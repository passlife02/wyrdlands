using UnityEngine;

/// <summary>Procedural geomorphology and hand-tuned palettes for Wyrdlands' twelve reaches.</summary>
public static class WyrdTerrainMath
{
    public static readonly Vector2[] Centers =
    {
        new Vector2(0, -176), new Vector2(88, -152.4f), new Vector2(152.4f, -88), new Vector2(176, 0),
        new Vector2(152.4f, 88), new Vector2(88, 152.4f), new Vector2(0, 176), new Vector2(-88, 152.4f),
        new Vector2(-152.4f, 88), new Vector2(-176, 0), new Vector2(-152.4f, -88), new Vector2(-88, -152.4f)
    };
    public static readonly float[] Radii =
    {
        114f, 111f, 108f, 113f, 107f, 114f, 124f, 109f, 112f, 123f, 113f, 118f
    };
    public const float WaterLevel = 0.62f;
    public const float LavaLevel = 4.25f;
    public static readonly Vector2 LavaCenter = new Vector2(-176, 0);

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            n ^= n >> 16;
            return (n & 0x00ffffffu) / 16777215f;
        }
    }

    public static float Value(float x, float y)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
        float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
    }

    public static float Fbm(float x, float y, int octaves = 4)
    {
        float s = 0f, a = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            s += a * Value(x, y);
            norm += a;
            x = x * 2.03f + 17.17f - y * 0.19f;
            y = y * 2.01f - 9.31f + x * 0.07f;
            a *= 0.5f;
        }
        return s / norm;
    }

    public static float Ridged(float x, float y, int octaves = 4)
    {
        float s = 0f, a = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            float n = 1f - Mathf.Abs(Value(x, y) * 2f - 1f);
            s += a * n * n;
            norm += a;
            x = x * 2.07f + 7.7f + y * 0.13f;
            y = y * 2.03f - 13.1f - x * 0.09f;
            a *= 0.52f;
        }
        return s / norm;
    }

    static Color H(int v) { return WyrdCatalog.Hex(v); }

    static float HeightRaw(int id, float lx, float lz, float x, float z)
    {
        float n0 = Fbm(x * 0.018f + 3.1f, z * 0.018f - 1.7f, 4);
        float n1 = Fbm(x * 0.045f + 12.3f, z * 0.045f - 7.4f, 3);
        float n2 = Fbm(x * 0.081f - 4.2f, z * 0.081f + 9.1f, 2);
        float rid = Ridged(x * 0.026f + 1.9f, z * 0.026f + 0.8f, 4);
        float rid2 = Ridged(x * 0.058f - 5.1f, z * 0.058f + 3.4f, 3);
        switch (id)
        {
            case 0: // Jadeveil Downs — generous, softly rolling green hills
                return 5.7f + 8.6f * (n0 - 0.5f) + 2.1f * (n1 - 0.5f) +
                       1.35f * Mathf.Sin(lx * 0.075f + 0.4f) * Mathf.Cos(lz * 0.063f - 0.3f);
            case 1: // Aurelian Goldwood — layered, forested ridges and bowls
                return 7.6f + 11.5f * (n0 - 0.5f) + 3.6f * (n1 - 0.5f) + 3.2f * rid * n0 +
                       1.6f * Mathf.Sin(lx * 0.062f + lz * 0.036f);
            case 2: // Sakurane Vale — spring valley with a shallow meandering creek
            {
                float h = 6.3f + 8.4f * (n0 - 0.5f) + 2.4f * (n1 - 0.5f) + 1.5f * Mathf.Sin(lx * 0.07f - 0.2f) * Mathf.Cos(lz * 0.06f);
                float creekX = lx - 7f * Mathf.Sin(lz * 0.055f) + 2.2f * Mathf.Sin(lz * 0.12f);
                h -= 5.6f * Mathf.Exp(-(creekX * creekX) / 82f);
                return h;
            }
            case 3: // Sunscar Erg — huge soft dunes with wandering crest lines
            {
                float s = lx * 0.83f + lz * 0.56f;
                float along = lx * 0.56f - lz * 0.83f;
                float warp = 35f * Mathf.Sin(along * 0.027f) + 21f * (n0 - 0.5f);
                float d = Mathf.Sin((s + warp) * 0.106f) * 0.5f + 0.5f;
                d = Mathf.Pow(d, 1.32f);
                return 3.8f + 10.8f * d + 3.2f * (n0 - 0.5f) + 1.15f * (n1 - 0.5f) + 0.42f * d * Mathf.Sin(along * 0.16f);
            }
            case 4: // Tideglass Atolls — scattered coral-sand islets in a turquoise lagoon
            {
                float s = n0 * 0.69f + n1 * 0.31f;
                float isl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.505f, 0.675f, s));
                float crest = Ridged(x * 0.055f + 2.3f, z * 0.055f + 1.1f, 3);
                return -4.9f + isl * (8.8f + 4.8f * Mathf.Pow(crest, 1.6f) + 2.4f * (n2 - 0.5f)) + 1.2f * (n2 - 0.5f);
            }
            case 5: // Gloamfen Mire — low mossy hummocks, peat cuts and standing pools
            {
                float h = 1.85f + 6.2f * (n0 - 0.5f) + 2.1f * (n1 - 0.5f) +
                          0.42f * Mathf.Sin(lx * 0.14f + Mathf.Sin(lz * 0.11f) * 1.3f);
                return h;
            }
            case 6: // Frostfang Peaks — folded alpine ranges with blade-like crests
            {
                float r = Mathf.Pow(rid, 1.25f);
                return 8f + 38f * r + 7f * rid2 * (0.4f + n0) + 5f * (n0 - 0.5f) + 2.2f * (n1 - 0.5f);
            }
            case 7: // Prismere Steppe — resonant mineral ridges, sharp quartz spires
            {
                float r = Mathf.Pow(rid, 1.55f);
                return 5.2f + 9.5f * r + 4.8f * Mathf.Pow(rid2, 1.5f) * (0.4f + 0.6f * n1) + 2.8f * (n0 - 0.5f)
                       + 0.8f * Mathf.Sin(lx * 0.095f) * Mathf.Sin(lz * 0.081f);
            }
            case 8: // Mycelia Hollow — dreamy blue knolls around a shallow moonlit glade
            {
                float rho2 = lx * lx + lz * lz;
                float h = 5.7f + 10.2f * (n0 - 0.5f) + 3.3f * (n1 - 0.5f) + 1.45f * Mathf.Sin(lx * 0.105f + 0.4f) * Mathf.Cos(lz * 0.087f);
                h -= 3.3f * Mathf.Exp(-rho2 / (31f * 31f));
                h += 1.1f * Mathf.Sin(rho2 * 0.022f) * Mathf.Exp(-rho2 / (58f * 58f));
                return h;
            }
            case 9: // Cindersoul Caldera — collapsed volcanic cone, ash rim and molten heart
            {
                float rho = Mathf.Sqrt(lx * lx + lz * lz);
                float bowl = 1f - Mathf.Exp(-(rho * rho) / (52f * 52f));
                float jag = 6.5f * rid * Mathf.Pow(bowl, 0.8f) + 4.8f * rid2 * bowl;
                float rimBurst = 4.6f * Mathf.Exp(-Mathf.Pow((rho - 38f) / 11f, 2f));
                return 0.9f + 15.5f * bowl + jag + rimBurst + 1.6f * (n1 - 0.5f);
            }
            case 10: // Vermilion Badlands — layered canyon country with stepped mesas
            {
                float raw = 5.4f + 19f * rid + 7.2f * (n0 - 0.5f) + 5f * rid2 + 1.4f * (n1 - 0.5f);
                float stepH = 2.65f;
                float q = raw / stepH;
                float cells = Mathf.Floor(q);
                float frac = q - cells;
                float stair = (cells + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.78f, frac))) * stepH;
                return Mathf.Lerp(raw, stair, 0.74f);
            }
            case 11: // Elderwood Rise — ancient high forest, broad ridges and hidden dells
                return 8.6f + 22f * rid + 8.6f * (n0 - 0.5f) + 4.4f * rid2 + 1.9f * (n1 - 0.5f);
        }
        return 0f;
    }

    static void ColorRaw(int id, float x, float z, float h, out Color c, out float frost, out Color glow)
    {
        float n = Fbm(x * 0.045f + 7.7f, z * 0.045f - 3.2f, 3);
        float n2 = Fbm(x * 0.087f - 2.4f, z * 0.087f + 8.8f, 2);
        float n3 = Fbm(x * 0.16f + 1.2f, z * 0.16f + 6.4f, 2);
        frost = 0.08f; glow = Color.black; c = new Color(0.4f, 0.5f, 0.4f, 1f);
        switch (id)
        {
            case 0:
            {
                float t = Mathf.InverseLerp(2f, 12.5f, h);
                c = Color.Lerp(H(0x2e7348), H(0x61a954), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xa7c75e), Mathf.SmoothStep(0.50f, 0.78f, n) * 0.62f);
                c = Color.Lerp(c, H(0xdcc56c), Mathf.SmoothStep(0.62f, 0.82f, n3) * 0.24f);
                break;
            }
            case 1:
            {
                float t = Mathf.InverseLerp(4f, 19f, h);
                c = Color.Lerp(H(0x4f622e), H(0x877d35), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xd7a343), Mathf.SmoothStep(0.48f, 0.80f, n) * 0.72f);
                c = Color.Lerp(c, H(0xf0bc56), Mathf.SmoothStep(0.64f, 0.86f, n3) * 0.36f);
                frost = 0.13f;
                break;
            }
            case 2:
            {
                float t = Mathf.InverseLerp(2f, 12.5f, h);
                c = Color.Lerp(H(0x3e7b6b), H(0x86b18e), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xf0aec6), Mathf.SmoothStep(0.48f, 0.76f, n) * 0.72f);
                c = Color.Lerp(c, H(0xffd4db), Mathf.SmoothStep(0.64f, 0.86f, n3) * 0.48f);
                frost = 0.14f;
                break;
            }
            case 3:
            {
                float t = Mathf.InverseLerp(1.5f, 15.8f, h);
                c = Color.Lerp(H(0x945c2d), H(0xcf963f), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xe9b85a), Mathf.SmoothStep(0.56f, 0.95f, t));
                c = Color.Lerp(c, H(0xf1d08a), Mathf.SmoothStep(0.62f, 0.86f, n2) * 0.24f);
                frost = 0.94f;
                break;
            }
            case 4:
            {
                float t = Mathf.InverseLerp(1.2f, 6.2f, h);
                c = Color.Lerp(H(0xe9d5a1), H(0xffedbc), Mathf.SmoothStep(0f, 1f, t * 0.9f));
                float veg = Mathf.SmoothStep(0.37f, 0.82f, t);
                c = Color.Lerp(c, H(0x77bf83), veg);
                c = Color.Lerp(c, H(0xa9d07e), Mathf.SmoothStep(0.55f, 0.86f, n2) * veg * 0.65f);
                frost = Mathf.Lerp(0.95f, 0.04f, veg);
                break;
            }
            case 5:
            {
                float t = Mathf.InverseLerp(-0.8f, 6.0f, h);
                c = Color.Lerp(H(0x243f3c), H(0x3e6857), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0x667a51), Mathf.SmoothStep(0.52f, 0.8f, n) * 0.55f);
                c = Color.Lerp(c, H(0x789767), Mathf.SmoothStep(0.62f, 0.86f, n3) * t * 0.34f);
                frost = 0.22f;
                float biolum = Mathf.SmoothStep(0.68f, 0.90f, Ridged(x * 0.13f + 2.1f, z * 0.13f - 4.2f, 2)) * Mathf.SmoothStep(2.2f, 0.7f, h);
                glow = H(0x35d7bd) * (biolum * 0.42f);
                break;
            }
            case 6:
            {
                float t = Mathf.InverseLerp(12f, 46f, h);
                c = Color.Lerp(H(0x92b4d2), H(0xdceaf4), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xffffff), Mathf.SmoothStep(0.47f, 1f, t));
                c = Color.Lerp(c, H(0xc0d8ef), Mathf.SmoothStep(0.56f, 0.82f, n2) * 0.20f);
                frost = 1f;
                break;
            }
            case 7:
            {
                float t = Mathf.InverseLerp(5f, 31f, h);
                c = Color.Lerp(H(0x26265f), H(0x59439e), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0xa566c5), Mathf.SmoothStep(0.54f, 0.96f, t));
                c = Color.Lerp(c, H(0x50b9de), Mathf.SmoothStep(0.58f, 0.82f, n3) * 0.30f);
                frost = 0.40f;
                float r = Ridged(x * 0.10f + 17.2f, z * 0.10f - 6.7f, 2);
                float veins = Mathf.Pow(Mathf.Clamp01(r), 9f);
                glow = Color.Lerp(H(0x8f66ff), H(0xff89df), n2) * (Mathf.Pow(Mathf.Clamp01(r), 4.5f) * 1.5f);
                break;
            }
            case 8:
            {
                float t = Mathf.InverseLerp(1.2f, 12.0f, h);
                c = Color.Lerp(H(0x172c53), H(0x295577), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0x4c79a9), Mathf.SmoothStep(0.55f, 1f, t));
                c = Color.Lerp(c, H(0x6b5bba), Mathf.SmoothStep(0.50f, 0.80f, n) * 0.55f);
                c = Color.Lerp(c, H(0x3a8e9a), Mathf.SmoothStep(0.56f, 0.82f, n3) * 0.35f);
                frost = 0.34f;
                float r = Ridged(x * 0.14f + 21.3f, z * 0.14f + 8.1f, 2);
                float spots = Mathf.Pow(Mathf.Clamp01(r), 10f);
                glow = Color.Lerp(H(0x2ceae0), H(0x8a6dff), n2) * (spots * 4.5f);
                break;
            }
            case 9:
            {
                float t = Mathf.InverseLerp(1f, 29f, h);
                c = Color.Lerp(H(0x17171f), H(0x31282b), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0x513b36), Mathf.SmoothStep(0.48f, 1f, t));
                c = Color.Lerp(c, H(0x795437), Mathf.SmoothStep(0.62f, 0.86f, n2) * 0.42f);
                frost = 0.25f;
                float r = Ridged(x * 0.105f + 11.2f, z * 0.105f - 9.7f, 3);
                float veins = Mathf.Pow(Mathf.Clamp01(r), 10f);
                glow = Color.Lerp(H(0xff4510), H(0xffb347), Mathf.SmoothStep(0.55f, 1f, t)) * (veins * 7.0f);
                break;
            }
            case 10:
            {
                float t = Mathf.InverseLerp(4f, 31f, h);
                Color a = Color.Lerp(H(0x4b1d25), H(0x8f332a), Mathf.SmoothStep(0f, 0.55f, t));
                a = Color.Lerp(a, H(0xc15734), Mathf.SmoothStep(0.48f, 0.86f, t));
                a = Color.Lerp(a, H(0xe0934f), Mathf.SmoothStep(0.76f, 1f, t));
                float band = 0.5f + 0.5f * Mathf.Sin(h * 1.48f + n2 * 2.2f + n * 1.3f);
                Color stripe = Color.Lerp(H(0xcb7443), H(0x6e2228), band);
                c = Color.Lerp(a, stripe, 0.29f * band + 0.08f * Mathf.Sin(h * 4.2f + n2 * 5f));
                c = Color.Lerp(c, H(0xe9b273), Mathf.SmoothStep(0.6f, 0.84f, n3) * 0.13f);
                frost = 0.56f;
                break;
            }
            case 11:
            {
                float t = Mathf.InverseLerp(5f, 38f, h);
                c = Color.Lerp(H(0x153c3c), H(0x2b6657), Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, H(0x5a8d6c), Mathf.SmoothStep(0.50f, 1f, t));
                c = Color.Lerp(c, H(0x748f57), Mathf.SmoothStep(0.55f, 0.82f, n2) * 0.36f);
                c = Color.Lerp(c, H(0x1c545a), Mathf.SmoothStep(0.58f, 0.84f, n) * 0.32f);
                frost = 0.12f;
                break;
            }
        }
    }

    public static void Sample(float x, float z, out float height, out Color color, out float frost, out Vector4 glow)
    {
        const int N = 12;
        float sw = 0f, dmin = 999f;
        float[] w = new float[N];
        for (int i = 0; i < N; i++)
        {
            float dx = x - Centers[i].x, dz = z - Centers[i].y;
            float d = Mathf.Sqrt(dx * dx + dz * dz) / Radii[i];
            if (d < dmin) dmin = d;
            w[i] = Mathf.Exp(-3.25f * d * d);
            sw += w[i];
        }
        float hSum = 0f, rSum = 0f, gSum = 0f, bSum = 0f, frostSum = 0f;
        for (int i = 0; i < N; i++)
        {
            if (w[i] < 0.00025f) continue;
            float lx = x - Centers[i].x, lz = z - Centers[i].y;
            float hi = HeightRaw(i, lx, lz, x, z);
            Color ci; float fi; Color gi;
            ColorRaw(i, x, z, hi, out ci, out fi, out gi);
            hSum += hi * w[i];
            rSum += ci.r * w[i]; gSum += ci.g * w[i]; bSum += ci.b * w[i]; frostSum += fi * w[i];
        }
        float weighted = hSum / sw;
        float colR = rSum / sw, colG = gSum / sw, colB = bSum / sw, fr = frostSum / sw;

        // glow: second lightweight pass only when a chromatic biome is nearby
        float gr = 0f, gg = 0f, gb = 0f;
        for (int i = 0; i < N; i++)
        {
            if (w[i] < 0.00025f) continue;
            if (i != 5 && i != 7 && i != 8 && i != 9) continue;
            float lx = x - Centers[i].x, lz = z - Centers[i].y;
            float hi = HeightRaw(i, lx, lz, x, z);
            Color ci; float fi; Color gi;
            ColorRaw(i, x, z, hi, out ci, out fi, out gi);
            gr += gi.r * w[i]; gg += gi.g * w[i]; gb += gi.b * w[i];
        }

        float land = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1.02f, dmin));
        height = Mathf.Lerp(-7f, weighted, land);
        Color outC = new Color(colR, colG, colB, 1f);

        float rr = Mathf.Sqrt(x * x + z * z);
        float hub = Mathf.Exp(-Mathf.Pow(rr / 62f, 4f));
        if (hub > 0.003f)
        {
            float hn = Fbm(x * 0.018f + 3.1f, z * 0.018f - 1.7f, 4);
            float hubH = 27.5f + 4.6f * (hn - 0.5f) + 4.4f * Ridged(x * 0.04f, z * 0.04f, 3);
            height = Mathf.Lerp(height, Mathf.Max(height, hubH), hub);
            float ht = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 35f, hubH));
            Color hc = Color.Lerp(H(0x315c54), H(0x729776), ht);
            hc = Color.Lerp(hc, H(0xb2a66e), Mathf.SmoothStep(0.5f, 0.8f, Fbm(x * 0.065f, z * 0.065f, 2)) * 0.46f);
            outC = Color.Lerp(outC, hc, hub * 0.93f);
            fr = Mathf.Lerp(fr, 0.12f, hub);
            float hr = Ridged(x * 0.125f + 9.2f, z * 0.125f + 4.4f, 2);
            float hglow = Mathf.Pow(Mathf.Clamp01(hr), 11f) * hub;
            gr = Mathf.Lerp(gr, 0.24f * 2.2f * hglow, hub); gg = Mathf.Lerp(gg, 0.87f * 2.2f * hglow, hub); gb = Mathf.Lerp(gb, 0.74f * 2.2f * hglow, hub);
        }
        color = outC; frost = fr; glow = new Vector4(gr, gg, gb, 1f);
    }

    public static float Height(float x, float z)
    {
        float h, fr; Color c; Vector4 g; Sample(x, z, out h, out c, out fr, out g); return h;
    }

    public static float Slope(float x, float z)
    {
        float e = 0.85f;
        float dx = Height(x + e, z) - Height(x - e, z);
        float dz = Height(x, z + e) - Height(x, z - e);
        return Mathf.Sqrt(dx * dx + dz * dz) / (2f * e);
    }
}
