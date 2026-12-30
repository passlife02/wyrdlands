using UnityEngine;
using UnityEditor;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class WyrdProbe
{
    public static void Run()
    {
        var sb = new StringBuilder();
        string[] roots = { "Assets/Lowpoly_forest_ruins", "Assets/Stylized Nature Pack" };
        foreach (var root in roots)
        {
            sb.AppendLine("===== " + root);
            var guids = AssetDatabase.FindAssets("", new[] { root });
            var models = new List<string>();
            var texs = new List<string>();
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                string ext = Path.GetExtension(path).ToLower();
                if (ext == ".prefab") models.Add(path);
                if (ext == ".fbx" || ext == ".obj" || ext == ".asset") texs.Add(path);
            }
            foreach (var path in models.OrderBy(x => x))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                var inst = Object.Instantiate(go);
                var rs = inst.GetComponentsInChildren<Renderer>();
                Bounds b = new Bounds(); bool first = true; int tris = 0;
                var mats = new HashSet<string>();
                foreach (var r in rs)
                {
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                    foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m.name + "[" + m.shader.name + "]");
                }
                sb.AppendLine("PREFAB " + path.Substring(root.Length + 1) + " | size " + b.size.ToString("F1") + " | tris " + tris + " | r " + rs.Length + " | " + string.Join(", ", mats));
                Object.DestroyImmediate(inst);
            }
            foreach (var path in texs.Where(p => p.EndsWith(".asset") || p.Contains("/Models/") || p.Contains("Trees/Models")).OrderBy(x => x))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null)
                {
                    var inst = Object.Instantiate(go);
                    var rs = inst.GetComponentsInChildren<Renderer>();
                    Bounds b = new Bounds(); bool first = true; int tris = 0; var mats = new HashSet<string>();
                    foreach (var r in rs)
                    {
                        if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                        foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m.name + "[" + m.shader.name + "]");
                    }
                    sb.AppendLine("MODEL " + path.Substring(root.Length + 1) + " | size " + b.size.ToString("F1") + " | tris " + tris + " | " + string.Join(", ", mats.Take(4)));
                    Object.DestroyImmediate(inst);
                }
                else
                {
                    var td = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                    if (td != null) sb.AppendLine("TERRAIN " + path.Substring(root.Length + 1) + " | size " + td.size + " | heights " + td.heightmapResolution);
                }
            }
        }
        sb.AppendLine("===== TEXTURES");
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Lowpoly_forest_ruins/Textures", "Assets/Stylized Nature Pack/Terrain", "Assets/Stylized Nature Pack/Nature/Trees/Textures" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t != null && (path.Contains("Summer") || path.Contains("Winter") || path.Contains("Terrain") || path.Contains("Trees/Textures")))
                sb.AppendLine(Path.GetFileName(path) + " " + t.width + "x" + t.height + " " + t.format);
        }
        File.WriteAllText("Logs/wyrd_probe.txt", sb.ToString());
        Debug.Log("WYRD_PROBE_DONE");
    }
}
