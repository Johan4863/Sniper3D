using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loading screen between scenes: a toy from the game turns slowly in the dark
/// with a (not very helpful) tip under it, while the next scene loads.
/// Drag with the mouse or use the right stick to turn the model.
/// Use LoadingScreen.Load(sceneName) instead of SceneManager.LoadScene.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    const float MinimumTime = 3.5f;
    const float FadeTime = 0.6f;
    const int StageLayer = 31;
    static readonly Vector3 StagePosition = new Vector3(0f, -500f, 0f);

    struct Tip
    {
        public string model, title, text;
        public Tip(string model, string title, string text) { this.model = model; this.title = title; this.text = text; }
    }

    static readonly Tip[] Tips =
    {
        new Tip("guard", "Guards", "Guards are trained to walk in squares. Nobody knows why. The guards don't know either."),
        new Tip("guard", "Guards", "A guard who finds a body gets very upset. Mostly about the paperwork."),
        new Tip("guard", "Guards", "Wounded guards run for the radio. They have never once remembered to duck."),
        new Tip("guard", "Patrols", "Every guard believes his route is the important one. Every guard is wrong."),
        new Tip("target", "The Target", "The target always walks around the books. He thinks it makes him look thoughtful."),
        new Tip("target", "The Target", "Golden paint was the target's idea. Security advised against it. Security was right."),
        new Tip("civilian", "Civilians", "Civilians run to the alarm button with a speed they never show at work."),
        new Tip("civilian", "Spies", "One of the civilians is a spy. He is the one trying very hard to look like a civilian."),
        new Tip("civilian", "Spies", "A dead spy talks more than a live one. Check the intel afterwards."),
        new Tip("car", "Toy Car", "No grown man in uniform can walk past a toy car. Shoot one and watch."),
        new Tip("car", "Toy Car", "The toy car has no engine, no wheels that turn and no driver. Guards investigate it anyway."),
        new Tip("mug", "Coffee Mug", "Coffee mugs stop bullets. Coffee does not."),
        new Tip("mug", "Cover", "Books are excellent cover. Nobody has ever shot through a library."),
        new Tip("books", "Cover", "Every desk is different. The guards still complain about the commute."),
        new Tip("books", "Intel", "Press V to see the intel. Press nothing to see nothing. Both are valid lifestyles."),
        new Tip("camera", "Security Cameras", "The security camera has watched the same desk for six years. It has opinions."),
        new Tip("camera", "Security Cameras", "Cameras see everything in their red light. Outside it, they mostly see the ceiling."),
        new Tip("rifle", "Shooting", "Headshots kill. Body shots are more of a strongly worded letter."),
        new Tip("rifle", "Shooting", "Reloading takes time. Use it to reflect on your choices."),
        new Tip("rifle", "Shooting", "Hold steady aim to breathe slower. Holding your actual breath does nothing. We checked."),
        new Tip("books", "Side Objectives", "Finishing a mission under time is worth points. Finishing it at all is worth more."),
        new Tip("guard", "Alarms", "Once the alarm goes off, everybody stops patrolling and starts looking busy."),
    };

    static LoadingScreen active;

    public static bool IsLoading => active != null;

    /// Shows the loading screen and loads the scene behind it.
    public static void Load(string sceneName)
    {
        if (active != null)
            return;
        var go = new GameObject("Loading Screen");
        DontDestroyOnLoad(go);
        active = go.AddComponent<LoadingScreen>();
        active.StartCoroutine(active.Run(sceneName));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => active = null;

    private Tip tip;
    private Transform stage, model;
    private Camera stageCamera;
    private RenderTexture renderTexture;
    static readonly Vector3 ModelCenter = new Vector3(0f, 0.5f, 0f);
    private float progress, shownProgress;
    private float fadeIn = 1f, fadeOut;
    private float spin, spinVelocity = 14f;
    private float lastDragTime = -1f;

    IEnumerator Run(string sceneName)
    {
        tip = Tips[Random.Range(0, Tips.Length)];
        BuildStage();

        float start = Time.unscaledTime;
        Time.timeScale = 1f;
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        load.allowSceneActivation = false;

        while (load.progress < 0.9f || Time.unscaledTime - start < MinimumTime)
        {
            progress = Mathf.Min(load.progress / 0.9f, (Time.unscaledTime - start) / MinimumTime);
            yield return null;
        }
        progress = 1f;
        yield return new WaitForSecondsRealtime(0.25f);

        // Fade to black, switch scenes, fade the new scene in
        while (fadeOut < 1f)
        {
            fadeOut = Mathf.MoveTowards(fadeOut, 1f, Time.unscaledDeltaTime / 0.3f);
            yield return null;
        }
        load.allowSceneActivation = true;
        while (!load.isDone)
            yield return null;

        Destroy(stage.gameObject);
        stage = null;
        tip.text = null;
        while (fadeOut > 0f)
        {
            fadeOut = Mathf.MoveTowards(fadeOut, 0f, Time.unscaledDeltaTime / FadeTime);
            yield return null;
        }
        active = null;
        Destroy(gameObject);
    }

    // ---- Stage ----

    void BuildStage()
    {
        stage = new GameObject("Loading Stage").transform;
        stage.SetParent(transform, false);
        stage.position = StagePosition;

        var camGo = new GameObject("Loading Camera");
        camGo.transform.SetParent(stage, false);
        stageCamera = camGo.AddComponent<Camera>();
        // Rendered into a texture that OnGUI draws above everything else (HUD, results, canvases)
        float rtScale = Mathf.Min(1f, 1920f / Mathf.Max(1, Screen.width));
        renderTexture = new RenderTexture(Mathf.Max(64, Mathf.RoundToInt(Screen.width * rtScale)), Mathf.Max(64, Mathf.RoundToInt(Screen.height * rtScale)), 24) { antiAliasing = 4 };
        stageCamera.targetTexture = renderTexture;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = Color.black;
        stageCamera.fieldOfView = 32f;
        stageCamera.nearClipPlane = 0.05f;
        stageCamera.farClipPlane = 10f;
        stageCamera.depth = 100f;
        PlaceCamera(0f);

        // Low-key lighting: hard warm key from the upper left, cold rim behind, almost no fill
        AddLight("Key", new Vector3(-1.3f, 1.6f, -1.1f), new Color(1f, 0.9f, 0.78f), 3.2f);
        AddLight("Rim", new Vector3(1.1f, 1.3f, 1.0f), new Color(0.6f, 0.7f, 1f), 2.2f);
        AddLight("Fill", new Vector3(1.2f, 0.3f, -1.6f), new Color(0.5f, 0.45f, 0.4f), 0.35f);

        model = new GameObject("Model").transform;
        model.SetParent(stage, false);
        model.localPosition = new Vector3(0f, 0f, 0f);
        BuildModel(tip.model);

        // Only our lights touch the model: own layer, old scene lights masked off, dark ambient.
        // The old scene is about to be unloaded, so these changes do not need undoing.
        foreach (Transform t in stage.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = StageLayer;
        stageCamera.cullingMask = 1 << StageLayer;
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.transform.IsChildOf(stage))
                light.cullingMask = 1 << StageLayer;
            else
                light.cullingMask &= ~(1 << StageLayer);
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.03f, 0.03f, 0.035f);
        RenderSettings.fog = false;
    }

    void AddLight(string name, Vector3 local, Color color, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(stage, false);
        go.transform.localPosition = local;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 5f;
    }

    GameObject Part(PrimitiveType type, Vector3 local, Vector3 scale, Color color, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(model, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        var m = new Material(Shader.Find("Standard")) { color = color };
        m.SetFloat("_Glossiness", 0.6f);
        go.GetComponent<Renderer>().material = m;
        return go;
    }

    void Figure(Color color, float height = 0.5f)
    {
        float r = height * 0.22f;
        Part(PrimitiveType.Capsule, new Vector3(0f, height * 0.5f, 0f), new Vector3(r * 2f, height * 0.5f, r * 2f), color);
        Part(PrimitiveType.Sphere, new Vector3(0f, height + r * 0.7f, 0f), Vector3.one * r * 1.9f, color);
        Part(PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(r * 3.2f, 0.01f, r * 3.2f), color * 0.7f);
    }

    void BuildModel(string kind)
    {
        switch (kind)
        {
            case "guard":
                Figure(new Color(0.75f, 0.12f, 0.1f));
                Part(PrimitiveType.Cube, new Vector3(0f, 0.68f, 0f), new Vector3(0.24f, 0.05f, 0.24f), new Color(0.15f, 0.15f, 0.12f)); // helmet brim
                break;
            case "target":
                Figure(new Color(0.95f, 0.75f, 0.15f), 0.55f);
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.78f, 0f), new Vector3(0.14f, 0.06f, 0.14f), new Color(0.1f, 0.1f, 0.1f)); // top hat
                break;
            case "civilian":
                Figure(new Color(0.2f, 0.4f, 0.85f));
                break;
            case "car":
                Part(PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.36f, 0.1f, 0.7f), new Color(0.85f, 0.15f, 0.1f));
                Part(PrimitiveType.Cube, new Vector3(0f, 0.22f, -0.05f), new Vector3(0.3f, 0.1f, 0.34f), new Color(0.6f, 0.75f, 0.9f));
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        Part(PrimitiveType.Cylinder, new Vector3(x * 0.19f, 0.07f, z * 0.22f), new Vector3(0.14f, 0.03f, 0.14f), new Color(0.08f, 0.08f, 0.08f), new Vector3(0f, 0f, 90f));
                break;
            case "mug":
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.36f, 0.22f, 0.36f), new Color(0.9f, 0.9f, 0.88f));
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.435f, 0f), new Vector3(0.32f, 0.004f, 0.32f), new Color(0.18f, 0.09f, 0.04f));
                Part(PrimitiveType.Cube, new Vector3(0.21f, 0.22f, 0f), new Vector3(0.06f, 0.22f, 0.04f), new Color(0.9f, 0.9f, 0.88f));
                break;
            case "books":
                float y = 0f;
                Color[] colors = { new Color(0.5f, 0.08f, 0.08f), new Color(0.1f, 0.18f, 0.45f), new Color(0.85f, 0.8f, 0.65f), new Color(0.15f, 0.35f, 0.2f) };
                for (int i = 0; i < 5; i++)
                {
                    float h = 0.06f + 0.02f * (i % 2);
                    Part(PrimitiveType.Cube, new Vector3(0f, y + h * 0.5f, 0f), new Vector3(0.42f - i * 0.02f, h, 0.3f), colors[i % colors.Length], new Vector3(0f, (i * 37 % 15) - 7, 0f));
                    y += h;
                }
                break;
            case "camera":
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.03f, 0.15f, 0.03f), new Color(0.3f, 0.3f, 0.32f));
                Part(PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.03f), new Vector3(0.16f, 0.13f, 0.32f), new Color(0.85f, 0.85f, 0.82f), new Vector3(12f, 0f, 0f));
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.33f, -0.15f), new Vector3(0.08f, 0.02f, 0.08f), new Color(0.05f, 0.05f, 0.05f), new Vector3(102f, 0f, 0f));
                Part(PrimitiveType.Sphere, new Vector3(0.05f, 0.42f, -0.12f), Vector3.one * 0.02f, new Color(1f, 0.1f, 0.05f));
                break;
            default: // rifle
                model.localRotation = Quaternion.Euler(0f, 0f, 0f);
                Color metal = new Color(0.12f, 0.12f, 0.13f);
                Part(PrimitiveType.Cylinder, new Vector3(0.2f, 0.25f, 0f), new Vector3(0.025f, 0.4f, 0.025f), metal, new Vector3(0f, 0f, 90f));
                Part(PrimitiveType.Cube, new Vector3(-0.25f, 0.25f, 0f), new Vector3(0.32f, 0.07f, 0.06f), metal);
                Part(PrimitiveType.Cube, new Vector3(-0.55f, 0.24f, 0f), new Vector3(0.3f, 0.09f, 0.05f), new Color(0.3f, 0.18f, 0.1f));
                Part(PrimitiveType.Cylinder, new Vector3(-0.22f, 0.32f, 0f), new Vector3(0.04f, 0.14f, 0.04f), metal, new Vector3(0f, 0f, 90f));
                Part(PrimitiveType.Cube, new Vector3(-0.22f, 0.19f, 0f), new Vector3(0.06f, 0.08f, 0.035f), metal);
                break;
        }

        // Fit the model to the frame and centre it
        Bounds bounds = ModelBounds();
        // About one unit tall: the camera frames it to fill most of the screen height
        model.localScale = Vector3.one * (1f / Mathf.Max(0.2f, Mathf.Max(bounds.size.y, bounds.size.x * 0.85f, bounds.size.z * 0.85f)));
        bounds = ModelBounds();
        model.position += StagePosition + ModelCenter - bounds.center;
    }

    Bounds ModelBounds()
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(model.position, Vector3.zero);
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    // ---- Loop ----

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fadeIn = Mathf.MoveTowards(fadeIn, 0f, dt / 0.5f);
        shownProgress = Mathf.MoveTowards(shownProgress, progress, dt * 1.5f);

        if (model == null)
            return;

        // Turn the model by dragging (see OnGUI) or with the stick, otherwise spin slowly
        float stick = GameInput.LookStick.x;
        if (Mathf.Abs(stick) > 0.2f)
            spinVelocity = -stick * 120f;
        else if (Time.unscaledTime - lastDragTime > 0.1f)
            spinVelocity = Mathf.Lerp(spinVelocity, 14f, dt * 1.5f);

        spin += spinVelocity * dt;
        model.localRotation = Quaternion.Euler(0f, spin, 0f);

        PlaceCamera(Time.unscaledTime);
    }

    /// Slow drift of the camera, always aimed at the model's centre.
    void PlaceCamera(float time)
    {
        if (stageCamera == null)
            return;
        Transform t = stageCamera.transform;
        // Model on the left third of the screen: shift the camera (not its aim) to the right
        float visibleHeight = 2f * 2.1f * Mathf.Tan(stageCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float shift = visibleHeight * stageCamera.aspect * 0.17f;
        var drift = new Vector3(Mathf.Sin(time * 0.17f) * 0.04f, Mathf.Sin(time * 0.11f) * 0.02f, Mathf.Sin(time * 0.13f) * 0.06f);
        t.localPosition = ModelCenter + new Vector3(shift, 0.12f, -2.1f) + drift;
        t.localRotation = Quaternion.LookRotation(ModelCenter + new Vector3(shift, 0f, 0f) - t.localPosition);
    }

    void OnDestroy()
    {
        if (smoke != null)
            Destroy(smoke);
        if (renderTexture != null)
        {
            if (stageCamera != null)
                stageCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }

    // ---- UI ----

    private GUIStyle textStyle;
    private Texture2D smoke;
    private float styleScale = -1f;

    static Font tipFont;

    static Font TipFont
    {
        get
        {
            if (tipFont == null)
                tipFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift SemiLight Condensed", "Bahnschrift Condensed", "Arial Narrow", "Bahnschrift", "Arial" }, 48);
            return tipFont;
        }
    }

    /// Soft tiling noise, strongest at the bottom, for the drifting smoke.
    static Texture2D BuildSmoke()
    {
        const int w = 256, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float fall = Mathf.Pow(1f - y / (float)(h - 1), 1.6f);
            for (int x = 0; x < w; x++)
            {
                float n = 0f, amp = 0.5f, freq = 1f;
                for (int o = 0; o < 4; o++)
                {
                    // Sample on a circle in x so the texture tiles horizontally
                    float a = x / (float)w * Mathf.PI * 2f;
                    n += amp * Mathf.PerlinNoise(10f + Mathf.Cos(a) * 1.3f * freq, 10f + Mathf.Sin(a) * 1.3f * freq + y / (float)h * 2.5f * freq);
                    amp *= 0.5f;
                    freq *= 2f;
                }
                float alpha = Mathf.Clamp01((n - 0.35f) * 1.8f) * fall;
                pixels[y * w + x] = new Color(0.75f, 0.75f, 0.78f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    void OnGUI()
    {
        GUI.depth = -1000;
        if (Event.current.type == EventType.MouseDrag && model != null)
        {
            spinVelocity = -Event.current.delta.x / Mathf.Max(Time.unscaledDeltaTime, 0.001f) * 0.3f;
            lastDragTime = Time.unscaledTime;
        }

        float scale = Screen.height / 1080f;
        if (!Mathf.Approximately(styleScale, scale))
        {
            styleScale = scale;
            textStyle = new GUIStyle
            {
                font = TipFont, fontSize = Mathf.RoundToInt(34 * scale), alignment = TextAnchor.LowerRight, wordWrap = true,
                normal = { textColor = new Color(0.93f, 0.92f, 0.88f) },
            };
        }
        if (smoke == null)
            smoke = BuildSmoke();

        Texture2D white = Texture2D.whiteTexture;
        Color baseColor = GUI.color;
        var screen = new Rect(0, 0, Screen.width, Screen.height);

        if (stage != null)
        {
            // Opaque backdrop hides whatever the old scene still draws, then the model
            GUI.color = Color.black;
            GUI.DrawTexture(screen, white);
            if (renderTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(screen, renderTexture, ScaleMode.ScaleAndCrop, false);
            }

            // Smoke drifting along the bottom, two layers at different speeds
            float t = Time.unscaledTime;
            var smokeRect = new Rect(0, Screen.height * 0.45f, Screen.width, Screen.height * 0.55f);
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTextureWithTexCoords(smokeRect, smoke, new Rect(t * 0.012f, 0f, 1.2f, 1f));
            GUI.color = new Color(1f, 1f, 1f, 0.1f);
            GUI.DrawTextureWithTexCoords(smokeRect, smoke, new Rect(0.37f - t * 0.007f, 0f, 0.8f, 1f));

            // Tip, bottom right, with a soft shadow
            if (!string.IsNullOrEmpty(tip.text))
            {
                float width = Mathf.Min(720 * scale, Screen.width * 0.42f);
                var area = new Rect(Screen.width - width - 95 * scale, Screen.height * 0.6f, width, Screen.height * 0.24f);
                Color text = textStyle.normal.textColor;
                textStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.color = Color.white;
                GUI.Label(new Rect(area.x + 2 * scale, area.y + 2 * scale, area.width, area.height), tip.text, textStyle);
                textStyle.normal.textColor = text;
                GUI.Label(area, tip.text, textStyle);
            }

            // Thin progress line at the bottom
            float barWidth = 260 * scale;
            var bar = new Rect((Screen.width - barWidth) * 0.5f, Screen.height - 46 * scale, barWidth, 2 * scale);
            GUI.color = new Color(1f, 1f, 1f, 0.1f);
            GUI.DrawTexture(bar, white);
            GUI.color = new Color(0.95f, 0.9f, 0.8f, 0.55f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * shownProgress, bar.height), white);
        }

        float black = Mathf.Max(fadeIn, fadeOut);
        if (black > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(screen, white);
        }
        GUI.color = baseColor;
    }
}
