using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public enum WyrdWeatherKind { Clear, Rain, Thunder, Mist, ToxicMist, Sandstorm, Snow, Ashfall }

/// <summary>
/// A living sky over the continent: local time turns the sun and sky-dome palette;
/// each ecology has its own weather, particle systems, and occasional extremes.
/// T: +3 h   R: cycle weather   G: pause / resume the clock
/// </summary>
[DefaultExecutionOrder(500)]
public class WyrdWeather : MonoBehaviour
{
    WyrdRuntimeWorld world;
    Camera cam;
    Light sun;
    public WyrdWeatherKind mode { get; private set; }
    public float hour { get; private set; } = 7.25f;
    public int season { get; private set; } = 1;
    public Vector2 WindDirection { get; private set; } = new Vector2(.72f, .70f);
    public float WindStrength { get; private set; } = 1f;
    public float SeasonClock { get; private set; }
    public void SetSeason(int s) { season = ((s % 4) + 4) % 4; }
    public float dayLength = 360f;
    public bool timeFlows = true;
    bool hold; WyrdWeatherKind holdMode; float holdHour;
    bool manualActive; float manualTimer; WyrdWeatherKind manualMode; int manualIndex = 0;
    WyrdWeatherKind autoMode; float eventClock; int lastRealm = -1;
    bool ready;
    ParticleSystem rainPs, snowPs, puffPs, plumePs, sparkPs;
    Material rainMat, snowMat, puffMat, plumeMat, sparkMat;
    Texture2D soft;
    WyrdWeatherKind visualMode = (WyrdWeatherKind)(-1);
    float flash; float flashClock = 2.3f; float thunderDelay = -1f; float rumble = 1f;
    AudioSource thunderSource; AudioClip thunderClip;
    float eruptionPulse; float eruptionClock = 3.5f;

    public Vector3 SunDirection { get { return sun != null ? -sun.transform.forward : Vector3.up; } }
    public bool Frozen { get { return hold; } }

    public string Label
    {
        get
        {
            switch (mode)
            {
                case WyrdWeatherKind.Rain: return "山雨  ·  RAIN";
                case WyrdWeatherKind.Thunder: return "雷暴  ·  THUNDERHEAD";
                case WyrdWeatherKind.Mist: return "晨雾  ·  MIST";
                case WyrdWeatherKind.ToxicMist: return "瘴气  ·  MIRE VAPOUR";
                case WyrdWeatherKind.Sandstorm: return "沙暴  ·  DUST SQUALL";
                case WyrdWeatherKind.Snow: return "风雪  ·  SNOWFALL";
                case WyrdWeatherKind.Ashfall: return "火山灰  ·  ERUPTION";
                default: return "晴  ·  CLEAR";
            }
        }
    }

    public void Configure(WyrdRuntimeWorld w)
    {
        world = w; cam = GetComponent<Camera>(); if (cam == null) cam = Camera.main; sun = RenderSettings.sun; if (cam != null) cam.depthTextureMode |= DepthTextureMode.Depth;
        EnsureInit();
    }

    void EnsureInit()
    {
        if (ready || world == null || cam == null) return;
        sun = RenderSettings.sun; if (sun == null) sun = FindObjectOfType<Light>();
        BuildSoftTexture();
        Material baseMote = world.weatherMoteMaterial != null ? world.weatherMoteMaterial : new Material(Shader.Find("Sprites/Default"));
        rainMat = MakeMote(baseMote, Texture2D.whiteTexture, 1.05f);
        snowMat = MakeMote(baseMote, soft, 1.0f);
        puffMat = MakeMote(baseMote, soft, .92f);
        plumeMat = MakeMote(baseMote, soft, .72f);
        sparkMat = MakeMote(baseMote, soft, 1.75f);
        BuildRain(); BuildSnow(); BuildPuffs(); BuildVolcanoPlume();
        var sgo = new GameObject("Wyrd thunder voice"); sgo.transform.position = cam.transform.position + Vector3.up * 35f;
        thunderSource = sgo.AddComponent<AudioSource>(); thunderSource.playOnAwake = false; thunderSource.spatialBlend = 0f; thunderSource.volume = .55f;
        thunderClip = BuildThunderClip(); thunderSource.clip = thunderClip;
        ready = true;
    }

    Material MakeMote(Material source, Texture2D tex, float emission)
    {
        var m = new Material(source); m.SetTexture("_MainTex", tex); m.SetColor("_Color", Color.white);
        if (m.HasProperty("_Emission")) m.SetFloat("_Emission", emission); return m;
    }

    void BuildSoftTexture()
    {
        soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Wyrd weather soft billboard", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[64 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            float dx = (x + .5f) / 32f - 1f, dy = (y + .5f) / 32f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
            float grain = .78f + .22f * Mathf.PerlinNoise(x * .19f + 7.1f, y * .19f + 3.8f);
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.65f) * grain;
            px[y * 64 + x] = new Color(1f, 1f, 1f, a);
        }
        soft.SetPixels(px); soft.Apply();
    }

    AudioClip BuildThunderClip()
    {
        int sr = 22050, n = Mathf.RoundToInt(sr * 3.4f); var data = new float[n]; var rng = new System.Random(2341);
        float brown = 0f, crack = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr, white = (float)(rng.NextDouble() * 2.0 - 1.0);
            brown = (brown + .018f * white) / 1.018f;
            if (t < .55f && rng.NextDouble() < .008) crack = .85f;
            crack *= .994f;
            float env = Mathf.Exp(-t * 1.25f) * Mathf.Clamp01(t * 32f);
            float envelope = env * (.72f + .28f * Mathf.Sin(t * 19f) * Mathf.Sin(t * 5.3f));
            data[i] = Mathf.Clamp(brown * 24f * envelope + crack * white * (.2f + envelope) * .55f, -1f, 1f);
        }
        var clip = AudioClip.Create("Wyrd procedural thunder", n, 1, sr, false); clip.SetData(data, 0); return clip;
    }

    ParticleSystem MakeSystem(string name, Material mat)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.playOnAwake = false; main.duration = 5f; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        return ps;
    }

    void BuildRain()
    {
        rainPs = MakeSystem("Weather - rain curtain", rainMat);
        var main = rainPs.main; main.maxParticles = 7000; main.startLifetime = 1.12f; main.startSpeed = new ParticleSystem.MinMaxCurve(25f, 35f);
        main.startSize = new ParticleSystem.MinMaxCurve(.012f, .027f); main.startColor = new Color(.78f, .87f, .96f, .28f); main.gravityModifier = .06f;
        var em = rainPs.emission; em.rateOverTime = 0f; em.enabled = true;
        var sh = rainPs.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(66f, 66f, 1.5f); sh.rotation = new Vector3(90f, 0f, 0f);
        var r = rainPs.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .031f; r.lengthScale = 1.0f; r.alignment = ParticleSystemRenderSpace.View;
        var noise = rainPs.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .2f; noise.scrollSpeed = .22f;
    }

    void BuildSnow()
    {
        snowPs = MakeSystem("Weather - drifting snow", snowMat);
        var main = snowPs.main; main.maxParticles = 3800; main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(.075f, .22f); main.startColor = new Color(.96f, .98f, 1f, .96f); main.gravityModifier = .012f;
        var em = snowPs.emission; em.rateOverTime = 0f; em.enabled = true;
        var sh = snowPs.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 60f, 2f); sh.rotation = new Vector3(84f, 0f, 11f);
        var r = snowPs.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.View;
        var noise = snowPs.noise; noise.enabled = true; noise.strength = .72f; noise.frequency = .23f; noise.scrollSpeed = .24f;
    }

    void BuildPuffs()
    {
        puffPs = MakeSystem("Weather - low air & dust", puffMat);
        var main = puffPs.main; main.maxParticles = 520; main.startLifetime = 5f; main.startSpeed = 1f; main.startSize = 12f; main.startColor = Color.white; main.gravityModifier = 0f;
        var em = puffPs.emission; em.rateOverTime = 0f; em.enabled = true;
        var sh = puffPs.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 26f; sh.radiusThickness = 1f; sh.rotation = Vector3.zero;
        var col = puffPs.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.82f, .16f), new GradientAlphaKey(.72f, .62f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var r = puffPs.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.View;
        var noise = puffPs.noise; noise.enabled = true; noise.strength = .9f; noise.frequency = .17f; noise.scrollSpeed = .22f;
    }

    void BuildVolcanoPlume()
    {
        plumePs = MakeSystem("Cindersoul - eruption plume", plumeMat);
        var main = plumePs.main; main.maxParticles = 520; main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f); main.startSpeed = new ParticleSystem.MinMaxCurve(28f, 48f);
        main.startSize = new ParticleSystem.MinMaxCurve(28f, 66f); main.startColor = new Color(.18f, .125f, .115f, .82f); main.gravityModifier = -.055f;
        var em = plumePs.emission; em.enabled = true; em.rateOverTime = 18f;
        var sh = plumePs.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 17f; sh.radius = 12f; sh.rotation = new Vector3(-90f, 0f, 0f);
        var col = plumePs.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(.95f,.40f,.16f), 0f), new GradientColorKey(new Color(.30f,.21f,.18f), .22f), new GradientColorKey(new Color(.115f,.10f,.105f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.88f, .08f), new GradientAlphaKey(.66f, .5f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var r = plumePs.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.View;
        var noise = plumePs.noise; noise.enabled = true; noise.strength = 4.2f; noise.frequency = .085f; noise.scrollSpeed = .16f;
        plumePs.transform.position = new Vector3(WyrdSculpt.VolcanoCentre.x, WyrdSculpt.LavaY + 2f, WyrdSculpt.VolcanoCentre.y);

        sparkPs = MakeSystem("Cindersoul - incandescent ejecta", sparkMat);
        var sm = sparkPs.main; sm.maxParticles = 1100; sm.startLifetime = new ParticleSystem.MinMaxCurve(2.1f, 4.2f); sm.startSpeed = new ParticleSystem.MinMaxCurve(30f, 68f);
        sm.startSize = new ParticleSystem.MinMaxCurve(1.7f, 4.4f); sm.startColor = new Color(1f, .31f, .065f, 1f); sm.gravityModifier = -.095f;
        var se = sparkPs.emission; se.enabled = true; se.rateOverTime = 130f;
        var ss = sparkPs.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 24f; ss.radius = 8f; ss.rotation = new Vector3(-90f, 0f, 0f);
        var sc = sparkPs.colorOverLifetime; sc.enabled = true; var sg = new Gradient();
        sg.SetKeys(new[] { new GradientColorKey(new Color(1f,.85f,.48f), 0f), new GradientColorKey(new Color(1f,.36f,.08f), .5f), new GradientColorKey(new Color(.65f,.12f,.03f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .06f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0f, 1f) });
        sc.color = new ParticleSystem.MinMaxGradient(sg);
        var sr = sparkPs.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = .018f; sr.lengthScale = 1.1f; sr.alignment = ParticleSystemRenderSpace.View;
        var sn = sparkPs.noise; sn.enabled = true; sn.strength = 2.8f; sn.frequency = .3f; sn.scrollSpeed = .3f;
        sparkPs.transform.position = plumePs.transform.position;
        plumePs.Play(); sparkPs.Play();
    }

    // ------------------------------------------------------------ natural schedule
    static WyrdWeatherKind Opening(int realm)
    {
        switch (realm) { case 0: return WyrdWeatherKind.Rain; case 1: return WyrdWeatherKind.Mist; case 2: return WyrdWeatherKind.ToxicMist; case 3: return WyrdWeatherKind.Snow; case 4: return WyrdWeatherKind.Sandstorm; default: return WyrdWeatherKind.Ashfall; }
    }

    static WyrdWeatherKind NextWeather(int realm, WyrdWeatherKind previous)
    {
        float x = Random.value; WyrdWeatherKind pick;
        if (realm == 0) pick = x < .34f ? WyrdWeatherKind.Rain : x < .57f ? WyrdWeatherKind.Thunder : x < .76f ? WyrdWeatherKind.Mist : WyrdWeatherKind.Clear;
        else if (realm == 1) pick = x < .29f ? WyrdWeatherKind.Mist : x < .45f ? WyrdWeatherKind.Rain : x < .54f ? WyrdWeatherKind.Thunder : WyrdWeatherKind.Clear;
        else if (realm == 2) pick = x < .52f ? WyrdWeatherKind.ToxicMist : x < .74f ? WyrdWeatherKind.Mist : x < .86f ? WyrdWeatherKind.Rain : WyrdWeatherKind.Clear;
        else if (realm == 3) pick = x < .55f ? WyrdWeatherKind.Snow : x < .70f ? WyrdWeatherKind.Mist : WyrdWeatherKind.Clear;
        else if (realm == 4) pick = x < .24f ? WyrdWeatherKind.Sandstorm : x < .42f ? WyrdWeatherKind.Mist : x < .48f ? WyrdWeatherKind.Thunder : WyrdWeatherKind.Clear;
        else pick = x < .46f ? WyrdWeatherKind.Ashfall : x < .65f ? WyrdWeatherKind.Mist : x < .73f ? WyrdWeatherKind.Thunder : WyrdWeatherKind.Clear;
        if (pick == previous && pick != WyrdWeatherKind.Clear) pick = WyrdWeatherKind.Clear;
        return pick;
    }

    static float Duration(WyrdWeatherKind k)
    {
        switch (k)
        {
            case WyrdWeatherKind.Clear: return Random.Range(15f, 25f);
            case WyrdWeatherKind.Mist: return Random.Range(22f, 34f);
            default: return Random.Range(26f, 40f);
        }
    }

    static readonly WyrdWeatherKind[] Cycle = { WyrdWeatherKind.Clear, WyrdWeatherKind.Rain, WyrdWeatherKind.Thunder, WyrdWeatherKind.Mist, WyrdWeatherKind.ToxicMist, WyrdWeatherKind.Sandstorm, WyrdWeatherKind.Snow, WyrdWeatherKind.Ashfall };
    public void SetSnapshot(WyrdWeatherKind k, float atHour) { EnsureInit(); hold = true; holdMode = k; holdHour = ((atHour % 24f) + 24f) % 24f; flashClock = .5f; }
    public void ReleaseSnapshot() { hold = false; lastRealm = -1; }
    public void StrikeForCapture() { flash = 1f; thunderDelay = -1f; if (thunderSource != null && thunderClip != null) thunderSource.PlayOneShot(thunderClip, .6f); }

    // ------------------------------------------------------------ main clock
    void LateUpdate()
    {
        if (world == null || world.Data == null) return;
        EnsureInit(); if (!ready) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        if (!captureMode())
        {
            if (Input.GetKeyDown(KeyCode.T)) { hour = (hour + 3f) % 24f; }
            if (Input.GetKeyDown(KeyCode.G)) timeFlows = !timeFlows;
            if (Input.GetKeyDown(KeyCode.R)) { manualIndex = (manualIndex + 1) % Cycle.Length; manualMode = Cycle[manualIndex]; manualActive = true; manualTimer = 28f; }
            if (Input.GetKeyDown(KeyCode.K)) season = (season + 1) % 4;
        }
        int realm = hold ? world.CurrentRealm : world.CurrentRealm;
        if (hold) { hour = holdHour; mode = holdMode; }
        else
        {
            if (timeFlows && !captureMode()) hour = (hour + dt * 24f / dayLength) % 24f;
            if (realm != lastRealm) { lastRealm = realm; autoMode = Opening(realm); eventClock = Duration(autoMode); manualActive = false; }
            if (manualActive) { manualTimer -= dt; if (manualTimer <= 0f) manualActive = false; }
            eventClock -= dt;
            if (manualActive) mode = manualMode;
            else
            {
                if (eventClock <= 0f) { autoMode = NextWeather(realm, autoMode); eventClock = Duration(autoMode); }
                mode = autoMode;
            }
        }

        // Electric storm: irregular double-flicker and delayed thunder rumble.
        if (mode == WyrdWeatherKind.Thunder)
        {
            if (hold && flash > 0f) { }
            else
            {
                flashClock -= dt;
                if (flashClock <= 0f)
                {
                    flash = Mathf.Max(flash, 1f); flashClock = Random.Range(3.3f, 7.2f); thunderDelay = Random.Range(.45f, 1.1f);
                    if (flashClock < 4.6f) flashClock = Random.Range(4.6f, 7f);
                }
                flash = Mathf.Max(0f, flash - dt * (flash > .48f ? 1.4f : 6.8f));
            }
            if (thunderDelay > 0f) { thunderDelay -= dt; if (thunderDelay <= 0f && thunderSource != null && thunderClip != null) { thunderSource.PlayOneShot(thunderClip, Random.Range(.55f, .9f)); } }
        }
        else { flash = 0f; thunderDelay = -1f; if (mode == WyrdWeatherKind.Rain) flashClock = Mathf.Max(flashClock, .8f); }

        if (mode != visualMode) { visualMode = mode; ApplyParticles(mode); }
        if (!hold && timeFlows && !captureMode()) { SeasonClock += dt / 95f; if (SeasonClock >= 1f) { SeasonClock -= 1f; season = (season + 1) % 4; } }
        PositionParticles(dt);
        ApplyAtmosphere(realm, dt);
    }

    bool captureMode()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-wyrdExploreShot") return true;
        return false;
    }

    // ------------------------------------------------------------ particle configuration
    void ApplyParticles(WyrdWeatherKind k)
    {
        if (rainPs == null) return;
        rainPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        snowPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        puffPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        switch (k)
        {
            case WyrdWeatherKind.Rain:
            case WyrdWeatherKind.Thunder:
            {
                var main = rainPs.main; bool storm = k == WyrdWeatherKind.Thunder;
                main.startSpeed = storm ? new ParticleSystem.MinMaxCurve(29f, 40f) : new ParticleSystem.MinMaxCurve(22f, 32f);
                main.startSize = storm ? new ParticleSystem.MinMaxCurve(.014f, .030f) : new ParticleSystem.MinMaxCurve(.011f, .024f);
                main.startColor = storm ? new Color(.76f, .85f, 1f, .34f) : new Color(.78f, .87f, .96f, .25f);
                main.startLifetime = storm ? .92f : 1.12f;
                var em = rainPs.emission; em.rateOverTime = storm ? 3200f : 1550f;
                rainPs.Play();
                break;
            }
            case WyrdWeatherKind.Snow:
            {
                var em = snowPs.emission; em.rateOverTime = 520f;
                snowPs.Play();
                break;
            }
            case WyrdWeatherKind.Mist:
            case WyrdWeatherKind.ToxicMist:
            case WyrdWeatherKind.Sandstorm:
            case WyrdWeatherKind.Ashfall:
                ConfigurePuffs(k); break;
        }
    }

    void ConfigurePuffs(WyrdWeatherKind k)
    {
        var main = puffPs.main; var sh = puffPs.shape; var em = puffPs.emission;
        var vel = puffPs.velocityOverLifetime; var noise = puffPs.noise; var r = puffPs.GetComponent<ParticleSystemRenderer>();
        vel.enabled = false; noise.enabled = false; r.renderMode = ParticleSystemRenderMode.Billboard;
        sh.rotation = Vector3.zero; sh.radiusThickness = 1f;
        if (k == WyrdWeatherKind.Mist || k == WyrdWeatherKind.ToxicMist)
        {
            bool toxic = k == WyrdWeatherKind.ToxicMist;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9f); main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .62f);
            main.startSize = new ParticleSystem.MinMaxCurve(9f, 22f); main.startColor = toxic ? new Color(.55f, .76f, .43f, .36f) : new Color(.78f, .84f, .87f, .32f);
            sh.radius = 29f; em.rateOverTime = toxic ? 43f : 32f; puffPs.Play();
        }
        else if (k == WyrdWeatherKind.Sandstorm)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.7f); main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(7f, 17f);
            main.startColor = new Color(.78f, .60f, .39f, .55f); sh.radius = 31f; em.rateOverTime = 170f;
            vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(10f, 20f); vel.y = new ParticleSystem.MinMaxCurve(-.55f, 1.4f); vel.z = new ParticleSystem.MinMaxCurve(4f, 10f);
            noise.enabled = true; noise.strength = 3.1f; noise.frequency = .22f; noise.scrollSpeed = .5f;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .026f; r.lengthScale = 1.45f; puffPs.Play();
        }
        else
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7.2f); main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, 1.15f); main.startSize = new ParticleSystem.MinMaxCurve(1.7f, 6.5f);
            main.startColor = new Color(.34f, .255f, .235f, .66f); sh.radius = 31f; em.rateOverTime = 125f;
            vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(-5.2f, -1.5f); vel.y = new ParticleSystem.MinMaxCurve(-3.1f, -1.2f); vel.z = new ParticleSystem.MinMaxCurve(-4.4f, -.4f);
            noise.enabled = true; noise.strength = 1.3f; noise.frequency = .32f; noise.scrollSpeed = .35f;
            r.renderMode = ParticleSystemRenderMode.Billboard; puffPs.Play();
        }
    }

    void PositionParticles(float dt)
    {
        Vector3 eye = cam.transform.position;
        rainPs.transform.position = eye + Vector3.up * 17f;
        snowPs.transform.position = eye + Vector3.up * 18f;
        puffPs.transform.position = eye + Vector3.down * 1.1f;
        // The caldera is alive whenever the traveller stands in Cindersoul; storms force a full eruption.
        bool erupting = mode == WyrdWeatherKind.Ashfall;
        bool burning = erupting || world.CurrentRealm == 5;
        eruptionClock -= dt;
        if (eruptionClock <= 0f) { eruptionClock = Random.Range(5.8f, 10.5f); if (burning) eruptionPulse = 1f; }
        eruptionPulse = Mathf.Max(0f, eruptionPulse - dt * .55f);
        float boost = burning ? 1f + 1.7f * Mathf.Pow(eruptionPulse, 1.5f) : .3f;
        var pe = plumePs.emission; pe.rateOverTime = (erupting ? 27f : (burning ? 15f : 7f)) * boost;
        var se = sparkPs.emission; se.rateOverTime = (erupting ? 150f : (burning ? 72f : 42f)) * boost;
        if (eruptionPulse > .96f && burning) { sparkPs.Emit(erupting ? 170 : 75); plumePs.Emit(erupting ? 52 : 24); }
    }

    public string PlumeDiagnostics()
    {
        var parts = new ParticleSystem.Particle[plumePs.particleCount];
        int n = plumePs.GetParticles(parts);
        string s = "plumeN=" + n + " rate=" + plumePs.emission.rateOverTime.constant + " active=" + plumePs.isPlaying;
        if (n > 0)
        {
            Vector3 min = parts[0].position, max = min; float life = 0f;
            for (int i = 0; i < n; i++) { min = Vector3.Min(min, parts[i].position); max = Vector3.Max(max, parts[i].position); life += parts[i].remainingLifetime; }
            s += " min=" + min.ToString("F1") + " max=" + max.ToString("F1") + " avgLife=" + (life / n).ToString("F1");
        }
        return s + " sparks=" + sparkPs.particleCount;
    }

    // ------------------------------------------------------------ light, dome, water, air
    static Color Mul(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a); }
    static Color Mul(Color a, float k) { return new Color(a.r * k, a.g * k, a.b * k, a.a); }

    void ApplyAtmosphere(int realm, float dt)
    {
        var a = WyrdAtlas.Realms[realm];
        float seasonElev = season == 0 ? 1f : season == 1 ? 1.13f : season == 2 ? .94f : .78f;
        float elevation = Mathf.Sin((hour - 6f) / 12f * Mathf.PI) * 58f * seasonElev + (season == 1 ? 4f : season == 3 ? -3f : season == 2 ? -1f : 0f);
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4f, 7f, elevation));
        float night = 1f - daylight;
        float horizon = daylight * (1f - Mathf.Clamp01(elevation / 22f));

        Color skyTop = a.skyTop, skyMid = a.skyMid, skyBottom = a.skyBottom, cloud = a.cloudColor;
        // Seasonal colour grading of the same per-reach climate: fresh spring, warm summer, copper autumn, cold winter.
        Color seasonGrade = season == 0 ? new Color(.94f,1.03f,.98f) : season == 1 ? new Color(1.045f,1.015f,.94f) : season == 2 ? new Color(1.085f,.96f,.83f) : new Color(.86f,.94f,1.08f);
        skyTop = Mul(skyTop, seasonGrade); skyMid = Mul(skyMid, seasonGrade); skyBottom = Mul(skyBottom, seasonGrade); cloud = Mul(cloud, Color.Lerp(Color.white, seasonGrade, .62f));
        float[] seasonSky = { .98f, 1.04f, .95f, .83f };
        Color nightTop = new Color(.028f, .052f, .125f), nightMid = new Color(.058f, .092f, .19f), nightBottom = new Color(.13f, .175f, .27f), nightCloud = new Color(.16f, .20f, .29f);
        skyTop = Color.Lerp(nightTop, skyTop, daylight); skyMid = Color.Lerp(nightMid, skyMid, daylight); skyBottom = Color.Lerp(nightBottom, skyBottom, daylight); cloud = Color.Lerp(nightCloud, cloud, daylight);
        Color emberWash = new Color(.98f, .52f, .32f);
        skyBottom = Color.Lerp(skyBottom, Color.Lerp(skyBottom, emberWash, .48f), horizon);
        cloud = Color.Lerp(cloud, new Color(.98f, .69f, .55f), horizon * .33f);

        Color sunTone = Color.Lerp(new Color(1f, .68f, .45f), Color.white, Mathf.Clamp01(elevation / 36f));
        Color sunTint = a.sunColor; float sunMul = 1f, ambMul = 1f, cloudMul = 1f, fogMul = 1f, fogBlend = 0f, skyBlend = 0f;
        Color skyTint = Color.white, fogTarget = Color.white, ambTint = Color.white;
        switch (mode)
        {
            case WyrdWeatherKind.Rain:
                sunMul=.43f; ambMul=.84f; cloudMul=1.25f; fogMul=2.9f; fogBlend=.62f; fogTarget=new Color(.63f,.70f,.79f); skyTint=new Color(.68f,.75f,.86f); skyBlend=.82f; ambTint=new Color(.86f,.91f,1f); break;
            case WyrdWeatherKind.Thunder:
                sunMul=.27f; ambMul=.66f; cloudMul=1.62f; fogMul=3.8f; fogBlend=.78f; fogTarget=new Color(.50f,.59f,.75f); skyTint=new Color(.40f,.48f,.65f); skyBlend=.92f; ambTint=new Color(.74f,.81f,1f); break;
            case WyrdWeatherKind.Mist:
                sunMul=.58f; ambMul=.96f; cloudMul=.58f; fogMul=8.2f; fogBlend=.86f; fogTarget=new Color(.76f,.81f,.82f); skyTint=new Color(.82f,.86f,.87f); skyBlend=.48f; break;
            case WyrdWeatherKind.ToxicMist:
                sunMul=.44f; ambMul=.90f; cloudMul=.68f; fogMul=6.4f; fogBlend=.9f; fogTarget=new Color(.42f,.56f,.33f); skyTint=new Color(.54f,.67f,.47f); skyBlend=.8f; ambTint=new Color(.80f,.94f,.71f); break;
            case WyrdWeatherKind.Sandstorm:
                sunMul=.43f; ambMul=.97f; cloudMul=.38f; fogMul=7.8f; fogBlend=.93f; fogTarget=new Color(.74f,.55f,.34f); skyTint=new Color(.78f,.60f,.39f); skyBlend=.88f; ambTint=new Color(1f,.88f,.72f); break;
            case WyrdWeatherKind.Snow:
                sunMul=.64f; ambMul=1.02f; cloudMul=1.12f; fogMul=2.7f; fogBlend=.56f; fogTarget=new Color(.82f,.88f,.93f); skyTint=new Color(.84f,.90f,.97f); skyBlend=.46f; ambTint=new Color(.92f,.96f,1f); break;
            case WyrdWeatherKind.Ashfall:
                sunMul=.39f; ambMul=.62f; cloudMul=1.18f; fogMul=4.8f; fogBlend=.86f; fogTarget=new Color(.45f,.29f,.24f); skyTint=new Color(.76f,.47f,.38f); skyBlend=.84f; ambTint=new Color(1f,.72f,.60f); break;
        }

        Color shadedSkyTop = Color.Lerp(skyTop, Mul(skyTop, skyTint), skyBlend), shadedMid = Color.Lerp(skyMid, Mul(skyMid, skyTint), skyBlend), shadedBottom = Color.Lerp(skyBottom, Mul(skyBottom, skyTint), skyBlend), shadedCloud = Color.Lerp(cloud, Mul(cloud, skyTint), skyBlend);
        shadedCloud = Mul(shadedCloud, cloudMul);
        float cloudAmount = Mathf.Lerp(a.cloudAmount * .45f, a.cloudAmount, daylight) * cloudMul;
        Color finalSun = Mul(sunTint, sunTone);
        Color fogBase = Color.Lerp(new Color(.075f,.10f,.155f), a.fogColor, daylight);
        Color finalFog = Color.Lerp(fogBase, Mul(fogTarget, Mathf.Lerp(.22f,.88f,daylight)), fogBlend);
        Color finalAmb = Mul(ambTint, Mathf.Lerp(.42f, 1f, daylight) * ambMul);
        finalAmb = Mul(finalAmb, season == 3 ? new Color(.88f,.94f,1.09f) : season == 1 ? new Color(1.04f,1.01f,.95f) : season == 2 ? new Color(1.03f,.96f,.9f) : new Color(.96f,1.01f,1f));
        float fogDensity = a.fogDensity * fogMul * Mathf.Lerp(1.2f,1f,daylight);
        float waterRough = .18f + .24f * a.fogDensity * 190f; // preserved from authored sea, strengthened below for rain
        if (mode == WyrdWeatherKind.Rain || mode == WyrdWeatherKind.Thunder) waterRough = .46f;
        if (mode == WyrdWeatherKind.Sandstorm) waterRough = .35f;

        if (sun != null)
        {
            if (daylight > .01f)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, 2.2f), a.sunEuler.y, 0f);
                sun.color = finalSun; sun.intensity = a.sunIntensity * Mathf.Lerp(.12f, 1f, daylight) * sunMul;
            }
            else
            {
                sun.transform.rotation = Quaternion.Euler(42f, a.sunEuler.y + 150f, 0f);
                sun.color = new Color(.55f,.67f,.96f); sun.intensity = .36f * sunMul;
            }
            if (flash > 0f) { sun.intensity += flash * 3.8f; sun.color = Color.Lerp(sun.color, new Color(.82f,.9f,1f), Mathf.Clamp01(flash)); }
        }
        Color ambSky = Mul(Color.Lerp(Color.Lerp(new Color(.21f,.27f,.44f), a.ambientSky, daylight), new Color(.70f,.82f,1f), flash * .8f), finalAmb);
        Color ambEq = Mul(Color.Lerp(Color.Lerp(new Color(.16f,.21f,.32f), a.ambientEquator, daylight), new Color(.54f,.66f,.84f), flash * .7f), finalAmb);
        Color ambGround = Mul(Color.Lerp(new Color(.085f,.105f,.15f), a.ambientGround, daylight), finalAmb);
        if (flash > .01f) { ambSky += new Color(.20f,.25f,.34f) * flash; ambEq += new Color(.13f,.17f,.24f) * flash; }
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq; RenderSettings.ambientGroundColor = ambGround;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = Color.Lerp(finalFog, new Color(.76f,.84f,.94f), Mathf.Clamp01(flash*.48f)); RenderSettings.fogDensity = Mathf.Min(.08f, fogDensity);

        Vector3 sunDir = -(sun != null ? sun.transform.forward : Vector3.up);
        Vector4 dir4 = new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f);
        Color domeSun = daylight > .01f ? Mul(finalSun, Mathf.Lerp(.2f, 1f, daylight)) : new Color(.46f,.57f,.82f);
        if (flash > .01f) { shadedCloud = Color.Lerp(shadedCloud, new Color(.86f,.92f,1f), flash * .8f); shadedSkyTop = Color.Lerp(shadedSkyTop, new Color(.63f,.72f,.87f), flash * .55f); shadedMid = Color.Lerp(shadedMid,new Color(.76f,.83f,.94f),flash*.7f); shadedBottom = Color.Lerp(shadedBottom,new Color(.8f,.86f,.95f),flash*.65f); }
        Material dome = world.domeMaterial, sky = world.skyMaterial;
        if (dome != null)
        {
            dome.SetColor("_TopColor", shadedSkyTop); dome.SetColor("_MidColor", shadedMid); dome.SetColor("_BottomColor", shadedBottom);
            dome.SetColor("_CloudColor", shadedCloud); dome.SetColor("_SunColor", domeSun); dome.SetFloat("_CloudAmount", Mathf.Clamp01(cloudAmount)); dome.SetVector("_SunDir", dir4);
            float wa = .74f + .31f*Mathf.Sin(Time.time*.041f + 1.7f) + realm*.61f + season*.96f;
            Vector2 wd = new Vector2(Mathf.Cos(wa), Mathf.Sin(wa));
            float ws = (mode == WyrdWeatherKind.Thunder ? 1.8f : mode == WyrdWeatherKind.Rain ? 1.35f : mode == WyrdWeatherKind.Sandstorm ? 2.1f : mode == WyrdWeatherKind.Snow ? 1.45f : 1f) * (season == 3 ? 1.32f : season == 2 ? 1.18f : .92f);
            WindDirection = wd; WindStrength = ws;
            dome.SetVector("_WindDir", new Vector4(wd.x, wd.y, 0, 0)); dome.SetFloat("_WindStrength", ws); dome.SetFloat("_Season", season);
            dome.SetFloat("_StarAmount", Mathf.Clamp01(night * (1f - cloudAmount) * (mode == WyrdWeatherKind.Clear ? 1.15f : .1f)));
            dome.SetFloat("_MoonStrength", Mathf.Clamp01(night * (mode == WyrdWeatherKind.Clear ? .92f : .12f)));
            dome.SetFloat("_Aurora", Mathf.Clamp01(night * (season == 3 ? .95f : season == 2 ? .16f : .04f) * (mode == WyrdWeatherKind.Clear ? 1f : .12f)));
        }
        if (sky != null)
        {
            sky.SetColor("_TopColor", shadedSkyTop); sky.SetColor("_MidColor", shadedMid); sky.SetColor("_BottomColor", shadedBottom); sky.SetColor("_CloudColor", shadedCloud); sky.SetColor("_SunColor", domeSun); sky.SetFloat("_CloudAmount", Mathf.Clamp01(cloudAmount)); sky.SetVector("_SunDir", dir4);
        }
        if (RenderSettings.skybox != sky && sky != null) RenderSettings.skybox = sky;
        Material water = world.waterMaterial;
        if (water != null)
        {
            water.SetColor("_SkyTopColor", shadedSkyTop); water.SetColor("_SkyHorizonColor", shadedBottom); water.SetColor("_FogColor", finalFog); water.SetFloat("_FogDensity", Mathf.Min(.08f, fogDensity));
            water.SetColor("_SunColor", daylight > .01f ? finalSun : new Color(.34f,.46f,.72f)); water.SetVector("_SunDir", dir4); water.SetFloat("_NormalStrength", waterRough);
            water.SetVector("_WindDir", new Vector4(WindDirection.x, WindDirection.y, 0, 0));
            float wav = realm == 2 ? .045f : mode == WyrdWeatherKind.Thunder ? .32f : mode == WyrdWeatherKind.Sandstorm ? .18f : mode == WyrdWeatherKind.Clear ? .15f : .22f;
            water.SetFloat("_WaveHeight", wav); water.SetFloat("_Clarity", realm == 2 ? 1.9f : 7.5f);
            water.SetFloat("_ScumAmount", realm == 2 ? .68f : realm == 0 ? .055f : .015f);
            water.SetColor("_ScumColor", realm == 2 ? new Color(.19f,.30f,.095f) : new Color(.22f,.30f,.12f));
            water.SetFloat("_FoamStrength", mode == WyrdWeatherKind.Clear ? .48f : .88f);
            water.SetColor("_DeepColor", realm == 2 ? new Color(.018f,.040f,.034f) : new Color(.012f,.045f,.048f));
            water.SetColor("_ShallowColor", realm == 2 ? new Color(.075f,.135f,.085f) : new Color(.065f,.185f,.155f));
        }
        if (world.AlpineWaterMaterial != null)
        {
            world.AlpineWaterMaterial.SetColor("_SkyTopColor", shadedSkyTop); world.AlpineWaterMaterial.SetColor("_SkyHorizonColor", shadedBottom); world.AlpineWaterMaterial.SetColor("_FogColor", finalFog); world.AlpineWaterMaterial.SetFloat("_FogDensity", Mathf.Min(.08f, fogDensity));
            world.AlpineWaterMaterial.SetColor("_SunColor", daylight > .01f ? finalSun : new Color(.34f,.46f,.72f)); world.AlpineWaterMaterial.SetVector("_SunDir", dir4); world.AlpineWaterMaterial.SetFloat("_NormalStrength", mode == WyrdWeatherKind.Snow ? .095f : .065f);
            world.AlpineWaterMaterial.SetFloat("_Clarity", 16f); world.AlpineWaterMaterial.SetFloat("_ScumAmount", 0f); world.AlpineWaterMaterial.SetFloat("_WaveHeight", .022f);
            world.AlpineWaterMaterial.SetVector("_WindDir", new Vector4(WindDirection.x, WindDirection.y, 0, 0));
        }
        Material lava = world.lavaMaterial;
        if (lava != null) lava.SetFloat("_Intensity", (1.15f + night * 1.35f + (mode == WyrdWeatherKind.Ashfall ? .75f : 0f)) * (1f + eruptionPulse * .42f));
        if (world.LavaGlow != null) world.LavaGlow.intensity = (2.5f + night * 5.2f + (mode == WyrdWeatherKind.Ashfall ? 3.2f : 0f)) * (1f + eruptionPulse * .8f);
        RenderSettings.reflectionIntensity = Mathf.Lerp(.45f, 1f, daylight);
    }

    void OnDestroy()
    {
        if (rainPs != null) Destroy(rainPs.gameObject); if (snowPs != null) Destroy(snowPs.gameObject); if (puffPs != null) Destroy(puffPs.gameObject);
        if (plumePs != null) Destroy(plumePs.gameObject); if (sparkPs != null) Destroy(sparkPs.gameObject); if (thunderSource != null) Destroy(thunderSource.gameObject);
        if (soft != null) Destroy(soft);
    }
}
