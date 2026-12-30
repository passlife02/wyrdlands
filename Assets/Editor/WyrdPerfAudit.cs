using UnityEngine;
using UnityEditor;

public static class WyrdPerfAudit
{
    public static void Run()
    {
        string[] roots = {
            "Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Third Party Asset Support/Vegetation Studio Unity 2017/VS_Prefabs/",
            "Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Third Party Asset Support/Vegetation Studio Unity 2017/VS_Prefabs_Snow/",
            "Assets/Grass Pack/Prefabs/"
        };
        string[] names = { "VS_Fir_04_Standalone_cheap", "VS_Fir_03_Medium", "VS_Fir_08_Dead_Forest_cheap", "VS_Snow_Fir_04_Standalone_cheap", "grass02", "grass03", "grass04", "grass05", "grass06", "grass01" };
        foreach (var n in names)
        {
            GameObject go = null;
            foreach (var r in roots) { go = AssetDatabase.LoadAssetAtPath<GameObject>(r + n + ".prefab"); if (go != null) break; }
            if (go == null) { Debug.Log("PERF missing " + n); continue; }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (m == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                Debug.Log("PERF " + n + " | " + mf.name + " | verts=" + m.vertexCount + " tris=" + (m.triangles.Length / 3) + " sub=" + m.subMeshCount + " renderer=" + (mr != null && mr.enabled) + " mats=" + (mr != null ? mr.sharedMaterials.Length : 0));
            }
        }
    }
}
