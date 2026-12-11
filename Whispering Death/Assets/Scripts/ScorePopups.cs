using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Floating score text at the spot where something happened
/// ("HEADSHOT +50", "ACCIDENT +300", "COMBO x3"...). Added by MissionManager.
/// </summary>
public class ScorePopups : MonoBehaviour
{
    struct Popup
    {
        public Vector3 world;
        public string text;
        public Color color;
        public float start;
        public float line;   // stacked popups at the same spot
    }

    const float Life = 1.8f;

    public static ScorePopups Instance { get; private set; }

    private readonly List<Popup> popups = new List<Popup>();
    private GUIStyle style;
    private float styleScale = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static readonly Color Gold = new Color(1f, 0.82f, 0.2f);
    public static readonly Color White = new Color(0.95f, 0.95f, 0.95f);
    public static readonly Color Red = new Color(1f, 0.3f, 0.25f);
    public static readonly Color Green = new Color(0.45f, 1f, 0.5f);
    public static readonly Color Blue = new Color(0.5f, 0.8f, 1f);

    public static void Show(Vector3 world, string text, Color color)
    {
        if (Instance == null)
            return;
        // Stack under other recent popups at the same place
        int stacked = 0;
        foreach (Popup p in Instance.popups)
            if (Time.unscaledTime - p.start < 0.6f && (p.world - world).sqrMagnitude < 0.04f)
                stacked++;
        Instance.popups.Add(new Popup { world = world, text = text, color = color, start = Time.unscaledTime, line = stacked });
    }

    void OnGUI()
    {
        if (popups.Count == 0 || LoadingScreen.IsLoading)
            return;
        Camera cam = CameraUtils.ActiveCamera;
        if (cam == null)
            return;

        float scale = Screen.height / 1080f;
        if (!Mathf.Approximately(scale, styleScale))
        {
            styleScale = scale;
            style = new GUIStyle
            {
                font = WorldLabel.SharedFont, fontSize = Mathf.RoundToInt(26 * scale), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter, richText = true,
            };
        }

        Color baseColor = GUI.color;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            Popup p = popups[i];
            float age = Time.unscaledTime - p.start;
            if (age > Life)
            {
                popups.RemoveAt(i);
                continue;
            }

            Vector3 screen = cam.WorldToScreenPoint(p.world);
            if (screen.z <= 0f)
                continue;

            float rise = Mathf.Sqrt(age / Life) * 70f * scale;
            float pop = age < 0.12f ? Mathf.Lerp(1.5f, 1f, age / 0.12f) : 1f;
            float alpha = age > Life - 0.5f ? (Life - age) / 0.5f : 1f;
            float y = Screen.height - screen.y - 40f * scale - rise + p.line * 32f * scale;
            var rect = new Rect(screen.x - 250 * scale, y - 20 * scale, 500 * scale, 40 * scale);

            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.ScaleAroundPivot(Vector2.one * pop, rect.center);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(rect.x + 2 * scale, rect.y + 2 * scale, rect.width, rect.height), p.text, style);
            style.normal.textColor = new Color(p.color.r, p.color.g, p.color.b, alpha);
            GUI.Label(rect, p.text, style);
            GUI.matrix = matrix;
        }
        GUI.color = baseColor;
    }
}
