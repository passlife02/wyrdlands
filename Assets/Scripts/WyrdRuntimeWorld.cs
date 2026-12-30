using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[Serializable]
public class WyrdFloraAsset
{
    public string key;
    public GameObject prefab;
    public Material material; // optional override; null keeps every authored material slot
    public bool shadows = true;
    public bool instanced = false;
}

/// <summary>
/// A streamed landscape: smooth painted ground, authored trees in their original palettes,
/// and instanced grass and understory grown in clumps around the traveller.
/// </summary>
public class WyrdRuntimeWorld : MonoBehaviour
{
    public Material terrainMaterial;
    public Material skyMaterial;
    public Material domeMaterial;
    public Material waterMaterial;
    public Material grassMaterial;
    public Material weatherMoteMaterial;
    public Material weatherPuffMaterial;
    public Material lavaMaterial;
    public WyrdFloraAsset[] flora;

    public WyrdWorldData Data { get; private set; }
    public Camera TravellerCamera { get; private set; }
    public int CurrentRealm { get { return Mathf.Clamp(currentRealm, 0, 5); } }
    public Material AlpineWaterMaterial { get; private set; }
    public Light LavaGlow { get; private set; }
    public Vector3 CameraPosition { get { return TravellerCamera != null ? TravellerCamera.transform.position : fallbackCam; } }
    public int VisibleInstances { get; private set; }
    float visibleGrassMinY = 999f, visibleGrassMaxY = -999f;
    public int LiveChunks { get { return chunks.Count; } }

    const int ChunkVerts = 65;
    const int ChunkQuads = ChunkVerts - 1;
    const float ChunkSize = 256f;
    const int TerrainRadius = 4;
    const int LifeRadius = 1;
    const int GrassRadius = 1;
    const int DrawBatch = 1023;
    Vector3 fallbackCam = new Vector3(220, 60, -208);
    long camKey = long.MinValue;
    bool hasStyle;
    int currentRealm = -1;
    float realmBlend = 1f;
    int fromRealm, toRealm;

    class Part { public Mesh mesh; public int submesh; public Matrix4x4 relative; public Material material; }
    class Template
    {
        public string key;
        public Part[] parts;
        public bool castShadows;
        public bool instanced;
        public Matrix4x4[] batch = new Matrix4x4[DrawBatch];
        public Matrix4x4[] transformed = new Matrix4x4[DrawBatch];
        public int batchCount;
        public int frameCount;
    }
    Template[] templates;
    Dictionary<string, int> lookup;
    List<int>[] grassIds;
    Mesh grassMesh, grassFarMesh;
    int[] grassFarIds;
    Dictionary<int,int> grassLodMap;
    class Chunk { public GameObject surface; public Mesh mesh; }
    readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
    readonly Dictionary<long, Dictionary<int, List<Matrix4x4>>> life = new Dictionary<long, Dictionary<int, List<Matrix4x4>>>();
    readonly Dictionary<long, Dictionary<int, List<Matrix4x4>>> grassLife = new Dictionary<long, Dictionary<int, List<Matrix4x4>>>();
    readonly List<long> release = new List<long>();

    static long Key(int cx, int cz) { return ((long)cx << 32) ^ (uint)cz; }
    static int ChunkIndex(float world) { return Mathf.FloorToInt((world + WyrdWorldData.WorldSize * .5f) / ChunkSize); }
    static float ChunkWorld(int c) { return -WyrdWorldData.WorldSize * .5f + c * ChunkSize; }
    static float Hash01(float x, float z, float salt) { return Mathf.Abs(Mathf.Sin(x * 12.9898f + z * 78.233f + salt * 37.719f) * 43758.5453f) % 1f; }

    void Awake()
    {
        // Laptop-first defaults. The world must read through silhouette, weather and light rather than polygon count.
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;
        // Sun shadows are the largest GPU cost on shared-memory integrated graphics. Keep lighting readable without a shadow map.
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowResolution = ShadowResolution.Low;
        QualitySettings.shadowDistance = 0f;
        QualitySettings.shadowCascades = 1;
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.realtimeReflectionProbes = false;
        QualitySettings.lodBias = 0.8f;
        var text = Resources.Load<TextAsset>("wyrdworld");
        if (text == null) { Debug.LogError("WYRDLANDS: Resources/wyrdworld.bytes missing"); enabled = false; return; }
        try { Data = WyrdWorldData.Load(text.bytes); WyrdSculpt.Apply(Data); }
        catch (Exception e) { Debug.LogError("WYRDLANDS world: " + e.Message); enabled = false; return; }

        lookup = new Dictionary<string, int>();
        var tlist = new List<Template>();
        if (flora != null)
        {
            foreach (var f in flora)
            {
                if (f == null || string.IsNullOrEmpty(f.key) || f.prefab == null) continue;
                var srcs = f.prefab.GetComponentsInChildren<Renderer>(true);
                var picked = new List<Renderer>();
                // Authored prefabs contain LOD0/1/2 as separate sibling objects. The old loader drew all three
                // at once. Grass uses its 12-28 triangle LODs; trees are drawn from the lightest authored LOD.
                if (f.instanced)
                {
                    foreach (var r in srcs)
                    {
                        if (r == null || r is ParticleSystemRenderer || r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                        if (r.name.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0) picked.Add(r);
                    }
                    if (picked.Count == 0)
                        foreach (var r in srcs)
                        {
                            if (r == null || r is ParticleSystemRenderer || r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                            if (r.name.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0) picked.Add(r);
                        }
                }
                else
                {
                    foreach (var r in srcs)
                    {
                        if (r == null || r is ParticleSystemRenderer || r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                        if (r.name.IndexOf("LOD", StringComparison.OrdinalIgnoreCase) < 0) picked.Add(r);
                    }
                }
                if (picked.Count == 0)
                {
                    string[] tiers = { "LOD2", "LOD1", "LOD0" };
                    for (int tier = 0; tier < tiers.Length && picked.Count == 0; tier++)
                        foreach (var r in srcs)
                        {
                            if (r == null || r is ParticleSystemRenderer || r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                            if (r.name.IndexOf(tiers[tier], StringComparison.OrdinalIgnoreCase) >= 0) picked.Add(r);
                        }
                }
                var parts = new List<Part>();
                Material forced = f.material != null ? new Material(f.material) : null;
                if (forced != null) forced.enableInstancing = true;
                foreach (var r in picked)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    var sm = mf.sharedMesh;
                    var shared = r.sharedMaterials;
                    for (int s = 0; s < sm.subMeshCount; s++)
                    {
                        Material mat = forced;
                        if (mat == null && shared != null && shared.Length > 0) mat = new Material(shared[Mathf.Min(s, shared.Length - 1)]);
                        if (mat == null) mat = r.sharedMaterial;
                        if (mat == null) continue;
                        mat.enableInstancing = true;
                        parts.Add(new Part { mesh = sm, submesh = s, relative = f.prefab.transform.worldToLocalMatrix * r.transform.localToWorldMatrix, material = mat });
                    }
                }
                if (parts.Count == 0) continue;
                lookup[f.key] = tlist.Count;
                tlist.Add(new Template { key = f.key, parts = parts.ToArray(), castShadows = f.shadows, instanced = true });
            }
        }
        AddGrassTemplates(tlist);
        grassIds = new List<int>[6]; for (int i = 0; i < 6; i++) grassIds[i] = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            int idx;
            if (lookup.TryGetValue("grass" + i, out idx)) grassIds[i].Add(idx);
        }
        templates = tlist.ToArray();
        TravellerCamera = Camera.main;
        if (waterMaterial != null && waterMaterial.shader.name.Contains("NVJOB"))
        {
            // Gamma-space art direction: deep humic water with restrained specular glints, not chalk-white surf.
            waterMaterial.SetFloat("_AlbedoIntensity", 1.15f); waterMaterial.SetColor("_AlbedoColor", new Color(.048f,.102f,.112f,1f));
            waterMaterial.SetFloat("_Glossiness", .69f); waterMaterial.SetFloat("_Metallic", .02f);
            waterMaterial.SetFloat("_NormalMap1Strength", .46f); waterMaterial.SetFloat("_NormalMap2Strength", .31f);
            waterMaterial.SetFloat("_MicrowaveStrength", .11f); waterMaterial.SetFloat("_FoamGain", .14f);
            waterMaterial.SetColor("_FoamColor", new Color(.38f,.48f,.44f,1f));
        }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wyrdNoSea") < 0) BuildSea();
        BuildAlpineWater();
        BuildVolcano();
        Debug.Log("WYRDLANDS painted terrain seed=" + Data.seed + " flora=" + lookup.Count + " templates=" + templates.Length);
    }

    void Start()
    {
        if (Data == null) return;
        ApplyRealm(Data.BiomeAt(Data.spawnX, Data.spawnZ), true);
        Refresh(true);
    }

    // ------------------------------------------------------------------ realm atmosphere
    public int RealmAt(float x, float z)
    {
        if (Data == null) return 0;
        if (Data.HeightAt(x, z) < .15f) return WyrdAtlas.Ocean;
        return Mathf.Clamp(Data.BiomeAt(x, z), 0, WyrdAtlas.Realms.Length - 1);
    }

    public void SetTravellerCamera(Camera cam) { TravellerCamera = cam; fallbackCam = cam.transform.position; }
    public void ForceRealm(int id)
    {
        if (id < 0 || id >= WyrdAtlas.Realms.Length) id = currentRealm >= 0 ? currentRealm : 0;
        ApplyRealm(id, true);
    }

    public void Refresh(bool force = false)
    {
        if (Data == null) return;
        if (TravellerCamera == null) TravellerCamera = Camera.main;
        Vector3 p = TravellerCamera != null ? TravellerCamera.transform.position : fallbackCam;
        int cx = ChunkIndex(p.x), cz = ChunkIndex(p.z);
        long k = Key(cx, cz);
        if (force || k != camKey)
        {
            camKey = k;
            UpdateTerrain(cx, cz);
            UpdateLife(cx, cz);
        }
        int r = RealmAt(p.x, p.z);
        if (!hasStyle) ApplyRealm(r == WyrdAtlas.Ocean ? 0 : r, true);
        else if (r != WyrdAtlas.Ocean && r != currentRealm)
        {
            fromRealm = currentRealm; toRealm = r; realmBlend = 0f; currentRealm = r;
        }
    }

    void ApplyRealm(int id, bool immediate)
    {
        currentRealm = id; hasStyle = true; fromRealm = id; toRealm = id; realmBlend = 1f;
        BlendRealm(1f);
    }

    void BlendRealm(float t)
    {
        var a = WyrdAtlas.Realms[fromRealm];
        var b = WyrdAtlas.Realms[toRealm];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(a.ambientSky, b.ambientSky, t);
        RenderSettings.ambientEquatorColor = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
        RenderSettings.ambientGroundColor = Color.Lerp(a.ambientGround, b.ambientGround, t);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(a.fogColor, b.fogColor, t);
        RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
        var sun = RenderSettings.sun;
        if (sun != null)
        {
            sun.color = Color.Lerp(a.sunColor, b.sunColor, t);
            sun.intensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
            sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t);
        }
        if (skyMaterial != null)
        {
            skyMaterial.SetColor("_TopColor", Color.Lerp(a.skyTop, b.skyTop, t));
            skyMaterial.SetColor("_MidColor", Color.Lerp(a.skyMid, b.skyMid, t));
            skyMaterial.SetColor("_BottomColor", Color.Lerp(a.skyBottom, b.skyBottom, t));
            skyMaterial.SetColor("_CloudColor", Color.Lerp(a.cloudColor, b.cloudColor, t));
            skyMaterial.SetColor("_SunColor", Color.Lerp(a.sunColor, b.sunColor, t));
            skyMaterial.SetFloat("_CloudAmount", Mathf.Lerp(a.cloudAmount, b.cloudAmount, t));
            Vector3 dir = -(Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t) * Vector3.forward);
            skyMaterial.SetVector("_SunDir", new Vector4(dir.x, dir.y, dir.z, 0));
        }
        if (domeMaterial != null)
        {
            domeMaterial.SetColor("_TopColor", Color.Lerp(a.skyTop, b.skyTop, t));
            domeMaterial.SetColor("_MidColor", Color.Lerp(a.skyMid, b.skyMid, t));
            domeMaterial.SetColor("_BottomColor", Color.Lerp(a.skyBottom, b.skyBottom, t));
            domeMaterial.SetColor("_CloudColor", Color.Lerp(a.cloudColor, b.cloudColor, t));
            domeMaterial.SetColor("_SunColor", Color.Lerp(a.sunColor, b.sunColor, t));
            domeMaterial.SetFloat("_CloudAmount", Mathf.Lerp(a.cloudAmount, b.cloudAmount, t));
            Vector3 dir = -(Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t) * Vector3.forward);
            domeMaterial.SetVector("_SunDir", new Vector4(dir.x, dir.y, dir.z, 0));
        }
        if (waterMaterial != null && !waterMaterial.shader.name.Contains("NVJOB"))
        {
            waterMaterial.SetColor("_SkyTopColor", Color.Lerp(a.skyTop, b.skyTop, t));
            waterMaterial.SetColor("_SkyHorizonColor", Color.Lerp(a.skyBottom, b.skyBottom, t));
            waterMaterial.SetColor("_FogColor", Color.Lerp(a.fogColor, b.fogColor, t));
            waterMaterial.SetFloat("_FogDensity", Mathf.Lerp(a.fogDensity, b.fogDensity, t));
            waterMaterial.SetColor("_SunColor", Color.Lerp(a.sunColor, b.sunColor, t));
            Vector3 seaDir = -(Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t) * Vector3.forward);
            waterMaterial.SetVector("_SunDir", new Vector4(seaDir.x, seaDir.y, seaDir.z, 0));
            waterMaterial.SetFloat("_NormalStrength", .18f + .24f * Mathf.Clamp01(Mathf.Lerp(a.fogDensity, b.fogDensity, t) * 190f));
        }
    }

    // ------------------------------------------------------------------ endless sea
    void BuildSea()
    {
        var go = new GameObject("Tideglass - endless shallows");
        go.transform.SetParent(transform, false); go.transform.position = new Vector3(0, .025f, 0);
        var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
        var m = new Mesh { name = "Sea quad" };
        m.vertices = new[] { new Vector3(-3000, 0, -3000), new Vector3(-3000, 0, 3000), new Vector3(3000, 0, 3000), new Vector3(3000, 0, -3000) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
        mf.sharedMesh = m; if (waterMaterial != null) mr.sharedMaterial = waterMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        if (waterMaterial != null && waterMaterial.shader.name.Contains("NVJOB"))
        {
            var nvw = go.AddComponent<NVWaterShaders>(); nvw.mirrorOn = false;
            nvw.depthTextureModeOn = true; nvw.rotateSpeed = new Vector2(.18f, .11f);
            nvw.rotateDistance = new Vector2(2.2f, 1.5f);
        }
    }

    // The high tarn sits at 84.5 m, so it is a separate water surface (not part of the sea quad).
    void BuildAlpineWater()
    {
        var go = new GameObject("Rimefang - glacier tarn");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(WyrdSculpt.AlpineCentre.x, WyrdSculpt.AlpineLevel, WyrdSculpt.AlpineCentre.y);
        go.transform.localScale = new Vector3(WyrdSculpt.AlpineRadiusX * .93f, 1f, WyrdSculpt.AlpineRadiusZ * .93f);
        const int n = 72; var v = new Vector3[n + 1]; var uv = new Vector2[n + 1]; var tr = new int[n * 3];
        v[0] = Vector3.zero; uv[0] = new Vector2(.5f, .5f);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            uv[i + 1] = new Vector2(.5f + Mathf.Sin(a) * .5f, .5f + Mathf.Cos(a) * .5f);
            tr[i * 3] = 0; tr[i * 3 + 1] = (i + 1) % n + 1; tr[i * 3 + 2] = i + 1;
        }
        var m = new Mesh { name = "Glacier tarn surface" }; m.vertices = v; m.uv = uv; m.triangles = tr; m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        AlpineWaterMaterial = waterMaterial != null ? new Material(waterMaterial) : null;
        if (AlpineWaterMaterial != null && AlpineWaterMaterial.shader.name.Contains("NVJOB"))
        {
            AlpineWaterMaterial.name = "Rimefang - cold tarn water";
            AlpineWaterMaterial.SetColor("_AlbedoColor", new Color(.22f,.38f,.43f,1f));
            AlpineWaterMaterial.SetFloat("_AlbedoIntensity", .95f); AlpineWaterMaterial.SetFloat("_Glossiness", .64f); AlpineWaterMaterial.SetFloat("_Metallic", 0f);
            AlpineWaterMaterial.SetFloat("_NormalMap1Strength", .32f); AlpineWaterMaterial.SetFloat("_NormalMap2Strength", .22f);
            AlpineWaterMaterial.SetFloat("_MicrowaveStrength", .07f); AlpineWaterMaterial.SetFloat("_FoamGain", .08f);
            foreach (string tx in new[] { "_AlbedoTex1", "_NormalMap1", "_AlbedoTex2", "_NormalMap2" }) AlpineWaterMaterial.SetTextureScale(tx, new Vector2(4f, 4f));
            mr.sharedMaterial = AlpineWaterMaterial;
            var nvw = go.AddComponent<NVWaterShaders>(); nvw.mirrorOn = false; nvw.depthTextureModeOn = true;
            nvw.rotateSpeed = new Vector2(.06f, .035f); nvw.rotateDistance = new Vector2(1.1f, .8f);
        }
        else if (AlpineWaterMaterial != null)
        {
            AlpineWaterMaterial.name = "Rimefang ice-water"; AlpineWaterMaterial.SetColor("_DeepColor", new Color(.035f,.16f,.21f));
            AlpineWaterMaterial.SetColor("_ShallowColor", new Color(.19f,.40f,.46f)); AlpineWaterMaterial.SetFloat("_NormalStrength", .065f);
            AlpineWaterMaterial.SetFloat("_WaveScale", .075f); mr.sharedMaterial = AlpineWaterMaterial;
        }
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
    }

    void BuildVolcano()
    {
        if (lavaMaterial == null || Data == null) return;
        var root = new GameObject("Cindersoul - live volcano"); root.transform.SetParent(transform, false);
        var lake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        lake.name = "Crater lava lake"; Destroy(lake.GetComponent<Collider>()); lake.transform.SetParent(root.transform, false);
        lake.transform.position = new Vector3(WyrdSculpt.VolcanoCentre.x, WyrdSculpt.LavaY - .46f, WyrdSculpt.VolcanoCentre.y);
        lake.transform.localScale = new Vector3(WyrdSculpt.CraterRadius * 1.54f, .48f, WyrdSculpt.CraterRadius * 1.54f);
        var lr = lake.GetComponent<MeshRenderer>(); lr.sharedMaterial = lavaMaterial; lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
        var glowGo = new GameObject("Crater glow"); glowGo.transform.SetParent(root.transform, false);
        glowGo.transform.position = new Vector3(WyrdSculpt.VolcanoCentre.x, WyrdSculpt.LavaY + 27f, WyrdSculpt.VolcanoCentre.y);
        LavaGlow = glowGo.AddComponent<Light>(); LavaGlow.type = LightType.Point; LavaGlow.color = new Color(1f, .32f, .08f);
        LavaGlow.intensity = 2.8f; LavaGlow.range = 470f; LavaGlow.shadows = LightShadows.None;
        float[] angles = { 142f, 111f, 168f };
        for (int c = 0; c < angles.Length; c++)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var uv = new List<Vector2>();
            int seg = 54; float a0 = angles[c] * Mathf.Deg2Rad;
            for (int s = 0; s <= seg; s++)
            {
                float t = s / (float)seg, r = Mathf.Lerp(WyrdSculpt.CraterRadius * .80f, 735f, t);
                float a = a0 + Mathf.Sin(t * 10.5f + c * 2.1f) * .048f + Mathf.Sin(t * 25f + c) * .014f;
                float x = WyrdSculpt.VolcanoCentre.x + Mathf.Sin(a) * r, z = WyrdSculpt.VolcanoCentre.y + Mathf.Cos(a) * r;
                float y = Data.HeightAt(x, z) + 1.45f;
                if (t < .12f) y = Mathf.Max(y, WyrdSculpt.LavaY + .08f);
                float half = Mathf.Lerp(9.5f, 2.1f, Mathf.Pow(t, .62f)) * (.82f + .22f * Mathf.Sin(t * 38f + c));
                Vector3 tangent = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                Vector3 side = new Vector3(-tangent.z, 0f, tangent.x);
                verts.Add(new Vector3(x - side.x * half, y, z - side.z * half)); verts.Add(new Vector3(x + side.x * half, y, z + side.z * half));
                uv.Add(new Vector2(0f, t * 12f)); uv.Add(new Vector2(1f, t * 12f));
                if (s < seg) { int q = s * 2; tris.Add(q); tris.Add(q + 2); tris.Add(q + 1); tris.Add(q + 1); tris.Add(q + 2); tris.Add(q + 3); }
            }
            var m = new Mesh { name = "Lava outflow " + c }; m.SetVertices(verts); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("Lava outflow " + c); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = lavaMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }
    }

    // ------------------------------------------------------------------ terrain surface
    void UpdateTerrain(int cx, int cz)
    {
        var needed = new HashSet<long>();
        for (int dz = -TerrainRadius; dz <= TerrainRadius; dz++)
            for (int dx = -TerrainRadius; dx <= TerrainRadius; dx++)
            {
                if (dx * dx + dz * dz > (TerrainRadius + .35f) * (TerrainRadius + .35f)) continue;
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= 16 || z >= 16) continue;
                long k = Key(x, z); needed.Add(k);
                if (!chunks.ContainsKey(k)) chunks[k] = BuildChunk(x, z);
            }
        release.Clear(); foreach (var kv in chunks) if (!needed.Contains(kv.Key)) release.Add(kv.Key);
        foreach (var k in release) { Destroy(chunks[k].surface); Destroy(chunks[k].mesh); chunks.Remove(k); }
    }

    Chunk BuildChunk(int cx, int cz)
    {
        int n = ChunkVerts, count = n * n;
        var verts = new Vector3[count]; var cols = new Color[count]; var uv = new Vector2[count]; var uv2 = new Vector4[count]; var uv3 = new Vector4[count];
        float ox = ChunkWorld(cx), oz = ChunkWorld(cz), step = ChunkSize / ChunkQuads;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i; float x = ox + i * step, z = oz + j * step;
                verts[k] = new Vector3(i * step, Data.HeightAt(x, z), j * step);
                int gx = Mathf.Clamp(Mathf.RoundToInt((x + WyrdWorldData.WorldSize * .5f) / WyrdWorldData.Cell), 0, WyrdWorldData.Resolution - 1);
                int gz = Mathf.Clamp(Mathf.RoundToInt((z + WyrdWorldData.WorldSize * .5f) / WyrdWorldData.Cell), 0, WyrdWorldData.Resolution - 1);
                int di = gz * WyrdWorldData.Resolution + gx;
                Color32 t = Data.tint[di]; Color32 layer = Data.layers[di]; int biome = Data.biome[di];
                float snow = layer.b / 255f, wet = layer.g / 255f, heat = layer.a / 255f;
                float frost = snow;
                if (biome == 4) frost = 0f;
                else if (biome == 5) frost = Mathf.Max(.12f, snow);
                // Muted earth pigments: wet moss, pine litter, peat, worn rock and cold embers.
                float nm = Mathf.PerlinNoise(x * .038f + 19.3f, z * .038f + 4.7f);
                float ns = Mathf.PerlinNoise(x * .19f + 3.1f, z * .19f + 7.7f);
                Color soil = Color.black;
                switch (biome)
                {
                    case 0: soil = Color.Lerp(new Color(.205f,.275f,.155f), new Color(.285f,.315f,.205f), nm); break;
                    case 1: soil = Color.Lerp(new Color(.275f,.24f,.165f), new Color(.355f,.30f,.215f), nm); break;
                    case 2: soil = Color.Lerp(new Color(.14f,.205f,.185f), new Color(.225f,.265f,.215f), nm); break;
                    case 3: soil = Color.Lerp(new Color(.53f,.60f,.66f), new Color(.84f,.88f,.90f), snow); break;
                    case 4:
                        {
                            float rip = .5f + .5f * Mathf.Sin(z * .16f + Mathf.Sin(x * .026f) * 2.3f + x * .011f);
                            soil = Color.Lerp(new Color(.61f,.47f,.29f), new Color(.83f,.70f,.46f), nm);
                            soil *= Mathf.Lerp(.88f, 1.07f, rip * .68f + ns * .32f);
                            break;
                        }
                    default: soil = Color.Lerp(new Color(.135f,.115f,.13f), new Color(.305f,.205f,.16f), nm * .76f + ns * .24f); break;
                }
                soil *= Mathf.Lerp(.84f, 1.10f, ns);
                cols[k] = new Color(soil.r, soil.g, soil.b, frost);
                Color glow = Color.black;
                if (biome == 5) glow = new Color(.36f, .065f, .018f) * Mathf.Pow(heat, 2.2f) * Mathf.Max(0f, nm - .45f) * .85f;
                uv[k] = new Vector2(x, z);
                uv2[k] = new Vector4(glow.r, glow.g, glow.b, wet);
                uv3[k] = new Vector4(biome / 5f, Mathf.Clamp01(verts[k].y / 220f), frost, Mathf.Clamp01(wet + snow * .25f));
            }
        var tris = new int[ChunkQuads * ChunkQuads * 6]; int ti = 0;
        for (int j = 0; j < ChunkQuads; j++)
            for (int i = 0; i < ChunkQuads; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b; tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
        var mesh = new Mesh { name = "Terrain " + cx + "," + cz };
        mesh.vertices = verts; mesh.colors = cols; mesh.uv = uv; mesh.SetUVs(1, uv2); mesh.SetUVs(2, uv3); mesh.triangles = tris;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject("Terrain " + cx + "," + cz);
        go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(ox, 0, oz);
        var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh; mr.sharedMaterial = terrainMaterial;
        mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true;
        return new Chunk { surface = go, mesh = mesh };
    }

    // ------------------------------------------------------------------ living landscape
    int Id(string key) { int v; return lookup != null && lookup.TryGetValue(key, out v) ? v : -1; }
    static readonly float[] TreeDensity = { .0074f, .0100f, .0080f, .0046f, .0034f, .0038f };
    static readonly float[] GrassDensity = { 1.12f, .70f, .86f, .26f, .50f, .33f };
    static readonly int[] ViewCount = { 6 };
    const float ClearViewTree = 8.2f;

    void UpdateLife(int cx, int cz)
    {
        var needed = new HashSet<long>();
        for (int dz = -LifeRadius; dz <= LifeRadius; dz++)
            for (int dx = -LifeRadius; dx <= LifeRadius; dx++)
            {
                if (dx * dx + dz * dz > (LifeRadius + .42f) * (LifeRadius + .42f)) continue;
                int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= 16 || z >= 16) continue;
                long k = Key(x, z); needed.Add(k);
                if (!life.ContainsKey(k)) life[k] = Grow(x, z);
            }
        release.Clear(); foreach (var kv in life) if (!needed.Contains(kv.Key)) release.Add(kv.Key);
        foreach (var k in release) life.Remove(k);

        needed.Clear();
        for (int dz = -GrassRadius; dz <= GrassRadius; dz++)
            for (int dx = -GrassRadius; dx <= GrassRadius; dx++)
            {
                if (dx * dx + dz * dz > (GrassRadius + .35f) * (GrassRadius + .35f)) continue;
                int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= 16 || z >= 16) continue;
                long k = Key(x, z); needed.Add(k);
                if (!grassLife.ContainsKey(k)) grassLife[k] = GrowGrass(x, z);
            }
        release.Clear(); foreach (var kv in grassLife) if (!needed.Contains(kv.Key)) release.Add(kv.Key);
        foreach (var k in release) grassLife.Remove(k);
    }

    bool NearView(float x, float z, float radius)
    {
        float rr = radius * radius;
        for (int i = 0; i < 6; i++)
        {
            float dx = x - Data.viewX[i], dz = z - Data.viewZ[i];
            if (dx * dx + dz * dz < rr) return true;
        }
        return false;
    }

    Dictionary<int, List<Matrix4x4>> Grow(int cx, int cz)
    {
        var result = new Dictionary<int, List<Matrix4x4>>();
        float ox = ChunkWorld(cx), oz = ChunkWorld(cz), area = ChunkSize * ChunkSize;
        // Real, authored fir trees. Density follows closed-canopy groves with natural clearings.
        string[][] choices = {
            new[] { "FirB", "FirC", "FirD" }, new[] { "FirA", "FirB", "FirC" }, new[] { "FirB", "FirC", "FirD" },
            new[] { "FirSnowA", "FirSnowB", "FirSnowC" }, new[] { "FirA", "FirC" }, new[] { "FirDeadA", "FirDeadB", "FirC" }
        };
        float[] dens = { .0042f, .0048f, .0034f, .0018f, 0f, .0013f };
        float[] thresholds = { .235f, .245f, .27f, .265f, .33f, .30f };
        for (int biome = 0; biome < 6; biome++)
        {
            var rng = new System.Random(unchecked(Data.seed * 73856093 ^ cx * 19349663 ^ cz * 83492791 ^ (biome + 1) * 15485863));
            string[] keys = choices[biome];
            int[] ids = new int[keys.Length]; int ntypes = 0;
            for (int i = 0; i < keys.Length; i++) { int v = Id(keys[i]); if (v >= 0) ids[ntypes++] = v; }
            if (ntypes == 0) continue;
            int attempts = Mathf.RoundToInt(area * dens[biome]);
            for (int n = 0; n < attempts; n++)
            {
                float x = ox + (float)rng.NextDouble() * ChunkSize, z = oz + (float)rng.NextDouble() * ChunkSize;
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = Mathf.Lerp(.66f, 1.04f, (float)rng.NextDouble());
                float lean = (float)rng.NextDouble();
                int chosen = ids[rng.Next(ntypes)];
                TryTree(biome, x, z, yaw, scale, chosen, thresholds[biome], lean, result);
            }
        }
        return result;
    }

    void TryTree(int biome, float x, float z, float yaw, float scale, int id, float groveThreshold, float lean, Dictionary<int, List<Matrix4x4>> result)
    {
        if (id < 0) return;
        float h = Data.HeightAt(x, z);
        if (h < 3.2f || h > 214f) return;
        if (Data.BiomeAt(x, z) != biome) return;
        float slope = Data.SlopeAt(x, z);
        if (slope > (biome == 3 ? .60f : biome == 5 ? .52f : .43f)) return;
        if (NearView(x, z, ClearViewTree)) return;
        float g = Mathf.PerlinNoise(x * .0063f + biome * 31.17f + 4.3f, z * .0063f + biome * 17.41f + 8.7f) * .68f
                + Mathf.PerlinNoise(x * .021f + biome * 7.7f, z * .021f + biome * 3.9f) * .32f;
        if (g < groveThreshold) return;
        // thin trees on exposed high ridges and keep summit snowfields open
        if (biome == 3 && h > 120f) scale *= .82f;
        Add(result, id, x, h - .055f * scale, z, yaw, scale, Mathf.Lerp(.9f, 1.16f, lean), biome == 3 ? .34f : .18f);
    }

    void TryFeature(string key, int biome, float x, float z, float yaw, float scale, float sink, Dictionary<int, List<Matrix4x4>> result)
    {
        int id = Id(key); if (id < 0) return;
        float h = Data.HeightAt(x, z);
        if (h < 2.5f || h > 220f) return;
        if (Data.BiomeAt(x, z) != biome) return;
        if (Data.SlopeAt(x, z) > (key.StartsWith("Rock") ? .54f : .38f)) return;
        if (NearView(x, z, 5.4f)) return;
        Add(result, id, x, h - sink * scale, z, yaw, scale, Mathf.Lerp(.9f, 1.16f, Hash01(x, z, 7.3f)), key.StartsWith("Rock") ? .72f : .12f);
    }

    void TryShrub(int biome, string key, float x, float z, float yaw, float scale, Dictionary<int, List<Matrix4x4>> result)
    {
        int id = Id(key); if (id < 0) return;
        float h = Data.HeightAt(x, z);
        if (h < 2.6f || h > 152f) return;
        if (Data.BiomeAt(x, z) != biome) return;
        if (Data.SlopeAt(x, z) > .43f) return;
        Add(result, id, x, h - .035f * scale, z, yaw, scale, Mathf.Lerp(.88f, 1.2f, Hash01(x, z, 1.9f)), .85f);
    }

    void Add(Dictionary<int, List<Matrix4x4>> result, int id, float x, float y, float z, float yaw, float scale, float tall, float align)
    {
        if (id < 0) return;
        List<Matrix4x4> list;
        if (!result.TryGetValue(id, out list)) { list = new List<Matrix4x4>(); result[id] = list; }
        Vector3 up = Data.NormalAt(x, z);
        Quaternion tilt = align > 0f ? Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, up, align)) : Quaternion.identity;
        list.Add(Matrix4x4.TRS(new Vector3(x, y, z), tilt * Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale * tall, scale)));
    }

    // ------------------------------------------------------------------ fine grasses
    void AddGrassTemplates(List<Template> list)
    {
        // Native tapered blade rosettes: the root of every blade is authored at local y=0, so the
        // clump grows directly out of the sampled terrain height instead of using coarse cutout cards.
        grassMesh = BuildGrassMesh(14); grassMesh.name = "Wyrd grass clump - hero";
        grassFarMesh = BuildGrassMesh(4); grassFarMesh.name = "Wyrd grass clump - distance";
        grassFarIds = new int[6];
        Color[] roots = { new Color(.055f,.15f,.042f), new Color(.12f,.105f,.035f), new Color(.035f,.115f,.070f), new Color(.13f,.17f,.19f), new Color(.105f,.083f,.032f), new Color(.082f,.036f,.022f) };
        Color[] tips = { new Color(.34f,.58f,.145f), new Color(.64f,.52f,.17f), new Color(.22f,.46f,.30f), new Color(.43f,.50f,.49f), new Color(.60f,.50f,.21f), new Color(.40f,.23f,.095f) };
        Color[] suns = { new Color(.72f,.80f,.46f), new Color(.84f,.72f,.38f), new Color(.46f,.66f,.54f), new Color(.80f,.86f,.94f), new Color(.90f,.78f,.42f), new Color(.82f,.42f,.18f) };
        float[] winds = { .075f,.058f,.05f,.038f,.082f,.035f };
        grassLodMap = new Dictionary<int,int>(6);
        for (int i = 0; i < 6; i++)
        {
            var mat = new Material(Shader.Find("Wyrd/Grass Blades")) { name = "Grass - province " + i };
            mat.enableInstancing = true; mat.SetColor("_RootColor", roots[i]); mat.SetColor("_TipColor", tips[i]); mat.SetColor("_SunTint", suns[i]); mat.SetFloat("_Wind", winds[i]);
            if (lookup != null) lookup["grass" + i] = list.Count;
            list.Add(new Template { key = "grass" + i, castShadows = false, parts = new[] { new Part { mesh = grassMesh, submesh = 0, relative = Matrix4x4.identity, material = mat } } });
            var farMat = new Material(mat) { name = "Grass - province " + i + " distance" };
            farMat.enableInstancing = true;
            int farId = list.Count;
            if (lookup != null) lookup["grassFar" + i] = farId;
            list.Add(new Template { key = "grassFar" + i, castShadows = false, parts = new[] { new Part { mesh = grassFarMesh, submesh = 0, relative = Matrix4x4.identity, material = farMat } } });
            grassFarIds[i] = farId;
        }
        for (int i = 0; i < 6; i++) { int hero = Id("grass" + i); if (hero >= 0) grassLodMap[hero] = grassFarIds[i]; }
    }

    Mesh BuildGrassMesh(int blades)
    {
        var verts = new List<Vector3>(); var cols = new List<Color>(); var uvs = new List<Vector2>(); var tris = new List<int>(); var norms = new List<Vector3>();
        const int segs = 2;
        for (int b = 0; b < blades; b++)
        {
            float a = b * 2.399963f + .38f;
            float radius = .025f + .34f * ((b * 3) % 7) / 6f;
            Vector3 root = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            float da = a + .47f * Mathf.Sin(b * 2.04f + .6f);
            Vector3 dir = new Vector3(Mathf.Cos(da), 0f, Mathf.Sin(da));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            float height = .27f + .53f * ((b * 5) % 7) / 6f;
            float width = .021f + .024f * ((b * 4) % 5) / 4f;
            float bend = .14f + .32f * ((b * 6) % 4) / 3f;
            float bright = .36f + .56f * ((b * 4) % 7) / 6f;
            int bbase = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float t = s / (float)segs;
                Vector3 c = root + dir * (bend * t * t + .027f * t); c.y = height * t;
                float w = width * (1f - .92f * t);
                verts.Add(c - side * w); verts.Add(c + side * w);
                norms.Add(Vector3.up); norms.Add(Vector3.up);
                var c0 = new Color(bright, bright, bright, 1f); cols.Add(c0); cols.Add(c0);
                uvs.Add(new Vector2(0f, t)); uvs.Add(new Vector2(1f, t));
            }
            for (int s = 0; s < segs; s++)
            {
                int a0 = bbase + s * 2, b0 = a0 + 1, c0 = a0 + 2, d0 = a0 + 3;
                tris.Add(a0); tris.Add(b0); tris.Add(c0); tris.Add(c0); tris.Add(b0); tris.Add(d0);
            }
        }
        var m = new Mesh();
        m.SetVertices(verts); m.SetNormals(norms); m.SetColors(cols); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateBounds();
        return m;
    }

    Dictionary<int, List<Matrix4x4>> GrowGrass(int cx, int cz)
    {
        var result = new Dictionary<int, List<Matrix4x4>>();
        if (grassIds == null) return result;
        float ox = ChunkWorld(cx), oz = ChunkWorld(cz), area = ChunkSize * ChunkSize;
        for (int biome = 0; biome < 6; biome++)
        {
            var ids = grassIds[biome]; if (ids == null || ids.Count == 0) continue;
            var rng = new System.Random(unchecked(Data.seed * 83492791 ^ cx * 73856093 ^ cz * 19349663 ^ (biome + 7) * 32452843));
            int attempts = Mathf.RoundToInt(area * GrassDensity[biome]);
            for (int n = 0; n < attempts; n++)
            {
                float x = ox + (float)rng.NextDouble() * ChunkSize, z = oz + (float)rng.NextDouble() * ChunkSize;
                float yaw = (float)rng.NextDouble() * 360f, sc = Mathf.Lerp(.42f, .76f, (float)rng.NextDouble());
                float tall = Mathf.Lerp(.82f, 1.22f, (float)rng.NextDouble());
                // Each reach gets its own stature spectrum: tall wet meadow, waist-high reeds,
                // wind-cropped tundra, low desert scrub and sparse scorched survivors.
                if (biome == 0) { sc = Mathf.Lerp(.30f, .98f, (float)rng.NextDouble()); tall = Mathf.Lerp(.76f, 1.43f, (float)rng.NextDouble()); }
                else if (biome == 1) { sc = Mathf.Lerp(.32f, .88f, (float)rng.NextDouble()); tall = Mathf.Lerp(.82f, 1.3f, (float)rng.NextDouble()); }
                else if (biome == 2) { sc = Mathf.Lerp(.46f, 1.32f, (float)rng.NextDouble()); tall = Mathf.Lerp(.95f, 1.66f, (float)rng.NextDouble()); }
                else if (biome == 3) { sc = Mathf.Lerp(.20f, .56f, (float)rng.NextDouble()); tall = Mathf.Lerp(.76f, 1.14f, (float)rng.NextDouble()); }
                else if (biome == 4) { sc = Mathf.Lerp(.25f, .74f, (float)rng.NextDouble()); tall = Mathf.Lerp(.78f, 1.34f, (float)rng.NextDouble()); }
                else if (biome == 5) { sc = Mathf.Lerp(.24f, .68f, (float)rng.NextDouble()); tall = Mathf.Lerp(.76f, 1.3f, (float)rng.NextDouble()); }
                float h = Data.HeightAt(x, z);
                if (h < 2.4f || h > 178f) continue;
                if (Data.BiomeAt(x, z) != biome) continue;
                if (Data.SlopeAt(x, z) > .46f) continue;
                if (NearView(x, z, .55f)) continue;
                float patch = Mathf.PerlinNoise(x * .19f + biome * 13.7f + 2.8f, z * .19f + biome * 6.3f + 9.4f);
                if (patch < .075f) continue;
                if (biome == 3 && h > 102f && Hash01(x, z, 3.1f) > .22f) continue;
                if (biome == 4 && h > 108f && Hash01(x, z, 4.4f) > .60f) continue;
                int id = ids[rng.Next(ids.Count)];
                if (biome == 2 && (n & 3) != 0 && ids.Count > 2) id = ids[2 + rng.Next(Mathf.Min(2, ids.Count - 2))]; // reeds dominate the bog
                List<Matrix4x4> list;
                if (!result.TryGetValue(id, out list)) { list = new List<Matrix4x4>(); result[id] = list; }
                Vector3 up = Data.NormalAt(x, z);
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, up, .72f));
                list.Add(Matrix4x4.TRS(new Vector3(x, h - .018f, z), tilt * Quaternion.Euler(0f, yaw, 0f), new Vector3(sc, sc * tall, sc)));
            }
        }
        return result;
    }

    // ------------------------------------------------------------------ instanced rendering
    void LateUpdate()
    {
        if (Data == null) return;
        Refresh(false);
        if (realmBlend < 1f)
        {
            realmBlend = Mathf.Min(1f, realmBlend + Time.unscaledDeltaTime / 1.35f);
            BlendRealm(Mathf.SmoothStep(0f, 1f, realmBlend));
        }
        if (skyMaterial != null && RenderSettings.skybox != skyMaterial) RenderSettings.skybox = skyMaterial;
        DrawEverything();
    }

    void DrawEverything()
    {
        if (templates == null) return;
        for (int i = 0; i < templates.Length; i++) { templates[i].batchCount = 0; templates[i].frameCount = 0; }
        VisibleInstances = 0;
        visibleGrassMinY = 999f; visibleGrassMaxY = -999f;
        // DrawMeshInstanced has no per-instance culling: every matrix in a batch is rasterised.
        // Cull here by walking range and view cone, so the CPU only submits what the traveller can see.
        Accumulate(life, 560f * 560f, false);
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wyrdNoGrass") < 0) Accumulate(grassLife, 27f * 27f, true);
        for (int i = 0; i < templates.Length; i++) Flush(templates[i]);
    }

    void Accumulate(Dictionary<long, Dictionary<int, List<Matrix4x4>>> source, float maxDistSq, bool forwardOnly)
    {
        Vector3 cp = TravellerCamera != null ? TravellerCamera.transform.position : fallbackCam;
        Vector3 fwd = TravellerCamera != null ? TravellerCamera.transform.forward : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < .0001f) fwd = Vector3.forward; else fwd.Normalize();
        foreach (var kv in source)
            foreach (var pair in kv.Value)
            {
                if (pair.Key < 0 || pair.Key >= templates.Length) continue;
                var list = pair.Value;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    float dx = m.m03 - cp.x, dz = m.m23 - cp.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 > maxDistSq) continue;
                    if (forwardOnly && dx * fwd.x + dz * fwd.z < Mathf.Abs(dx * fwd.z - dz * fwd.x) * 1.15f - 2f) continue;
                    if (forwardOnly) { float my = m.m13; if (my < visibleGrassMinY) visibleGrassMinY = my; if (my > visibleGrassMaxY) visibleGrassMaxY = my; }
                    int targetId = pair.Key;
                    if (forwardOnly && d2 > 100f && grassLodMap != null) { int lo; if (grassLodMap.TryGetValue(pair.Key, out lo)) targetId = lo; }
                    var tt = templates[targetId];
                    tt.batch[tt.batchCount++] = m;
                    if (tt.batchCount == DrawBatch) Flush(tt);
                }
            }
    }

    void Flush(Template t)
    {
        if (t.batchCount == 0) return;
        t.frameCount += t.batchCount;
        var shadow = t.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        for (int p = 0; p < t.parts.Length; p++)
        {
            var part = t.parts[p];
            if (!t.instanced)
            {
                for (int i = 0; i < t.batchCount; i++)
                {
                    Matrix4x4 m = t.batch[i] * part.relative;
                    Graphics.DrawMesh(part.mesh, m, part.material, 0, null, part.submesh, null, t.castShadows, true, false);
                }
                continue;
            }
            if (part.relative.isIdentity) Graphics.DrawMeshInstanced(part.mesh, part.submesh, part.material, t.batch, t.batchCount, null, shadow, true, 0, null, LightProbeUsage.Off, null);
            else
            {
                for (int i = 0; i < t.batchCount; i++) t.transformed[i] = t.batch[i] * part.relative;
                Graphics.DrawMeshInstanced(part.mesh, part.submesh, part.material, t.transformed, t.batchCount, null, shadow, true, 0, null, LightProbeUsage.Off, null);
            }
        }
        VisibleInstances += t.batchCount;
        t.batchCount = 0;
    }

    public bool IsBlocked(float x, float z, float bodyRadius) { return false; }

    public string Diagnostics()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Wyrdlands painted landscape seed=" + Data.seed + " templates=" + templates.Length + " chunks=" + chunks.Count + " lifechunks=" + life.Count + " grasschunks=" + grassLife.Count + " instances=" + VisibleInstances);
        sb.AppendLine("  grass root elevation range=" + visibleGrassMinY.ToString("0.00") + " .. " + visibleGrassMaxY.ToString("0.00") + " cameraY=" + (TravellerCamera != null ? TravellerCamera.transform.position.y : 0f).ToString("0.00"));
        var seaProbe = GameObject.Find("Tideglass - endless shallows");
        if (seaProbe != null) sb.AppendLine("  sea world position=" + seaProbe.transform.position.ToString("0.000") + " lossyScale=" + seaProbe.transform.lossyScale.ToString("0.000"));
        sb.AppendLine("  camera world position=" + (TravellerCamera != null ? TravellerCamera.transform.position.ToString("0.00") : "none"));
        sb.AppendLine("  world root position=" + transform.position.ToString("0.00") + " lossyScale=" + transform.lossyScale.ToString("0.00"));
        foreach (var t in templates) sb.AppendLine("  " + t.key + ": parts=" + t.parts.Length + " castsShadows=" + t.castShadows + " count=" + t.frameCount);
        return sb.ToString();
    }
}
