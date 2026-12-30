using System;
using System.IO;
using UnityEngine;

/// <summary>Shared, deterministic height/biome field used by the editor baker, runtime and tooling.</summary>
public sealed class WyrdWorldData
{
    public const int Resolution = 1025;
    public const float WorldSize = 4096f;
    public const float Cell = WorldSize / (Resolution - 1);
    public const float SeaLevel = 0f;
    public const int Magic = 0x57595244; // WYRD
    public const int Version = 3;

    public int seed;
    public float[] heights;
    public byte[] biome;
    public Color32[] tint;
    public Color32[] layers; // r: turf, g: wetness, b: snow, a: ember heat
    public float spawnX, spawnZ, spawnYaw;
    // Six authored vantage points chosen by the baker, one for each ecological province.
    public float[] viewX = new float[6], viewZ = new float[6], viewYaw = new float[6];

    public float SpawnHeight { get { return HeightAt(spawnX, spawnZ); } }
    public static float XAt(int i) { return i * Cell - WorldSize * 0.5f; }
    public static float ZAt(int j) { return j * Cell - WorldSize * 0.5f; }

    public float HeightAt(float x, float z)
    {
        float fx = Mathf.Clamp((x + WorldSize * 0.5f) / Cell, 0f, Resolution - 1.001f);
        float fz = Mathf.Clamp((z + WorldSize * 0.5f) / Cell, 0f, Resolution - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        int a = iz * Resolution + ix;
        float h0 = Mathf.Lerp(heights[a], heights[a + 1], tx);
        float h1 = Mathf.Lerp(heights[a + Resolution], heights[a + Resolution + 1], tx);
        return Mathf.Lerp(h0, h1, tz);
    }

    public Vector3 NormalAt(float x, float z)
    {
        float e = 2f;
        float hl = HeightAt(x - e, z), hr = HeightAt(x + e, z);
        float hd = HeightAt(x, z - e), hu = HeightAt(x, z + e);
        return new Vector3(hl - hr, 2f * e, hd - hu).normalized;
    }

    public float SlopeAt(float x, float z)
    {
        return 1f - NormalAt(x, z).y;
    }

    public int BiomeAt(float x, float z)
    {
        int ix = Mathf.Clamp(Mathf.RoundToInt((x + WorldSize * 0.5f) / Cell), 0, Resolution - 1);
        int iz = Mathf.Clamp(Mathf.RoundToInt((z + WorldSize * 0.5f) / Cell), 0, Resolution - 1);
        return biome[iz * Resolution + ix];
    }

    public void Save(string path)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var w = new BinaryWriter(File.Open(path, FileMode.Create)))
        {
            w.Write(Magic); w.Write(Version); w.Write(Resolution); w.Write(WorldSize); w.Write(SeaLevel);
            w.Write(seed); w.Write(spawnX); w.Write(spawnZ); w.Write(spawnYaw);
            for (int i = 0; i < 6; i++) { w.Write(viewX[i]); w.Write(viewZ[i]); w.Write(viewYaw[i]); }
            var hb = new byte[heights.Length * 4];
            Buffer.BlockCopy(heights, 0, hb, 0, hb.Length); w.Write(hb);
            w.Write(biome);
            var tb = new byte[tint.Length * 4];
            for (int i = 0; i < tint.Length; i++) { tb[i * 4] = tint[i].r; tb[i * 4 + 1] = tint[i].g; tb[i * 4 + 2] = tint[i].b; tb[i * 4 + 3] = tint[i].a; }
            w.Write(tb);
            var lb = new byte[layers.Length * 4];
            for (int i = 0; i < layers.Length; i++) { lb[i * 4] = layers[i].r; lb[i * 4 + 1] = layers[i].g; lb[i * 4 + 2] = layers[i].b; lb[i * 4 + 3] = layers[i].a; }
            w.Write(lb);
        }
    }

    public static WyrdWorldData Load(byte[] bytes)
    {
        using (var r = new BinaryReader(new MemoryStream(bytes)))
        {
            if (r.ReadInt32() != Magic) throw new Exception("Not a Wyrd world file");
            int ver = r.ReadInt32(); if (ver != Version) throw new Exception("World format version " + ver);
            int res = r.ReadInt32();
            float size = r.ReadSingle(); float sea = r.ReadSingle();
            if (res != Resolution || Mathf.Abs(size - WorldSize) > .1f) throw new Exception("World layout mismatch");
            var d = new WyrdWorldData { seed = r.ReadInt32(), spawnX = r.ReadSingle(), spawnZ = r.ReadSingle(), spawnYaw = r.ReadSingle() };
            for (int i = 0; i < 6; i++) { d.viewX[i] = r.ReadSingle(); d.viewZ[i] = r.ReadSingle(); d.viewYaw[i] = r.ReadSingle(); }
            int n = res * res;
            d.heights = new float[n]; var hb = r.ReadBytes(n * 4); Buffer.BlockCopy(hb, 0, d.heights, 0, hb.Length);
            d.biome = r.ReadBytes(n);
            var tb = r.ReadBytes(n * 4); d.tint = new Color32[n];
            for (int i = 0; i < n; i++) d.tint[i] = new Color32(tb[i * 4], tb[i * 4 + 1], tb[i * 4 + 2], tb[i * 4 + 3]);
            var lb = r.ReadBytes(n * 4); d.layers = new Color32[n];
            for (int i = 0; i < n; i++) d.layers[i] = new Color32(lb[i * 4], lb[i * 4 + 1], lb[i * 4 + 2], lb[i * 4 + 3]);
            return d;
        }
    }
}
