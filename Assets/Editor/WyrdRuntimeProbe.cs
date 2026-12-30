using System.Text;
using UnityEditor;
using UnityEngine;

public static class WyrdRuntimeProbe
{
    public static void Run()
    {
        var sb = new StringBuilder();
        string[] roots = {
            "Assets/Lowpoly_forest_ruins/Prefabs/Pine_tree.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Pine_tree_snowy.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Tree_1.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Tree_2.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Tree_1_snowy.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Tree_2_snowy.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Crystals_1.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Crystals_2.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Crystals_3.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Altar 1.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Pine_tree.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Spruce_1.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_1.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_2.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_3.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Bush_1.prefab",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Bush_2.prefab"
        };
        foreach (string p in roots)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (prefab == null) { sb.AppendLine("MISSING " + p); continue; }
            sb.AppendLine("PREFAB " + p);
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                sb.AppendLine("  R " + r.name + " mesh=" + (mesh != null ? mesh.name + " verts=" + mesh.vertexCount + " sub=" + mesh.subMeshCount + " tris=" + mesh.triangles.Length / 3 : "null") + " mats=" + r.sharedMaterials.Length);
                foreach (var m in r.sharedMaterials)
                    sb.AppendLine("    MAT " + (m != null ? m.name + " | " + m.shader.name + " | " + AssetDatabase.GetAssetPath(m) + " | cull=" + (m.HasProperty("_Cull") ? m.GetFloat("_Cull").ToString() : "-") + " | tex=" + (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "-") : "null"));
            }
        }
        System.IO.File.WriteAllText("Logs/runtime_probe.txt", sb.ToString());
        Debug.Log("WYRD_RUNTIME_PROBE_OK");
    }
}
