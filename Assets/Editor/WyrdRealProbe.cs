using UnityEngine;
using UnityEditor;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class WyrdRealProbe
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var roots = new[] { "Assets/Grass Pack", "Assets/pine_trees", "Assets/NatureManufacture Assets" };
        foreach (var root in roots)
        {
            sb.AppendLine("=== " + root);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[]{root}))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                var inst = Object.Instantiate(go);
                inst.transform.position = Vector3.zero;
                var rs = inst.GetComponentsInChildren<Renderer>(true);
                int verts = 0; int mats = 0; Bounds b = new Bounds();
                bool first = true; string mnames = "";
                foreach (var r in rs)
                {
                    if (r is MeshRenderer) {}
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) verts += mf.sharedMesh.vertexCount;
                    foreach (var m in r.sharedMaterials) if (m != null) { mats++; if (mats <= 4) mnames += m.shader.name + ":" + m.name + " | "; }
                    if (r.enabled)
                    {
                        if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                    }
                }
                sb.AppendLine(go.name + " | renderers=" + rs.Length + " verts=" + verts + " bounds=" + b.size.ToString("F2") + " center=" + b.center.ToString("F2") + " mats=" + mnames);
                Object.DestroyImmediate(inst);
            }
            sb.AppendLine("=== Materials");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[]{root}))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) continue;
                sb.AppendLine(path + " | " + (m.shader == null ? "NULL" : m.shader.name));
            }
        }
        File.WriteAllText("Logs/real_probe.txt", sb.ToString());
        Debug.Log("REAL_PROBE_OK " + sb.Length);
    }
}
