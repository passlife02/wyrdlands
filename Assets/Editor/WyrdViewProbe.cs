using System.IO;
using UnityEngine;

public static class WyrdViewProbe
{
    public static void Dump()
    {
        // Offline framing diagnostic only: dump the sculpted height field for viewshed analysis.
        byte[] raw = File.ReadAllBytes("Assets/Resources/wyrdworld.bytes");
        WyrdWorldData d = WyrdWorldData.Load(raw);
        WyrdSculpt.Apply(d);
        string dir = "Logs";
        using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "sculpted.bin"))))
        {
            bw.Write(WyrdWorldData.Resolution);
            bw.Write(WyrdWorldData.WorldSize);
            foreach (var h in d.heights) bw.Write(h);
            bw.Write(d.biome);
            for (int i = 0; i < 6; i++) { bw.Write(d.viewX[i]); bw.Write(d.viewZ[i]); bw.Write(d.viewYaw[i]); }
        }
        Debug.Log("WYRD_PROBE_DUMP res=" + WyrdWorldData.Resolution + " lava=" + WyrdSculpt.LavaY + " summit=" + WyrdSculpt.SummitY);
    }
}
