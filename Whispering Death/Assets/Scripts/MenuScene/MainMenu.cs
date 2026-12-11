using System;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Main menu set in a 3D room. Every page has its own camera shot (a Cinemachine
/// virtual camera created at a "shot" transform); changing page blends the camera
/// to the next place in the room. Hovering a level frames its diorama, launching
/// a level pushes in on it, fades out and loads the scene.
///
/// Mouse, keyboard (arrows / W S, Enter, Esc) and gamepad (stick / d-pad, A, B).
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Serializable]
    public class LevelEntry
    {
        public string scene = "sample";
        public string title = "Level";
        [TextArea(2, 5)] public string description = "";
        [Tooltip("Shot used while this level is selected.")]
        public Transform shot;
        [Tooltip("Close-up the camera pushes into when the level is launched.")]
        public Transform launchShot;
    }

    [Header("Shots")]
    public Transform titleShot;
    public Transform playShot;
    public Transform controlsShot;
    public Transform settingsShot;
    public Transform quitShot;

    [Header("Levels")]
    public LevelEntry[] levels = new LevelEntry[0];

    [Header("Camera")]
    public float blendTime = 1.6f;
    public float launchBlendTime = 1.4f;
    public float fadeTime = 0.7f;
    [Tooltip("Handheld drift of the shots.")]
    public float driftPosition = 0.008f;
    public float driftDegrees = 0.35f;

    [Header("Room")]
    [Tooltip("Optional labels in the room that light up when their page is selected.")]
    public WorldLabel playSign;
    public WorldLabel controlsSign;
    public WorldLabel settingsSign;
    public WorldLabel quitSign;

    enum Page { Title, Play, Controls, Settings, Quit }

    private Page page = Page.Title;
    private int selected;
    private readonly Dictionary<Transform, CinemachineVirtualCamera> shots = new Dictionary<Transform, CinemachineVirtualCamera>();
    private CinemachineVirtualCamera currentShot;
    private CinemachineBrain brain;
    private bool launching;
    private float launchTime;
    private string launchScene;
    private float fade = 1f;          // 1 = black (fades in at start)
    private float uiAlpha;            // UI fades in after the opening shot
    private float selectionY;         // animated selection bar position
    private Vector2 lastMouse;

    // ---- Setup ----

    void Awake()
    {
        Time.timeScale = 1f;
        GameInput.ShowCrosshair = false;

        Camera camera = Camera.main;
        if (camera != null)
        {
            brain = camera.GetComponent<CinemachineBrain>();
            if (brain == null)
                brain = camera.gameObject.AddComponent<CinemachineBrain>();
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, blendTime);
        }

        foreach (Transform t in new[] { titleShot, playShot, controlsShot, settingsShot, quitShot })
            CreateShot(t);
        foreach (LevelEntry level in levels)
        {
            CreateShot(level.shot);
            CreateShot(level.launchShot);
        }

        // Start on the title shot without blending from nowhere
        SetShot(titleShot);
    }

    void OnDestroy()
    {
        GameInput.ShowCrosshair = true;
    }

    void CreateShot(Transform anchor)
    {
        if (anchor == null || shots.ContainsKey(anchor))
            return;

        var go = new GameObject("VCam " + anchor.name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        var vcam = go.AddComponent<CinemachineVirtualCamera>();
        vcam.m_Lens.FieldOfView = 45f;
        vcam.m_Lens.NearClipPlane = 0.02f;
        vcam.Priority = 0;
        shots[anchor] = vcam;
    }

    void SetShot(Transform anchor)
    {
        if (anchor == null || !shots.TryGetValue(anchor, out CinemachineVirtualCamera vcam) || vcam == currentShot)
            return;

        if (currentShot != null)
            currentShot.Priority = 0;
        currentShot = vcam;
        currentShot.Priority = 10;
    }

    // ---- Pages ----

    List<string> Items()
    {
        var items = new List<string>();
        switch (page)
        {
            case Page.Title:
                items.Add("Play");
                items.Add("Controls");
                items.Add("Settings");
                items.Add("Quit");
                break;
            case Page.Play:
                foreach (LevelEntry level in levels)
                    items.Add(level.title);
                items.Add("Back");
                break;
            case Page.Controls:
                items.Add("Back");
                break;
            case Page.Settings:
                items.Add($"Aim assist      {(GameSettings.AimAssist ? "On" : "Off")}");
                items.Add($"Volume          {Mathf.RoundToInt(GameSettings.Volume * 100f)}%");
                items.Add($"Fullscreen      {(GameSettings.Fullscreen ? "On" : "Off")}");
                items.Add("Back");
                break;
            case Page.Quit:
                items.Add("Stay");
                items.Add("Leave");
                break;
        }
        return items;
    }

    void GoTo(Page next)
    {
        page = next;
        selected = 0;
        UpdateShot();
    }

    void UpdateShot()
    {
        switch (page)
        {
            case Page.Title: SetShot(titleShot); break;
            case Page.Play:
                if (selected < levels.Length && levels[selected].shot != null)
                    SetShot(levels[selected].shot);
                else
                    SetShot(playShot);
                break;
            case Page.Controls: SetShot(controlsShot); break;
            case Page.Settings: SetShot(settingsShot); break;
            case Page.Quit: SetShot(quitShot); break;
        }
        HighlightSigns();
    }

    void HighlightSigns()
    {
        Highlight(playSign, page == Page.Play || (page == Page.Title && selected == 0));
        Highlight(controlsSign, page == Page.Controls || (page == Page.Title && selected == 1));
        Highlight(settingsSign, page == Page.Settings || (page == Page.Title && selected == 2));
        Highlight(quitSign, page == Page.Quit || (page == Page.Title && selected == 3));
    }

    static void Highlight(WorldLabel sign, bool on)
    {
        if (sign != null)
            sign.SetColor(on ? new Color(1f, 0.25f, 0.2f) : new Color(0.85f, 0.82f, 0.75f));
    }

    void Activate(int index)
    {
        switch (page)
        {
            case Page.Title:
                if (index == 0) GoTo(Page.Play);
                else if (index == 1) GoTo(Page.Controls);
                else if (index == 2) GoTo(Page.Settings);
                else GoTo(Page.Quit);
                break;

            case Page.Play:
                if (index < levels.Length) Launch(levels[index]);
                else GoTo(Page.Title);
                break;

            case Page.Controls:
                GoTo(Page.Title);
                break;

            case Page.Settings:
                if (index == 0) GameSettings.AimAssist = !GameSettings.AimAssist;
                else if (index == 1) GameSettings.Volume = GameSettings.Volume >= 0.99f ? 0f : GameSettings.Volume + 0.1f;
                else if (index == 2) GameSettings.Fullscreen = !GameSettings.Fullscreen;
                else GoTo(Page.Title);
                break;

            case Page.Quit:
                if (index == 1) Quit();
                else GoTo(Page.Title);
                break;
        }
    }

    void Adjust(int direction)
    {
        if (page != Page.Settings)
            return;
        if (selected == 0) GameSettings.AimAssist = !GameSettings.AimAssist;
        else if (selected == 1) GameSettings.Volume = Mathf.Round((GameSettings.Volume + 0.1f * direction) * 10f) / 10f;
        else if (selected == 2) GameSettings.Fullscreen = !GameSettings.Fullscreen;
    }

    void Back()
    {
        if (page == Page.Title)
            GoTo(Page.Quit);
        else
            GoTo(Page.Title);
    }

    void Launch(LevelEntry level)
    {
        if (launching)
            return;
        launching = true;
        launchTime = Time.unscaledTime;
        launchScene = level.scene;

        if (brain != null)
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseIn, launchBlendTime);
        SetShot(level.launchShot != null ? level.launchShot : level.shot);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---- Loop ----

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (launching)
        {
            uiAlpha = Mathf.MoveTowards(uiAlpha, 0f, dt * 3f);
            float t = Time.unscaledTime - launchTime;
            if (t > launchBlendTime * 0.6f)
                fade = Mathf.MoveTowards(fade, 1f, dt / fadeTime);
            if (fade >= 1f && !string.IsNullOrEmpty(launchScene))
            {
                string scene = launchScene;
                launchScene = null;
                LoadingScreen.Load(scene);
            }
            return;
        }

        fade = Mathf.MoveTowards(fade, 0f, dt / 1.2f);
        if (fade < 0.5f)
            uiAlpha = Mathf.MoveTowards(uiAlpha, 1f, dt * 2f);

        int count = Items().Count;
        int move = GameInput.NavigateVertical;
        if (move != 0)
        {
            selected = (selected + move + count) % count;
            UpdateShot();
        }

        int adjust = GameInput.NavigateHorizontal;
        if (adjust != 0)
            Adjust(adjust);

        if (GameInput.ConfirmPressed)
            Activate(selected);
        else if (GameInput.BackPressed)
            Back();
    }

    void LateUpdate()
    {
        // Handheld drift on the active shot
        if (currentShot == null)
            return;

        foreach (KeyValuePair<Transform, CinemachineVirtualCamera> pair in shots)
        {
            Transform anchor = pair.Key;
            Transform cam = pair.Value.transform;
            float t = Time.unscaledTime * 0.25f;
            float seed = anchor.GetInstanceID() * 0.013f;
            Vector3 offset = new Vector3(Mathf.PerlinNoise(t, seed) - 0.5f, Mathf.PerlinNoise(seed, t) - 0.5f, 0f) * (2f * driftPosition);
            Vector3 angles = new Vector3(Mathf.PerlinNoise(t + 3.1f, seed) - 0.5f, Mathf.PerlinNoise(seed, t + 7.7f) - 0.5f, 0f) * (2f * driftDegrees);
            cam.SetPositionAndRotation(anchor.position + anchor.rotation * offset, anchor.rotation * Quaternion.Euler(angles));
        }
    }

    // ---- UI ----

    private GUIStyle titleStyle, subtitleStyle, itemStyle, textStyle, hintStyle, headerStyle;
    private Texture2D panelTexture, white;
    private float styleScale = -1f;

    void EnsureStyles(float scale)
    {
        if (panelTexture == null)
        {
            // Dark panel on the left that fades out to the right
            panelTexture = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float a = x < 150 ? 0.82f : Mathf.Lerp(0.82f, 0f, (x - 150) / 105f);
                panelTexture.SetPixel(x, 0, new Color(0.02f, 0.025f, 0.035f, a));
            }
            panelTexture.Apply();
            white = Texture2D.whiteTexture;
        }

        if (Mathf.Approximately(styleScale, scale))
            return;
        styleScale = scale;

        Font font = WorldLabel.SharedFont;
        titleStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(64 * scale), fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        subtitleStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(20 * scale), normal = { textColor = new Color(1f, 1f, 1f, 0.6f) } };
        headerStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(18 * scale), fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.3f, 0.25f) } };
        itemStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(30 * scale), alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
        textStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(20 * scale), wordWrap = true, richText = true, normal = { textColor = new Color(1f, 1f, 1f, 0.85f) } };
        hintStyle = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(16 * scale), normal = { textColor = new Color(1f, 1f, 1f, 0.45f) } };
    }

    void OnGUI()
    {
        float scale = Screen.height / 1080f;
        EnsureStyles(scale);
        Color baseColor = GUI.color;

        if (uiAlpha > 0f)
            DrawMenu(scale);

        if (fade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
        }
        GUI.color = baseColor;
    }

    void DrawMenu(float scale)
    {
        float a = uiAlpha;
        float panelWidth = 760 * scale;
        GUI.color = new Color(1f, 1f, 1f, a);
        GUI.DrawTexture(new Rect(0, 0, panelWidth, Screen.height), panelTexture);

        float x = 90 * scale;
        float y = 120 * scale;

        GUI.Label(new Rect(x, y, 700 * scale, 80 * scale), "WHISPERING DEATH", titleStyle);
        y += 82 * scale;
        GUI.color = new Color(1f, 0.25f, 0.2f, a);
        GUI.DrawTexture(new Rect(x, y, 90 * scale, 4 * scale), white);
        GUI.color = new Color(1f, 1f, 1f, a);
        y += 16 * scale;
        GUI.Label(new Rect(x, y, 600 * scale, 30 * scale), "a tabletop sniper game", subtitleStyle);
        y += 90 * scale;

        string header = page switch
        {
            Page.Play => "SELECT LEVEL",
            Page.Controls => "CONTROLS",
            Page.Settings => "SETTINGS",
            Page.Quit => "LEAVE THE HIDEOUT?",
            _ => "",
        };
        if (header.Length > 0)
        {
            GUI.Label(new Rect(x, y, 600 * scale, 30 * scale), header, headerStyle);
            y += 40 * scale;
        }

        if (page == Page.Controls)
        {
            float h = DrawControls(new Rect(x, y, 560 * scale, 520 * scale), scale);
            y += h + 20 * scale;
        }

        // Items
        List<string> items = Items();
        float itemHeight = 58 * scale;
        Event e = Event.current;
        Vector2 mouse = e.mousePosition;
        bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 1f && e.type == EventType.Repaint;
        if (e.type == EventType.Repaint)
            lastMouse = mouse;

        float targetBar = y + selected * itemHeight;
        if (e.type == EventType.Repaint)
            selectionY = selectionY <= 0f ? targetBar : Mathf.Lerp(selectionY, targetBar, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));

        for (int i = 0; i < items.Count; i++)
        {
            Rect row = new Rect(x - 30 * scale, y + i * itemHeight, 560 * scale, itemHeight);
            if (!launching && row.Contains(mouse))
            {
                if (mouseMoved && selected != i)
                {
                    selected = i;
                    UpdateShot();
                }
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    selected = i;
                    Activate(i);
                    e.Use();
                    return;
                }
            }
        }

        // Selection bar
        GUI.color = new Color(1f, 1f, 1f, 0.07f * a);
        GUI.DrawTexture(new Rect(x - 30 * scale, selectionY, 560 * scale, itemHeight), white);
        GUI.color = new Color(1f, 0.25f, 0.2f, a);
        GUI.DrawTexture(new Rect(x - 30 * scale, selectionY + 10 * scale, 5 * scale, itemHeight - 20 * scale), white);

        for (int i = 0; i < items.Count; i++)
        {
            bool isSelected = i == selected;
            float shift = isSelected ? 14 * scale : 0f;
            GUI.color = new Color(1f, 1f, 1f, (isSelected ? 1f : 0.55f) * a);
            GUI.Label(new Rect(x + shift, y + i * itemHeight, 520 * scale, itemHeight), items[i], itemStyle);
        }
        y += items.Count * itemHeight + 20 * scale;

        // Level details
        if (page == Page.Play && selected < levels.Length)
        {
            LevelEntry level = levels[selected];
            GUI.color = new Color(1f, 1f, 1f, a);
            int best = GameSettings.BestScore(level.scene);
            string text = level.description + (best > 0 ? $"\n\n<b>Best score</b>  {best}" : "\n\n<b>Best score</b>  -") + "\n<b>Mode</b>  Basic";
            GUI.Label(new Rect(x, y, 540 * scale, 240 * scale), text, textStyle);
        }
        else if (page == Page.Settings && selected == 0)
        {
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(x, y, 540 * scale, 120 * scale), "Helps aiming with a controller: slows the crosshair over targets and pulls it towards them.", textStyle);
        }

        // Footer
        GUI.color = new Color(1f, 1f, 1f, a);
        string hint = page == Page.Settings
            ? "Up/Down  select     Left/Right  change     Enter / A  toggle     Esc / B  back"
            : "Up/Down  select     Enter / A  confirm     Esc / B  back";
        GUI.Label(new Rect(x, Screen.height - 70 * scale, 900 * scale, 30 * scale), hint, hintStyle);
    }

    float DrawControls(Rect area, float scale)
    {
        string[,] rows =
        {
            { "Aim", "Mouse", "Right stick" },
            { "Shoot", "Left mouse", "RT / A" },
            { "Steady aim", "Right mouse", "LT" },
            { "Walk around the table", "A / D", "LB / RB" },
            { "Intel view", "V", "Y" },
            { "Reload", "R", "X" },
            { "Restart", "F5", "Back / View" },
        };

        float rowHeight = 34 * scale;
        float y = area.y;
        GUI.Label(new Rect(area.x + 250 * scale, y, 150 * scale, rowHeight), "<b>Keyboard</b>", textStyle);
        GUI.Label(new Rect(area.x + 400 * scale, y, 180 * scale, rowHeight), "<b>Controller</b>", textStyle);
        y += rowHeight;
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            GUI.Label(new Rect(area.x, y, 250 * scale, rowHeight), rows[i, 0], textStyle);
            GUI.Label(new Rect(area.x + 250 * scale, y, 150 * scale, rowHeight), rows[i, 1], textStyle);
            GUI.Label(new Rect(area.x + 400 * scale, y, 180 * scale, rowHeight), rows[i, 2], textStyle);
            y += rowHeight;
        }
        return y - area.y;
    }
}
