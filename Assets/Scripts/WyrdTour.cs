using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Runtime curator: fly between the twelve reaches, with a quiet illustrated atlas HUD.</summary>
public class WyrdTour : MonoBehaviour
{
    public Camera cam;
    public Light sun;
    public Material skyMaterial;
    public Vector3[] views;
    public Vector3[] targets;
    public float[] fovs;
    public WyrdExplorer explorer;
    public bool IsAutoTour { get { return autoTour; } }
    public int CurrentIndex { get { return current; } }

    static readonly string[] Slugs =
    {
        "jadeveil", "goldwood", "sakurane", "sunscar", "tideglass", "gloamfen",
        "frostfang", "prismere", "mycelia", "cindersoul", "vermilion", "elderwood"
    };

    int current = 0;
    float transition = 1f;
    Vector3 fromPos, fromTarget, orbitTarget;
    float fromFov = 53f;
    float yawOffset = 0f, pitchOffset = 0f, zoom = 1f;
    bool autoOrbit = false;
    bool autoTour = false;
    bool showHud = true;
    bool dragging = false;
    Vector3 lastMouse;
    float tourDelay = 1.1f;
    string tourDir = null;
    string logPath = null;

    // IMGUI palette & textures
    Font fTitle, fEnglish, fSans, fSansBold, fMono;
    Texture2D texRound, texRoundThin, texGradTop, texGradBottom, texPx;
    GUIStyle sBrand, sBrandSub, sTopRight, sIndex, sBig, sEnglish, sMotto, sBtn, sBtnActive, sHint, sTiny;
    Color ivory = new Color(0.97f, 0.95f, 0.91f, 1f);
    Color ink = new Color(0.055f, 0.07f, 0.105f, 1f);
    float logicalW = 1920f, logicalH = 1080f;
    float lastClickTime = -10f;
    int lastClicked = -1;

    void Awake()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-wyrdTour" && i + 1 < args.Length) { autoTour = true; tourDir = args[i + 1]; }
            if (args[i] == "-wyrdNoHud") showHud = false;
            if (args[i] == "-wyrdView" && i + 1 < args.Length) { int.TryParse(args[i + 1], out current); }
        }
        current = Mathf.Clamp(current, 0, WyrdCatalog.Biomes.Length - 1);
        if (autoTour) { Directory.CreateDirectory(tourDir); logPath = Path.Combine(tourDir, "tour.log"); File.WriteAllText(logPath, "Wyrdlands runtime tour began\n"); }
        InitHud();
    }

    void Start()
    {
        if (autoTour) { Screen.SetResolution(1600, 900, false); StartCoroutine(RunAutoTour()); }
        else { showHud = true; Snap(current); }
    }

    void Snap(int idx)
    {
        current = Mathf.Clamp(idx, 0, WyrdCatalog.Biomes.Length - 1);
        transition = 1f; yawOffset = pitchOffset = 0f; zoom = 1f;
        orbitTarget = targets[current];
        cam.transform.position = views[current];
        cam.transform.rotation = Quaternion.LookRotation((targets[current] - views[current]).normalized, Vector3.up);
        cam.fieldOfView = fovs[current];
        ApplyEnvironment(current);
    }

    IEnumerator RunAutoTour()
    {
        yield return new WaitForSecondsRealtime(0.4f);
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++)
        {
            Snap(i);
            yield return null;
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(tourDelay);
            string file = Path.Combine(tourDir, i.ToString("00") + "_" + Slugs[i] + ".png");
            ScreenCapture.CaptureScreenshot(file, 1);
            if (logPath != null) File.AppendAllText(logPath, "CAPTURE " + i + " " + WyrdCatalog.Biomes[i].english + " -> " + file + "\n");
            yield return new WaitForSecondsRealtime(0.55f);
        }
        if (logPath != null) File.AppendAllText(logPath, "DONE\n");
        yield return new WaitForSecondsRealtime(0.2f);
        Application.Quit();
    }

    /// <summary>Called by the exploration layer while entering a reach.</summary>
    public void PrepareExplore()
    {
        transition = 1f;
        autoOrbit = false;
        dragging = false;
        yawOffset = pitchOffset = 0f;
        zoom = 1f;
    }

    public void ShowGallery(int idx)
    {
        showHud = true;
        Snap(idx);
    }

    public void SetHudVisible(bool visible)
    {
        showHud = visible;
    }

    public void ApplyEnvironment(int idx)
    {
        WyrdBiome b = WyrdCatalog.Biomes[idx];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = b.ambientSky;
        RenderSettings.ambientEquatorColor = b.ambientEquator;
        RenderSettings.ambientGroundColor = b.ambientGround;
        RenderSettings.ambientLight = b.ambientSky;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = b.fogColor;
        RenderSettings.fogDensity = b.fogDensity;
        RenderSettings.sun = sun;
        RenderSettings.skybox = skyMaterial;
        RenderSettings.reflectionIntensity = 0.35f;
        if (sun != null)
        {
            sun.color = b.sunColor;
            sun.intensity = b.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(b.sunEuler);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
        }
        if (skyMaterial != null)
        {
            skyMaterial.SetColor("_TopColor", b.skyTop);
            skyMaterial.SetColor("_MidColor", b.skyMid);
            skyMaterial.SetColor("_BottomColor", b.skyBottom);
            skyMaterial.SetColor("_CloudColor", b.cloudColor);
            skyMaterial.SetColor("_SunColor", b.sunColor);
            skyMaterial.SetFloat("_CloudAmount", b.cloudAmount);
            Vector3 toSun = sun != null ? -(sun.transform.forward) : new Vector3(0.3f, 0.7f, 0.5f);
            skyMaterial.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
        }
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++)
        {
            GameObject g = GameObject.Find("FX_Lights_" + i.ToString("00"));
            if (g != null && g.activeSelf != (i == idx)) g.SetActive(i == idx);
        }
    }

    void Update()
    {
        if (autoTour) return;
        if (explorer != null)
        {
            if (explorer.active) return;
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.G)) { explorer.EnterBiome(current, true); return; }
        }
        int n = WyrdCatalog.Biomes.Length;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.E)) Select((current + 1) % n);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q)) Select((current - 1 + n) % n);
        for (int k = 1; k <= 9; k++) if (Input.GetKeyDown(KeyCode.Alpha0 + k)) Select(k - 1);
        if (Input.GetKeyDown(KeyCode.Alpha0)) Select(9);
        if (Input.GetKeyDown(KeyCode.Minus)) Select(10);
        if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) Select(11);
        if (Input.GetKeyDown(KeyCode.R)) Snap(current);
        if (Input.GetKeyDown(KeyCode.T)) autoOrbit = !autoOrbit;
        if (Input.GetKeyDown(KeyCode.H)) showHud = !showHud;

        if (transition >= 1f)
        {
            if (Input.GetMouseButtonDown(1)) { dragging = true; lastMouse = Input.mousePosition; }
            if (Input.GetMouseButtonUp(1)) dragging = false;
            if (dragging)
            {
                Vector3 delta = Input.mousePosition - lastMouse;
                lastMouse = Input.mousePosition;
                yawOffset += delta.x * 0.16f;
                pitchOffset = Mathf.Clamp(pitchOffset - delta.y * 0.09f, -14f, 16f);
            }
            if (autoOrbit) yawOffset += Time.unscaledDeltaTime * 4.5f;
            zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * 0.055f, 0.72f, 1.38f);
            Vector3 offset = views[current] - targets[current];
            Quaternion orbit = Quaternion.Euler(pitchOffset, yawOffset, 0f);
            cam.transform.position = targets[current] + orbit * offset * zoom;
            Vector3 look = targets[current];
            cam.transform.rotation = Quaternion.LookRotation((look - cam.transform.position).normalized, Vector3.up);
            float tilt = Mathf.Sin(yawOffset * Mathf.Deg2Rad) * 0.9f;
            cam.transform.rotation = Quaternion.AngleAxis(tilt, Vector3.forward) * cam.transform.rotation;
            cam.fieldOfView = fovs[current];
        }
    }

    void LateUpdate()
    {
        if (autoTour || transition >= 1f) return;
        transition = Mathf.Min(1f, transition + Time.unscaledDeltaTime / 1.05f);
        float e = transition * transition * (3f - 2f * transition);
        cam.transform.position = Vector3.Lerp(fromPos, views[current], e);
        orbitTarget = Vector3.Lerp(fromTarget, targets[current], e);
        cam.transform.rotation = Quaternion.LookRotation((orbitTarget - cam.transform.position).normalized, Vector3.up);
        cam.fieldOfView = Mathf.Lerp(fromFov, fovs[current], e);
    }

    public void Select(int idx)
    {
        int n = WyrdCatalog.Biomes.Length;
        idx = ((idx % n) + n) % n;
        if (idx == current && transition >= 1f) { Snap(idx); return; }
        fromPos = cam.transform.position;
        fromTarget = transition < 1f ? orbitTarget : targets[current];
        fromFov = cam.fieldOfView;
        current = idx;
        transition = 0f;
        yawOffset = pitchOffset = 0f; zoom = 1f;
        ApplyEnvironment(current);
    }

    // --------------------------------------------------------------------- HUD
    void InitHud()
    {
        fTitle = Font.CreateDynamicFontFromOSFont(new[] { "STZhongsong", "SimSun", "Microsoft YaHei" }, 72);
        fEnglish = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 32);
        fSans = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei" }, 24);
        fSansBold = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" }, 24);
        fMono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Segoe UI", "Microsoft YaHei" }, 18);
        texRound = MakeRound(96, 48, 24);
        texRoundThin = MakeRound(96, 48, 20);
        texGradTop = MakeGradient(true);
        texGradBottom = MakeGradient(false);
        texPx = new Texture2D(1, 1); texPx.SetPixel(0, 0, Color.white); texPx.Apply();

        sBrand = new GUIStyle { font = fEnglish, fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = ivory } };
        sBrandSub = new GUIStyle { font = fSans, fontSize = 18, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.92f, 0.92f, 0.9f, 0.86f) } };
        sTopRight = new GUIStyle { font = fMono, fontSize = 17, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.95f, 0.95f, 0.92f, 0.78f) } };
        sIndex = new GUIStyle { font = fMono, fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = ivory } };
        sBig = new GUIStyle { font = fTitle, fontSize = 72, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft, normal = { textColor = ivory } };
        sEnglish = new GUIStyle { font = fEnglish, fontSize = 27, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.96f) } };
        sMotto = new GUIStyle { font = fTitle, fontSize = 27, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.99f, 0.94f, 0.84f, 0.95f) } };
        sBtn = new GUIStyle { font = fSans, fontSize = 21, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.9f, 0.91f, 0.89f, 0.86f) }, hover = { textColor = Color.white } };
        sBtnActive = new GUIStyle { font = fSansBold, fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = ink }, hover = { textColor = ink } };
        sHint = new GUIStyle { font = fSans, fontSize = 17, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.96f, 0.94f, 0.89f, 0.82f) } };
        sTiny = new GUIStyle { font = fMono, fontSize = 15, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.95f, 0.93f, 0.88f, 0.72f) } };
    }

    Texture2D MakeRound(int w, int h, int radius)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float dx = Mathf.Max(0, Mathf.Max(radius - x, x - (w - 1 - radius)));
            float dy = Mathf.Max(0, Mathf.Max(radius - y, y - (h - 1 - radius)));
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(radius - d + 0.5f);
            px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        t.SetPixels32(px); t.Apply(); return t;
    }

    Texture2D MakeGradient(bool topHeavy)
    {
        int h = 128; var t = new Texture2D(1, h, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            float u = y / (float)(h - 1);
            float a = topHeavy ? Mathf.Lerp(0f, 0.58f, u) : Mathf.Lerp(0.86f, 0f, u);
            a = a * a * (3f - 2f * a) * 0.55f + a * 0.45f;
            t.SetPixel(0, y, new Color(1f, 1f, 1f, a));
        }
        t.Apply(); return t;
    }

    void Tex(Rect r, Texture t, Color c)
    {
        Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); GUI.color = old;
    }

    static string Spaced(string s)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++) { sb.Append(s[i]); if (i < s.Length - 1) sb.Append(" "); }
        return sb.ToString();
    }

    void OnGUI()
    {
        if (!showHud) return;
        if (explorer != null && explorer.active) return;
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float W = Screen.width / scale, H = 1080f;
        WyrdBiome b = WyrdCatalog.Biomes[current];
        Color accent = b.accent;
        // atmospheric washes
        Tex(new Rect(0, 0, W, 230), texGradTop, new Color(0.025f, 0.045f, 0.085f, 0.80f));
        Tex(new Rect(0, H - 410, W, 410), texGradBottom, new Color(0.018f, 0.028f, 0.052f, 0.98f));

        // masthead
        Rect logo = new Rect(76, 48, 48, 48);
        Tex(logo, texRoundThin, accent);
        var logoStyle = new GUIStyle { font = fEnglish, fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = ink } };
        GUI.Label(logo, "W", logoStyle);
        GUI.Label(new Rect(140, 38, 720, 46), Spaced("WYRDLANDS"), sBrand);
        GUI.Label(new Rect(142, 82, 720, 28), "十二异境  ·  WORLD ECOLOGY PROTOTYPE", sBrandSub);
        GUI.Label(new Rect(W - 560, 54, 480, 28), "●  LIVE WORLD     /     TERRAIN ARCHIVE", sTopRight);
        // small accent rule under top right
        Tex(new Rect(W - 164, 88, 84, 2), texPx, new Color(accent.r, accent.g, accent.b, 0.82f));

        // reach caption
        float bx = 88f;
        Color accentSoft = new Color(accent.r, accent.g, accent.b, 0.96f);
        var smallAccent = new GUIStyle(sTiny) { fontStyle = FontStyle.Bold };
        smallAccent.normal.textColor = accentSoft;
        GUI.Label(new Rect(bx + 2, H - 344, 920, 28), string.Format("REACH  {0:00} / {1:00}   ·   {2}", current + 1, WyrdCatalog.Biomes.Length, Spaced(b.terrain)), smallAccent);
        // title shadow + title
        sBig.normal.textColor = new Color(0f, 0f, 0f, 0.42f);
        GUI.Label(new Rect(bx + 3, H - 309, 1000, 96), b.name, sBig);
        sBig.normal.textColor = ivory;
        GUI.Label(new Rect(bx, H - 312, 1000, 96), b.name, sBig);
        // little painted stroke beside the title
        Tex(new Rect(bx + 4, H - 215, 64, 3), texPx, accentSoft);
        sEnglish.normal.textColor = Color.Lerp(ivory, accent, 0.28f);
        GUI.Label(new Rect(bx + 82, H - 235, 1050, 38), Spaced(b.english), sEnglish);
        GUI.Label(new Rect(bx + 3, H - 184, 1250, 38), b.motto, sMotto);

        sHint.normal.textColor = new Color(0.94f, 0.93f, 0.89f, 0.74f);
        GUI.Label(new Rect(W - 1020, H - 105, 920, 26), "← → 切换异境   ·   Tab 进入拾光模式   ·   右键拖动环视   ·   滚轮缩放   ·   R 复位   ·   T 自动环绕   ·   H 隐藏界面", sHint);

        // atlas dock
        Rect dock = new Rect(88, H - 76, W - 176, 54);
        Tex(dock, texRound, new Color(0.035f, 0.055f, 0.095f, 0.80f));
        Tex(new Rect(dock.x + 1, dock.y + 1, dock.width - 2, 1), texPx, new Color(1f, 1f, 1f, 0.12f));
        int n = WyrdCatalog.Biomes.Length;
        float innerW = dock.width - 24f;
        float gap = 5f;
        float bw = (innerW - gap * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            Rect r = new Rect(dock.x + 12 + i * (bw + gap), dock.y + 6, bw, 42);
            WyrdBiome bi = WyrdCatalog.Biomes[i];
            if (i == current)
            {
                Tex(r, texRoundThin, Color.Lerp(bi.accent, Color.white, 0.10f));
                GUI.Label(r, bi.name, sBtnActive);
            }
            else
            {
                Tex(r, texRoundThin, new Color(1f, 1f, 1f, 0.055f));
                sBtn.normal.textColor = new Color(0.93f, 0.93f, 0.9f, 0.86f);
                GUI.Label(r, bi.name, sBtn);
            }
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                if (i != current || transition >= 1f) Select(i);
            }
        }
        // tiny footer brand
        GUI.Label(new Rect(88, H - 19, 780, 18), "WYRDLANDS   /   A COZY EXPLORATION GAME   ·   REAL UNITY ASSETS   ·   REAL-TIME TERRAIN", new GUIStyle(sTiny) { fontSize = 12, normal = { textColor = new Color(0.9f, 0.9f, 0.88f, 0.52f) } });
        GUI.color = Color.white;
        GUI.matrix = Matrix4x4.identity;
    }
}
