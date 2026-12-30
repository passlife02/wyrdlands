using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Plants real Unity asset meshes across the authored continent: forests, groves, crystal fields and living ruins.</summary>
public static class WyrdPopulate
{
    const string ForestAssets = "Assets/Lowpoly_forest_ruins/";
    const string StylizedAssets = "Assets/Stylized Nature Pack/Nature/Trees/Models/";
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Transform parent;
    static Vector3[] cameraPositions;

    public static void PopulateAll(Transform world, Vector3[] views, Vector3[] targets)
    {
        cache.Clear();
        cameraPositions = views;
        var root = new GameObject("Life & Relics"); root.transform.SetParent(world, false);
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++)
        {
            var zone = new GameObject(i.ToString("00") + " - " + WyrdCatalog.Biomes[i].english); zone.transform.SetParent(root.transform, false);
            parent = zone.transform;
            Zone(i);
        }
        // a sacred grove crowns the central high sanctuary
        parent = new GameObject("Sanctuary - The First Hearth").transform; parent.SetParent(root.transform, false);
        hub();
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ palette
    static Material Source(string rel) { var m = AssetDatabase.LoadAssetAtPath<Material>(rel); if (m == null) Debug.LogWarning("WYRD_MAT_MISSING " + rel); return m; }
    static Material Variant(string key, Material src, Color tint, Color? emission = null)
    {
        Material m;
        if (cache.TryGetValue(key, out m) && m != null) return m;
        if (src == null) return null;
        bool painted = src.shader.name.Contains("Tree Creator Leaves");
        if (painted)
        {
            // Re-ink only the leaf pixels of the atlas; the trunk keeps its original hand-painted bark.
            m = new Material(Shader.Find("Wyrd/Tree Painted")) { name = "Wyrd - " + key };
            m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
            m.SetColor("_Tint", tint);
            // The stylized pack uses a dedicated leaf sub-material; its atlas contains leaves only.
            m.SetFloat("_PaintAll", src.shader.name.Contains("Optimized") ? 1f : 0f);
            m.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? Mathf.Max(.015f, src.GetFloat("_Cutoff")) : .28f);
            if (emission.HasValue) m.SetColor("_Emission", emission.Value);
        }
        else
        {
            m = new Material(src); m.name = "Wyrd - " + key;
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
        string p = WyrdWorldBuilder.GenDir + "/Pig - " + key + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(p) != null) AssetDatabase.DeleteAsset(p);
        AssetDatabase.CreateAsset(m, p); cache[key] = m; return m;
    }

    static GameObject Clean(GameObject go)
    {
        if (go == null) return null;
        foreach (var c in go.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            if (c is MonoBehaviour || c is Collider || c is Rigidbody || c is Animator || c is Animation || c is WindZone) UnityEngine.Object.DestroyImmediate(c);
        }
        return go;
    }

    static GameObject Forest(string name, float x, float z, float h, float yaw, float scale, Material force = null, float aspect = 1f)
    {
        string path = ForestAssets + (name.StartsWith("Crystals_") ? "Prefabs/" : "Prefabs/") + name + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("WYRD_PREFAB_MISSING " + path); return null; }
        var go = UnityEngine.Object.Instantiate(prefab, new Vector3(x, h - .07f, z), Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = new Vector3(scale, scale * aspect, scale);
        if (force != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var arr = r.sharedMaterials; for (int i = 0; i < arr.Length; i++) arr[i] = force; r.sharedMaterials = arr; }
        go.name = name; Clean(go); go.transform.SetParent(parent, true); return go;
    }

    static GameObject Sty(string name, float x, float z, float h, float yaw, float scale, Color? leafTint = null, Color? leafEmission = null, float aspect = 1f)
    {
        string path = StylizedAssets + name + ".prefab"; var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("WYRD_PREFAB_MISSING " + path); return null; }
        var go = UnityEngine.Object.Instantiate(prefab, new Vector3(x, h - .08f, z), Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = new Vector3(scale, scale * aspect, scale);
        if (leafTint.HasValue)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    var m = arr[i]; if (m == null) continue; string ln = m.name.ToLowerInvariant();
                    if (ln.Contains("leaf") || ln.Contains("leaves") || ln.Contains("frond"))
                    {
                        string key = "Leaf " + m.name + " " + Mathf.RoundToInt(leafTint.Value.r * 100) + "_" + Mathf.RoundToInt(leafTint.Value.g * 100) + "_" + Mathf.RoundToInt(leafTint.Value.b * 100);
                        arr[i] = Variant(key, m, leafTint.Value, leafEmission);
                    }
                }
                r.sharedMaterials = arr;
            }
        }
        go.name = name; Clean(go); go.transform.SetParent(parent, true); return go;
    }

    static GameObject Raw(string name, float x, float z, float h, float yaw, Vector3 scale, Material mat, string summerName = null)
    {
        string path = ForestAssets + "Models/" + name + ".FBX"; var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("WYRD_MODEL_MISSING " + path); return null; }
        var go = UnityEngine.Object.Instantiate(prefab, new Vector3(x, h - .18f, z), Quaternion.Euler(0, yaw, 0)); go.transform.localScale = scale;
        if (mat == null && summerName != null) mat = Source(ForestAssets + "Materials/Summer/" + summerName + ".mat");
        if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var arr = r.sharedMaterials; for (int i = 0; i < arr.Length; i++) arr[i] = mat; r.sharedMaterials = arr; }
        go.name = name; Clean(go); go.transform.SetParent(parent, true); return go;
    }

    static float R(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    static int Nearest(float x, float z)
    {
        int b = 0; float bv = float.MaxValue;
        for (int i = 0; i < WyrdTerrainMath.Centers.Length; i++)
        {
            float dx = x - WyrdTerrainMath.Centers[i].x, dz = z - WyrdTerrainMath.Centers[i].y;
            float d = Mathf.Sqrt(dx * dx + dz * dz) / WyrdTerrainMath.Radii[i];
            if (d < bv) { bv = d; b = i; }
        }
        return b;
    }

    static void Place(int id, int count, float rmax, float minH, float maxSlope, float camClear, System.Random rng, Action<float, float, float> action)
    {
        Vector2 c = WyrdTerrainMath.Centers[id]; int placed = 0, tries = 0, cap = count * 80 + 100;
        while (placed < count && tries++ < cap)
        {
            double a = rng.NextDouble() * Mathf.PI * 2.0; float rr = Mathf.Sqrt((float)rng.NextDouble()) * rmax;
            float x = c.x + Mathf.Cos((float)a) * rr, z = c.y + Mathf.Sin((float)a) * rr;
            if (Mathf.Abs(x) > 335f || Mathf.Abs(z) > 335f) continue;
            if (x * x + z * z < 76f * 76f) continue;
            if (Nearest(x, z) != id) continue;
            float h = WyrdTerrainMath.Height(x, z); if (h < minH) continue;
            if (WyrdTerrainMath.Slope(x, z) > maxSlope) continue;
            bool nearCam = false; for (int k = 0; k < cameraPositions.Length; k++) { float dx = x - cameraPositions[k].x, dz = z - cameraPositions[k].z; if (dx * dx + dz * dz < camClear * camClear) { nearCam = true; break; } }
            if (nearCam) continue;
            action(x, z, h); placed++;
        }
        if (placed < count) Debug.LogWarning("WYRD_SCATTER_SHORT id=" + id + " requested=" + count + " placed=" + placed);
    }

    static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

    // ------------------------------------------------------------------ the twelve reaches
    static void Zone(int id)
    {
        var rng = new System.Random(1703 + id * 331);
        float G(float a, float b) { return R(rng, a, b); }
        Color gold = C(1.06f, .82f, .24f), copper = C(1.02f, .48f, .22f), lime = C(.55f, .96f, .45f);
        Color blush = C(1.0f, .68f, .82f), pink = C(1.0f, .50f, .72f), emerald = C(.46f, 1.02f, .65f), teal = C(.45f, .94f, .82f);
        Color dusk = C(.50f, .64f, .98f), violet = C(.82f, .55f, 1.0f), amber = C(1.02f, .76f, .36f), ash = C(.46f, .30f, .28f), rust = C(.82f, .38f, .25f);
        Material rookWood = Source(ForestAssets + "Materials/Summer/Tree_pref_1.mat");
        Material pineWood = Source(ForestAssets + "Materials/Summer/Pine_tree2.mat");
        Material crystalSrc = Source(ForestAssets + "Materials/Summer/Crystals.mat");
        Material rockA = Source(ForestAssets + "Materials/Summer/Rocks_1_2.mat"), rockB = Source(ForestAssets + "Materials/Summer/Rocks_3_4.mat"), logMat = Source(ForestAssets + "Materials/Summer/Log_stump_mushrooms.mat");
        Material crystalAqua = Variant("Crystal Aqua", crystalSrc, C(.62f, 1.15f, 1.12f), new Color(.05f, 1.05f, .92f) * 1.75f);
        Material crystalAmber = Variant("Crystal Amber", crystalSrc, C(1.35f, .92f, .48f), new Color(1.2f, .56f, .10f) * 1.65f);
        Material crystalPink = Variant("Crystal Rose", crystalSrc, C(1.45f, .82f, 1.25f), new Color(1.35f, .26f, .88f) * 1.55f);
        Material crystalViolet = Variant("Crystal Amethyst", crystalSrc, C(1.12f, .72f, 1.45f), new Color(.84f, .26f, 1.35f) * 1.85f);
        Material crystalMagenta = Variant("Crystal Peony", crystalSrc, C(1.4f, .68f, 1.2f), new Color(1.38f, .22f, .95f) * 1.9f);
        Material crystalCyan = Variant("Crystal Cyan", crystalSrc, C(.55f, 1.15f, 1.25f), new Color(.10f, 1.15f, 1.25f) * 1.85f);
        Material crystalIce = Variant("Crystal Ice", crystalSrc, C(.78f, 1.05f, 1.32f), new Color(.28f, .80f, 1.30f) * 1.8f);
        Material crystalEmber = Variant("Crystal Ember", crystalSrc, C(1.35f, .84f, .55f), new Color(1.45f, .39f, .08f) * 2.05f);
        Material shroomWarm = Variant("Mooncap Vermilion", logMat, Color.white, new Color(.42f, .115f, .075f));
        Material rockPurple = Variant("Stone Amethyst", rockB, C(.72f, .55f, .92f));
        Material rockBlue = Variant("Stone Moonblue", rockA, C(.49f, .63f, .88f));
        Material rockDark = Variant("Stone Obsidian", rockB, C(.34f, .26f, .25f));
        Material rockWarm = Variant("Stone Desert Sand", rockA, C(1.18f, .94f, .72f));
        Material rockCoral = Variant("Stone Vermilion", rockB, C(1.13f, .68f, .55f));
        Material rockMoss = Variant("Stone Moss", rockB, C(.68f, .88f, .62f));
        Material rockFrost = Variant("Stone Rime", rockA, C(.67f, .84f, .98f));
        Material logChar = Variant("Charred Bark", logMat, C(.35f, .25f, .23f));

        switch (id)
        {
            case 0: // JADEVEIL DOWNS — airy deciduous meadows and clear streams of blossom-quartz
                Place(id, 58, 104, .9f, .36f, 10f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.1f, 3.2f), null, G(.9f, 1.18f)));
                Place(id, 24, 104, .9f, .32f, 10f, rng, (x, z, h) => Forest("Tree_1", x, z, h, R(rng, 0, 360), G(1.9f, 2.8f), Variant("Jade dewleaf", rookWood, C(.82f, 1.32f, .66f))));
                Place(id, 35, 108, .9f, .46f, 10f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.35f, 3.35f), null, G(.88f, 1.2f)));
                Place(id, 14, 94, 1.1f, .5f, 3f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.4f, 3.1f), crystalAqua));
                Place(id, 16, 96, 1.0f, .5f, 2.5f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 2.8f), logMat));
                Place(id, 25, 110, .8f, 1.3f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.2f, 2.9f), null, "Rocks_1_2"));
                Place(id, 1, 55, 2f, .3f, 12f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.0f, 1.18f), null, "Ruined_tower"));
                Place(id, 4, 80, 1.1f, .4f, 6f, rng, (x, z, h) => Raw("Pillar_ruined_" + rng.Next(1, 3), x, z, h, G(0, 360), Vector3.one * G(1.4f, 2.2f), null, "Pillars, arch"));
                for (int k = 0; k < 8; k++) { float x, z, h; TryNear(id, 20f + k * 3.1f, rng, out x, out z, out h, .9f); if (!float.IsNaN(x)) Raw("Lamppost", x, z, h, R(rng, 0, 360), Vector3.one * 1.45f, null, "Lampposts"); }
                break;

            case 1: // AURELIAN GOLDWOOD — amber leaves raining over mossy arches
                Place(id, 46, 108, 1.0f, .36f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.25f, 3.35f), Variant("Aurelian gold", rookWood, gold), G(.85f, 1.2f)));
                Place(id, 25, 106, 1.0f, .4f, 8f, rng, (x, z, h) => Forest("Tree_1", x, z, h, R(rng, 0, 360), G(2.0f, 3.0f), Variant("Aurelian copper", rookWood, copper), G(.9f, 1.15f)));
                Place(id, 18, 108, 1.0f, .45f, 9f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.2f, 3.25f), null, G(.9f, 1.23f)));
                Place(id, 28, 100, 1.0f, .5f, 2.5f, rng, (x, z, h) => Sty(rng.Next(2) == 0 ? "Bush_1" : "Bush_2", x, z, h, R(rng, 0, 360), G(.6f, .95f), gold));
                Place(id, 28, 100, 1.0f, .55f, 3f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.2f, 3.0f), crystalAmber));
                Place(id, 24, 108, .8f, 1.2f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.5f, 3.4f), rockMoss, null));
                Place(id, 2, 72, 1.2f, .35f, 10f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.1f, 1.35f), null, "Ruined_tower"));
                Place(id, 6, 88, 1.1f, .4f, 4f, rng, (x, z, h) => Raw("Arch", x, z, h, G(0, 360), Vector3.one * G(1.7f, 2.5f), null, "Pillars, arch"));
                Place(id, 10, 92, 1.1f, .45f, 4f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Pillar" : "Pillar_ruined_1", x, z, h, G(0, 360), Vector3.one * G(1.5f, 2.4f), null, "Pillars, arch"));
                Place(id, 8, 88, 1.0f, .45f, 3f, rng, (x, z, h) => Raw("Lamppost", x, z, h, G(0, 360), Vector3.one * 1.65f, null, "Lampposts"));
                Place(id, 14, 100, 1.0f, .7f, 2.8f, rng, (x, z, h) => Raw("Log", x, z, h, G(0, 360), Vector3.one * G(1.3f, 2.4f), logMat));
                Place(id, 15, 98, 1.0f, .5f, 2.4f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, G(0, 360), Vector3.one * G(1.5f, 3.3f), logMat));
                break;

            case 2: // SAKURANE VALE — rose-coloured canopy and luminous petals made of quartz
                Place(id, 44, 108, .95f, .37f, 8f, rng, (x, z, h) => Sty("Tree_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.53f, .86f), rng.Next(3) == 0 ? (Color?)pink : (Color?)blush));
                Place(id, 32, 104, 1.0f, .38f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.0f, 3.0f), Variant(rng.Next(2) == 0 ? "Sakurane petal" : "Sakurane blush", rookWood, rng.Next(2) == 0 ? pink : blush), G(.82f, 1.12f)));
                Place(id, 16, 105, 1.0f, .45f, 9f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.15f, 3.05f), null, G(.86f, 1.13f)));
                Place(id, 26, 98, 1.05f, .55f, 2.5f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.6f, 1.05f), blush));
                Place(id, 20, 98, 1.0f, .55f, 2.8f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.3f, 2.9f), crystalPink));
                Place(id, 19, 108, .9f, 1.2f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 2.8f), null, "Rocks_1_2"));
                Place(id, 5, 82, 1.1f, .45f, 4f, rng, (x, z, h) => Raw("Pillar_ruined_" + rng.Next(1, 3), x, z, h, G(0, 360), Vector3.one * G(1.3f, 2.1f), null, "Pillars, arch"));
                Place(id, 3, 80, 1.1f, .4f, 5f, rng, (x, z, h) => Raw("Arch", x, z, h, G(0, 360), Vector3.one * G(1.5f, 2.1f), null, "Pillars, arch"));
                Place(id, 8, 90, 1.0f, .45f, 2.5f, rng, (x, z, h) => Raw("Lamppost", x, z, h, G(0, 360), Vector3.one * G(1.25f, 1.7f), null, "Lampposts"));
                Place(id, 12, 95, 1.0f, .55f, 2.3f, rng, (x, z, h) => Raw("Mushroom_" + rng.Next(2, 4), x, z, h, G(0, 360), Vector3.one * G(1.4f, 2.8f), logMat));
                break;

            case 3: // SUNSCAR ERG — honey dunes, wind-worn watchtowers and sunstone
                Place(id, 29, 104, 1.05f, .42f, 9f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.05f, 3.0f), Variant("Sunscar acacia", rookWood, amber), G(.8f, 1.08f)));
                Place(id, 12, 100, 1.05f, .42f, 8f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(2, 4), x, z, h, R(rng, 0, 360), G(.38f, .58f), copper));
                Place(id, 52, 110, .9f, 1.45f, 2.6f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(2.0f, 5.2f), rockWarm, null));
                Place(id, 16, 106, 1.0f, .65f, 2.4f, rng, (x, z, h) => Raw("Stump", x, z, h, G(0, 360), Vector3.one * G(1.5f, 3.2f), null, "Log_stump_mushrooms"));
                Place(id, 15, 105, 1.1f, .6f, 3f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.1f, 2.7f), crystalAmber));
                Place(id, 2, 70, 1.2f, .42f, 12f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.15f, 1.4f), null, "Ruined_tower"));
                Place(id, 8, 85, 1.1f, .48f, 4.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Arch" : "Pillar_ruined_1", x, z, h, G(0, 360), Vector3.one * G(1.6f, 2.4f), null, "Pillars, arch"));
                Place(id, 8, 94, 1.0f, .7f, 2.4f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, G(0, 360), Vector3.one * G(1.6f, 3f), logMat));
                break;

            case 4: // TIDEGLASS ATOLLS — coral gardens, saltwind evergreens and offshore candle-quartz
                Place(id, 58, 105, 1.15f, .38f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.1f, 3.15f), Variant("Tideglass emerald", rookWood, emerald), G(.84f, 1.18f)));
                Place(id, 25, 104, 1.15f, .36f, 9f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(1.9f, 2.8f), Variant("Tideglass aqua leaf", rookWood, teal)));
                Place(id, 22, 105, 1.2f, .42f, 8f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(1.9f, 2.85f), null, G(.88f, 1.16f)));
                Place(id, 16, 102, 1.25f, .43f, 7f, rng, (x, z, h) => Sty("Tree_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.42f, .62f), pink));
                Place(id, 22, 103, 1.2f, .55f, 2.3f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.55f, .88f), emerald));
                Place(id, 38, 104, 1.0f, .55f, 2.3f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.0f, 2.85f), rng.Next(3) == 0 ? crystalPink : crystalAqua));
                Place(id, 30, 108, .95f, 1.2f, 2.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 3.4f), rockWarm, null));
                Place(id, 10, 90, 1.05f, .5f, 3.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Pillar_ruined_1" : "Pillar_ruined_2", x, z, h, R(rng, 0, 360), Vector3.one * G(1.4f, 2.3f), null, "Pillars, arch"));
                Place(id, 3, 74, 1.2f, .45f, 7f, rng, (x, z, h) => Raw("Arch", x, z, h, R(rng, 0, 360), Vector3.one * G(1.6f, 2.2f), null, "Pillars, arch"));
                Place(id, 15, 100, 1.1f, .55f, 2.4f, rng, (x, z, h) => Raw("Mushroom_" + rng.Next(2, 4), x, z, h, R(rng, 0, 360), Vector3.one * G(1.5f, 3f), logMat));
                break;

            case 5: // GLOAMFEN MIRE — blue-hour bog, old spires and bobbing red lantern caps
                Place(id, 42, 106, .95f, .34f, 7.5f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.52f, .83f), teal));
                Place(id, 28, 107, .95f, .35f, 7.5f, rng, (x, z, h) => Sty("Tree_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.48f, .76f), dusk));
                Place(id, 38, 106, .95f, .45f, 8f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.1f, 3.25f), Variant("Gloamfen midnight needles", pineWood, C(.40f, .74f, .80f)), G(.85f, 1.25f)));
                Place(id, 34, 99, 1.05f, .55f, 2.3f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.64f, 1.05f), teal));
                Place(id, 50, 104, 1.05f, .7f, 2.1f, rng, (x, z, h) => Raw("Mushroom_" + rng.Next(1, 5), x, z, h, R(rng, 0, 360), Vector3.one * G(1.5f, rng.Next(4) == 0 ? 5.2f : 3.2f), logMat));
                Place(id, 32, 103, 1.0f, .55f, 2.1f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.85f, 2.3f), crystalAqua));
                Place(id, 34, 108, .9f, 1.18f, 2.4f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.25f, 2.9f), rockMoss, null));
                Place(id, 2, 67, 1.25f, .4f, 9f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.0f, 1.3f), rockMoss, null));
                Place(id, 5, 86, 1.15f, .46f, 4f, rng, (x, z, h) => Raw("Arch", x, z, h, G(0, 360), Vector3.one * G(1.55f, 2.25f), rockMoss, null));
                Place(id, 12, 94, 1.1f, .48f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Pillar_ruined_1" : "Pillar_ruined_2", x, z, h, G(0, 360), Vector3.one * G(1.3f, 2.3f), rockMoss, null));
                Place(id, 16, 96, 1.0f, .65f, 2.3f, rng, (x, z, h) => Raw("Log", x, z, h, G(0, 360), Vector3.one * G(1.2f, 2.2f), logMat));
                break;

            case 6: // FROSTFANG PEAKS — hoarfrost evergreens, blue ice quartz and snowblind ridges
                Place(id, 56, 113, 3.0f, .55f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Pine_tree_snowy" : "Pine_tree", x, z, h, R(rng, 0, 360), G(2.6f, 3.8f), null, G(.88f, 1.24f)));
                Place(id, 30, 110, 2.8f, .52f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1_snowy" : "Tree_2_snowy", x, z, h, R(rng, 0, 360), G(1.9f, 2.85f), null, G(.86f, 1.16f)));
                Place(id, 22, 111, 3.4f, .46f, 8f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.48f, .74f), null, null, G(.92f, 1.18f)));
                Place(id, 33, 108, 1.5f, .62f, 2.5f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.25f, 3.4f), rng.Next(3) == 0 ? crystalAqua : crystalIce));
                Place(id, 40, 112, 2.2f, 1.35f, 2.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.7f, 4.3f), rockFrost, null));
                Place(id, 12, 108, 2.5f, .55f, 2.5f, rng, (x, z, h) => Raw("Log", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 2.4f), null, "Log_stump_mushrooms"));
                Place(id, 1, 65, 3.0f, .48f, 10f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.15f, 1.4f), rockFrost, null));
                Place(id, 4, 90, 2.6f, .5f, 5f, rng, (x, z, h) => Raw("Arch", x, z, h, G(0, 360), Vector3.one * G(1.5f, 2.1f), rockFrost, null));
                Place(id, 8, 92, 2.2f, .55f, 3f, rng, (x, z, h) => Raw("Pillar_ruined_" + rng.Next(1, 3), x, z, h, G(0, 360), Vector3.one * G(1.3f, 2.1f), rockFrost, null));
                break;

            case 7: // PRISMERE STEPPE — singing crystal spires and twilight conifers
                Place(id, 60, 108, 1.1f, .54f, 2.4f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.25f, rng.Next(4) == 0 ? 5.0f : 3.2f), rng.Next(3) == 0 ? crystalViolet : rng.Next(2) == 0 ? crystalMagenta : crystalCyan));
                Place(id, 30, 108, 1.2f, .6f, 2.5f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.65f, 1.6f), rng.Next(2) == 0 ? crystalIce : crystalMagenta));
                Place(id, 36, 108, 1.0f, .46f, 8f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.4f, .68f), dusk));
                Place(id, 18, 106, 1.0f, .55f, 7f, rng, (x, z, h) => Sty("Tree_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.4f, .61f), violet));
                Place(id, 16, 102, 1.0f, .55f, 2.4f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.55f, .92f), violet));
                Place(id, 38, 110, 1.0f, 1.35f, 2.6f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.8f, 4.8f), rockPurple, null));
                Place(id, 12, 95, 1.1f, .6f, 2.3f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 3.1f), logMat));
                break;

            case 8: // MYCELIA HOLLOW — colossal vermilion mooncaps over teal bioluminescence
                Place(id, 34, 108, 1.1f, .36f, 7.5f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.53f, .88f), violet));
                Place(id, 22, 106, 1.1f, .38f, 7.5f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.1f, 3.1f), Variant("Mycelia violet crown", rookWood, violet), G(.83f, 1.17f)));
                Place(id, 34, 107, 1.05f, .56f, 2.3f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, R(rng, 0, 360), new Vector3(R(rng, 8f, 15f), R(rng, 8f, 17f), R(rng, 8f, 15f)), shroomWarm));
                Place(id, 74, 106, 1.05f, .62f, 2.1f, rng, (x, z, h) => Raw("Mushroom_" + rng.Next(1, 5), x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, rng.Next(4) == 0 ? 6.5f : 3.6f), logMat));
                Place(id, 58, 107, 1.05f, .58f, 2.1f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.9f, rng.Next(4) == 0 ? 4f : 2.8f), rng.Next(3) == 0 ? crystalMagenta : rng.Next(2) == 0 ? crystalCyan : crystalAqua));
                Place(id, 30, 108, 1.0f, 1.2f, 2.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 3.6f), rockBlue, null));
                Place(id, 18, 102, 1.05f, .55f, 2.3f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.58f, .98f), violet));
                break;

            case 9: // CINDERSOUL CALDERA — scorched silhouettes, blaze-quartz and the breathing molten lake
                Place(id, 29, 108, 1.25f, .42f, 7.5f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.48f, .8f), C(.48f, .26f, .26f)));
                Place(id, 20, 106, 1.25f, .44f, 7.5f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.25f, 3.3f), Variant("Cindersoul scorched needles", pineWood, C(.48f, .25f, .22f)), G(.84f, 1.16f)));
                Place(id, 43, 108, 1.25f, .62f, 2.2f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.15f, rng.Next(4) == 0 ? 4.5f : 3.0f), crystalEmber));
                Place(id, 38, 109, 1.1f, 1.3f, 2.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.7f, 4.1f), rockDark, null));
                Place(id, 21, 104, 1.25f, .65f, 2.3f, rng, (x, z, h) => Raw("Log", x, z, h, R(rng, 0, 360), Vector3.one * G(1.4f, 2.8f), logChar));
                Place(id, 9, 102, 1.3f, .55f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Pillar_ruined_1" : "Pillar_ruined_2", x, z, h, R(rng, 0, 360), Vector3.one * G(1.3f, 2.3f), rockDark, null));
                Place(id, 4, 88, 1.3f, .48f, 5f, rng, (x, z, h) => Raw("Arch", x, z, h, R(rng, 0, 360), Vector3.one * G(1.55f, 2.2f), rockDark, null));
                Place(id, 14, 105, 1.3f, .55f, 2.2f, rng, (x, z, h) => Raw("Mushroom_2", x, z, h, R(rng, 0, 360), Vector3.one * G(1.2f, 2.7f), logChar));
                break;

            case 10: // VERMILION BADLANDS — iron-red mesas, copper canopies and amber geode seams
                Place(id, 34, 108, 1.1f, .38f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.1f, 3.15f), Variant("Vermilion copper crown", rookWood, copper), G(.83f, 1.13f)));
                Place(id, 20, 108, 1.1f, .4f, 8f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.43f, .68f), C(1.02f, .68f, .38f)));
                Place(id, 26, 107, 1.1f, .56f, 2.4f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.6f, 1.03f), rust));
                Place(id, 58, 110, 1.05f, 1.42f, 2.5f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), new Vector3(R(rng, 2.2f, 4.9f), R(rng, 2.6f, 7.2f), R(rng, 2.2f, 4.9f)), rockCoral, null));
                Place(id, 30, 105, 1.1f, .6f, 2.4f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(1.1f, 3.0f), rng.Next(3) == 0 ? crystalPink : crystalAmber));
                Place(id, 1, 66, 1.25f, .45f, 11f, rng, (x, z, h) => Raw("Tower", x, z, h, G(0, 360), Vector3.one * G(1.2f, 1.38f), null, "Ruined_tower"));
                Place(id, 6, 88, 1.15f, .5f, 4f, rng, (x, z, h) => Raw("Arch", x, z, h, R(rng, 0, 360), Vector3.one * G(1.6f, 2.35f), null, "Pillars, arch"));
                Place(id, 13, 96, 1.1f, .63f, 2.3f, rng, (x, z, h) => Raw("Log", x, z, h, R(rng, 0, 360), Vector3.one * G(1.2f, 2.3f), logMat));
                break;

            default: // ELDERWOOD RISE — mossy forest cathedral of hundred-year spruces
                Place(id, 42, 112, 1.1f, .4f, 8f, rng, (x, z, h) => Sty("Spruce_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.58f, .95f), null, null, G(.88f, 1.15f)));
                Place(id, 48, 110, 1.05f, .42f, 7.5f, rng, (x, z, h) => Forest("Pine_tree", x, z, h, R(rng, 0, 360), G(2.55f, 4.0f), null, G(.88f, 1.25f)));
                Place(id, 42, 108, 1.05f, .4f, 8f, rng, (x, z, h) => Forest(rng.Next(2) == 0 ? "Tree_1" : "Tree_2", x, z, h, R(rng, 0, 360), G(2.15f, 3.2f), null, G(.88f, 1.2f)));
                Place(id, 22, 110, 1.05f, .4f, 8f, rng, (x, z, h) => Sty("Tree_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.5f, .75f), C(.62f, .98f, .60f)));
                Place(id, 35, 108, 1.1f, .56f, 2.3f, rng, (x, z, h) => Sty("Bush_" + rng.Next(1, 3), x, z, h, R(rng, 0, 360), G(.62f, 1.06f), C(.62f, .98f, .60f)));
                Place(id, 38, 108, .95f, 1.22f, 2.4f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Rock_2" : "Rock_3", x, z, h, R(rng, 0, 360), Vector3.one * G(1.35f, 3.45f), rockMoss, null));
                Place(id, 38, 104, 1.05f, .63f, 2.1f, rng, (x, z, h) => Raw("Mushroom_" + rng.Next(1, 5), x, z, h, R(rng, 0, 360), Vector3.one * G(1.2f, rng.Next(4) == 0 ? 4.6f : 3.0f), logMat));
                Place(id, 26, 106, 1.05f, .58f, 2.1f, rng, (x, z, h) => Crystal("Crystals_" + rng.Next(1, 4), x, z, h, R(rng, 0, 360), G(.8f, 2.4f), crystalAqua));
                Place(id, 2, 68, 1.25f, .45f, 10f, rng, (x, z, h) => Raw("Tower", x, z, h, R(rng, 0, 360), Vector3.one * G(1.0f, 1.3f), rockMoss, null));
                Place(id, 5, 91, 1.15f, .46f, 4f, rng, (x, z, h) => Raw("Arch", x, z, h, R(rng, 0, 360), Vector3.one * G(1.5f, 2.25f), rockMoss, null));
                Place(id, 10, 95, 1.12f, .47f, 3f, rng, (x, z, h) => Raw(rng.Next(2) == 0 ? "Pillar" : "Pillar_ruined_1", x, z, h, R(rng, 0, 360), Vector3.one * G(1.4f, 2.25f), null, "Pillars, arch"));
                Place(id, 12, 97, 1.05f, .46f, 2.5f, rng, (x, z, h) => Raw("Lamppost", x, z, h, R(rng, 0, 360), Vector3.one * G(1.2f, 1.65f), null, "Lampposts"));
                Place(id, 16, 99, 1.0f, .65f, 2.3f, rng, (x, z, h) => Raw("Log", x, z, h, R(rng, 0, 360), Vector3.one * G(1.25f, 2.3f), logMat));
                break;
        }
    }

    static GameObject Crystal(string prefab, float x, float z, float h, float yaw, float scale, Material mat) { return Forest(prefab, x, z, h, yaw, scale, mat, 1f); }

    // A simple helper to place rare landmarks in an annular band around the biome centre.
    static void TryNear(int id, float radius, System.Random rng, out float x, out float z, out float h, float minH)
    {
        x = float.NaN; z = 0; h = 0;
        Vector2 c = WyrdTerrainMath.Centers[id]; double ang = rng.NextDouble() * Math.PI * 2.0;
        for (int k = 0; k < 18; k++)
        {
            double a = ang + k * .37; float px = c.x + Mathf.Cos((float)a) * radius, pz = c.y + Mathf.Sin((float)a) * radius;
            if (Nearest(px, pz) != id) continue; float ph = WyrdTerrainMath.Height(px, pz); if (ph < minH) continue;
            x = px; z = pz; h = ph; return;
        }
    }

    // The First Hearth: a ring of ancient trees and standing stones on the world's highest plateau.
    static void hub()
    {
        var rng = new System.Random(8091);
        Vector3 top = new Vector3(0, WyrdTerrainMath.Height(0, 0), 0);
        Raw("Altar", 0, 0, top.y, 0, Vector3.one * 4.2f, null, "Stone_tiles");
        Material gold = Source(ForestAssets + "Materials/Summer/Tree_pref_1.mat");
        Material rock = Source(ForestAssets + "Materials/Summer/Rocks_3_4.mat");
        Material cry = Source(ForestAssets + "Materials/Summer/Crystals.mat");
        Material aqua = Variant("Sanctuary Dew", cry, C(.55f, 1.15f, .95f), new Color(.10f, 1.1f, .82f) * 2.0f);
        Material warm = Variant("Sanctuary Goldquartz", cry, C(1.55f, 1.15f, .65f), new Color(1.35f, .82f, .22f) * 1.75f);
        for (int i = 0; i < 18; i++)
        {
            double a = i * Mathf.PI * 2.0 / 18.0; float rad = 13.5f + (i % 2) * 2.6f;
            float x = Mathf.Cos((float)a) * rad, z = Mathf.Sin((float)a) * rad, h = WyrdTerrainMath.Height(x, z);
            Raw(i % 2 == 0 ? "Pillar" : "Pillar_ruined_1", x, z, h, -i * 20f, Vector3.one * (1.7f + (i % 3) * .2f), null, "Pillars, arch");
        }
        for (int i = 0; i < 8; i++)
        {
            double a = i * Mathf.PI * 2.0 / 8.0 + .2; float rad = 10.5f;
            float x = Mathf.Cos((float)a) * rad, z = Mathf.Sin((float)a) * rad, h = WyrdTerrainMath.Height(x, z);
            Crystal("Crystals_" + (i % 3 + 1), x, z, h, i * 47f, 2.6f + (i % 3) * .55f, i % 2 == 0 ? aqua : warm);
        }
        for (int i = 0; i < 24; i++)
        {
            double a = i * Mathf.PI * 2.0 / 24.0 + .08; float rad = 29f + (i % 5) * 4.2f;
            float x = Mathf.Cos((float)a) * rad, z = Mathf.Sin((float)a) * rad, h = WyrdTerrainMath.Height(x, z);
            if (i % 3 == 0) Sty("Spruce_" + (i % 3 + 1), x, z, h, i * 37f, .58f + (i % 4) * .075f);
            else Forest(i % 2 == 0 ? "Tree_1" : "Tree_2", x, z, h, i * 53f, 2.5f + (i % 3) * .35f, i % 4 == 0 ? Variant("Sanctuary bronze leaves", gold, C(1.0f, .76f, .32f)) : null, .95f + (i % 3) * .08f);
        }
    }
}
