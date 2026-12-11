using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Intel view (V / Y): colors NPCs by the role the player knows about, shows their
/// names and roles above their heads, and opens an intel panel with the mission brief
/// and side objectives. Created by the MissionManager.
///
/// Spies show up as civilians and additional targets under their cover role,
/// until intel (from a killed spy) reveals them.
/// </summary>
public class IntelView : MonoBehaviour
{
    public static IntelView Instance { get; private set; }
    public static bool Active => Instance != null && Instance.active;

    private static readonly Color GuardColor = new Color(0.9f, 0.2f, 0.15f);
    private static readonly Color TargetColor = new Color(1f, 0.82f, 0.1f);
    private static readonly Color AdditionalTargetColor = new Color(1f, 0.45f, 0.05f);
    private static readonly Color CivilianColor = new Color(0.25f, 0.5f, 1f);
    private static readonly Color SpyColor = new Color(0.7f, 0.3f, 1f);
    private static readonly Color DeadColor = new Color(0.35f, 0.35f, 0.35f);

    private static readonly string[] NpcTags =
    {
        "Soldier", "SoldierHead", "Target", "TargetHead", "Civilian", "CivilianHead", "DeadEnemy",
    };

    private bool active;
    private readonly Dictionary<Renderer, Color> originalColors = new Dictionary<Renderer, Color>();
    private readonly List<LineRenderer> routeLines = new List<LineRenderer>();
    private Material routeMaterial;

    /// Set when a spy has been killed and the additional targets are known.
    public bool AdditionalTargetsRevealed { get; private set; }
    /// Set when a spy has been killed in a level without additional targets.
    public bool RoutesRevealed { get; private set; }

    private GUIStyle labelStyle, panelTitleStyle, panelStyle;
    private Texture2D panelTexture;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (routeMaterial != null)
            Destroy(routeMaterial);
    }

    void Update()
    {
        if (GameInput.IntelViewPressed && MissionManager.Instance != null && !MissionManager.Instance.InBrief)
            SetActive(!active);

        if (active)
            ApplyColors(); // NPCs die or get revealed while the view is open
    }

    public void SetActive(bool value)
    {
        active = value;
        if (active)
            ApplyColors();
        else
            RestoreColors();

        foreach (LineRenderer line in routeLines)
            if (line != null)
                line.enabled = active;
    }

    // ---- Intel from spies ----

    /// Reveals what a dead spy knew: the additional targets, or else the guard routes.
    public string RevealIntel()
    {
        bool anyAdditional = false;
        foreach (EnemyController npc in EnemyController.All)
            if (npc.IsAdditionalTarget && npc.IsAlive)
                anyAdditional = true;

        if (anyAdditional && !AdditionalTargetsRevealed)
        {
            AdditionalTargetsRevealed = true;
            return "Intel: additional target revealed (press V)";
        }

        if (!RoutesRevealed)
        {
            RoutesRevealed = true;
            BuildRouteLines();
            return "Intel: guard routes revealed (press V)";
        }

        return "Intel: nothing new";
    }

    void BuildRouteLines()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        routeMaterial = new Material(shader);

        foreach (SimpleAI ai in FindObjectsByType<SimpleAI>(FindObjectsSortMode.None))
        {
            EnemyController npc = ai.GetComponent<EnemyController>();
            if (npc == null || npc.Role != NpcRole.Guard || ai.waypoints == null || ai.waypoints.Length < 2)
                continue;

            var lineObject = new GameObject($"Route ({npc.DisplayName})");
            lineObject.transform.SetParent(transform, false);
            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = routeMaterial;
            line.loop = true;
            line.positionCount = ai.waypoints.Length;
            line.widthMultiplier = 0.012f;
            line.startColor = line.endColor = new Color(GuardColor.r, GuardColor.g, GuardColor.b, 0.6f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < ai.waypoints.Length; i++)
            {
                Vector3 p = ai.waypoints[i] != null ? ai.waypoints[i].position : ai.transform.position;
                p.y = ai.transform.position.y - 0.08f; // just above the table
                line.SetPosition(i, p);
            }
            line.enabled = active;
            routeLines.Add(line);
        }
    }

    // ---- What the player knows ----

    public bool IsKnownAdditionalTarget(EnemyController npc) => npc.IsAdditionalTarget && AdditionalTargetsRevealed;

    public string KnownRoleLabel(EnemyController npc)
    {
        if (!npc.IsAlive) return npc.Role == NpcRole.Spy ? "SPY (DEAD)" : "DEAD";
        if (npc.Role == NpcRole.Target) return "TARGET";
        if (IsKnownAdditionalTarget(npc)) return "ADDITIONAL TARGET";
        return npc.CoverRole == NpcRole.Guard ? "GUARD" : "CIVILIAN";
    }

    public Color KnownRoleColor(EnemyController npc)
    {
        if (!npc.IsAlive) return npc.Role == NpcRole.Spy ? SpyColor * 0.6f : DeadColor;
        if (npc.Role == NpcRole.Target) return TargetColor;
        if (IsKnownAdditionalTarget(npc)) return AdditionalTargetColor;
        return npc.CoverRole == NpcRole.Guard ? GuardColor : CivilianColor;
    }

    // ---- Colors ----

    void ApplyColors()
    {
        foreach (EnemyController npc in EnemyController.All)
        {
            Color color = KnownRoleColor(npc);
            foreach (Renderer renderer in npc.GetComponentsInChildren<Renderer>())
            {
                if (!IsNpcRenderer(renderer))
                    continue;
                if (!originalColors.ContainsKey(renderer))
                    originalColors[renderer] = renderer.material.color;
                renderer.material.color = color;
            }
        }
    }

    void RestoreColors()
    {
        foreach (KeyValuePair<Renderer, Color> entry in originalColors)
            if (entry.Key != null)
                entry.Key.material.color = entry.Value;
        originalColors.Clear();
    }

    static bool IsNpcRenderer(Renderer renderer)
    {
        if (renderer is LineRenderer)
            return false;
        foreach (string tag in NpcTags)
            if (renderer.CompareTag(tag))
                return true;
        return false;
    }

    // ---- Drawing ----

    void EnsureStyles(float scale)
    {
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold, richText = true };
            panelTitleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            panelStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            panelTexture.Apply();
        }
        labelStyle.fontSize = Mathf.RoundToInt(17 * scale);
        panelTitleStyle.fontSize = Mathf.RoundToInt(22 * scale);
        panelStyle.fontSize = Mathf.RoundToInt(17 * scale);
    }

    void OnGUI()
    {
        if (LoadingScreen.IsLoading)
            return;
        if (!active || MissionManager.Instance == null || !MissionManager.IsPlaying)
            return;

        float scale = Screen.height / 1080f;
        EnsureStyles(scale);
        DrawLabels(scale);
        DrawPanel(scale);
    }

    void DrawLabels(float scale)
    {
        Camera camera = CameraUtils.ActiveCamera;
        if (camera == null)
            return;

        foreach (EnemyController npc in EnemyController.All)
        {
            Vector3 world = npc.transform.position + Vector3.up * 0.17f;
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z <= 0f)
                continue;

            Color color = KnownRoleColor(npc);
            string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(color, Color.white, 0.35f));
            string text = $"{npc.DisplayName}\n<color=#{hex}>{KnownRoleLabel(npc)}</color>";
            Rect rect = new Rect(screen.x - 150 * scale, Screen.height - screen.y - 60 * scale, 300 * scale, 56 * scale);

            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), $"{npc.DisplayName}\n{KnownRoleLabel(npc)}", labelStyle);
            GUI.color = Color.white;
            GUI.Label(rect, text, labelStyle);
        }
    }

    void DrawPanel(float scale)
    {
        List<string> lines = MissionManager.Instance.BriefLines(true);
        float width = 470 * scale;
        float lineHeight = 26 * scale;
        float height = (56 + lines.Count * 26 + 16) * scale;
        Rect panel = new Rect(Screen.width - width - 20 * scale, 20 * scale, width, height);
        GUI.DrawTexture(panel, panelTexture);

        GUI.Label(new Rect(panel.x + 16 * scale, panel.y + 10 * scale, width, 34 * scale), "INTEL", panelTitleStyle);
        float y = panel.y + 52 * scale;
        foreach (string line in lines)
        {
            GUI.Label(new Rect(panel.x + 16 * scale, y, width - 32 * scale, lineHeight), line, panelStyle);
            y += lineHeight;
        }
    }
}
