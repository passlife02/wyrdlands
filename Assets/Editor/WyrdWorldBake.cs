using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Bakes the seeded island into a compact runtime resource. Re-run with another seed for a new world.</summary>
public static class WyrdWorldBake
{
    public const int DefaultSeed = 587203;
    public static void Bake()
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string resDir = Path.Combine(Application.dataPath, "Resources");
        Directory.CreateDirectory(resDir);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var data = WyrdWorldGenV2.Generate(DefaultSeed, s => Debug.Log("WYRD_GEN " + s));
        string path = Path.Combine(resDir, "wyrdworld.bytes");
        data.Save(path);
        AssetDatabase.Refresh();
        Debug.Log("WYRD_BAKE_OK seed=" + DefaultSeed + " bytes=" + new FileInfo(path).Length + " seconds=" + (sw.ElapsedMilliseconds / 1000f).ToString("F1") + " spawn=" + data.spawnX.ToString("F1") + "," + data.spawnZ.ToString("F1"));
    }
}
