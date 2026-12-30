using UnityEngine;

/// <summary>Second-pass landform sculpt. Keeps the authored continent bytes as a base map,
/// then gives every province its own geomorphology: rivers, tarns, peat pools, ridged alpine
/// peaks, a dune sea and a live stratovolcano with a crater lake and outflow channels.</summary>
public static class WyrdSculpt
{
    public static readonly Vector2 VolcanoCentre = new Vector2(-880f, 1080f);
    public static readonly Vector2 AlpineCentre = new Vector2(780f, 990f);
    public static readonly Vector2 GoldTarnCentre = new Vector2(980f, -260f);
    public const float VolcanoRadius = 880f;
    public const float CraterRadius = 104f;
    public static float LavaY = 286f;
    public static float SummitY = 318f;
    public const float AlpineLevel = 84.5f;
    public const float AlpineRadiusX = 132f, AlpineRadiusZ = 96f;
    public static bool Applied;

    public static float Fbm(float x, float y)
    {
        float sum = 0f, a = .5f;
        for (int i = 0; i < 4; i++) { sum += a * Mathf.PerlinNoise(x + i * 17.13f, y + i * 9.71f); x *= 2.03f; y *= 2.03f; a *= .5f; }
        return sum / .9375f;
    }
    static float S(float a, float b, float v) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v)); }
    static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

    public static float RainRiverZ(float x)
    {
        return -100f + 76f * Mathf.Sin((x - 10f) * .0105f) + 29f * Mathf.Sin(x * .024f + 1.1f);
    }
    public static float RainLakeRadius(float x, float z)
    {
        float dx = (x + 230f) / 112f, dz = (z - 175f) / 78f;
        return dx * dx + dz * dz;
    }
    public static float GoldTarnRadius(float x, float z)
    {
        float dx = (x - GoldTarnCentre.x) / 112f, dz = (z - GoldTarnCentre.y) / 72f;
        return dx * dx + dz * dz;
    }
    public static float AlpineRadius(float x, float z)
    {
        float dx = (x - AlpineCentre.x) / AlpineRadiusX, dz = (z - AlpineCentre.y) / AlpineRadiusZ;
        return dx * dx + dz * dz;
    }
    public static bool InsideAlpineLake(float x, float z) { return AlpineRadius(x, z) < 1.0f; }

    public static bool Interior(byte[] b, int ix, int iy, int margin, byte id)
    {
        int span = WyrdWorldData.Resolution - 1;
        return b[Mathf.Clamp(iy, 0, span) * WyrdWorldData.Resolution + Mathf.Clamp(ix - margin, 0, span)] == id
            && b[Mathf.Clamp(iy, 0, span) * WyrdWorldData.Resolution + Mathf.Clamp(ix + margin, 0, span)] == id
            && b[Mathf.Clamp(iy - margin, 0, span) * WyrdWorldData.Resolution + Mathf.Clamp(ix, 0, span)] == id
            && b[Mathf.Clamp(iy + margin, 0, span) * WyrdWorldData.Resolution + Mathf.Clamp(ix, 0, span)] == id;
    }

    public static void Apply(WyrdWorldData d)
    {
        if (Applied) return;
        Applied = true;
        int R = WyrdWorldData.Resolution; byte[] origB = (byte[])d.biome.Clone();
        float[] origH = (float[])d.heights.Clone();
        float bestCrater = 99999f, bestSummit = -99999f;
        for (int j = 0; j < R; j++) for (int i = 0; i < R; i++)
        {
            int k = j * R + i; byte biome = origB[k]; if (biome > 5) continue;
            float x = WyrdWorldData.XAt(i), z = WyrdWorldData.ZAt(j), h = origH[k], h0 = h;
            Color32 l = d.layers[k]; float snow = l.b / 255f, wet = l.g / 255f, heat = l.a / 255f;
            float margin = S(0f, 42f, Mathf.Min(Mathf.Min(x + 2048f, 2048f - x), Mathf.Min(z + 2048f, 2048f - z)));

            if (biome == 0)
            {
                // Rainwood: a broad meandering trout river, an oxbow lake and deep rolling hollows.
                float hills = (Fbm(x * .0062f + 1.3f, z * .0062f + 7.4f) - .5f) * 32f;
                h += hills * S(12f, 90f, Mathf.Abs(z - RainRiverZ(x)));
                float dist = Mathf.Abs(z - RainRiverZ(x));
                float w = 1f - S(21f, 69f, dist);
                if (Mathf.Abs(x) < 690f) h = Mathf.Lerp(h, -3.2f + .38f * Mathf.PerlinNoise(x * .044f, z * .044f), w);
                float lr = Mathf.Sqrt(RainLakeRadius(x, z)) + (Fbm(x * .022f, z * .022f) - .5f) * .15f;
                float lw = 1f - S(.74f, 1.19f, lr);
                h = Mathf.Lerp(h, -3.7f, lw);
                wet = Mathf.Max(wet, Mathf.Max(w, lw) * .86f);
            }
            else if (biome == 1)
            {
                // Amberwood: higher moraine ridges, scattered forest tarns.
                float hills = (Fbm(x * .0049f + 8f, z * .0049f + 2f) - .5f) * 42f;
                h += hills;
                float lr = Mathf.Sqrt(GoldTarnRadius(x, z)) + (Fbm(x * .024f + 3f, z * .024f) - .5f) * .17f;
                float lw = 1f - S(.70f, 1.17f, lr);
                h = Mathf.Lerp(h, -3.4f, lw);
                wet = Mathf.Max(wet, lw * .82f);
            }
            else if (biome == 2)
            {
                // Blackwater: dozens of irregular bog pools separated by mossy hummocks.
                bool core = Interior(origB, i, j, 34, 2);
                float basin = Fbm(x * .0105f + 13f, z * .0105f + 5f) + .22f * Fbm(x * .027f + 9f, z * .027f + 1f);
                float pool = core ? S(.54f, .70f, basin) : 0f;
                float bed = -1.7f - 1.2f * Mathf.PerlinNoise(x * .032f + 5f, z * .032f + 8f);
                h = Mathf.Lerp(h + (Fbm(x * .04f, z * .04f) - .5f) * 2.8f, bed, pool * margin);
                wet = Mathf.Max(wet, Mathf.Clamp01(pool * 1.3f + .24f));
            }
            else if (biome == 3)
            {
                // Rimefang: eroded arêtes and avalanche couloirs instead of one smooth snow dome.
                float r = 1f - Mathf.Abs(Fbm(x * .0066f + 4.1f, z * .0066f + 9.3f) * 2f - 1f);
                float r2 = 1f - Mathf.Abs(Fbm(x * .015f + 2.7f, z * .015f + 1.9f) * 2f - 1f);
                float high = S(48f, 138f, h);
                h += ((r - .54f) * 82f + (r2 - .52f) * 21f) * high;
                h += (Fbm(x * .0042f + 22f, z * .0042f + 17f) - .5f) * 22f;
                float lr = Mathf.Sqrt(AlpineRadius(x, z)) + (Fbm(x * .028f + 12f, z * .028f) - .5f) * .12f;
                float lw = 1f - S(.83f, 1.09f, lr);
                h = Mathf.Lerp(h, AlpineLevel - 3.1f, lw);
                snow = Mathf.Max(snow, S(52f, 102f, h));
                if (lw > .40f) snow *= Mathf.Lerp(.30f, 1f, Mathf.Abs(lw * 2f - 1f)); // dark wind-scoured shore / ice rim
                wet = Mathf.Max(wet, lw * .8f);
            }
            else if (biome == 4)
            {
                // Windscar: transverse barchan dunes. Long windward slopes, sharp crests and troughs.
                float n = Fbm(x * .0032f + 7f, z * .0032f + 2f);
                float m = Fbm(x * .0085f + 11f, z * .0085f + 4f);
                float phase = (x * .77f + z * .64f) * .024f + n * 8.4f + Mathf.Sin(z * .006f + x * .002f) * 1.3f;
                float wave = Mathf.Sin(phase);
                float crest = Mathf.Pow(.5f + .5f * wave, 1.7f);
                float dune = 7f + crest * (66f + 24f * m) + m * 19f;
                h = Mathf.Lerp(h, dune, .90f);
                snow = 0f; wet = 0f; heat = 0f;
            }
            else if (biome == 5)
            {
                float baseAsh = Mathf.Lerp(h, 42f + (Fbm(x * .009f + 4f, z * .009f) - .5f) * 35f, .83f);
                float dx = x - VolcanoCentre.x, dz = z - VolcanoCentre.y;
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                float ang = Mathf.Atan2(dx, dz);
                float t = Clamp01(1f - r / VolcanoRadius);
                float cone = 340f * Mathf.Pow(t, 1.32f);
                cone *= 1f + .075f * (Fbm(x * .018f, z * .018f) - .5f) * 2f * t;
                cone += Mathf.Sin(ang * 11f + r * .012f + Mathf.Sin(r * .017f)) * 8f * t;
                h = baseAsh + cone;
                float crater = 1f - S(34f, CraterRadius, r);
                h -= crater * (94f - 9f * Mathf.Cos(ang * 5f));
                float rn = Mathf.Sqrt(AlpineRadius(x, z));
                heat = Mathf.Max(heat, Clamp01(crater * 1.2f + Mathf.Exp(-r / 140f) * .75f));
                wet = 0f;
            }
            d.heights[k] = h;
            d.layers[k] = new Color32(l.r, (byte)(Clamp01(wet) * 255f), (byte)(Clamp01(snow) * 255f), (byte)(Clamp01(heat) * 255f));
        }

        // Measure the crater floor and rim after the full pass (including its noisy outline).
        for (int j = 0; j < R; j++) for (int i = 0; i < R; i++)
        {
            int k = j * R + i; if (origB[k] != 5) continue;
            float x = WyrdWorldData.XAt(i), z = WyrdWorldData.ZAt(j);
            float r = Vector2.Distance(new Vector2(x, z), VolcanoCentre);
            if (r < 70f) bestCrater = Mathf.Min(bestCrater, d.heights[k]);
            if (r < CraterRadius + 24f) bestSummit = Mathf.Max(bestSummit, d.heights[k]);
        }
        LavaY = bestCrater + 15.5f; SummitY = bestSummit;

        // Curated framing points on dry ground / shorelines. The update only sets positions, not the map.
        d.viewX[0] = -280f; d.viewZ[0] = 100f; d.viewYaw[0] = 34f;
        d.viewX[1] = 1318f; d.viewZ[1] = -226f; d.viewYaw[1] = -96f;
        d.viewX[2] = 340f; d.viewZ[2] = -1020f; d.viewYaw[2] = 300f;
        d.viewX[3] = 940f; d.viewZ[3] = 1000f; d.viewYaw[3] = -106f;
        d.viewX[4] = -1240f; d.viewZ[4] = -430f; d.viewYaw[4] = 78f;
        d.viewX[5] = -410f; d.viewZ[5] = 940f; d.viewYaw[5] = -64f;
        // Spawn on the river terrace, looking upstream into the Rainwood.
        d.spawnX = d.viewX[0]; d.spawnZ = d.viewZ[0]; d.spawnYaw = d.viewYaw[0];
        Debug.Log("WYRD_SCULPT_OK crater=" + bestCrater.ToString("0.0") + " summit=" + SummitY.ToString("0.0") + " lava=" + LavaY.ToString("0.0") + " alpine=" + AlpineLevel);
    }
}
