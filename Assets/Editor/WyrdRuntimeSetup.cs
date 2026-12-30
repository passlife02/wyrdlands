using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the painted-landscape player scene. The authored materials keep their real leaves/bark/snow;
/// province variants are only tinted copies, never flat restorations. All planting happens at runtime
/// from the baked terrain field.
/// </summary>
public static class WyrdRuntimeSetup
{
    public const string ScenePath = "Assets/Scenes/WyrdlandsExpedition.unity";
    const string Forest = "Assets/Lowpoly_forest_ruins/";
    const string Stylized = "Assets/Stylized Nature Pack/Nature/Trees/Models/";
    const string StylizedMats = "Assets/Stylized Nature Pack/Nature/Trees/Materials/";
    const string PaletteDir = "Assets/Generated/Streaming";

    static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

    [MenuItem("Wyrdlands/Rebuild Painted Landscape")]
    public static void BuildRuntime()
    {
        try
        {
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
            if (AssetDatabase.IsValidFolder(PaletteDir)) AssetDatabase.DeleteAsset(PaletteDir);
            AssetDatabase.CreateFolder("Assets/Generated", "Streaming");

            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.productName = "Wyrdlands";
            PlayerSettings.companyName = "Wyrdlands";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 155f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.pixelLightCount = 4;

            Material terrain = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Continent - Living Pigment.mat");
            Material sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Painted Sky.mat");
            Material water = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Tideglass Sea.mat");
            Shader terrainShader = Shader.Find("Wyrd/Terrain Painted");
            Shader grassShader = Shader.Find("Wyrd/Grass Blades");
            if (terrain == null || sky == null || water == null || terrainShader == null || grassShader == null)
                throw new Exception("Missing terrain/sky/water/grass shader");
            terrain.shader = terrainShader;
            terrain.SetTexture("_GrassTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Generated/StreamingTex/MeadowGrain.png"));
            terrain.SetTexture("_SnowTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Generated/StreamingTex/FrostGrain.png"));
            terrain.SetTexture("_RockTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Generated/StreamingTex/RockGrain.png"));
            terrain.SetColor("_Tint", Color.white);
            terrain.SetColor("_RockTint", C(.67f, .65f, .60f));
            terrain.SetFloat("_RockStrength", .9f);
            terrain.SetFloat("_Smoothness", .15f);
            EditorUtility.SetDirty(terrain);

            var grassMat = new Material(grassShader) { name = "Wyrd - Wind-combed grass blades" };
            grassMat.SetColor("_RootColor", C(.055f, .15f, .045f));
            grassMat.SetColor("_TipColor", C(.36f, .61f, .17f));
            grassMat.SetColor("_SunTint", C(.95f, .88f, .48f));
            grassMat.SetFloat("_Wind", .075f);
            Save(grassMat, "GrassBlades");

            // Keep the native Tree Creator / Standard shaders and atlases. Copies are tinted only.
            Material pine = Source(Forest + "Materials/Summer/Pine_tree2.mat");
            Material broad = Source(Forest + "Materials/Summer/Tree_pref_1.mat");
            Material crown = Source(Forest + "Materials/Summer/Tree_pref_2.mat");
            Material snowPine = Source(Forest + "Materials/Winter/Pine_tree_pref_snowy.mat");
            Material snowBroad = Source(Forest + "Materials/Winter/Tree_pref_2_snowy.mat");
            Material snowCrown = Source(Forest + "Materials/Winter/Tree_pref_3_snowy.mat");

            var mPine = Tone("Verdant Pine", pine, Color.white);
            var mBroad = Tone("Verdant Broadleaf", broad, Color.white);
            var mCrown = Tone("Verdant Crown", crown, Color.white);
            // Repaint the leaf masks only: trunks keep their original bark maps.
            var mGoldPine = Paint("Gilded Pine", pine, C(1.27f, .88f, .28f), C(.13f, .067f, .008f));
            var mGoldBroad = Paint("Gilded Broadleaf", broad, C(1.32f, .83f, .24f), C(.15f, .06f, .006f));
            var mGoldCopper = Paint("Amber Crown", crown, C(1.22f, .65f, .20f), C(.14f, .042f, .006f));
            var mSwampPine = Paint("Tidepine", pine, C(.35f, .74f, .76f), C(.018f, .075f, .08f));
            var mSwampBroad = Paint("Blue Willow", broad, C(.30f, .64f, .82f), C(.015f, .06f, .10f));
            var mSwampCrown = Paint("Moonleaf", crown, C(.48f, .68f, .90f), C(.04f, .07f, .13f));
            var mSnowPine = Tone("Hoarfrost Pine", snowPine, Color.white);
            var mSnowBroad = Tone("Hoarfrost Broadleaf", snowBroad, Color.white);
            var mSnowCrown = Tone("Hoarfrost Crown", snowCrown, Color.white);
            var mPlainBroad = Paint("Straw Broadleaf", broad, C(1.22f, .89f, .31f), C(.12f, .08f, .015f));
            var mPlainPine = Paint("Straw Pine", pine, C(1.01f, .76f, .29f), C(.085f, .055f, .012f));
            var mAshPine = Paint("Ember Pine", pine, C(.96f, .38f, .22f), C(.13f, .025f, .005f));
            var mAshBroad = Paint("Cinder Broadleaf", broad, C(1.08f, .36f, .16f), C(.17f, .035f, .006f));
            var mAshCrown = Paint("Cinder Crown", crown, C(.92f, .32f, .16f), C(.15f, .02f, .004f));

            Material crystalSrc = Source(Forest + "Materials/Summer/Crystals.mat");
            var matDew = Crystal("CrystalDew", crystalSrc, C(.62f, 1.05f, 1.08f), new Color(.04f, .82f, .72f));
            var matRose = Crystal("CrystalRose", crystalSrc, C(1.20f, .76f, 1.12f), new Color(1.00f, .22f, .67f));
            var matAmber = Crystal("CrystalAmber", crystalSrc, C(1.22f, .91f, .52f), new Color(1.05f, .48f, .10f));
            var matViolet = Crystal("CrystalViolet", crystalSrc, C(.98f, .70f, 1.25f), new Color(.66f, .22f, 1.02f));
            var matIce = Crystal("CrystalIce", crystalSrc, C(.73f, 1.00f, 1.23f), new Color(.22f, .63f, 1.03f));
            var matEmber = Crystal("CrystalEmber", crystalSrc, C(1.24f, .82f, .57f), new Color(1.10f, .34f, .08f));

            Material rockSrc = Source(Forest + "Materials/Summer/Rocks_1_2.mat");
            Material rockDeep = Source(Forest + "Materials/Summer/Rocks_3_4.mat");
            var matRockMoss = Tone("Mossy Strata", rockSrc, C(.68f, .88f, .62f));
            var matRockWarm = Tone("Warm Strata", rockSrc, C(1.12f, .92f, .70f));
            var matRockFrost = Tone("Rimed Strata", rockSrc, C(.72f, .88f, 1.0f));
            var matRockDark = Tone("Obsidian Strata", rockDeep, C(.40f, .32f, .34f));
            var matRockViolet = Tone("Violet Strata", rockDeep, C(.72f, .58f, .94f));

            var worldGo = new GameObject("Wyrdlands - Painted Living Continent");
            var world = worldGo.AddComponent<WyrdRuntimeWorld>();
            world.terrainMaterial = terrain; world.skyMaterial = sky; world.waterMaterial = water; world.grassMaterial = grassMat;
            var hidden = new GameObject("__Painted Flora Templates (inactive)");
            hidden.transform.SetParent(worldGo.transform, false);
            var list = new List<WyrdFloraAsset>();

            // Original materials and their authored sub-meshes are kept intact.
            Add(list, hidden.transform, "MeadowPine", Forest + "Prefabs/Pine_tree.prefab", 2.35f, mPine);
            Add(list, hidden.transform, "MeadowBroad", Forest + "Prefabs/Tree_1.prefab", 2.30f, mBroad);
            Add(list, hidden.transform, "MeadowCrown", Forest + "Prefabs/Tree_2.prefab", 2.30f, mCrown);
            Add(list, hidden.transform, "GoldPine", Forest + "Prefabs/Pine_tree.prefab", 2.38f, mGoldPine);
            Add(list, hidden.transform, "GoldBroad", Forest + "Prefabs/Tree_1.prefab", 2.28f, mGoldBroad);
            Add(list, hidden.transform, "GoldCopper", Forest + "Prefabs/Tree_2.prefab", 2.28f, mGoldCopper);
            Add(list, hidden.transform, "SwampPine", Forest + "Prefabs/Pine_tree.prefab", 2.32f, mSwampPine);
            Add(list, hidden.transform, "SwampBroad", Forest + "Prefabs/Tree_1.prefab", 2.38f, mSwampBroad);
            Add(list, hidden.transform, "SwampCrown", Forest + "Prefabs/Tree_2.prefab", 2.28f, mSwampCrown);
            Add(list, hidden.transform, "SnowPine", Forest + "Prefabs/Pine_tree_snowy.prefab", 2.58f, mSnowPine);
            Add(list, hidden.transform, "SnowBroad", Forest + "Prefabs/Tree_1_snowy.prefab", 2.23f, mSnowBroad);
            Add(list, hidden.transform, "SnowCrown", Forest + "Prefabs/Tree_2_snowy.prefab", 2.22f, mSnowCrown);
            Add(list, hidden.transform, "PlainBroad", Forest + "Prefabs/Tree_1.prefab", 2.30f, mPlainBroad);
            Add(list, hidden.transform, "PlainPine", Forest + "Prefabs/Pine_tree.prefab", 2.30f, mPlainPine);
            Add(list, hidden.transform, "AshPine", Forest + "Prefabs/Pine_tree.prefab", 2.28f, mAshPine);
            Add(list, hidden.transform, "AshBroad", Forest + "Prefabs/Tree_1.prefab", 2.28f, mAshBroad);
            Add(list, hidden.transform, "AshCrown", Forest + "Prefabs/Tree_2.prefab", 2.23f, mAshCrown);

            // These pack models already carry two real material slots: bark and leaf. Keep both.
            Add(list, hidden.transform, "BushLush", Stylized + "Bush_1.prefab", .255f, null, .65f, false);
            Add(list, hidden.transform, "BushLow", Stylized + "Bush_2.prefab", .470f, null, .5f, false);
            Add(list, hidden.transform, "SaplingA", Stylized + "Tree_1.prefab", .315f, null, .9f, false);
            Add(list, hidden.transform, "SaplingB", Stylized + "Tree_2.prefab", .285f, null, .85f, false);

            Add(list, hidden.transform, "CrystalDew", Forest + "Prefabs/Crystals_1.prefab", 2.25f, matDew, false);
            Add(list, hidden.transform, "CrystalRose", Forest + "Prefabs/Crystals_2.prefab", 2.25f, matRose, false);
            Add(list, hidden.transform, "CrystalAmber", Forest + "Prefabs/Crystals_3.prefab", 2.25f, matAmber, false);
            Add(list, hidden.transform, "CrystalViolet", Forest + "Prefabs/Crystals_2.prefab", 2.2f, matViolet, false);
            Add(list, hidden.transform, "CrystalIce", Forest + "Prefabs/Crystals_1.prefab", 2.30f, matIce, false);
            Add(list, hidden.transform, "CrystalEmber", Forest + "Prefabs/Crystals_3.prefab", 2.20f, matEmber, false);
            AddModel(list, hidden.transform, "RockMoss", Forest + "Models/Rock_1.FBX", 1.20f, matRockMoss, .8f, true);
            AddModel(list, hidden.transform, "RockWarm", Forest + "Models/Rock_2.FBX", 1.28f, matRockWarm, .85f, true);
            AddModel(list, hidden.transform, "RockFrost", Forest + "Models/Rock_3.FBX", 1.38f, matRockFrost, .9f, true);
            AddModel(list, hidden.transform, "RockDark", Forest + "Models/Rock_4.FBX", 1.12f, matRockDark, .85f, true);
            AddModel(list, hidden.transform, "RockViolet", Forest + "Models/Rock_1.FBX", 1.05f, matRockViolet, .75f, true);

            hidden.SetActive(false);
            world.flora = list.ToArray();
            Debug.Log("WYRD_TEMPLATES " + list.Count);

            var sunGo = new GameObject("Sun - Painted Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = .76f;
            sun.shadowBias = .05f; sun.shadowNormalBias = .35f;
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.reflectionIntensity = .28f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var traveller = new GameObject("Traveller");
            traveller.transform.position = new Vector3(220f, 50f, -208f);
            var cam = traveller.AddComponent<Camera>();
            cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = .10f; cam.farClipPlane = 3300f; cam.fieldOfView = 62f;
            cam.allowHDR = true; cam.allowMSAA = true; cam.renderingPath = RenderingPath.Forward;
            traveller.AddComponent<AudioListener>();
            traveller.AddComponent<WyrdVoyager>();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
            Debug.Log("WYRD_RUNTIME_SETUP_OK flora=" + list.Count + " scene=" + ScenePath);
        }
        catch (Exception e)
        {
            Debug.LogError("WYRD_RUNTIME_SETUP_FAILED " + e);
            EditorApplication.Exit(3);
        }
    }

    static Material Source(string p)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) throw new Exception("Missing source material: " + p);
        return m;
    }

    static void Save(Material m, string key)
    {
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, PaletteDir + "/" + key + ".mat");
    }

    static Material Tone(string key, Material src, Color tint)
    {
        var m = new Material(src) { name = "Wyrd - " + key };
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        Save(m, key);
        return m;
    }

    static Material Paint(string key, Material src, Color leaf, Color translucency, float paintAll = 0f)
    {
        var shader = Shader.Find("Wyrd/Tree Painted");
        if (shader == null) throw new Exception("Missing foliage shader: Wyrd/Tree Painted");
        var m = new Material(shader) { name = "Wyrd - " + key };
        m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
        m.SetColor("_Tint", leaf);
        m.SetColor("_Emission", translucency);
        m.SetFloat("_PaintAll", paintAll);
        m.SetFloat("_Cutoff", 0.28f);
        Save(m, key);
        return m;
    }

    static Material Crystal(string key, Material src, Color tint, Color emission)
    {
        var m = new Material(src) { name = "Wyrd - " + key };
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        Save(m, key);
        return m;
    }

    static void Add(List<WyrdFloraAsset> list, Transform parent, string key, string prefabPath, float baseScale, Material mat, bool shadows = true)
    {
        Add(list, parent, key, prefabPath, baseScale, mat, 1f, shadows);
    }

    static void Add(List<WyrdFloraAsset> list, Transform parent, string key, string prefabPath, float baseScale, Material mat, float stem, bool shadows)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning("WYRD_TEMPLATE_SKIP " + key + " prefab=" + prefabPath); return; }
        var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (go == null) return;
        go.name = "Template - " + key;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(baseScale, baseScale * stem, baseScale);
        list.Add(new WyrdFloraAsset { key = key, prefab = go, material = mat, shadows = shadows });
    }

    static void AddModel(List<WyrdFloraAsset> list, Transform parent, string key, string modelPath, float baseScale, Material mat, float stem, bool shadows)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null || mat == null) { Debug.LogWarning("WYRD_MODEL_SKIP " + key + " model=" + modelPath); return; }
        var go = PrefabUtility.InstantiatePrefab(model) as GameObject;
        if (go == null) return;
        go.name = "Template - " + key;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(baseScale, baseScale * stem, baseScale);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) r.sharedMaterial = mat;
        list.Add(new WyrdFloraAsset { key = key, prefab = go, material = null, shadows = shadows });
    }
}
