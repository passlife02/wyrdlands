using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// 拾光十二境 — the playable layer of Wyrdlands.
/// A quiet first-person exploration game: walk each reach, gather four fallen-light motes,
/// rekindle its heart, then let the wind carry you to the next land.
/// </summary>
[DefaultExecutionOrder(200)]
public class WyrdExplorer : MonoBehaviour
{
    public WyrdTour tour;

    public bool active = false;
    public bool showHud = true;

    const float Half = 340f;
    const float WaterLevel = 0.62f;
    const float LavaTop = 4.34f;
    const float EyeHeight = 1.72f;
    const int SeedsPerReach = 4;
    const int N = 641;

    Vector3[] terrainVerts;
    Vector3[,] seedPositions;
    bool[,] collected;
    int current = 0;

    Vector3 pos;
    float yaw, pitch, vy, stepPhase, playTime;
    bool grounded = true;
    float burstT = 10f;
    Vector3 burstPos;
    Color burstColor;
    int burstSeed = -1;

    string toast = "";
    float toastTime = 0f;
    float regionCompleteAt = -100f;
    bool ending = false;

    // optional automated tour of the game layer (-wyrdExploreShot <dir>)
    bool captureMode = false;
    string captureDir = null;
    string captureLog = null;

    Vector3 groundVel;
    AudioSource audioSource;
    AudioClip[] chirps;

    // ---- IMGUI resources
    Font fTitle, fSerif, fSans, fMono;
    Texture2D texRound, texRoundWide, texCircle, texGlow, texGradTop, texGradBottom, texPx;
    GUIStyle sBrand, sBrandSub, sStats, sSmall, sBig, sMotto, sBody, sPrompt, sHint, sPipLabel;
    Color ivory = new Color(0.975f, 0.957f, 0.914f, 1f);
    Color ink = new Color(0.055f, 0.07f, 0.105f, 1f);

    void Awake()
    {
        if (tour == null) tour = GetComponent<WyrdTour>();
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "-wyrdExploreShot" && i + 1 < args.Length) { captureMode = true; captureDir = args[i + 1]; }
        collected = new bool[WyrdCatalog.Biomes.Length, SeedsPerReach];
        LoadTerrain();
        BuildSeeds();
        InitHud();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.24f;
        chirps = new AudioClip[4];
        for (int i = 0; i < 4; i++) chirps[i] = MakeChime(523.25f * Mathf.Pow(2f, (i * 3 + 2) / 12f), 0.34f);
    }

    void Start()
    {
        if (tour != null && tour.IsAutoTour) { active = false; return; }
        if (captureMode) { active = true; StartCoroutine(CaptureGameplay()); return; }
        EnterBiome(tour != null ? tour.CurrentIndex : 0, true);
    }

    // ------------------------------------------------------------------ terrain
    void LoadTerrain()
    {
        GameObject terrain = GameObject.Find("Continent - Painted Terrain");
        if (terrain == null) { Debug.LogError("WYRDLANDS terrain mesh missing"); return; }
        var mf = terrain.GetComponent<MeshFilter>();
        terrainVerts = mf.sharedMesh.vertices;
    }

    public float HeightAt(float x, float z)
    {
        if (terrainVerts == null || terrainVerts.Length == 0) return 0f;
        float cell = Half * 2f / (N - 1);
        float fx = Mathf.Clamp((x + Half) / cell, 0f, N - 1.001f);
        float fz = Mathf.Clamp((z + Half) / cell, 0f, N - 1.001f);
        int ix = Mathf.FloorToInt(fx), iz = Mathf.FloorToInt(fz);
        float tx = fx - ix, tz = fz - iz;
        float h00 = terrainVerts[iz * N + ix].y;
        float h10 = terrainVerts[iz * N + ix + 1].y;
        float h01 = terrainVerts[(iz + 1) * N + ix].y;
        float h11 = terrainVerts[(iz + 1) * N + ix + 1].y;
        return Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
    }

    float SupportHeight(int biome, float x, float z)
    {
        float g = HeightAt(x, z);
        if (biome == 4) g = Mathf.Max(g, WaterLevel + 0.02f);   // drift just above the lagoon
        if (biome == 9) g = Mathf.Max(g, LavaTop + 0.06f);      // hover above the molten heart
        return g + EyeHeight;
    }

    Color SeedColor(int biome)
    {
        Color a = WyrdCatalog.Biomes[biome].accent;
        return Color.Lerp(a, new Color(1f, 0.94f, 0.72f), 0.34f);
    }

    void BuildSeeds()
    {
        int n = WyrdCatalog.Biomes.Length;
        seedPositions = new Vector3[n, SeedsPerReach];
        float[] fractions = { 0.085f, 0.19f, 0.30f, 0.42f };
        float[] lateral = { 3.4f, -4.2f, 4.4f, -3.2f };
        for (int i = 0; i < n; i++)
        {
            Vector3 a = tour.views[i];
            Vector3 b = tour.targets[i];
            Vector2 dir = new Vector2(b.x - a.x, b.z - a.z);
            float len = Mathf.Max(1f, dir.magnitude);
            dir /= len;
            Vector2 side = new Vector2(-dir.y, dir.x);
            for (int j = 0; j < SeedsPerReach; j++)
            {
                Vector2 p2 = new Vector2(a.x, a.z) + (new Vector2(b.x - a.x, b.z - a.z)) * fractions[j] + side * lateral[j];
                float x = Mathf.Clamp(p2.x, -Half + 4f, Half - 4f), z = Mathf.Clamp(p2.y, -Half + 4f, Half - 4f);
                float support = SupportHeight(i, x, z);
                Vector3 p = new Vector3(x, support + 0.36f + 0.10f * Mathf.Sin(j * 2.1f + i), z);
                // keep the very first game object comfortably in front of the entry point
                seedPositions[i, j] = p;
            }
        }
    }

    // ------------------------------------------------------------------ game flow
    public void EnterBiome(int idx, bool resetLook = false)
    {
        int n = WyrdCatalog.Biomes.Length;
        current = ((idx % n) + n) % n;
        tour.ApplyEnvironment(current);
        tour.PrepareExplore();
        Vector3 v = tour.views[current];
        Vector3 t = tour.targets[current];
        float spawnX = Mathf.Lerp(v.x, t.x, 0.035f), spawnZ = Mathf.Lerp(v.z, t.z, 0.035f);
        pos = new Vector3(spawnX, SupportHeight(current, spawnX, spawnZ), spawnZ);
        Vector3 look = new Vector3(t.x - pos.x, 0f, t.z - pos.z);
        if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
        yaw = Quaternion.LookRotation(look.normalized, Vector3.up).eulerAngles.y;
        pitch = -3.5f;
        vy = 0f; grounded = true; stepPhase = 0f;
        burstT = 10f; toastTime = 0f; ending = false;
        ApplyCamera();
        if (!captureMode)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        active = true;
        tour.SetHudVisible(false);
    }

    void ApplyCamera()
    {
        cam().transform.position = pos;
        cam().transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        cam().fieldOfView = 63f;
    }

    Camera cam() { return tour.cam; }

    int BiomeProgress(int i)
    {
        int k = 0;
        for (int j = 0; j < SeedsPerReach; j++) if (collected[i, j]) k++;
        return k;
    }

    int TotalProgress()
    {
        int k = 0;
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++) for (int j = 0; j < SeedsPerReach; j++) if (collected[i, j]) k++;
        return k;
    }

    void TryCollect()
    {
        for (int j = 0; j < SeedsPerReach; j++)
        {
            if (collected[current, j]) continue;
            Vector3 p = seedPositions[current, j];
            float dx = p.x - pos.x, dz = p.z - pos.z;
            if (dx * dx + dz * dz < 4.4f * 4.4f && Mathf.Abs(p.y - pos.y) < 4.3f)
            {
                collected[current, j] = true;
                burstT = 0f; burstPos = p; burstColor = SeedColor(current); burstSeed = j;
                int got = BiomeProgress(current);
                PlayChime(got);
                toastTime = 2.7f;
                if (got >= SeedsPerReach)
                {
                    regionCompleteAt = Time.unscaledTime;
                    if (TotalProgress() >= WyrdCatalog.Biomes.Length * SeedsPerReach)
                    {
                        ending = true;
                        toast = "十二境重燃";
                        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                    }
                    else toast = "异境重燃  ·  按 E 随风前往下一境";
                }
                else toast = "拾得一枚星屑  ·  " + got + " / " + SeedsPerReach;
                break;
            }
        }
    }

    void Update()
    {
        if (!active) return;
        playTime += Time.unscaledDeltaTime;
        if (captureMode) { TryCollect(); return; }

        if (ending)
        {
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.G))
        {
            active = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            tour.ShowGallery(current);
            return;
        }
        if (Input.GetKeyDown(KeyCode.H)) showHud = !showHud;
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        if (Input.GetKeyDown(KeyCode.Q)) { EnterBiome(current - 1); return; }
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return))
        {
            if (BiomeProgress(current) >= SeedsPerReach) { EnterBiome(current + 1); return; }
            toast = "星屑尚未集齐  ·  还有 " + (SeedsPerReach - BiomeProgress(current)) + " 枚藏在风景里"; toastTime = 2.3f;
        }
        if (Input.GetKeyDown(KeyCode.R))
        {
            Vector3 v = tour.views[current]; Vector3 t = tour.targets[current];
            float sx = Mathf.Lerp(v.x, t.x, 0.035f), sz = Mathf.Lerp(v.z, t.z, 0.035f);
            pos = new Vector3(sx, SupportHeight(current, sx, sz), sz);
            Vector3 look = new Vector3(t.x - pos.x, 0f, t.z - pos.z);
            yaw = Quaternion.LookRotation(look.normalized, Vector3.up).eulerAngles.y; pitch = -3.5f; vy = 0f;
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxis("Mouse X") * 2.15f;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 1.75f, -72f, 72f);
        }

        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 wish = Vector3.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) wish += fwd;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) wish -= fwd;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) wish += right;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) wish -= right;
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        float speed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? 9.2f : 5.3f;
        Vector3 step = wish * speed * Time.deltaTime;
        pos.x = Mathf.Clamp(pos.x + step.x, -Half + 3f, Half - 3f);
        pos.z = Mathf.Clamp(pos.z + step.z, -Half + 3f, Half - 3f);

        float support = SupportHeight(current, pos.x, pos.z);
        if (grounded && Input.GetKeyDown(KeyCode.Space)) { vy = 5.6f; grounded = false; }
        if (!grounded)
        {
            vy -= 14.5f * Time.deltaTime;
            pos.y += vy * Time.deltaTime;
            if (pos.y <= support) { pos.y = support; vy = 0f; grounded = true; }
        }
        else
        {
            // Glide over slopes and small mounds with a soft wind-step stride.
            pos.y = Mathf.Lerp(pos.y, support, 1f - Mathf.Exp(-13f * Time.deltaTime));
            if (Mathf.Abs(pos.y - support) > 1.7f) pos.y = Mathf.Lerp(pos.y, support, 0.3f);
        }

        float moving = wish.magnitude;
        if (grounded && moving > 0.05f) stepPhase += Time.deltaTime * speed * 1.55f;
        Vector3 bob = new Vector3(0f, grounded ? Mathf.Sin(stepPhase * 2f) * 0.028f * moving : 0f, 0f);
        cam().transform.position = pos + bob;
        cam().transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        cam().fieldOfView = 63f;
        TryCollect();
    }

    void Restart()
    {
        for (int i = 0; i < WyrdCatalog.Biomes.Length; i++) for (int j = 0; j < SeedsPerReach; j++) collected[i, j] = false;
        playTime = 0f; ending = false;
        EnterBiome(0, true);
    }

    // ------------------------------------------------------------------ audio
    AudioClip MakeChime(float freq, float duration)
    {
        int rate = 22050;
        int samples = Mathf.CeilToInt(rate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 5.8f) * Mathf.Min(1f, t * 180f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.68f + Mathf.Sin(2f * Mathf.PI * freq * 2.01f * t) * 0.22f + Mathf.Sin(2f * Mathf.PI * freq * 3f * t) * 0.10f) * env;
        }
        AudioClip c = AudioClip.Create("WyrdLight", samples, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }

    void PlayChime(int got)
    {
        if (audioSource == null || chirps == null) return;
        audioSource.pitch = 1f + 0.045f * Mathf.Clamp(got - 1, 0, 3);
        audioSource.PlayOneShot(chirps[Mathf.Clamp(got - 1, 0, 3)]);
    }

    // ------------------------------------------------------------------ automated gameplay proof
    IEnumerator CaptureGameplay()
    {
        Directory.CreateDirectory(captureDir);
        captureLog = Path.Combine(captureDir, "gameplay.log");
        File.WriteAllText(captureLog, "Wyrdlands gameplay layer - live collection test\n");
        Cursor.lockState = CursorLockMode.None; Cursor.visible = false;
        yield return new WaitForSecondsRealtime(0.45f);
        int n = WyrdCatalog.Biomes.Length;
        for (int i = 0; i < n; i++)
        {
            EnterBiome(i, true);
            yield return null; yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.55f);
            string slug = i.ToString("00") + "_reach";
            string f1 = Path.Combine(captureDir, slug + "_before.png");
            ScreenCapture.CaptureScreenshot(f1, 1);
            yield return new WaitForSecondsRealtime(0.22f);
            for (int j = 0; j < SeedsPerReach; j++)
            {
                pos = seedPositions[i, j];
                yield return null; yield return null;
                float wait = 0f;
                while (!collected[i, j] && wait < 0.4f) { wait += Time.unscaledDeltaTime; yield return null; }
            }
            File.AppendAllText(captureLog, "REACH " + i.ToString("00") + " collected=" + BiomeProgress(i) + "/4 total=" + TotalProgress() + "/48 ending=" + ending + "\n");
            if (i == 0 || i == 2 || i == 7 || i == 8 || i == n - 1)
            {
                yield return new WaitForSecondsRealtime(0.18f);
                string f2 = Path.Combine(captureDir, slug + (i == n - 1 ? "_finale" : "_lit")) + ".png";
                ScreenCapture.CaptureScreenshot(f2, 1);
                yield return new WaitForSecondsRealtime(0.22f);
            }
        }
        bool ok = TotalProgress() == n * SeedsPerReach && ending;
        File.AppendAllText(captureLog, (ok ? "GAME_LOOP_OK" : "GAME_LOOP_FAIL") + " total=" + TotalProgress() + " ending=" + ending + " playTime=" + playTime.ToString("0.0") + "\n");
        yield return new WaitForSecondsRealtime(0.25f);
        Application.Quit(ok ? 0 : 3);
    }

    // ------------------------------------------------------------------ HUD
    void InitHud()
    {
        fTitle = Font.CreateDynamicFontFromOSFont(new[] { "STZhongsong", "SimSun", "Microsoft YaHei" }, 72);
        fSerif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 32);
        fSans = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei" }, 24);
        fMono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Segoe UI", "Microsoft YaHei" }, 18);
        texRound = MakeRound(96, 48, 22);
        texRoundWide = MakeRound(192, 96, 36);
        texCircle = MakeRound(64, 64, 32);
        texGlow = MakeGlow(96);
        texGradTop = MakeGradient(true);
        texGradBottom = MakeGradient(false);
        texPx = new Texture2D(1, 1); texPx.SetPixel(0, 0, Color.white); texPx.Apply();
        sBrand = new GUIStyle { font = fSerif, fontSize = 31, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = ivory } };
        sBrandSub = new GUIStyle { font = fSans, fontSize = 17, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.94f, 0.94f, 0.9f, 0.9f) } };
        sStats = new GUIStyle { font = fMono, fontSize = 19, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.97f, 0.96f, 0.91f, 0.94f) } };
        sSmall = new GUIStyle { font = fMono, fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        sBig = new GUIStyle { font = fTitle, fontSize = 68, alignment = TextAnchor.MiddleLeft, normal = { textColor = ivory } };
        sMotto = new GUIStyle { font = fTitle, fontSize = 28, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(1f, 0.95f, 0.86f, 0.96f) } };
        sBody = new GUIStyle { font = fSans, fontSize = 25, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = new Color(0.93f, 0.94f, 0.93f, 0.95f) } };
        sPrompt = new GUIStyle { font = fMono, fontSize = 18, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.95f, 0.94f, 0.9f, 0.82f) } };
        sHint = new GUIStyle { font = fSans, fontSize = 18, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.95f, 0.94f, 0.9f, 0.78f) } };
        sPipLabel = new GUIStyle { font = fSans, fontSize = 20, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.96f, 0.95f, 0.91f, 0.89f) } };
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

    Texture2D MakeGlow(int s)
    {
        var t = new Texture2D(s, s, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
        {
            float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f) + Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx) * 7f), 3f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy)), 2f) * 0.26f + Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy) * 7f), 3f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx)), 2f) * 0.26f;
            t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
        }
        t.Apply(); return t;
    }

    Texture2D MakeGradient(bool topHeavy)
    {
        int h = 128; var t = new Texture2D(1, h, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            float u = y / (float)(h - 1);
            float a = topHeavy ? Mathf.Lerp(0f, 0.55f, u) : Mathf.Lerp(0.90f, 0f, u);
            a = a * a * (3f - 2f * a) * 0.5f + a * 0.5f;
            t.SetPixel(0, y, new Color(1f, 1f, 1f, a));
        }
        t.Apply(); return t;
    }

    void Draw(Rect r, Texture tex, Color c)
    {
        Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true); GUI.color = old;
    }

    void Shadowed(Rect r, string s, GUIStyle st, Color c, float dx = 2f, float dy = 2f)
    {
        Color old = st.normal.textColor;
        st.normal.textColor = new Color(0.015f, 0.02f, 0.04f, 0.62f * c.a);
        GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), s, st);
        st.normal.textColor = c;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }

    static string Spaced(string s)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++) { sb.Append(s[i]); if (i < s.Length - 1) sb.Append(" "); }
        return sb.ToString();
    }

    void OnGUI()
    {
        if (!active || !showHud || tour == null) return;
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float W = Screen.width / scale, H = 1080f;
        WyrdBiome b = WyrdCatalog.Biomes[current];
        Color accent = b.accent;

        if (!ending) DrawMotes(W, H, scale);

        // soft cinematic washes keep every overlay readable on bright or dark terrain
        Draw(new Rect(0, 0, W, 200), texGradTop, new Color(0.025f, 0.04f, 0.075f, 0.92f));
        Draw(new Rect(0, H - 365, W, 365), texGradBottom, new Color(0.016f, 0.025f, 0.05f, 0.98f));

        Rect logo = new Rect(76, 48, 48, 48);
        Draw(logo, texRound, accent);
        var ls = new GUIStyle { font = fSerif, fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = ink } };
        GUI.Label(logo, "W", ls);
        Shadowed(new Rect(138, 38, 760, 44), Spaced("WYRDLANDS"), sBrand, ivory, 1.5f, 1.5f);
        sBrandSub.normal.textColor = new Color(0.94f, 0.94f, 0.9f, 0.88f);
        GUI.Label(new Rect(141, 82, 760, 28), "拾光十二境  ·  A SMALL PILGRIMAGE THROUGH TWELVE WILDS", sBrandSub);

        int total = TotalProgress();
        int sec = Mathf.FloorToInt(playTime); string clock = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        sStats.normal.textColor = new Color(0.97f, 0.96f, 0.92f, 0.93f);
        string topLine = "✦  " + total.ToString("00") + " / 48   STARS GATHERED      REACH " + (current + 1).ToString("00") + " / 12      " + clock;
        Shadowed(new Rect(W - 850, 50, 758, 34), topLine, sStats, new Color(0.97f, 0.96f, 0.92f, 0.93f), 1.4f, 1.4f);
        Draw(new Rect(W - 168, 90, 76, 2), texPx, new Color(accent.r, accent.g, accent.b, 0.9f));

        if (!ending)
        {
            float bx = 88f;
            Color accentText = Color.Lerp(accent, Color.white, 0.16f); accentText.a = 1f;
            Shadowed(new Rect(bx, H - 332, 1200, 28), string.Format("拾光手记  ·  REACH {0:00} / 12  /  {1}", current + 1, Spaced(b.terrain)), sSmall, accentText, 1.5f, 1.5f);
            Shadowed(new Rect(bx, H - 310, 1250, 92), b.name, sBig, ivory, 3f, 3f);
            Shadowed(new Rect(bx + 3, H - 222, 1250, 38), b.motto, sMotto, new Color(1f, 0.95f, 0.86f, 0.96f), 1.5f, 1.5f);

            // four fallen-light pips
            float px0 = bx + 3f, py0 = H - 163f;
            GUIStyle pl = new GUIStyle(sPipLabel); pl.normal.textColor = new Color(0.97f, 0.95f, 0.9f, 0.88f);
            GUI.Label(new Rect(px0, py0 - 19, 130, 38), "星屑  " + BiomeProgress(current) + " / 4", pl);
            for (int j = 0; j < SeedsPerReach; j++)
            {
                float cx = px0 + 152f + j * 38f;
                if (collected[current, j])
                {
                    Draw(new Rect(cx - 21, py0 - 21, 42, 42), texGlow, new Color(accent.r, accent.g, accent.b, 0.78f));
                    Draw(new Rect(cx - 9, py0 - 9, 18, 18), texCircle, Color.Lerp(accent, Color.white, 0.25f));
                }
                else
                {
                    Draw(new Rect(cx - 8, py0 - 8, 16, 16), texCircle, new Color(1f, 1f, 1f, 0.21f));
                    Draw(new Rect(cx - 5, py0 - 5, 10, 10), texCircle, new Color(0.04f, 0.06f, 0.1f, 0.62f));
                }
            }
            if (BiomeProgress(current) >= SeedsPerReach)
                Shadowed(new Rect(px0 + 322, py0 - 18, 600, 36), "异境已重燃   ·   按 E 前往下一境", pl, accentText, 1.4f, 1.4f);

            sHint.normal.textColor = new Color(0.95f, 0.94f, 0.9f, 0.82f);
            GUI.Label(new Rect(W - 920, H - 152, 832, 26), "W A S D 行走  ·  Shift 疾行  ·  空格 跃起  ·  鼠标环视", sHint);
            Color dim = new Color(0.93f, 0.93f, 0.9f, 0.62f);
            var hs = new GUIStyle(sHint); hs.fontSize = 16; hs.normal.textColor = dim;
            GUI.Label(new Rect(W - 920, H - 122, 832, 24), "Q / E 转境  ·  Tab 星图  ·  R 回到起点  ·  H 隐去文字  ·  Esc 松开鼠标", hs);

            if (toastTime > 0f)
            {
                toastTime -= Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(toastTime / 0.45f);
                float tw = 640f; float tx = (W - tw) * 0.5f;
                Draw(new Rect(tx, H - 414, tw, 54), texRoundWide, new Color(0.035f, 0.05f, 0.09f, 0.80f * a));
                var ts = new GUIStyle { font = fSans, fontSize = 23, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(accent.r, accent.g, accent.b, a) } };
                // make sure the accent is legible on its dark plate
                ts.normal.textColor = new Color(Mathf.Lerp(accent.r, 1f, .35f), Mathf.Lerp(accent.g, 1f, .35f), Mathf.Lerp(accent.b, 1f, .35f), a);
                GUI.Label(new Rect(tx, H - 414, tw, 54), "✦   " + toast + "   ✦", ts);
            }

            if (Cursor.lockState == CursorLockMode.Locked)
                Draw(new Rect(W * 0.5f - 2.5f, H * 0.5f - 2.5f, 5, 5), texCircle, new Color(1f, 1f, 1f, 0.66f));
        }
        else DrawEnding(W, H, accent);
        GUI.color = Color.white;
        GUI.matrix = Matrix4x4.identity;
    }

    void DrawMotes(float W, float H, float scale)
    {
        Color accent = SeedColor(current);
        Camera c = tour.cam;
        float now = Time.unscaledTime;
        for (int j = 0; j < SeedsPerReach; j++)
        {
            if (collected[current, j]) continue;
            Vector3 wp = seedPositions[current, j];
            Vector3 sp = c.WorldToScreenPoint(wp);
            if (sp.z <= 0.2f) continue;
            float sx = sp.x / scale, sy = (Screen.height - sp.y) / scale;
            float dist = Vector3.Distance(c.transform.position, wp);
            float size = Mathf.Lerp(114f, 26f, Mathf.Clamp01((dist - 3f) / 52f));
            float pulse = 0.86f + 0.14f * Mathf.Sin(now * 3.4f + j * 1.7f + current);
            Draw(new Rect(sx - size, sy - size, size * 2f, size * 2f), texGlow, new Color(accent.r, accent.g, accent.b, 0.58f * pulse));
            float inner = Mathf.Max(16f, size * 0.24f);
            Draw(new Rect(sx - inner, sy - inner, inner * 2f, inner * 2f), texGlow, new Color(1f, 0.98f, 0.9f, 0.96f));
            // little orbiting companions make the light read as a collectible, not a UI dot
            float orbit = size * 0.55f + 7f * Mathf.Sin(now * 2f + j);
            for (int k = 0; k < 3; k++)
            {
                float a = now * (1.15f + k * .13f) + j * 2.1f + k * 2.094f;
                float ox = sx + Mathf.Cos(a) * orbit, oy = sy + Mathf.Sin(a) * orbit * .58f;
                float ds = Mathf.Max(9f, size * .13f);
                Draw(new Rect(ox - ds, oy - ds, ds * 2f, ds * 2f), texGlow, new Color(accent.r, accent.g, accent.b, .78f));
            }
        }
        if (burstT < 0.75f)
        {
            burstT += Time.unscaledDeltaTime;
            Vector3 sp = c.WorldToScreenPoint(burstPos);
            if (sp.z > 0.1f)
            {
                float sx = sp.x / scale, sy = (Screen.height - sp.y) / scale;
                float u = Mathf.Clamp01(burstT / 0.75f);
                float rad = Mathf.Lerp(22f, 150f, u);
                Color gc = burstColor; gc.a = (1f - u) * (1f - u) * .85f;
                Draw(new Rect(sx - rad, sy - rad, rad * 2f, rad * 2f), texGlow, gc);
                Draw(new Rect(sx - rad * .48f, sy - rad * .48f, rad * .96f, rad * .96f), texGlow, new Color(1f, .98f, .88f, gc.a));
            }
        }
    }

    void DrawEnding(float W, float H, Color accent)
    {
        Draw(new Rect(0, 0, W, H), texPx, new Color(0.018f, 0.028f, 0.065f, 0.74f));
        float cw = 980f, ch = 604f, cx = (W - cw) * .5f, cy = 236f;
        Draw(new Rect(cx, cy, cw, ch), texRoundWide, new Color(0.045f, 0.062f, 0.12f, 0.96f));
        Draw(new Rect(cx + 44, cy + 114, cw - 88, 1), texPx, new Color(accent.r, accent.g, accent.b, 0.38f));
        var ornament = new GUIStyle { font = fMono, fontSize = 19, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(accent.r, accent.g, accent.b, 0.95f) } };
        GUI.Label(new Rect(cx, cy + 42, cw, 32), "T W E L V E   R E A C H E S ,   R E K I N D L E D", ornament);
        var big = new GUIStyle { font = fTitle, fontSize = 86, alignment = TextAnchor.MiddleCenter, normal = { textColor = ivory } };
        Shadowed(new Rect(cx, cy + 132, cw, 120), "十二境 · 重燃", big, ivory, 3f, 3f);
        Draw(new Rect(W * .5f - 66, cy + 256, 132, 3), texPx, new Color(accent.r, accent.g, accent.b, .95f));
        var body = new GUIStyle(sBody) { fontSize = 27 };
        body.normal.textColor = new Color(0.95f, 0.94f, 0.9f, .95f);
        GUI.Label(new Rect(cx + 80, cy + 286, cw - 160, 100), "四十八枚失落的星屑，已经回到它们该在的地方。\n风从翡翠丘原出发，绕行整个世界，终于把夜色点亮。", body);
        int sec = Mathf.FloorToInt(playTime); string clock = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        var stat = new GUIStyle { font = fMono, fontSize = 21, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(accent.r, accent.g, accent.b, .96f) } };
        GUI.Label(new Rect(cx, cy + 405, cw, 40), "旅程用时  " + clock + "     ·     异境  12 / 12     ·     星屑  48 / 48", stat);
        var prompt = new GUIStyle { font = fSans, fontSize = 23, alignment = TextAnchor.MiddleCenter, normal = { textColor = ivory } };
        Draw(new Rect(W * .5f - 180, cy + 490, 360, 58), texRoundWide, new Color(accent.r, accent.g, accent.b, .88f));
        prompt.normal.textColor = ink; prompt.fontStyle = FontStyle.Bold;
        GUI.Label(new Rect(W * .5f - 180, cy + 490, 360, 58), "R   重新启程", prompt);
    }
}
