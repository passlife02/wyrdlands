using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// A quiet first-person walk across the painted continent. No objectives, counters or collectibles:
/// the landscape itself is the destination. A small editorial location card fades as you enter a biome.
/// </summary>
[RequireComponent(typeof(Camera))]
public class WyrdVoyager : MonoBehaviour
{
    WyrdRuntimeWorld world;
    WyrdWeather weather;
    Camera cam;
    Vector3 feet;
    float yaw, pitch, verticalVelocity, stridePhase, fovKick;
    bool grounded;
    int shownRealm = -1;
    float titleTime;
    float titleLength = 5.2f;
    bool captureMode;
    bool benchMode;
    string captureDir;
    Font fontBody, fontTitle;
    Texture2D shadeBottom, shadeTop;
    GUIStyle wordStyle, tinyStyle, titleStyle, englishStyle, mottoStyle, controlStyle, weatherStyle;
    float titleAlpha;

    void Awake()
    {
        world = FindObjectOfType<WyrdRuntimeWorld>();
        cam = GetComponent<Camera>();
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-wyrdExploreShot") { captureMode = true; captureDir = args[i + 1]; }
        for (int i = 0; i < args.Length; i++) if (args[i] == "-wyrdBench") benchMode = true;
    }

    void Start()
    {
        if (world == null || world.Data == null) { Debug.LogError("WYRDLANDS: painted world not initialised"); enabled = false; return; }
        world.SetTravellerCamera(cam);
        // Integrated-GPU friendly camera: no HDR/MSAA backbuffer, and fog hides the shortened far plane.
        cam.allowHDR = false; cam.allowMSAA = false; cam.farClipPlane = 1900f;
        weather = gameObject.AddComponent<WyrdWeather>();
        weather.Configure(world);
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        if (captureMode) { StartCoroutine(CaptureTour()); return; }
        if (benchMode) { StartCoroutine(Benchmark()); return; }
        Spawn(); shownRealm = world.RealmAt(feet.x, feet.z); titleTime = titleLength;
    }

    IEnumerator Benchmark()
    {
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        Spawn();
        yield return new WaitForSecondsRealtime(2.5f);
        var samples = new System.Collections.Generic.List<float>();
        float t = 0f, worst = 0f;
        while (t < 8f)
        {
            float d = Time.unscaledDeltaTime; t += d;
            if (d > 0f && d < .5f) { samples.Add(d); if (d > worst) worst = d; }
            yaw += d * 16f;
            PlaceCamera(0f);
            yield return null;
        }
        samples.Sort();
        float sum = 0f; foreach (float s in samples) sum += s;
        float avgMs = sum / Mathf.Max(1, samples.Count) * 1000f;
        float p95 = samples[Mathf.Min(samples.Count - 1, Mathf.FloorToInt(samples.Count * .95f))] * 1000f;
        Debug.Log("WYRD_BENCH frames=" + samples.Count + " avgFps=" + (1000f / avgMs).ToString("0.0") + " avgMs=" + avgMs.ToString("0.00") + " p95Ms=" + p95.ToString("0.00") + " worstMs=" + (worst * 1000f).ToString("0.00") + " visible=" + world.VisibleInstances);
        Debug.Log(world.Diagnostics());
        Application.Quit(0);
    }

    void Spawn()
    {
        var d = world.Data;
        feet = new Vector3(d.spawnX, d.HeightAt(d.spawnX, d.spawnZ) + .06f, d.spawnZ);
        yaw = d.spawnYaw; pitch = -3.2f; verticalVelocity = 0f; grounded = true;
        world.ForceRealm(world.RealmAt(feet.x, feet.z));
        world.Refresh(true);
        PlaceCamera(0f);
    }

    void Update()
    {
        if (captureMode || benchMode) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        float dt = Mathf.Min(Time.deltaTime, .05f);
        if (titleTime > 0f) titleTime -= Time.unscaledDeltaTime;

        bool looking = Cursor.lockState == CursorLockMode.Locked;
        if (looking)
        {
            yaw += Input.GetAxis("Mouse X") * 2.15f;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 1.72f, -64f, 68f);
        }
        float ix = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float iz = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
        Vector3 wish = heading * new Vector3(ix, 0f, iz);
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float speed = sprint ? 10.4f : 5.35f;
        float water = world.Data.HeightAt(feet.x, feet.z);
        if (water < .18f) speed *= Mathf.Lerp(.46f, 1f, Mathf.InverseLerp(-.55f, .18f, water));
        Vector3 next = feet + wish * speed * dt;
        if (world.Data.HeightAt(next.x, next.z) > -.62f && Mathf.Abs(next.x) < 1980f && Mathf.Abs(next.z) < 1980f)
            feet.x = next.x; feet.z = next.z;
        float floor = world.Data.HeightAt(feet.x, feet.z) + .06f;
        grounded = feet.y <= floor + .035f && verticalVelocity <= 0f;
        if (grounded)
        {
            feet.y = Mathf.Lerp(feet.y, floor, 1f - Mathf.Exp(-18f * dt));
            verticalVelocity = 0f;
            if (Input.GetKeyDown(KeyCode.Space)) { verticalVelocity = 6.5f; grounded = false; }
        }
        else
        {
            verticalVelocity -= 23.5f * dt; feet.y += verticalVelocity * dt;
            if (feet.y <= floor) { feet.y = floor; verticalVelocity = 0f; grounded = true; }
        }
        float moving = wish.magnitude * (grounded ? 1f : .32f);
        stridePhase += dt * (sprint ? 11.3f : 8.2f) * moving;
        fovKick = Mathf.Lerp(fovKick, sprint && wish.sqrMagnitude > .1f ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
        cam.fieldOfView = Mathf.Lerp(62f, 66.5f, fovKick);
        cam.transform.position = feet + Vector3.up * 1.69f;
        float bob = Mathf.Sin(stridePhase) * .032f * moving;
        float sway = Mathf.Cos(stridePhase * .5f) * .016f * moving;
        cam.transform.position += Vector3.up * bob + heading * new Vector3(sway, 0f, 0f);
        cam.transform.rotation = Quaternion.Euler(pitch + Mathf.Sin(stridePhase * 2f) * .14f * moving, yaw + Mathf.Cos(stridePhase) * .11f * moving, Mathf.Sin(stridePhase * .5f) * .12f * moving);
        world.Refresh(false);

        int r = world.RealmAt(feet.x, feet.z);
        if (r != WyrdAtlas.Ocean && r != shownRealm)
        {
            shownRealm = r; titleTime = titleLength;
        }
    }

    void PlaceCamera(float extraBob)
    {
        cam.transform.position = feet + Vector3.up * (1.69f + extraBob);
        cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    // ------------------------------------------------------------------ art direction of the quiet HUD
    void BuildHud()
    {
        fontBody = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC" }, 24);
        fontTitle = fontBody;
        shadeBottom = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++) { float t = y / 63f; shadeBottom.SetPixel(0, y, new Color(.015f, .025f, .035f, Mathf.Pow(1f - t, 2.15f) * .58f)); }
        shadeBottom.Apply();
        shadeTop = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++) { float t = y / 31f; shadeTop.SetPixel(0, y, new Color(.015f, .025f, .035f, Mathf.Pow(t, 1.9f) * .36f)); }
        shadeTop.Apply();
        wordStyle = Style(25, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        tinyStyle = Style(11, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, .72f));
        titleStyle = Style(58, FontStyle.Normal, TextAnchor.LowerLeft, Color.white);
        englishStyle = Style(15, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
        mottoStyle = Style(19, FontStyle.Normal, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, .88f));
        controlStyle = Style(14, FontStyle.Normal, TextAnchor.LowerRight, new Color(1f, 1f, 1f, .72f));
        weatherStyle = Style(17, FontStyle.Normal, TextAnchor.UpperRight, new Color(1f, 1f, 1f, .92f));
    }

    GUIStyle Style(int size, FontStyle weight, TextAnchor anchor, Color color)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, alignment = anchor, wordWrap = false, richText = false };
        if (fontBody != null) s.font = fontBody;
        s.normal.textColor = color;
        return s;
    }

    void Shadowed(Rect r, string text, GUIStyle s, float alpha, float shadow = .62f)
    {
        Color old = s.normal.textColor;
        s.normal.textColor = new Color(0f, 0f, 0f, alpha * shadow);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, s);
        s.normal.textColor = new Color(old.r, old.g, old.b, alpha);
        GUI.Label(r, text, s);
        s.normal.textColor = old;
    }

    void OnGUI()
    {
        if (wordStyle == null) BuildHud();
        if (fontBody == null || captureMode == false && Event.current.type != EventType.Repaint) return;
        float w = Screen.width, h = Screen.height, k = Mathf.Max(.72f, w / 1600f);
        if (Event.current.type == EventType.Repaint)
        {
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(.22f, 1f, captureMode ? 1f : titleAlpha));
            GUI.DrawTexture(new Rect(0, h - 240f * k, w, 240f * k), shadeBottom, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 0, w, 104f * k), shadeTop, ScaleMode.StretchToFill, true);
        }
        // small field-journal wordmark
        float x = 58f * k, y = 33f * k;
        if (Event.current.type == EventType.Repaint)
        {
            GUI.color = new Color(1f, .78f, .55f, .96f); GUI.DrawTexture(new Rect(x, y + 3f * k, 4f * k, 42f * k), Texture2D.whiteTexture); GUI.color = Color.white;
        }
        Shadowed(new Rect(x + 18f * k, y, 360f * k, 34f * k), "WYRDLANDS", wordStyle, .97f);
        Shadowed(new Rect(x + 20f * k, y + 29f * k, 420f * k, 20f * k), "AN UNTAMED WILDERNESS  /  FIELD NOTES", tinyStyle, .72f);

        float dt = Time.unscaledDeltaTime;
        float age = titleLength - titleTime;
        float target = (titleTime > 0f && shownRealm >= 0 && shownRealm < 6) ? Mathf.Clamp01(age / .55f) * Mathf.Clamp01(titleTime / .85f) : 0f;
        titleAlpha = captureMode ? 1f : target;
        if (titleAlpha > .002f && shownRealm >= 0 && shownRealm < 6)
        {
            var realm = WyrdAtlas.Realms[shownRealm];
            Color accent = Color.Lerp(realm.accent, Color.white, .12f);
            float baseY = h - 176f * k + (1f - titleAlpha) * 10f;
            float left = 64f * k;
            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = new Color(accent.r, accent.g, accent.b, titleAlpha * .95f);
                GUI.DrawTexture(new Rect(left, baseY - 58f * k, 40f * k, 3f * k), Texture2D.whiteTexture); GUI.color = Color.white;
            }
            englishStyle.normal.textColor = new Color(accent.r, accent.g, accent.b, 1f);
            Shadowed(new Rect(left + 2f, baseY - 55f * k, 760f * k, 24f * k), string.Format("REACH {0:00} / 06     ·     {1}", shownRealm + 1, realm.english), englishStyle, titleAlpha, .5f);
            Shadowed(new Rect(left - 3f * k, baseY - 30f * k, 900f * k, 80f * k), realm.name, titleStyle, titleAlpha, .6f);
            Shadowed(new Rect(left + 2f, baseY + 57f * k, 820f * k, 34f * k), realm.motto, mottoStyle, titleAlpha * .92f, .55f);
            // tiny quiet progress ticks replace counters and maps
            if (Event.current.type == EventType.Repaint)
            {
                for (int i = 0; i < 6; i++)
                {
                    bool on = i == shownRealm;
                    GUI.color = on ? new Color(accent.r, accent.g, accent.b, titleAlpha) : new Color(1f, 1f, 1f, titleAlpha * .25f);
                    GUI.DrawTexture(new Rect(left + 2f + i * 22f * k, baseY + 98f * k, on ? 18f * k : 14f * k, 2f * k), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
            }
        }
        if (weather != null)
        {
            int hh = Mathf.FloorToInt(weather.hour) % 24, mm = Mathf.FloorToInt((weather.hour - Mathf.Floor(weather.hour)) * 60f);
            Shadowed(new Rect(w - 520f * k, 38f * k, 462f * k, 28f * k), string.Format("{0:00}:{1:00}     {2}", hh, mm, weather.Label), weatherStyle, .92f, .72f);
        }
        Shadowed(new Rect(w - 1190f * k, h - 48f * k, 1143f * k, 22f * k), "W A S D  walk     Shift  run     Space  leap     Mouse  look     T  +3 hours     R  weather     G  clock     Esc  release cursor", controlStyle, .74f, .6f);
    }

    IEnumerator CaptureTour()
    {
        Directory.CreateDirectory(captureDir);
        string[] names = {
            "verdant_woodland", "aurelian_goldwood", "gloamfen_mire", "frostfang_peaks", "sunscar_prairie", "cindersoul_barrens",
            "rainwood_rain", "goldwood_mist", "blackwater_toxic_vapour", "rimefang_snowfall", "windscar_sandstorm", "ashfall_eruption",
            "cycle_dawn", "cycle_noon", "cycle_dusk", "cycle_night", "thunderstrike" };
        int[] realmOf = { 0,1,2,3,4,5, 0,1,2,3,4,5, 0,0,0,0,0 };
        WyrdWeatherKind[] kindOf = {
            WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear,
            WyrdWeatherKind.Rain, WyrdWeatherKind.Mist, WyrdWeatherKind.ToxicMist, WyrdWeatherKind.Snow, WyrdWeatherKind.Sandstorm, WyrdWeatherKind.Ashfall,
            WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Clear, WyrdWeatherKind.Thunder };
        float[] hourOf = { 7.35f, 7.15f, 10.5f, 8.3f, 7.6f, 17.1f, 8.45f, 6.72f, 16.8f, 9.6f, 13.8f, 17.75f, 6.20f, 12f, 17.85f, 23.15f, 16.4f };
        float[] sunFraming = { -17f, 17f, -20f, 15f, 18f, -16f };
        float[] pitchOf = { -1.5f, 1.2f, -1.5f, -1.5f, 1.2f, -18f };
        bool[] landmarkAim = { true, false, true, true, false, true };
        string report = "WYRDLANDS living wilderness tour\n";
        yield return new WaitForSecondsRealtime(.5f);
        for (int i = 0; i < names.Length; i++)
        {
            var d = world.Data; int realm = realmOf[i]; var kind = kindOf[i];
            weather.SetSnapshot(kind, hourOf[i]);
            feet = new Vector3(d.viewX[realm], d.HeightAt(d.viewX[realm], d.viewZ[realm]) + .06f, d.viewZ[realm]);
            pitch = pitchOf[realm]; verticalVelocity = 0f; grounded = true; cam.fieldOfView = 62f;
            if (landmarkAim[realm]) yaw = d.viewYaw[realm];
            world.SetTravellerCamera(cam); world.ForceRealm(realm); shownRealm = realm; titleTime = titleLength; world.Refresh(true);
            // Let the sky controller orient the sun first, then frame the authored view toward the light.
            yield return null;
            if (!landmarkAim[realm])
            {
                Vector3 toSun = weather.SunDirection;
                yaw = Mathf.Atan2(toSun.x, toSun.z) * Mathf.Rad2Deg + sunFraming[realm];
            }
            PlaceCamera(0f); world.SetTravellerCamera(cam); world.Refresh(true);
            yield return new WaitForSecondsRealtime(kind == WyrdWeatherKind.Thunder ? .95f : .78f);
            // The eruption plume is a continuous column: let it build before the still is taken.
            if (realm == 5) yield return new WaitForSecondsRealtime(kind == WyrdWeatherKind.Ashfall ? 4.4f : 5.2f);
            if (i == 11) Debug.Log("WYRD_PLUME " + weather.PlumeDiagnostics());
            if (kind == WyrdWeatherKind.Thunder) { weather.StrikeForCapture(); yield return new WaitForSecondsRealtime(.095f); }
            else yield return new WaitForEndOfFrame();
            if (kind == WyrdWeatherKind.Thunder) yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); tex.Apply();
            string path = Path.Combine(captureDir, i.ToString("00") + "_" + names[i] + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex);
            report += names[i] + " realm=" + realm + " weather=" + kind + " clock=" + hourOf[i].ToString("0.00") + " at " + feet.x.ToString("0") + "," + feet.z.ToString("0") + " h=" + world.Data.HeightAt(feet.x, feet.z).ToString("0.0") + " instances=" + world.VisibleInstances + " chunks=" + world.LiveChunks + "\n";
            yield return new WaitForEndOfFrame();
        }
        weather.ReleaseSnapshot();
        report += world.Diagnostics();
        report += "TOUR_OK shots=" + names.Length + "\n";
        File.WriteAllText(Path.Combine(captureDir, "tour.log"), report);
        Debug.Log("WYRDLANDS LIVING WORLD TOUR_OK shots=" + names.Length);
        Application.Quit();
    }
}
