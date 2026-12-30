using System;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Deterministic continent baker. The same seed always produces the same 4.096 km island:
/// warped coastline, continental hills, ridged mountain belts, lake basins, hydraulic erosion,
/// climate-driven biome provinces and vertex paint for the terrain shader.
/// </summary>
public static class WyrdWorldGen
{
    public const byte Meadow = 0, Forest = 1, Swamp = 2, Mountain = 3, Plains = 4, Ashlands = 5, Ocean = 6;
    public static readonly string[] Names = { "翠幕林", "幽松密林", "雾霭沼泽", "霜脊群山", "金穗原野", "烬火荒原", "无垠海" };
    public static readonly string[] English = { "EMERALD MEADOWS", "GLOAMWOOD", "MIREFEN", "RIMEPEAKS", "GILDED PLAINS", "CINDER WASTES", "OPEN SEA" };

    sealed class Perlin
    {
        readonly int[] p = new int[512];
        uint state;
        public Perlin(int seed)
        {
            state = (uint)seed * 747796405u + 2891336453u;
            var src = new int[256]; for (int i = 0; i < 256; i++) src[i] = i;
            for (int i = 255; i > 0; i--) { int j = (int)(Next() % (uint)(i + 1)); int t = src[i]; src[i] = src[j]; src[j] = t; }
            for (int i = 0; i < 512; i++) p[i] = src[i & 255];
        }
        uint Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state; }
        static float Fade(float t) { return t * t * t * (t * (t * 6 - 15) + 10); }
        static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y; case 1: return -x + y; case 2: return x - y; case 3: return -x - y;
                case 4: return x * 1.4142f; case 5: return -x * 1.4142f; case 6: return y * 1.4142f; default: return -y * 1.4142f;
            }
        }
        public float Noise(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi; int X = xi & 255, Y = yi & 255;
            float u = Fade(xf), v = Fade(yf);
            int aa = p[p[X] + Y], ab = p[p[X] + Y + 1], ba = p[p[X + 1] + Y], bb = p[p[X + 1] + Y + 1];
            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1), Grad(bb, xf - 1, yf - 1), u);
            return Lerp(x1, x2, v);
        }
        public float Fbm(float x, float y, int oct, float gain = .5f, float lac = 2.03f)
        {
            float s = 0, a = .5f, n = 0;
            for (int i = 0; i < oct; i++) { s += a * Noise(x, y); n += a; x = x * lac + 17.17f; y = y * lac - 9.31f; a *= gain; }
            return s / n;
        }
        public float Ridged(float x, float y, int oct)
        {
            float s = 0, a = .55f, n = 0, prev = 1f;
            for (int i = 0; i < oct; i++)
            {
                float v = 1f - Math.Abs(Noise(x, y)); v *= v; v *= prev; prev = Mathf.Clamp01(v * 1.8f);
                s += v * a; n += a; x = x * 2.07f + 5.3f; y = y * 2.07f + 12.7f; a *= .49f;
            }
            return s / n;
        }
    }

    static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    static float Sat(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
    static float Smooth(float e0, float e1, float x) { float t = Sat((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

    public static WyrdWorldData Generate(int seed, Action<string> log = null)
    {
        var sw = Stopwatch.StartNew(); int res = WyrdWorldData.Resolution; int n = res * res; const float half = WyrdWorldData.WorldSize * .5f;
        var noise = new Perlin(seed);
        float ox = (seed & 1023) * .173f + 11.3f, oz = ((seed >> 7) & 1023) * .091f + 51.7f;

        float[] raw = new float[n];
        for (int j = 0; j < res; j++)
        {
            float z = WyrdWorldData.ZAt(j), nz = z / half;
            for (int i = 0; i < res; i++)
            {
                float x = WyrdWorldData.XAt(i), nx = x / half;
                // Domain-warped island silhouette. Big bays and headlands come from low-frequency noise.
                float wx = noise.Fbm(x * .00055f + ox, z * .00055f + oz, 3);
                float wz = noise.Fbm(x * .00055f - 73.1f + ox, z * .00055f + 31.7f + oz, 3);
                float wnx = nx + wx * .46f, wnz = nz + wz * .46f;
                float rw = (float)Math.Sqrt(wnx * wnx + wnz * wnz);
                float shape = noise.Fbm(x * .00040f + 31.9f + ox, z * .00040f - 12.3f + oz, 4);
                float coast = rw - shape * .46f;
                float cont = Smooth(1.03f, .76f, coast);
                float hills = noise.Fbm(x * .00105f + 12 + ox, z * .00105f + 4 + oz, 5);
                float upland = noise.Fbm(x * .0021f + 55 + ox, z * .0021f - 27 + oz, 4);
                float grain = noise.Fbm(x * .0063f + 16 + ox, z * .0063f + 78 + oz, 3);
                float h = -32f + cont * (58f + hills * 42f + upland * 19f + grain * 5.2f + 14f);

                // Tectonic belts: ridged noise only becomes mountains inside a broad provincial mask.
                float province = noise.Fbm(x * .00047f + 94.1f - ox, z * .00047f + 66.2f + oz, 3);
                float prov = Sat(province * 1.95f + .46f);
                float belt = Smooth(.55f, .79f, prov);
                float ridge = noise.Ridged(x * .00122f + 59f - ox, z * .00122f + 23f + oz, 5);
                float ridge2 = noise.Ridged(x * .00315f + 71f + ox, z * .00315f + 43f - oz, 3);
                float mountain = belt * cont * (0.22f + ridge) * (0.84f + .32f * ridge2);
                h += mountain * mountain * 235f;
                // Broad saddle rises under the foothills so ranges grow out of high land, not flat plains.
                h += belt * cont * 19f;

                // Inland lake basins: shallow depressions with irregular shores in low/mid country.
                float lakes = noise.Fbm(x * .00145f + 133.7f + oz, z * .00145f + 29.1f - ox, 4);
                float lakeMask = Smooth(.13f, .34f, lakes) * (1f - Smooth(.25f, .62f, mountain)) * cont;
                h -= lakeMask * 31f;
                raw[j * res + i] = h;
            }
        }
        float min = float.MaxValue, max = float.MinValue; for (int k = 0; k < n; k++) { min = Math.Min(min, raw[k]); max = Math.Max(max, raw[k]); }
        log?.Invoke("raw range " + min.ToString("F1") + " .. " + max.ToString("F1") + " in " + sw.ElapsedMilliseconds + "ms");

        // Work in normalised elevation for numerically stable droplets, then scale back to metres.
        float[] hmap = (float[])raw.Clone();
        float span = Math.Max(.001f, max - min);
        for (int k = 0; k < n; k++) hmap[k] = (hmap[k] - min) / span;
        Erode(hmap, res, 175000, 42, .085f, 4.0f, .30f, .30f, 4.0f);
        for (int k = 0; k < n; k++) hmap[k] = min + hmap[k] * span;
        float emin = float.MaxValue, emax = float.MinValue, esum = 0; int land = 0;
        for (int k = 0; k < n; k++) { emin = Math.Min(emin, hmap[k]); emax = Math.Max(emax, hmap[k]); if (hmap[k] > 0) { land++; esum += hmap[k]; } }
        log?.Invoke("eroded range " + emin.ToString("F1") + " .. " + emax.ToString("F1") + " land=" + (land * 100f / n).ToString("F1") + "% meanLand=" + (esum / Math.Max(1, land)).ToString("F1") + " in " + sw.ElapsedMilliseconds + "ms");

        var data = new WyrdWorldData { seed = seed, heights = hmap };
        data.biome = new byte[n]; data.tint = new Color32[n]; data.layers = new Color32[n];
        float[] temp = new float[n], moist = new float[n];
        int[] counts = new int[7];
        for (int j = 0; j < res; j++)
        {
            float z = WyrdWorldData.ZAt(j);
            for (int i = 0; i < res; i++)
            {
                int k = j * res + i; float x = WyrdWorldData.XAt(i), h = hmap[k];
                float tw = noise.Fbm(x * .00073f + 33f, z * .00073f - 17f, 2);
                float mw = noise.Fbm(x * .00078f - 48f, z * .00078f + 29f, 2);
                float t = noise.Fbm((x + tw * 370f) * .00047f + 71.3f - ox, (z + tw * 370f) * .00047f + 18.8f + oz, 4);
                float m = noise.Fbm((x + mw * 390f) * .00050f + 187.1f + oz, (z + mw * 390f) * .00050f + 9.3f - ox, 4);
                float T = Sat(.50f + t * 2.05f);
                float M = Sat(.50f + m * 2.0f);
                temp[k] = T; moist[k] = M;
                int id;
                if (h > 104f + (T - .5f) * 18f) id = Mountain;
                else if (M > .625f && T < .60f && h < 38f) id = Swamp;
                else if (T > .655f && M < .47f) id = Ashlands;
                else if (T > .565f && M < .57f) id = Plains;
                else if (T < .47f || M > .585f) id = Forest;
                else id = Meadow;
                if ((id != Swamp && h < 0.15f) || h < -2.4f) id = Ocean;
                data.biome[k] = (byte)id; counts[id]++;
            }
        }
        // Prefer a spacious, gently rolling Meadow clearing for the first hearth.
        float best = float.MaxValue; int bi = -1, bj = -1;
        for (int j = 20; j < res - 20; j++)
        {
            float z = WyrdWorldData.ZAt(j);
            for (int i = 20; i < res - 20; i++)
            {
                int k = j * res + i; float x = WyrdWorldData.XAt(i), h = hmap[k];
                float dc = (float)Math.Sqrt(x * x + z * z);
                if (dc > 1340 || dc < 120 || data.biome[k] != Meadow || h < 12f || h > 62f) continue;
                float sx = (hmap[k + 1] - hmap[k - 1]) / (2f * WyrdWorldData.Cell), sz = (hmap[k + res] - hmap[k - res]) / (2f * WyrdWorldData.Cell);
                float slope = (float)Math.Sqrt(sx * sx + sz * sz); if (slope > .24f) continue;
                int same = 0; for (int a = -14; a <= 14; a += 2) for (int b = -14; b <= 14; b += 2) if (data.biome[k + a * res + b] == Meadow) same++;
                float score = slope * 14f + Math.Abs(h - 25f) * .05f + dc / 2800f + (1f - same / 225f) * 8f;
                if (score < best) { best = score; bi = i; bj = j; }
            }
        }
        if (bi < 0) { bi = res / 2; bj = res / 2; log?.Invoke("WARN no meadow clearing found; fallback centre"); }
        data.spawnX = WyrdWorldData.XAt(bi); data.spawnZ = WyrdWorldData.ZAt(bj);
        // Face downhill where possible, giving the opening shot a vista instead of a wall of trees.
        float faceBest = float.MaxValue;
        for (int a = 0; a < 24; a++)
        {
            float ang = a * Mathf.PI * 2f / 24f; float dx = Mathf.Sin(ang), dz = Mathf.Cos(ang), sum = 0;
            for (int s = 1; s <= 5; s++) sum += data.HeightAt(data.spawnX + dx * s * 38f, data.spawnZ + dz * s * 38f);
            if (sum < faceBest) { faceBest = sum; data.spawnYaw = ang * Mathf.Rad2Deg; }
        }
        log?.Invoke("spawn " + data.spawnX.ToString("F0") + "," + data.spawnZ.ToString("F0") + " h=" + data.HeightAt(data.spawnX, data.spawnZ).ToString("F1") + " yaw=" + data.spawnYaw.ToString("F0") + " counts=" + string.Join("/", counts));

        // Vertex paint. Color is authored in-gamut; the terrain shader multiplies it by grayscale detail,
        // slope rock and altitude snow rather than simply tinting one flat texture.
        for (int j = 0; j < res; j++)
        {
            float z = WyrdWorldData.ZAt(j);
            for (int i = 0; i < res; i++)
            {
                int k = j * res + i, id = data.biome[k]; float x = WyrdWorldData.XAt(i), h = hmap[k];
                float fine = Sat(noise.Fbm(x * .0083f + 5.4f, z * .0083f - 10.7f, 3) * 1.5f + .5f);
                float micro = Sat(noise.Fbm(x * .027f + 88f, z * .027f + 42f, 2) * 1.3f + .5f);
                float slope = data.SlopeAt(x, z);
                Color32 c; Color32 w;
                if (id == Meadow)
                {
                    Color a = new Color(.25f, .43f, .145f), b = new Color(.43f, .58f, .24f);
                    c = Color.Lerp(a, b, fine * .8f + micro * .2f);
                    w = Weight(.92f, .10f, 0f, 0f);
                }
                else if (id == Forest)
                {
                    Color a = new Color(.12f, .205f, .095f), b = new Color(.24f, .32f, .145f);
                    c = Color.Lerp(a, b, fine); w = Weight(.52f + fine * .22f, .20f, 0f, 0f);
                }
                else if (id == Swamp)
                {
                    Color a = new Color(.075f, .145f, .12f), b = new Color(.17f, .245f, .145f);
                    c = Color.Lerp(a, b, fine); w = Weight(.56f, .82f, 0f, 0f);
                }
                else if (id == Plains)
                {
                    Color a = new Color(.55f, .41f, .175f), b = new Color(.76f, .585f, .28f);
                    c = Color.Lerp(a, b, fine * .7f + micro * .3f); w = Weight(.95f, .06f, 0f, 0f);
                }
                else if (id == Ashlands)
                {
                    Color a = new Color(.115f, .072f, .065f), b = new Color(.245f, .12f, .10f);
                    c = Color.Lerp(a, b, fine); w = Weight(.04f, .02f, 0f, 0f);
                }
                else if (id == Mountain)
                {
                    Color a = new Color(.235f, .245f, .27f), b = new Color(.39f, .365f, .36f);
                    c = Color.Lerp(a, b, fine); float snowNoise = noise.Fbm(x * .0033f + 81f, z * .0033f + 24f, 3) * 38f;
                    float snow = Smooth(112f, 153f, h + snowNoise) * Smooth(.34f, .68f, 1f - slope);
                    if (snow > .2f) c = Color.Lerp(c, new Color(.75f, .80f, .84f), snow * .44f);
                    w = Weight(.10f, .08f, snow, 0f);
                }
                else
                {
                    c = Color.Lerp(new Color(.065f, .165f, .175f), new Color(.12f, .285f, .255f), fine);
                    w = Weight(.22f, .65f, 0f, 0f);
                }
                data.tint[k] = c; data.layers[k] = w;
            }
        }
        BlurColors(data.tint, res, 2);
        log?.Invoke("surface paint done in " + sw.ElapsedMilliseconds + "ms");
        return data;
    }

    static Color32 Weight(float grass, float wet, float snow, float heat)
    {
        return new Color32((byte)(Sat(grass) * 255f), (byte)(Sat(wet) * 255f), (byte)(Sat(snow) * 255f), (byte)(Sat(heat) * 255f));
    }

    static void BlurColors(Color32[] a, int res, int r)
    {
        var tmp = new Color32[a.Length]; int[] sum = new int[res];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int j = 0; j < res; j++)
            {
                for (int ch = 0; ch < 3; ch++)
                {
                    int s = 0; for (int x = -r; x <= r; x++) s += Chan(a[j * res + Mathf.Clamp(x, 0, res - 1)], ch);
                    for (int i = 0; i < res; i++)
                    {
                        int v = s / (2 * r + 1); tmp[j * res + i] = WithChan(tmp[j * res + i], ch, (byte)v, a[j * res + i].a);
                        s += Chan(a[j * res + Mathf.Clamp(i + r + 1, 0, res - 1)], ch) - Chan(a[j * res + Mathf.Clamp(i - r, 0, res - 1)], ch);
                    }
                }
            }
            for (int i = 0; i < res; i++)
            {
                for (int ch = 0; ch < 3; ch++)
                {
                    int s = 0; for (int z = -r; z <= r; z++) s += Chan(tmp[Mathf.Clamp(z, 0, res - 1) * res + i], ch);
                    for (int j = 0; j < res; j++)
                    {
                        int v = s / (2 * r + 1); a[j * res + i] = WithChan(a[j * res + i], ch, (byte)v, 255); a[j * res + i].a = 255;
                        s += Chan(tmp[Mathf.Clamp(j + r + 1, 0, res - 1) * res + i], ch) - Chan(tmp[Mathf.Clamp(j - r, 0, res - 1) * res + i], ch);
                    }
                }
            }
        }
    }
    static int Chan(Color32 c, int ch) { return ch == 0 ? c.r : ch == 1 ? c.g : c.b; }
    static Color32 WithChan(Color32 c, int ch, byte v, byte alpha)
    {
        if (ch == 0) c.r = v; else if (ch == 1) c.g = v; else c.b = v; c.a = alpha; return c;
    }

    // Particle hydraulic erosion: water carries sediment downhill, deposits it in hollows and scours banks.
    static void Erode(float[] map, int res, int droplets, int life, float inertia, float capacityFactor, float erodeSpeed, float depositSpeed, float gravity)
    {
        var rng = new System.Random(93517);
        int radius = 2; var bx = new System.Collections.Generic.List<int>(); var by = new System.Collections.Generic.List<int>(); var bw = new System.Collections.Generic.List<float>();
        float ws = 0; for (int y = -radius; y <= radius; y++) for (int x = -radius; x <= radius; x++) { float d = (float)Math.Sqrt(x * x + y * y); if (d <= radius) { float wt = 1f - d / (radius + 1f); bx.Add(x); by.Add(y); bw.Add(wt); ws += wt; } }
        for (int b = 0; b < bw.Count; b++) bw[b] /= ws;
        for (int drop = 0; drop < droplets; drop++)
        {
            float px = 3 + (float)rng.NextDouble() * (res - 7), py = 3 + (float)rng.NextDouble() * (res - 7);
            if (map[(int)py * res + (int)px] < .065f) continue;
            float dirX = 0, dirY = 0, speed = 1f, water = 1f, sediment = 0f;
            for (int l = 0; l < life; l++)
            {
                int nx = (int)px, ny = (int)py; float cx = px - nx, cy = py - ny; int idx = ny * res + nx;
                float hNW = map[idx], hNE = map[idx + 1], hSW = map[idx + res], hSE = map[idx + res + 1];
                float gx = (hNE - hNW) * (1 - cy) + (hSE - hSW) * cy;
                float gy = (hSW - hNW) * (1 - cx) + (hSE - hNE) * cx;
                float height = hNW * (1 - cx) * (1 - cy) + hNE * cx * (1 - cy) + hSW * (1 - cx) * cy + hSE * cx * cy;
                dirX = dirX * inertia - gx * (1 - inertia); dirY = dirY * inertia - gy * (1 - inertia);
                float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY); if (len < 1e-7f) break; dirX /= len; dirY /= len;
                px += dirX; py += dirY;
                if (px < 3 || px > res - 4 || py < 3 || py > res - 4) break;
                int mx = (int)px, my = (int)py; float c2x = px - mx, c2y = py - my; int mi = my * res + mx;
                float newHeight = map[mi] * (1 - c2x) * (1 - c2y) + map[mi + 1] * c2x * (1 - c2y) + map[mi + res] * (1 - c2x) * c2y + map[mi + res + 1] * c2x * c2y;
                float delta = newHeight - height;
                float capacity = Math.Max(-delta * speed * water * capacityFactor, .012f);
                if (sediment > capacity || delta > 0)
                {
                    float amount = delta > 0 ? Math.Min(delta, sediment) : (sediment - capacity) * depositSpeed; sediment -= amount;
                    map[idx] += amount * (1 - cx) * (1 - cy); map[idx + 1] += amount * cx * (1 - cy); map[idx + res] += amount * (1 - cx) * cy; map[idx + res + 1] += amount * cx * cy;
                }
                else
                {
                    float amount = Math.Min((capacity - sediment) * erodeSpeed, -delta); sediment += amount;
                    for (int b = 0; b < bw.Count; b++) { int ex = nx + bx[b], ey = ny + by[b]; if (ex > 1 && ex < res - 2 && ey > 1 && ey < res - 2) map[ey * res + ex] -= amount * bw[b]; }
                }
                speed = (float)Math.Sqrt(Math.Max(0f, speed * speed + -delta * gravity));
                water *= .985f;
            }
        }
    }
}
