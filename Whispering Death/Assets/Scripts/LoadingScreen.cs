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
    static readonly Vector3 ModelCenter = new Vector3(0f, 0.3f, 0f);
    private float progress, shownProgress;
    private float fadeIn = 1f, fadeOut;
    private float spin, spinVelocity = 14f;
    private float lastDragTime = -1f;
    private string levelName;

    IEnumerator Run(string sceneName)
    {
        tip = Tips[Random.Range(0, Tips.Length)];
        levelName = sceneName == "sample" ? "The Table" : sceneName == "desk" ? "The Desk" : sceneName == "menu" ? "The Hideout" : sceneName;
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
        renderTexture = new RenderTexture(1024, 1024, 24) { antiAliasing = 4 };
        stageCamera.targetTexture = renderTexture;
        PlaceCamera(0f);
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = new Color(0.015f, 0.015f, 0.018f);
        stageCamera.fieldOfView = 30f;
        stageCamera.nearClipPlane = 0.05f;
        stageCamera.farClipPlane = 6f;
        stageCamera.depth = 100f;

        // Dramatic key light from above and a cold rim from behind
        AddLight("Key", new Vector3(0.6f, 1.6f, -0.8f), new Color(1f, 0.92f, 0.8f), 3.5f);
        AddLight("Rim", new Vector3(-0.8f, 0.8f, 1.2f), new Color(0.55f, 0.65f, 1f), 2.5f);

        model = new GameObject("Model").transform;
        model.SetParent(stage, false);
        model.localPosition = new Vector3(0f, 0f, 0f);
        BuildModel(tip.model);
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
        light.range = 3f;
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
        model.localScale = Vector3.one * (0.45f / Mathf.Max(0.2f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z)));
        bounds = ModelBounds();
        model.position += new Vector3(StagePosition.x - bounds.center.x, StagePosition.y + 0.3f - bounds.center.y, StagePosition.z - bounds.center.z);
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
        t.localPosition = new Vector3(Mathf.Sin(time * 0.2f) * 0.05f, 0.42f, -1.7f + Mathf.Sin(time * 0.13f) * 0.06f);
        t.localRotation = Quaternion.LookRotation(ModelCenter - t.localPosition);
    }

    void OnDestroy()
    {
        if (renderTexture != null)
        {
            if (stageCamera != null)
                stageCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }

    // ---- UI ----

    private GUIStyle titleStyle, textStyle, smallStyle;

    void OnGUI()
    {
        GUI.depth = -1000;
        if (Event.current.type == EventType.MouseDrag && model != null)
        {
            spinVelocity = -Event.current.delta.x / Mathf.Max(Time.unscaledDeltaTime, 0.001f) * 0.3f;
            lastDragTime = Time.unscaledTime;
        }
        float scale = Screen.height / 1080f;
        if (titleStyle == null || titleStyle.fontSize != Mathf.RoundToInt(30 * scale))
        {
            Font font = WorldLabel.SharedFont;
            titleStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.92f, 0.88f, 0.8f) } };
            textStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(24 * scale), alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = new Color(0.85f, 0.82f, 0.75f, 0.9f) } };
            smallStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(16 * scale), alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(1f, 1f, 1f, 0.4f) } };
        }

        Texture2D white = Texture2D.whiteTexture;
        Color baseColor = GUI.color;

        if (stage != null)
        {
            // Opaque backdrop hides whatever the old scene still draws, then the model
            GUI.color = new Color(0.015f, 0.015f, 0.018f, 1f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            if (renderTexture != null)
            {
                GUI.color = Color.white;
                float size = Screen.height * 0.7f;
                GUI.DrawTexture(new Rect((Screen.width - size) * 0.5f, Screen.height * 0.03f, size, size), renderTexture, ScaleMode.ScaleToFit, false);
            }

            GUI.color = Color.white;
            float w = Mathf.Min(1100 * scale, Screen.width - 80 * scale);
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 220 * scale;
            GUI.Label(new Rect(x, y, w, 40 * scale), tip.title.ToUpperInvariant(), titleStyle);
            GUI.color = new Color(0.9f, 0.85f, 0.75f, 0.35f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 160 * scale, y + 46 * scale, 320 * scale, 1.5f * scale), white);
            GUI.color = Color.white;
            if (!string.IsNullOrEmpty(tip.text))
                GUI.Label(new Rect(x, y + 62 * scale, w, 100 * scale), tip.text, textStyle);

            // Progress, bottom right
            GUI.Label(new Rect(Screen.width - 460 * scale, Screen.height - 62 * scale, 400 * scale, 24 * scale), "Loading  " + levelName, smallStyle);
            GUI.color = new Color(1f, 1f, 1f, 0.12f);
            GUI.DrawTexture(new Rect(Screen.width - 360 * scale, Screen.height - 32 * scale, 300 * scale, 3 * scale), white);
            GUI.color = new Color(0.95f, 0.88f, 0.75f, 0.8f);
            GUI.DrawTexture(new Rect(Screen.width - 360 * scale, Screen.height - 32 * scale, 300 * scale * shownProgress, 3 * scale), white);
        }

        float black = Mathf.Max(fadeIn, fadeOut);
        if (black > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
        }
        GUI.color = baseColor;
    }
}
