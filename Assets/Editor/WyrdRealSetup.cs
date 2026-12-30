using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class WyrdRealSetup
{
    const string ScenePath = "Assets/Scenes/WyrdlandsExpedition.unity";
    const string OutDir = "Assets/Generated/RealSet";
    const string GrassRoot = "Assets/Grass Pack/Prefabs/";
    const string VsRoot = "Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Third Party Asset Support/Vegetation Studio Unity 2017/VS_Prefabs/";
    const string VsSnowRoot = "Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Third Party Asset Support/Vegetation Studio Unity 2017/VS_Prefabs_Snow/";

    static T Load<T>(string path) where T : UnityEngine.Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) throw new Exception("Missing authored asset: " + path);
        return a;
    }

    static Color C(float r, float g, float b, float a = 1f) { return new Color(r, g, b, a); }

    public static void Build()
    {
        try
        {
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.DeleteAsset(OutDir);
            AssetDatabase.CreateFolder("Assets/Generated", "RealSet");
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.productName = "Wyrdlands";
            PlayerSettings.companyName = "Wyrdlands";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 76f; QualitySettings.shadowCascades = 4;
            QualitySettings.antiAliasing = 4; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.pixelLightCount = 4;

            Material terrain = Load<Material>("Assets/Generated/Continent - Living Pigment.mat");
            Material sky = Load<Material>("Assets/Generated/Painted Sky.mat");
            Material oldWater = Load<Material>("Assets/Generated/Tideglass Sea.mat");
            terrain.shader = Shader.Find("Wyrd/Terrain Real");
            terrain.SetTexture("_GroundTex", Load<Texture2D>("Assets/Grass Pack/Textures/Ground_D.tga"));
            terrain.SetTexture("_NormalTex", Load<Texture2D>("Assets/Grass Pack/Textures/Ground_N.tga"));
            terrain.SetTexture("_SnowTex", Load<Texture2D>("Assets/NatureManufacture Assets/Dynamic Nature - Mountain Tree Pack/Textures/Snow Cover_BC.tga"));
            terrain.SetTexture("_CliffTex", Load<Texture2D>("Assets/Grass Pack/Textures/Ground_D.tga"));
            terrain.SetColor("_Tint", Color.white);
            terrain.SetColor("_RockTint", C(.56f,.54f,.50f));
            terrain.SetFloat("_RockStrength", .72f); terrain.SetFloat("_Smoothness", .09f);
            terrain.SetFloat("_DetailStrength", 1f);
            EditorUtility.SetDirty(terrain);
            // Adapted open-source water: #NVJOB Water Shaders V2 (MIT), stripped to the built-in runtime shader.
            Material water = new Material(oldWater);
            water.name = "Wyrd - Deep Tarn";
            // NVJOB Surface/Specular were evaluated and rejected in this Gamma built-in project:
            // both clipped to pale grey at grazing angles. Keep the authored reflective tarn material.
            AssetDatabase.CreateAsset(water, OutDir + "/WildernessWater_Final.mat");

            var worldGo = new GameObject("WYRDLANDS - Realistic Wilderness");
            var world = worldGo.AddComponent<WyrdRuntimeWorld>();
            Material blades = new Material(Shader.Find("Wyrd/Grass Blades")) { name = "Generated - Native grass blades" };
            AssetDatabase.CreateAsset(blades, OutDir + "/GrassBlades.mat");
            world.terrainMaterial = terrain; world.skyMaterial = sky; world.waterMaterial = water; world.grassMaterial = blades;
            var hidden = new GameObject("__Real flora library (templates are referenced assets)");
            hidden.transform.SetParent(worldGo.transform, false);
            var list = new List<WyrdFloraAsset>();
            // Each authored prefab is wrapped in its own scene instance, so the pack stays untouched.
            Action<string,string,float,bool> addTree = (key, path, s, shadows) =>
            {
                var p = Load<GameObject>(path);
                var wrapper = new GameObject("real_" + key);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(p);
                inst.transform.SetParent(wrapper.transform, false); inst.transform.localPosition = Vector3.zero;
                wrapper.transform.SetParent(hidden.transform, false); wrapper.transform.localScale = Vector3.one * s;
                list.Add(new WyrdFloraAsset { key=key, prefab=wrapper, material=null, shadows=shadows, instanced=true });
            };
            addTree("FirB", VsRoot + "VS_Fir_04_Standalone_cheap.prefab", .74f, true);
            addTree("FirC", VsRoot + "VS_Fir_05_Standalone_cheap.prefab", .73f, true);
            addTree("FirD", VsRoot + "VS_Fir_06_Forest_cheap.prefab", .72f, true);
            addTree("FirE", VsRoot + "VS_Fir_07_Forest_cheap.prefab", .72f, true);
            addTree("FirA", VsRoot + "VS_Fir_03_Medium.prefab", .90f, true);
            addTree("FirDeadA", VsRoot + "VS_Fir_08_Dead_Forest_cheap.prefab", .78f, true);
            addTree("FirDeadB", VsRoot + "VS_Fir_08_Dead_Forest_cheap.prefab", .94f, true);
            addTree("FirSnowA", VsSnowRoot + "VS_Snow_Fir_03_Medium.prefab", .90f, true);
            addTree("FirSnowB", VsSnowRoot + "VS_Snow_Fir_04_Standalone_cheap.prefab", .74f, true);
            addTree("FirSnowC", VsSnowRoot + "VS_Snow_Fir_05_Standalone_cheap.prefab", .73f, true);

            Shader gs = Shader.Find("Wyrd/Grass Real");
            if (gs == null) throw new Exception("Missing Wyrd/Grass Real shader");
            string[] grassFiles = { "Grass1_m", "Grass2_m", "Grass3_m", "Grass4_m", "Grass2_m", "Grass3_m" };
            string[] prefabs = { "grass02", "grass03", "grass04", "grass05", "grass03", "grass05" };
            Color[] tint = { C(1.04f,1.20f,.86f), C(1.04f,.95f,.66f), C(.64f,.92f,.82f), C(.88f,.98f,1.04f), C(.94f,.84f,.56f), C(.88f,.61f,.46f) };
            Color[] root = { C(.58f,.66f,.48f), C(.60f,.56f,.38f), C(.42f,.56f,.50f), C(.62f,.70f,.75f), C(.46f,.44f,.28f), C(.50f,.38f,.30f) };
            float[] winds = { .11f,.085f,.07f,.055f,.12f,.045f };
            for (int i = 0; i < 6; i++)
            {
                Material src = Load<Material>("Assets/Grass Pack/Materials/" + grassFiles[i] + ".mat");
                var m = new Material(gs) { name = "LW Grass - " + i };
                m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
                m.SetColor("_Color", tint[i]); m.SetColor("_RootShade", root[i]);
                m.SetFloat("_Cutoff", .24f); m.SetFloat("_Wind", winds[i]); m.SetFloat("_Translucency", .17f);
                m.enableInstancing = true;
                AssetDatabase.CreateAsset(m, OutDir + "/LW_Grass_" + i + ".mat");
                list.Add(new WyrdFloraAsset { key="gr"+i, prefab=Load<GameObject>(GrassRoot + prefabs[i] + ".prefab"), material=m, shadows=false, instanced=true });
            }
            // Additional real Grass Pack meshes, separately painted for each ecology.
            // These give meadows a mixed height / seed-head silhouette instead of one repeated tuft.
            Action<string,string,string,Color,Color,float> addGrassVariant = (key, srcName, prefabName, c, rt, wind) =>
            {
                Material src = Load<Material>("Assets/Grass Pack/Materials/" + srcName + ".mat");
                Shader gsV = Shader.Find("Wyrd/Grass Real");
                var m = new Material(gsV) { name = "LW Grass - " + key };
                m.SetTexture("_MainTex", src.GetTexture("_MainTex")); m.SetColor("_Color", c); m.SetColor("_RootShade", rt);
                m.SetFloat("_Cutoff", .22f); m.SetFloat("_Wind", wind); m.SetFloat("_Translucency", .20f); m.enableInstancing = true;
                AssetDatabase.CreateAsset(m, OutDir + "/LW_Grass_" + key + ".mat");
                list.Add(new WyrdFloraAsset { key=key, prefab=Load<GameObject>(GrassRoot + prefabName + ".prefab"), material=m, shadows=false, instanced=true });
            };
            addGrassVariant("gr0b", "Grass6_m", "grass06", C(.88f,1.12f,.74f), C(.45f,.58f,.39f), .135f);
            addGrassVariant("gr0c", "Grass1_m", "grass01", C(1.10f,1.22f,.86f), C(.55f,.67f,.45f), .100f);
            addGrassVariant("gr1b", "Grass1_m", "grass01", C(1.20f,1.05f,.68f), C(.62f,.54f,.35f), .096f);
            addGrassVariant("gr1c", "Grass6_m", "grass06", C(1.02f,.91f,.60f), C(.56f,.48f,.33f), .112f);
            addGrassVariant("gr2b", "Grass4_m", "grass04", C(.56f,.82f,.72f), C(.32f,.46f,.40f), .076f);
            addGrassVariant("gr2c", "Grass1_m", "grass01", C(.62f,.88f,.77f), C(.35f,.48f,.40f), .090f);
            addGrassVariant("gr3b", "Grass5_m", "grass05", C(.90f,1.00f,1.10f), C(.66f,.73f,.78f), .060f);
            addGrassVariant("gr4b", "Grass4_m", "grass04", C(1.04f,.90f,.62f), C(.55f,.46f,.30f), .108f);
            addGrassVariant("gr4c", "Grass1_m", "grass01", C(.98f,.82f,.54f), C(.52f,.42f,.28f), .124f);
            addGrassVariant("gr5b", "Grass6_m", "grass06", C(.72f,.44f,.32f), C(.38f,.28f,.24f), .050f);

            // Runtime particle / lightning materials keep their shaders in the player build.
            var mote = new Material(Shader.Find("Wyrd/Weather Mote")) { name = "LW Weather Mote" };
            AssetDatabase.CreateAsset(mote, OutDir + "/LW_WeatherMote.mat"); world.weatherMoteMaterial = mote;
            var puff = new Material(Shader.Find("Wyrd/Weather Mote")) { name = "LW Weather Puff" };
            puff.SetFloat("_Emission", 1f); AssetDatabase.CreateAsset(puff, OutDir + "/LW_WeatherPuff.mat"); world.weatherPuffMaterial = puff;
            var molten = new Material(Shader.Find("Wyrd/Molten Heart")) { name = "LW Molten Heart" };
            molten.SetFloat("_Intensity", 3.8f); molten.SetFloat("_FlowSpeed", .74f);
            AssetDatabase.CreateAsset(molten, OutDir + "/LW_MoltenHeart.mat"); world.lavaMaterial = molten;
            world.flora = list.ToArray();
            hidden.SetActive(false);
            Debug.Log("WYRD_REAL_LIBRARY " + list.Count);

            var sunGo = new GameObject("Sun - overcast break");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = .82f;
            sun.shadowBias = .045f; sun.shadowNormalBias = .32f;
            RenderSettings.sun = sun; RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.reflectionIntensity = .32f; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            var traveller = new GameObject("Traveller");
            traveller.transform.position = new Vector3(220f, 60f, -208f);
            var cam = traveller.AddComponent<Camera>(); cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.nearClipPlane = .08f; cam.farClipPlane = 3300f; cam.fieldOfView = 66f;
            cam.allowHDR = true; cam.allowMSAA = true; cam.renderingPath = RenderingPath.Forward;
            traveller.AddComponent<AudioListener>(); traveller.AddComponent<WyrdVoyager>();
            // A real inverted sky sphere rides with the traveller. Its material is animated per reach.
            var domeMat = new Material(Shader.Find("Wyrd/Atmosphere Dome")) { name = "Atmosphere Dome - running sky" };
            domeMat.SetFloat("_Exposure", 1.04f); domeMat.SetFloat("_CloudScale", 1f); domeMat.SetFloat("_SunDisc", 3200f);
            var domeGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            domeGo.name = "Atmosphere Sky Dome";
            UnityEngine.Object.DestroyImmediate(domeGo.GetComponent<Collider>());
            domeGo.transform.SetParent(traveller.transform, false);
            domeGo.transform.localPosition = Vector3.zero; domeGo.transform.localRotation = Quaternion.identity;
            domeGo.transform.localScale = Vector3.one * 2600f;
            var domeRenderer = domeGo.GetComponent<MeshRenderer>();
            domeRenderer.sharedMaterial = domeMat;
            domeRenderer.shadowCastingMode = ShadowCastingMode.Off; domeRenderer.receiveShadows = false;
            domeRenderer.lightProbeUsage = LightProbeUsage.Off; domeRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            AssetDatabase.DeleteAsset(OutDir + "/WyrdSkyDome.mat");
            AssetDatabase.CreateAsset(domeMat, OutDir + "/WyrdSkyDome.mat");
            AssetDatabase.SaveAssets();
            world.domeMaterial = domeMat;
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
            Debug.Log("WYRD_REAL_SETUP_OK flora=" + list.Count);
        }
        catch (Exception e) { Debug.LogError("WYRD_REAL_SETUP_FAILED " + e); EditorApplication.Exit(3); }
    }
}
