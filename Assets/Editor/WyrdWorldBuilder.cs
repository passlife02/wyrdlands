using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Builds the authored continent, sky, light rig and preset viewpoints. Saved as ordinary editable Unity assets + scene.</summary>
public static class WyrdWorldBuilder
{
    public const string ScenePath = "Assets/Scenes/WyrdlandsMain.unity";
    public const string GenDir = "Assets/Generated";
    const int Res = 641;
    const float Half = 340f;

    [MenuItem("Wyrdlands/Rebuild World")]
    public static void BuildAll()
    {
        try
        {
            BuildTerrainAndScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("WYRD_BUILD_OK");
        }
        catch (Exception e)
        {
            Debug.LogError("WYRD_BUILD_FAILED " + e);
            EditorApplication.Exit(1);
        }
    }

    static void BuildTerrainAndScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
        AssetDatabase.CreateFolder("Assets", "Generated");

        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.productName = "Wyrdlands";
        PlayerSettings.companyName = "Wyrdlands";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowDistance = 250f;
        QualitySettings.shadowCascades = 4;
        QualitySettings.antiAliasing = 4;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.pixelLightCount = 6;

        // ---- atmosphere & sun
        Shader skyShader = Shader.Find("Wyrd/Painted Sky");
        if (skyShader == null) throw new Exception("Wyrd/Painted Sky shader missing");
        var skyMat = new Material(skyShader) { name = "Painted Sky" };
        if (AssetDatabase.LoadAssetAtPath<Material>(GenDir + "/Painted Sky.mat") != null) AssetDatabase.DeleteAsset(GenDir + "/Painted Sky.mat");
        AssetDatabase.CreateAsset(skyMat, GenDir + "/Painted Sky.mat");

        var sunGo = new GameObject("Sun - Painted Noon");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = .78f;
        sunGo.transform.rotation = Quaternion.Euler(43, -38, 0);
        RenderSettings.sun = sun;
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .0018f;
        RenderSettings.reflectionIntensity = .35f;

        // ---- terrain material
        Shader terrainShader = Shader.Find("Wyrd/Terrain Painted");
        if (terrainShader == null) throw new Exception("Wyrd/Terrain Painted shader missing");
        var tmat = new Material(terrainShader) { name = "Continent - Living Pigment" };
        Texture2D grassTex = LoadTex("Assets/Lowpoly_forest_ruins/Textures/Summer/Grass_texture_1.tif");
        Texture2D snowTex = LoadTex("Assets/Lowpoly_forest_ruins/Textures/Summer/Snow_texture.tif");
        Texture2D rockTex = LoadTex("Assets/Lowpoly_forest_ruins/Textures/Summer/Rocks_1_2_texture.tif");
        if (grassTex != null) tmat.SetTexture("_GrassTex", grassTex);
        if (snowTex != null) tmat.SetTexture("_SnowTex", snowTex);
        if (rockTex != null) tmat.SetTexture("_RockTex", rockTex);
        tmat.SetVector("_GroundScale", new Vector4(.105f, .09f, .17f, .032f));
        tmat.SetFloat("_RockStrength", .88f); tmat.SetFloat("_Smoothness", .14f);
        if (AssetDatabase.LoadAssetAtPath<Material>(GenDir + "/Continent - Living Pigment.mat") != null) AssetDatabase.DeleteAsset(GenDir + "/Continent - Living Pigment.mat");
        AssetDatabase.CreateAsset(tmat, GenDir + "/Continent - Living Pigment.mat");

        // ---- continuous hand-shaped continent: 641 x 641 verts, half extent 340 m
        var mesh = new Mesh { name = "Wyrdlands - Continuous Continent", indexFormat = IndexFormat.UInt32 };
        int n = Res;
        var verts = new Vector3[n * n]; var cols = new Color[n * n]; var uv0 = new Vector2[n * n]; var glow4 = new Vector4[n * n];
        float step = Half * 2f / (n - 1);
        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                float wx = -Half + x * step, wz = -Half + z * step;
                float h; Color c; float frost; Vector4 glow;
                WyrdTerrainMath.Sample(wx, wz, out h, out c, out frost, out glow);
                int k = z * n + x;
                verts[k] = new Vector3(wx, h, wz);
                cols[k] = new Color(c.r, c.g, c.b, Mathf.Clamp01(frost));
                uv0[k] = new Vector2(wx, wz);
                glow4[k] = new Vector4(glow.x, glow.y, glow.z, 1f);
            }
        }
        var tris = new int[(n - 1) * (n - 1) * 6];
        int ti = 0;
        for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int a = z * n + x, b = a + 1, c2 = a + n, d = c2 + 1;
                tris[ti++] = a; tris[ti++] = c2; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c2; tris[ti++] = d;
            }
        mesh.vertices = verts; mesh.colors = cols; mesh.uv = uv0; mesh.SetUVs(1, new List<Vector4>(glow4)); mesh.triangles = tris;
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        string meshPath = GenDir + "/Wyrdlands Continent.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);

        var world = new GameObject("WYRDLANDS - World");
        var terrGo = new GameObject("Continent - Painted Terrain");
        terrGo.transform.SetParent(world.transform, false);
        terrGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        var tr = terrGo.AddComponent<MeshRenderer>();
        tr.sharedMaterial = tmat; tr.receiveShadows = true; tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.lightProbeUsage = LightProbeUsage.Off; tr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        tr.allowOcclusionWhenDynamic = false;

        // ---- water bodies: one large animated sea, plus placeholders for authored reaches (filled in later pass)
        Shader waterShader = Shader.Find("Wyrd/Living Water");
        Shader lavaShader = Shader.Find("Wyrd/Molten Heart");
        if (waterShader != null)
        {
            var wmat = new Material(waterShader) { name = "Tideglass Sea" };
            wmat.SetColor("_DeepColor", new Color(.035f, .25f, .29f)); wmat.SetColor("_ShallowColor", new Color(.16f, .64f, .64f)); wmat.SetColor("_FoamColor", new Color(.88f, .98f, .94f));
            wmat.SetFloat("_FoamStrength", .55f); wmat.SetFloat("_WaveScale", .19f); wmat.SetFloat("_FlowSpeed", .32f); wmat.SetFloat("_Smoothness", .76f); wmat.SetFloat("_Emission", .12f);
            if (AssetDatabase.LoadAssetAtPath<Material>(GenDir + "/Tideglass Sea.mat") != null) AssetDatabase.DeleteAsset(GenDir + "/Tideglass Sea.mat");
            AssetDatabase.CreateAsset(wmat, GenDir + "/Tideglass Sea.mat");
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane); sea.name = "Sea - Tideglass"; sea.transform.SetParent(world.transform, false);
            sea.transform.position = new Vector3(0, WyrdTerrainMath.WaterLevel, 0); sea.transform.localScale = new Vector3(820f, 1f, 820f);
            var sc = sea.GetComponent<Collider>(); if (sc != null) UnityEngine.Object.DestroyImmediate(sc);
            var sr = sea.GetComponent<MeshRenderer>(); sr.sharedMaterial = wmat; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = true;
        }
        if (lavaShader != null)
        {
            var lmat = new Material(lavaShader) { name = "Cindersoul - Molten Heart" };
            lmat.SetColor("_CrustColor", new Color(.11f, .035f, .025f)); lmat.SetColor("_EmberColor", new Color(.85f, .18f, .035f)); lmat.SetColor("_HotColor", new Color(1f, .72f, .22f));
            lmat.SetFloat("_FlowSpeed", .36f); lmat.SetFloat("_Intensity", 2.4f);
            if (AssetDatabase.LoadAssetAtPath<Material>(GenDir + "/Cindersoul - Molten Heart.mat") != null) AssetDatabase.DeleteAsset(GenDir + "/Cindersoul - Molten Heart.mat");
            AssetDatabase.CreateAsset(lmat, GenDir + "/Cindersoul - Molten Heart.mat");
            var lava = GameObject.CreatePrimitive(PrimitiveType.Cylinder); lava.name = "Caldera - Molten Lake"; lava.transform.SetParent(world.transform, false);
            Vector2 lc = WyrdTerrainMath.LavaCenter;
            lava.transform.position = new Vector3(lc.x, WyrdTerrainMath.LavaLevel, lc.y);
            lava.transform.localScale = new Vector3(28.5f, .08f, 28.5f);
            UnityEngine.Object.DestroyImmediate(lava.GetComponent<Collider>());
            var lr = lava.GetComponent<MeshRenderer>(); lr.sharedMaterial = lmat; lr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- camera + curator
        var camGo = new GameObject("World Curator Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 53f; cam.nearClipPlane = .12f; cam.farClipPlane = 1350f; cam.allowHDR = true; cam.allowMSAA = true;
        cam.clearFlags = CameraClearFlags.Skybox; cam.renderingPath = RenderingPath.Forward;
        camGo.AddComponent<AudioListener>();
        var tour = camGo.AddComponent<WyrdTour>(); tour.cam = cam; tour.sun = sun; tour.skyMaterial = skyMat;
        var explorer = camGo.AddComponent<WyrdExplorer>(); explorer.tour = tour; tour.explorer = explorer;
        int count = WyrdCatalog.Biomes.Length;
        var views = new Vector3[count]; var targets = new Vector3[count]; var fovs = new float[count];
        // radial offset, tangent offset, camera height above terrain; target radial/tangent offset, target height above terrain; fov
        float[,] table = {
            {-52f,-14f,11.0f, 20f, 4f, 2.0f, 52f}, {-48f, 17f,13.0f, 18f,-4f, 5.0f, 52f}, {-48f,-13f,10.0f, 17f, 5f, 3.0f, 52f},
            {-56f, 18f,16.5f, 25f,-5f, 1.6f, 54f}, {-56f,-12f,13.5f,  2f, 0f, 1.7f, 52f}, {-50f, 16f, 8.5f, 18f,-4f, 2.5f, 53f},
            {-52f, 18f,17.0f, 24f,-7f,11.5f, 55f}, {-47f,-15f,12.5f, 16f, 5f, 4.8f, 52f}, {-46f, 12f, 8.0f, 13f,-3f, 4.0f, 52f},
            {-50f, 14f,12.5f,  3f, 0f, 2.6f, 54f}, {-52f, 16f,15.5f, 18f,-5f, 5.0f, 54f}, {-48f,-15f,11.5f, 18f, 3f, 8.5f, 52f}
        };
        for (int i = 0; i < count; i++)
        {
            float ang = (-90f + i * 30f) * Mathf.Deg2Rad;
            Vector2 u = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); Vector2 t = new Vector2(-u.y, u.x);
            Vector2 c0 = WyrdTerrainMath.Centers[i];
            float camX = c0.x + u.x * table[i, 0] + t.x * table[i, 1]; float camZ = c0.y + u.y * table[i, 0] + t.y * table[i, 1];
            float tarX = c0.x + u.x * table[i, 3] + t.x * table[i, 4]; float tarZ = c0.y + u.y * table[i, 3] + t.y * table[i, 4];
            float cy = WyrdTerrainMath.Height(camX, camZ) + table[i, 2]; float ty = WyrdTerrainMath.Height(tarX, tarZ) + table[i, 5];
            cy = Mathf.Max(cy, WyrdTerrainMath.WaterLevel + table[i, 2] * .35f);
            views[i] = new Vector3(camX, cy, camZ); targets[i] = new Vector3(tarX, ty, tarZ); fovs[i] = table[i, 6];
        }
        tour.views = views; tour.targets = targets; tour.fovs = fovs;

        // save initial environment as biome 0 so the scene is beautiful even before pressing Play
        WyrdBiome bb = WyrdCatalog.Biomes[0];
        RenderSettings.ambientSkyColor = bb.ambientSky; RenderSettings.ambientEquatorColor = bb.ambientEquator; RenderSettings.ambientGroundColor = bb.ambientGround;
        RenderSettings.fogColor = bb.fogColor; RenderSettings.fogDensity = bb.fogDensity;
        sun.color = bb.sunColor; sun.intensity = bb.sunIntensity; sunGo.transform.rotation = Quaternion.Euler(bb.sunEuler);
        skyMat.SetColor("_TopColor", bb.skyTop); skyMat.SetColor("_MidColor", bb.skyMid); skyMat.SetColor("_BottomColor", bb.skyBottom); skyMat.SetColor("_CloudColor", bb.cloudColor); skyMat.SetColor("_SunColor", bb.sunColor); skyMat.SetFloat("_CloudAmount", bb.cloudAmount);
        Vector3 sunDir = -sunGo.transform.forward; skyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
        cam.transform.position = views[0]; cam.transform.rotation = Quaternion.LookRotation((targets[0] - views[0]).normalized, Vector3.up); cam.fieldOfView = fovs[0];

        WyrdPopulate.PopulateAll(world.transform, views, targets);
        Debug.Log("WYRD_POPULATE_OK total renderers=" + UnityEngine.Object.FindObjectsOfType<Renderer>().Length);
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static Texture2D LoadTex(string p)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        if (t == null) Debug.LogWarning("Texture missing " + p);
        return t;
    }
}
