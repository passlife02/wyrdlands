using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

public static class WyrdMatTest
{
    static GameObject Put(string path, Vector3 pos, Vector3 scale, string matFolder = null, string matName = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("missing " + path); return null; }
        var go = Object.Instantiate(prefab, pos, Quaternion.identity);
        go.transform.localScale = scale;
        if (matFolder != null)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lowpoly_forest_ruins/Materials/" + matFolder + "/" + matName + ".mat");
            if (m != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = m; }
        }
        return go;
    }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(18, 1, 8);
        var gm = new Material(Shader.Find("Standard"));
        gm.color = new Color(0.38f, 0.48f, 0.34f);
        gm.SetFloat("_Glossiness", 0.1f);
        ground.GetComponent<Renderer>().sharedMaterial = gm;

        var lightGo = new GameObject("Sun"); var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.25f; li.color = new Color(1f, .94f, .82f); li.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(42, -35, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.53f, .55f, .62f);

        string R = "Assets/Lowpoly_forest_ruins/";
        // back row: stylized nature (original prefab)
        Put("Assets/Stylized Nature Pack/Nature/Trees/Models/Spruce_2.prefab", new Vector3(-11, 0, 8), Vector3.one * .52f);
        Put("Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_1.prefab", new Vector3(-6.5f, 0, 8), Vector3.one * .56f);
        Put("Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_2.prefab", new Vector3(-1.5f, 0, 8), Vector3.one * .5f);
        Put("Assets/Stylized Nature Pack/Nature/Trees/Models/Bush_1.prefab", new Vector3(3, 0, 7), Vector3.one * .6f);
        Put("Assets/Stylized Nature Pack/Nature/Trees/Models/Tree_3.prefab", new Vector3(8, 0, 9), Vector3.one * .5f);
        // front row: forest ruins prefab trees and raw models
        Put(R + "Prefabs/Pine_tree.prefab", new Vector3(-10, 0, 1), Vector3.one * 1.7f);
        Put(R + "Prefabs/Pine_tree_snowy.prefab", new Vector3(-6, 0, 1), Vector3.one * 1.7f);
        Put(R + "Prefabs/Tree_1.prefab", new Vector3(-2, 0, 1), Vector3.one * 2.5f);
        Put(R + "Prefabs/Tree_2.prefab", new Vector3(2.5f, 0, 1), Vector3.one * 2.0f);
        Put(R + "Prefabs/Tree_1_snowy.prefab", new Vector3(7, 0, 1), Vector3.one * 2.5f);
        Put(R + "Prefabs/Crystals_1.prefab", new Vector3(-13, .2f, -3), Vector3.one * 4f);
        Put(R + "Prefabs/Crystals_2.prefab", new Vector3(-11, .2f, -3), Vector3.one * 3.4f);
        Put(R + "Prefabs/Crystals_3.prefab", new Vector3(-9.2f, .2f, -3), Vector3.one * 3.5f);
        // raw models with guessed original materials
        Put(R + "Models/Tower.FBX", new Vector3(11, .3f, 3), Vector3.one * 1.25f, "Summer", "Ruined_tower");
        Put(R + "Models/Pillar.FBX", new Vector3(5, .3f, -3), Vector3.one * 2.2f, "Summer", "Pillars, arch");
        Put(R + "Models/Pillar_ruined_1.FBX", new Vector3(6.4f, .3f, -3), Vector3.one * 2.2f, "Summer", "Pillars, arch");
        Put(R + "Models/Arch.FBX", new Vector3(4, 1.4f, -4), Vector3.one * 2.3f, "Summer", "Pillars, arch");
        Put(R + "Models/Altar.FBX", new Vector3(-4, .3f, -4), Vector3.one * 2.3f, "Summer", "Stone_tiles");
        Put(R + "Models/Rock_2.FBX", new Vector3(-8, .3f, -4), Vector3.one * 2.5f, "Summer", "Rocks_1_2");
        Put(R + "Models/Rock_3.FBX", new Vector3(-10.2f, .3f, -4), Vector3.one * 2.2f, "Summer", "Rocks_3_4");
        Put(R + "Models/Log.FBX", new Vector3(-1.5f, .3f, -4), Vector3.one * 2.2f, "Summer", "Log_stump_mushrooms");
        Put(R + "Models/Mushroom_2.FBX", new Vector3(0.5f, .3f, -4), Vector3.one * 4f, "Summer", "Log_stump_mushrooms");
        Put(R + "Models/Lamppost.FBX", new Vector3(2, .3f, -3), Vector3.one * 1.8f, "Summer", "Lampposts");
        Put(R + "Models/Stairs.FBX", new Vector3(-15, .2f, 1), Vector3.one * 2, "Summer", "Stairs");
        Put(R + "Models/Wall_1.FBX", new Vector3(-15, .1f, -1), Vector3.one * 3, "Summer", "Ruined_walls");
        Put(R + "Models/Chest.FBX", new Vector3(1, .3f, -3), Vector3.one * 1.8f, "Summer", "Chest");

        var camGo = new GameObject("CaptureCam"); var cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0, 7.2f, -21); cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, 3, 0) - cam.transform.position);
        cam.fieldOfView = 52; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .73f, .9f); cam.allowHDR = true;
        cam.nearClipPlane = .1f; cam.farClipPlane = 300;
        var rt = new RenderTexture(1400, 800, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1400, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1400, 800), 0, 0); tex.Apply();
        Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/wyrd_mat_test.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Debug.Log("WYRD_MAT_TEST_DONE");
    }
}
