using UnityEngine;
using UnityEditor;
using System.Text;
using System.Collections.Generic;
public static class WyrdAudit
{
    public static void Run()
    {
        var sb = new StringBuilder();
        string[] paths = {
            "Assets/Lowpoly_forest_ruins/Prefabs/Pine_tree.prefab","Assets/Lowpoly_forest_ruins/Prefabs/Tree_1.prefab","Assets/Lowpoly_forest_ruins/Prefabs/Tree_2.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Pine_tree_snowy.prefab","Assets/Lowpoly_forest_ruins/Prefabs/Tree_1_snowy.prefab","Assets/Lowpoly_forest_ruins/Prefabs/Tree_2_snowy.prefab",
            "Assets/Lowpoly_forest_ruins/Prefabs/Altar 1.prefab","Assets/Lowpoly_forest_ruins/Prefabs/Crystals_1.prefab",
            "Assets/Lowpoly_forest_ruins/Models/Fern.FBX","Assets/Lowpoly_forest_ruins/Models/Flowers_1.FBX","Assets/Lowpoly_forest_ruins/Models/Flowers_2.FBX","Assets/Lowpoly_forest_ruins/Models/Flower.FBX","Assets/Lowpoly_forest_ruins/Models/Mushroom_2.FBX","Assets/Lowpoly_forest_ruins/Models/Stump.FBX","Assets/Lowpoly_forest_ruins/Models/Rock_2.FBX","Assets/Lowpoly_forest_ruins/Models/Rock_3.FBX","Assets/Lowpoly_forest_ruins/Models/Rock_1.FBX","Assets/Lowpoly_forest_ruins/Models/Bush_1.FBX","Assets/Lowpoly_forest_ruins/Models/Bush_2.FBX",
            "Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_1.prefab","Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_2.prefab","Assets/Stylized Nature Pack/Nature/Trees/Models/Bush_1.prefab","Assets/Stylized Nature Pack/Nature/Trees/Models/Bush_2.prefab"
        };
        foreach (var p in paths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (go == null) { sb.AppendLine("MISSING " + p); continue; }
            sb.AppendLine("ASSET " + p + " rootScale=" + go.transform.localScale);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); var m = r.sharedMaterial;
                sb.AppendLine("  R " + r.name + " mat=" + (m==null?"NULL":m.name) + " shared=[" + string.Join(",", System.Array.ConvertAll(r.sharedMaterials, x => x == null ? "NULL" : x.name)) + "] tex=" + (m!=null&&m.HasProperty("_MainTex")&&m.GetTexture("_MainTex")!=null?m.GetTexture("_MainTex").name:"-") + " mesh=" + (mf!=null&&mf.sharedMesh!=null?mf.sharedMesh.vertexCount+"v "+mf.sharedMesh.subMeshCount+"sub bounds="+mf.sharedMesh.bounds.size.ToString():"-"));
            }
        }
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) { if (m.shader != null && (m.name=="Tree_pref_1"||m.name=="Pine_tree2"||m.name=="Fern"||m.name=="Plants"||m.name=="Rocks_1_2"||m.name=="Rocks_3_4"||m.name=="Log_stump_mushrooms")) sb.AppendLine("MAT " + m.name + " tex=" + (m.HasProperty("_MainTex")?m.GetTexture("_MainTex").name:"-") + " col=" + (m.HasProperty("_Color")?m.GetColor("_Color").ToString():"-")); }
        System.IO.File.WriteAllText("Logs/audit.txt", sb.ToString()); Debug.Log("WYRD_AUDIT_DONE");
    }
}
