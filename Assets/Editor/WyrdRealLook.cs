using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using System.IO;

public static class WyrdRealLook
{
    static GameObject Put(string path, Vector3 pos, float scale, float yrot)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("missing " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yrot, 0); go.transform.localScale = Vector3.one * scale;
        return go;
    }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(50, 1, 50);
        var gm = new Material(Shader.Find("Standard"));
        gm.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Grass Pack/Textures/Ground_D.tga"));
        gm.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Grass Pack/Textures/Ground_N.tga"));
        gm.SetFloat("_BumpScale", 1.2f); gm.SetFloat("_Glossiness", .08f); gm.color = new Color(.58f, .60f, .46f);
        gm.mainTextureScale = new Vector2(38, 38);
        ground.GetComponent<Renderer>().sharedMaterial = gm;

        var lightGo = new GameObject("Sun"); var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.15f; li.color = new Color(1f, .88f, .72f); li.shadows = LightShadows.Soft; li.shadowStrength = .82f;
        lightGo.transform.rotation = Quaternion.Euler(24, -52, 0);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.46f, .55f, .57f);
        RenderSettings.ambientEquatorColor = new Color(.32f, .36f, .32f);
        RenderSettings.ambientGroundColor = new Color(.10f, .12f, .09f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .012f; RenderSettings.fogColor = new Color(.58f, .64f, .58f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Painted Sky.mat");

        string A = "Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Prefabs/";
        Put(A + "Fir_05_Standalone.prefab", new Vector3(-8, 0, 12), 1.35f, 25);
        Put(A + "Fir_07_Forest.prefab", new Vector3(9, 0, 16), 1.25f, 120);
        Put(A + "Fir_03_Medium.prefab", new Vector3(-3, 0, 20), 1.6f, 75);
        Put(A + "Fir_04_Standalone.prefab", new Vector3(-15, 0, 19), 1.15f, 60);
        Put(A + "Fir_06_Forest.prefab", new Vector3(16, 0, 23), 1.3f, 150);
        Put(A + "Fir_02_Small.prefab", new Vector3(3, 0, 8.5f), 1.25f, 60);
        Put(A + "Fir_01_Plant.prefab", new Vector3(-4.5f, 0, 8), 1.5f, 15);
        Put(A + "Fir_02_Small.prefab", new Vector3(11, 0, 11), 1.1f, 200);
        Put(A + "Fir_03_Medium.prefab", new Vector3(5, 0, 14), 1.15f, 40);
        string G = "Assets/Grass Pack/Prefabs/";
        string[] gs = { "grass01.prefab", "grass02.prefab", "grass03.prefab", "grass04.prefab", "grass05.prefab", "grass06.prefab", "clover01.prefab", "clover02.prefab" };
        var big = Put(G + "grass02.prefab", new Vector3(-1.8f, 0.02f, -0.5f), 1.0f, 0);
        foreach (var rr in big.GetComponentsInChildren<Renderer>()) Debug.Log("GRASSDBG " + rr.name + " en=" + rr.enabled + " active=" + rr.gameObject.activeInHierarchy + " bounds=" + rr.bounds.size + " mat=" + (rr.sharedMaterial == null ? "null" : rr.sharedMaterial.shader.name) + " mesh=" + (rr.GetComponent<MeshFilter>() == null || rr.GetComponent<MeshFilter>().sharedMesh == null ? "null" : rr.GetComponent<MeshFilter>().sharedMesh.vertexCount.ToString()));
        var rnd = new System.Random(7);
        for (int i = 0; i < 520; i++)
        {
            float ang = (float)rnd.NextDouble() * Mathf.PI * 2f; float rad = Mathf.Sqrt((float)rnd.NextDouble()) * 18f;
            float x = Mathf.Cos(ang) * rad; float z = 3f + Mathf.Sin(ang) * rad * 1.25f;
            int k = rnd.Next(gs.Length);
            float sc = k < 2 ? .14f + (float)rnd.NextDouble() * .06f : .16f + (float)rnd.NextDouble() * .16f;
            Put(G + gs[k], new Vector3(x, 0.02f, z), sc, (float)rnd.NextDouble() * 360f);
        }

        var camGo = new GameObject("CaptureCam"); var cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0, 1.82f, -5.5f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(1.2f, 2.3f, 14f) - cam.transform.position);
        cam.fieldOfView = 58; cam.clearFlags = CameraClearFlags.Skybox; cam.allowHDR = true; cam.allowMSAA = true;
        cam.nearClipPlane = .08f; cam.farClipPlane = 600;
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
        Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/real_look_test.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Debug.Log("REAL_LOOK_DONE");
    }
}
