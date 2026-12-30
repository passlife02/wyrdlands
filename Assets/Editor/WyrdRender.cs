using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reads the saved world with a real GPU camera and writes review plates to Logs/views.</summary>
public static class WyrdRender
{
    [MenuItem("Wyrdlands/Render Review Plates")]
    public static void RenderAll()
    {
        try
        {
            EditorSceneManager.OpenScene(WyrdWorldBuilder.ScenePath, OpenSceneMode.Single);
            var tour = UnityEngine.Object.FindObjectOfType<WyrdTour>();
            if (tour == null) throw new Exception("WyrdTour missing in scene");
            RenderPresets(tour, "Logs/views", 1600, 900);
            Debug.Log("WYRD_RENDER_OK");
        }
        catch (Exception e)
        {
            Debug.LogError("WYRD_RENDER_FAILED " + e);
            EditorApplication.Exit(1);
        }
    }

    public static void RenderOne()
    {
        EditorSceneManager.OpenScene(WyrdWorldBuilder.ScenePath, OpenSceneMode.Single);
        var tour = UnityEngine.Object.FindObjectOfType<WyrdTour>();
        RenderSingle(tour, 0, "Logs/review_jadeveil.png", 1600, 900);
    }

    public static void RenderPresets(WyrdTour tour, string outDir, int w, int h)
    {
        Directory.CreateDirectory(outDir);
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++)
            RenderSingle(tour, i, Path.Combine(outDir, i.ToString("00") + "_" + Safe(WyrdCatalog.Biomes[i].english) + ".png"), w, h);
    }

    static string Safe(string s) { return s.ToLowerInvariant().Replace(" ", "_"); }

    public static void RenderSingle(WyrdTour tour, int idx, string file, int w, int h)
    {
        Camera cam = tour.cam; Light sun = tour.sun; Material sky = tour.skyMaterial;
        cam.transform.position = tour.views[idx];
        cam.transform.rotation = Quaternion.LookRotation((tour.targets[idx] - tour.views[idx]).normalized, Vector3.up);
        cam.fieldOfView = tour.fovs[idx];
        ApplyEnvironment(idx, cam, sun, sky);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4; rt.wrapMode = TextureWrapMode.Clamp; rt.filterMode = FilterMode.Bilinear;
        rt.Create();
        RenderTexture previous = RenderTexture.active;
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = previous; cam.targetTexture = null; cam.ResetAspect();
        UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        Debug.Log("WYRD_PLATE " + idx + " " + file);
    }

    public static void ApplyEnvironment(int idx, Camera cam, Light sun, Material sky)
    {
        WyrdBiome b = WyrdCatalog.Biomes[idx];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = b.ambientSky; RenderSettings.ambientEquatorColor = b.ambientEquator; RenderSettings.ambientGroundColor = b.ambientGround;
        RenderSettings.ambientLight = b.ambientSky;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = b.fogColor; RenderSettings.fogDensity = b.fogDensity;
        RenderSettings.sun = sun; RenderSettings.skybox = sky; RenderSettings.reflectionIntensity = .35f;
        if (sun != null)
        {
            sun.color = b.sunColor; sun.intensity = b.sunIntensity; sun.transform.rotation = Quaternion.Euler(b.sunEuler); sun.shadows = LightShadows.Soft; sun.shadowStrength = .78f;
        }
        if (sky != null)
        {
            sky.SetColor("_TopColor", b.skyTop); sky.SetColor("_MidColor", b.skyMid); sky.SetColor("_BottomColor", b.skyBottom); sky.SetColor("_CloudColor", b.cloudColor); sky.SetColor("_SunColor", b.sunColor);
            sky.SetFloat("_CloudAmount", b.cloudAmount);
            Vector3 toSun = sun != null ? -(sun.transform.forward) : new Vector3(.3f, .7f, .5f);
            sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
        }
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++)
        {
            GameObject g = GameObject.Find("FX_Lights_" + i.ToString("00"));
            if (g != null && g.activeSelf != (i == idx)) g.SetActive(i == idx);
        }
    }
}
