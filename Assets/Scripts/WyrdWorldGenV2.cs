using System;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Second-generation continent baker. A warped six-province climate field drives six
/// genuinely different landform recipes inside ONE connected island: woodland valleys,
/// autumn hills, tidal mire, alpine cirques, terraced sandstone and a volcanic caldera.
/// Techniques follow the public procedural-terrain literature: fBm domain warping for
/// coastlines, ridged multifractal for orogeny, hydraulic droplet erosion, and a
/// height/slope/regional-pigment splat map for the runtime shader.
/// </summary>
public static class WyrdWorldGenV2
{
    public const byte Meadow = 0, Forest = 1, Swamp = 2, Mountain = 3, Plains = 4, Ashlands = 5, Ocean = 6;
    const float Half = WyrdWorldData.WorldSize * .5f;
    // Province seeds: a warm heartland surrounded by five distinct outer provinces.
    static readonly float[] AX = { .035f, .395f, -.035f, .185f, -.395f, -.285f };
    static readonly float[] AZ = { -.015f, .015f, -.415f, .385f, -.125f, .335f };

    sealed class Perlin
    {
        readonly int[] p = new int[512]; uint state;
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
    static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
    static Color32 Weight(float grass, float wet, float snow, float heat)
    {
        return new Color32((byte)(Sat(grass) * 255f), (byte)(Sat(wet) * 255f), (byte)(Sat(snow) * 255f), (byte)(Sat(heat) * 255f));
    }
    static float H(float v) { return Mathf.Clamp01(v); }

    static void Weights(float px, float pz, float[] w)
    {
        float total = 0f;
        for (int i = 0; i < 6; i++)
        {
            float dx = px - AX[i], dz = pz - AZ[i];
            float d2 = dx * dx + dz * dz + 0.00002f;
            float inv = 1f / (d2 * Mathf.Sqrt(d2));
            w[i] = inv; total += inv;
        }
        for (int i = 0; i < 6; i++) w[i] /= total;
    }

    public static WyrdWorldData Generate(int seed, Action<string> log = null)
    {
        var sw = Stopwatch.StartNew(); int res = WyrdWorldData.Resolution; int n = res * res;
        var noise = new Perlin(seed);
        float ox = (seed & 1023) * .173f + 11.3f, oz = ((seed >> 7) & 1023) * .091f + 51.7f;
        var raw = new float[n]; var landness = new float[n];
        var w = new float[6];
        float[] pmin = new float[6], pmax = new float[6];
        for (int i = 0; i < 6; i++) { pmin[i] = float.MaxValue; pmax[i] = float.MinValue; }

        for (int j = 0; j < res; j++)
        {
            float z = WyrdWorldData.ZAt(j), nz = z / Half;
            for (int i = 0; i < res; i++)
            {
                float x = WyrdWorldData.XAt(i), nx = x / Half;
                // Organic, warped province boundaries.
                float bx = nx + .31f * noise.Fbm(nx * 2.15f + 40.3f + ox * .03f, nz * 2.15f - 8.1f + oz * .03f, 3);
                float bz = nz + .31f * noise.Fbm(nx * 2.15f - 70.1f + ox * .03f, nz * 2.15f + 22.7f + oz * .03f, 3);
                Weights(bx, bz, w);

                float roll = noise.Fbm(nx * 2.12f + 13.1f + ox * .05f, nz * 2.12f + 5.3f + oz * .05f, 5);
                float roll2 = noise.Fbm(nx * 5.2f + 41.7f + ox * .08f, nz * 5.2f - 22.1f + oz * .08f, 4);
                float ridge = noise.Ridged(nx * 2.7f + 3.3f + ox * .03f, nz * 2.7f + 17.4f + oz * .03f, 5);
                float ridge2 = noise.Ridged(nx * 6.8f - 19.3f + ox * .05f, nz * 6.8f + 8.7f + oz * .05f, 4);
                float lakes = noise.Fbm(nx * 4.1f - 17.7f + ox * .04f, nz * 4.1f + 33.1f + oz * .04f, 3);

                // 0 - Verdant woodland: soft glacial hills and spring-fed pools.
                float hv = 29f + roll * 55f + roll2 * 15f + ridge * 9f - Smooth(.075f, .225f, lakes) * 49f;
                // 1 - Aurelian goldwood: higher rolling moraine country.
                float hg = 47f + roll * 64f + roll2 * 19f + ridge * 25f - Smooth(.18f, .30f, -lakes) * 9f;
                // 2 - Gloamfen mire: very low fen with many broad tidal pools.
                float hs = 10.5f + roll * 13f + roll2 * 4.5f + ridge * 2.2f - Smooth(.035f, .185f, lakes) * 29f;
                // 3 - Frostfang: ridged alpine massif rising from high foothills.
                float mask = Smooth(.27f, .61f, noise.Fbm(nx * 2.38f + 61.9f + ox * .04f, nz * 2.38f + 11.4f + oz * .04f, 3));
                float peak = (.155f + ridge) * (.76f + .36f * ridge2);
                float dm3 = Mathf.Sqrt((bx - AX[3]) * (bx - AX[3]) + (bz - AZ[3]) * (bz - AZ[3]));
                float dome3 = 1f - Smooth(.045f, .36f, dm3);
                float hm = 46f + roll * 35f + roll2 * 12f + mask * peak * peak * 420f + mask * ridge2 * 22f
                    + dome3 * (106f + ridge * 74f + ridge2 * 55f);
                // 4 - Sunscar mesa country: elevations are softly quantised into benches.
                float mesaNoise = noise.Fbm(nx * 3.3f + 7.7f + ox * .05f, nz * 3.3f - 39.8f + oz * .05f, 4);
                float raws = 33f + roll * 37f + roll2 * 9f + Smooth(-.01f, .255f, mesaNoise) * 57f;
                float step = 15.5f; float q = Mathf.Floor(raws / step); float fq = raws / step - q;
                float terrace = q * step + Smooth(.20f, .80f, fq) * step;
                float hs2 = Lerp(raws, terrace, .86f);
                float cut = Mathf.Abs(noise.Noise(nx * 5.4f + 23.3f, nz * 4.7f - 12.9f));
                hs2 -= (1f - Smooth(.018f, .105f, cut)) * 21f;
                // 5 - Cindersoul: corrugated volcanic highland with a molten rift system.
                float vmask = Smooth(.18f, .58f, noise.Fbm(nx * 2.62f - 31.1f + ox * .04f, nz * 2.62f + 48.6f + oz * .04f, 3));
                float vridge = noise.Ridged(nx * 3.25f + 47.2f + ox * .04f, nz * 3.25f - 21.7f + oz * .04f, 5);
                float vpeak = (.17f + vridge) * (.77f + .34f * ridge2);
                float dm5 = Mathf.Sqrt((bx - AX[5]) * (bx - AX[5]) + (bz - AZ[5]) * (bz - AZ[5]));
                float dome5 = 1f - Smooth(.045f, .34f, dm5);
                float ha = 38f + roll * 34f + roll2 * 14f + vmask * vpeak * vpeak * 300f
                    + dome5 * (64f + vridge * 88f + ridge2 * 52f);

                float hLand = w[0] * hv + w[1] * hg + w[2] * hs + w[3] * hm + w[4] * hs2 + w[5] * ha;
                if (hv < pmin[0]) pmin[0] = hv; if (hv > pmax[0]) pmax[0] = hv;
                if (hg < pmin[1]) pmin[1] = hg; if (hg > pmax[1]) pmax[1] = hg;
                if (hs < pmin[2]) pmin[2] = hs; if (hs > pmax[2]) pmax[2] = hs;
                if (hm < pmin[3]) pmin[3] = hm; if (hm > pmax[3]) pmax[3] = hm;
                if (hs2 < pmin[4]) pmin[4] = hs2; if (hs2 > pmax[4]) pmax[4] = hs2;
                if (ha < pmin[5]) pmin[5] = ha; if (ha > pmax[5]) pmax[5] = ha;

                // Shape the island with two scales of warped coastline: broad bights + fine coves.
                float cwx = nx + .235f * noise.Fbm(nx * 1.52f + 27.3f, nz * 1.52f - 11.7f, 3);
                float cwz = nz + .235f * noise.Fbm(nx * 1.52f - 19.4f, nz * 1.52f + 53.4f, 3);
                float cr = Mathf.Sqrt(cwx * cwx + cwz * cwz);
                float shore = .785f + .088f * noise.Fbm(nx * 2.5f + 6.6f, nz * 2.5f + 39.1f, 3) + .038f * noise.Fbm(nx * 6.9f - 13.4f, nz * 6.9f + 24.4f, 3);
                float land = Smooth(shore + .052f, shore - .052f, cr);
                landness[j * res + i] = land;
                raw[j * res + i] = -31f + land * (hLand + 31f);
            }
        }
        for (int i = 0; i < 6; i++) log?.Invoke("recipe " + i + " range " + pmin[i].ToString("F1") + " .. " + pmax[i].ToString("F1"));

        float min = float.MaxValue, max = float.MinValue;
        for (int k = 0; k < n; k++) { min = Math.Min(min, raw[k]); max = Math.Max(max, raw[k]); }
        log?.Invoke("raw range " + min.ToString("F1") + " .. " + max.ToString("F1") + " in " + sw.ElapsedMilliseconds + "ms");
        float[] hmap = (float[])raw.Clone();
        float span = Math.Max(.001f, max - min);
        for (int k = 0; k < n; k++) hmap[k] = (hmap[k] - min) / span;
        Erode(hmap, res, 190000, 46, .085f, 4.0f, .30f, .30f, 4.0f);
        for (int k = 0; k < n; k++) hmap[k] = min + hmap[k] * span;
        float emin = float.MaxValue, emax = float.MinValue, esum = 0; int landCount = 0;
        for (int k = 0; k < n; k++) { emin = Math.Min(emin, hmap[k]); emax = Math.Max(emax, hmap[k]); if (hmap[k] > 0) { landCount++; esum += hmap[k]; } }
        log?.Invoke("eroded range " + emin.ToString("F1") + " .. " + emax.ToString("F1") + " land=" + (landCount * 100f / n).ToString("F1") + "% meanLand=" + (esum / Math.Max(1, landCount)).ToString("F1") + " in " + sw.ElapsedMilliseconds + "ms");

        var data = new WyrdWorldData { seed = seed, heights = hmap };
        data.biome = new byte[n]; data.tint = new Color32[n]; data.layers = new Color32[n];
        int[] counts = new int[8];
        for (int j = 0; j < res; j++)
        {
            float z = WyrdWorldData.ZAt(j), nz = z / Half;
            for (int i = 0; i < res; i++)
            {
                float x = WyrdWorldData.XAt(i), nx = x / Half; int k = j * res + i; float h = hmap[k];
                float bx = nx + .31f * noise.Fbm(nx * 2.15f + 40.3f + ox * .03f, nz * 2.15f - 8.1f + oz * .03f, 3);
                float bz = nz + .31f * noise.Fbm(nx * 2.15f - 70.1f + ox * .03f, nz * 2.15f + 22.7f + oz * .03f, 3);
                Weights(bx, bz, w); int id = 0; for (int q = 1; q < 6; q++) if (w[q] > w[id]) id = q;
                if (landness[k] < .46f || h < -15f) id = Ocean;
                data.biome[k] = (byte)id; counts[id]++;

                float fine = Sat(.5f + noise.Fbm(nx * 13f + 5.4f, nz * 13f - 10.7f, 3) * 1.5f);
                float micro = Sat(.5f + noise.Fbm(nx * 39f + 8.8f, nz * 39f + 4.2f, 2) * 1.5f);
                float patch = Sat(.5f + noise.Fbm(nx * 5.1f - 21f, nz * 24f + 13f, 4) * 1.5f);
                Color c; Color32 layer;
                if (id == Meadow)
                {
                    c = Color.Lerp(C(.115f, .225f, .095f), C(.305f, .48f, .165f), fine * .76f + micro * .24f);
                    c = Color.Lerp(c, C(.455f, .49f, .165f), Smooth(.54f, .86f, patch) * .22f);
                    layer = Weight(1f, .07f + micro * .06f, 0, 0);
                }
                else if (id == Forest)
                {
                    c = Color.Lerp(C(.305f, .225f, .095f), C(.635f, .495f, .195f), fine * .72f + micro * .28f);
                    c = Color.Lerp(c, C(.595f, .345f, .125f), Smooth(.56f, .9f, patch) * .30f);
                    layer = Weight(.95f, .08f, 0, .08f);
                }
                else if (id == Swamp)
                {
                    c = Color.Lerp(C(.052f, .10f, .083f), C(.145f, .225f, .15f), fine * .72f + micro * .28f);
                    c = Color.Lerp(c, C(.215f, .25f, .095f), Smooth(.62f, .9f, patch) * .38f);
                    float wet = Smooth(6f, -1.5f, h);
                    layer = Weight(.68f, wet, 0, .10f + wet * .25f);
                }
                else if (id == Mountain)
                {
                    Color rock = Color.Lerp(C(.16f, .185f, .235f), C(.34f, .355f, .40f), fine * .7f + micro * .3f);
                    float sn = noise.Fbm(nx * 8.3f + 31f, nz * 8.3f + 24f, 3) * 31f;
                    float snow = Smooth(103f, 143f, h + sn) * Smooth(.14f, .52f, 1f - (1f - 0f));
                    snow = Smooth(103f, 143f, h + sn);
                    c = Color.Lerp(rock, C(.84f, .89f, .94f), snow * .93f);
                    layer = Weight(.25f, .08f, snow, 0);
                }
                else if (id == Plains)
                {
                    float band = .5f + .5f * Mathf.Sin(h * .31f + (noise.Fbm(nx * 4.1f + 17f, nz * 4.1f - 8f, 3)) * 2.5f + nx * 1.8f);
                    Color a = C(.34f, .25f, .105f), b = C(.69f, .56f, .25f), pale = C(.89f, .78f, .47f);
                    c = Color.Lerp(a, b, band);
                    c = Color.Lerp(c, pale, ref0(Smooth(.57f, .9f, patch) * .46f + micro * .10f));
                    c = Color.Lerp(c, C(.28f, .19f, .10f), Smooth(.65f, .95f, fine) * .14f);
                    layer = Weight(.04f, .03f, .90f, .04f);
                }
                else if (id == Ashlands)
                {
                    c = Color.Lerp(C(.092f, .074f, .090f), C(.265f, .185f, .20f), fine * .7f + micro * .3f);
                    c = Color.Lerp(c, C(.42f, .16f, .105f), Smooth(.55f, .9f, patch) * .42f);
                    float zone = Smooth(.035f, .23f, noise.Fbm(nx * 5.8f - 14.2f, nz * 5.8f + 33.3f, 3));
                    float fissure = 1f - Smooth(.015f, .075f, Mathf.Abs(noise.Noise(nx * 21f + 4.7f, nz * 21f - 8.9f)));
                    float heat = Sat(fissure * zone * 1.55f * (1f - Smooth(120f, 220f, h) * .55f));
                    c = Color.Lerp(c, C(.82f, .24f, .045f), heat * .72f);
                    layer = Weight(.035f, .025f, .03f, heat);
                }
                else
                {
                    c = Color.Lerp(C(.030f, .105f, .13f), C(.067f, .205f, .225f), fine); layer = Weight(0, .92f, 0, .06f);
                }
                data.tint[k] = c; data.layers[k] = layer;
            }
        }
        BlurColors(data.tint, res, 2);
        log?.Invoke("surface paint done in " + sw.ElapsedMilliseconds + "ms counts=" + string.Join("/", counts));

        // Curated vantage points. Each sits in a calm representative part of its province;
        // yaw is selected for nearby composition (open sky, rising ridgeline, tarn or peaks).
        float[] tx = { 29f, 56f, 2.4f, 105f, 57f, 62f };
        float[] lo = { 12f, 24f, 1.15f, 48f, 24f, 22f };
        float[] hi = { 49f, 98f, 6f, 154f, 112f, 118f };
        float[] ms = { .095f, .19f, .065f, .225f, .19f, .19f };
        for (int b = 0; b < 6; b++)
        {
            float best = float.MaxValue; int bi = -1, bj = -1;
            for (int j = 8; j < res - 8; j++)
            {
                float z = WyrdWorldData.ZAt(j), nz = z / Half;
                for (int i = 8; i < res - 8; i++)
                {
                    int k = j * res + i; if (data.biome[k] != b) continue;
                    float h = hmap[k]; if (h < lo[b] || h > hi[b]) continue;
                    float x = WyrdWorldData.XAt(i), nx = x / Half;
                    float sx = (hmap[k + 1] - hmap[k - 1]) / (2f * WyrdWorldData.Cell), sz = (hmap[k + res] - hmap[k - res]) / (2f * WyrdWorldData.Cell);
                    float slope = Mathf.Sqrt(sx * sx + sz * sz); if (slope > ms[b]) continue;
                    float dist = Mathf.Sqrt((nx - AX[b]) * (nx - AX[b]) + (nz - AZ[b]) * (nz - AZ[b]));
                    float score = Mathf.Abs(h - tx[b]) * .21f + slope * 26f + dist * 4.8f;
                    if (score < best) { best = score; bi = i; bj = j; }
                }
            }
            if (bi < 0) { bi = res / 2; bj = res / 2; }
            data.viewX[b] = WyrdWorldData.XAt(bi); data.viewZ[b] = WyrdWorldData.ZAt(bj);
            float here = data.HeightAt(data.viewX[b], data.viewZ[b]);
            float bestYaw = 0, bestScore = float.MinValue;
            for (int a = 0; a < 72; a++)
            {
                float ang = a * Mathf.PI * 2f / 72f, dx = Mathf.Sin(ang), dz = Mathf.Cos(ang);
                float mn = float.MaxValue, mx = float.MinValue, near = 0, far = 0, water = 0;
                for (int s = 1; s <= 12; s++)
                {
                    float d = 8f + s * 12.5f; float hh = data.HeightAt(data.viewX[b] + dx * d, data.viewZ[b] + dz * d);
                    mn = Math.Min(mn, hh); mx = Math.Max(mx, hh); if (s <= 3) near += hh; if (s >= 10) far += hh; if (hh < .25f) water += 1f;
                }
                near /= 3f; far /= 3f;
                float sc = (mx - mn) * .72f + (far - near) * .18f;
                if (b == 2) sc = water * 13f + (far - near) * .12f - Mathf.Max(0, far - here - 8f) * .25f;
                else if (b == 3 || b == 5) sc = far * .43f + Mathf.Max(0, mx - here) * .42f + (mx - mn) * .15f;
                else if (b == 4) sc = (mx - mn) * .8f + (far - near) * .24f + water * 3f;
                else sc = (mx - mn) * .62f + Mathf.Max(0, far - here) * .22f + water * 2.2f;
                if (sc > bestScore) { bestScore = sc; bestYaw = ang * Mathf.Rad2Deg; }
            }
            data.viewYaw[b] = bestYaw;
            log?.Invoke("view " + b + " " + data.viewX[b].ToString("F0") + "," + data.viewZ[b].ToString("F0") + " h=" + here.ToString("F1") + " yaw=" + bestYaw.ToString("F1"));
        }
        data.spawnX = data.viewX[0]; data.spawnZ = data.viewZ[0]; data.spawnYaw = data.viewYaw[0];
        log?.Invoke("spawn " + data.spawnX.ToString("F1") + "," + data.spawnZ.ToString("F1") + " h=" + data.SpawnHeight.ToString("F1") + " yaw=" + data.spawnYaw.ToString("F1"));
        return data;
    }
    static float ref0(float v) { return v; }

    static void BlurColors(Color32[] a, int res, int r)
    {
        var tmp = new Color32[a.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    int rr = 0, gg = 0, bb = 0, cnt = 0;
                    for (int dz = -r; dz <= r; dz++)
                    {
                        int zz = Mathf.Clamp(j + dz, 0, res - 1);
                        for (int dx = -r; dx <= r; dx++)
                        {
                            Color32 q = a[zz * res + Mathf.Clamp(i + dx, 0, res - 1)]; rr += q.r; gg += q.g; bb += q.b; cnt++;
                        }
                    }
                    tmp[j * res + i] = new Color32((byte)(rr / cnt), (byte)(gg / cnt), (byte)(bb / cnt), 255);
                }
            Array.Copy(tmp, a, a.Length);
        }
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
        // Talus relaxation adapted from the thermal-erosion stage of
        // bshishov/UnityTerrainErosionGPU (MIT): steep rock sheds material into its
        // lower neighbours until the local slope falls below the talus angle.
        // Offline CPU pass, baked once; the game never pays for it at runtime.
        ThermalRelax(map, res, 5, .0032f, .16f);
    }

    static readonly float[] TalusDistance = { 1f, .70710678f, 1f, .70710678f, 1f, .70710678f, 1f, .70710678f };
    static readonly int[] TalusX = { -1, 0, 1, -1, 1, -1, 0, 1 };
    static readonly int[] TalusY = { -1, -1, -1, 0, 0, 1, 1, 1 };
    static void ThermalRelax(float[] h, int res, int passes, float talus, float rate)
    {
        var delta = new float[h.Length];
        for (int pass = 0; pass < passes; pass++)
        {
            System.Array.Clear(delta, 0, delta.Length);
            for (int y = 1; y < res - 1; y++)
            for (int x = 1; x < res - 1; x++)
            {
                int i = y * res + x; float move = 0f;
                for (int k = 0; k < 8; k++)
                {
                    float diff = h[i] - h[(y + TalusY[k]) * res + x + TalusX[k]];
                    float excess = diff - talus * TalusDistance[k];
                    if (excess > 0f) move += excess;
                }
                if (move <= 0f) continue;
                float budget = move * rate * .48f;
                for (int k = 0; k < 8; k++)
                {
                    int j = (y + TalusY[k]) * res + x + TalusX[k];
                    float excess = h[i] - h[j] - talus * TalusDistance[k];
                    if (excess <= 0f) continue;
                    float amount = budget * excess / move;
                    delta[i] -= amount; delta[j] += amount;
                }
            }
            for (int i = 0; i < h.Length; i++) h[i] += delta[i];
        }
    }
}
