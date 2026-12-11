using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws hierarchy separators: any GameObject whose name starts with "---"
/// (e.g. "--- CAMERAS ---") is shown as a colored category bar.
/// Separators are tagged EditorOnly, so they are stripped from builds.
/// Create one with GameObject > Create Separator.
/// </summary>
[InitializeOnLoad]
public static class HierarchySeparators
{
    private const string Prefix = "---";

    private static GUIStyle labelStyle;

    static HierarchySeparators()
    {
        EditorApplication.hierarchyWindowItemOnGUI -= OnHierarchyItem;
        EditorApplication.hierarchyWindowItemOnGUI += OnHierarchyItem;
    }

    static void OnHierarchyItem(int instanceID, Rect rect)
    {
        GameObject go = EditorUtility.InstanceIDToObject(instanceID) as GameObject;
        if (go == null || !go.name.StartsWith(Prefix))
            return;

        if (Event.current.type != EventType.Repaint)
            return;

        string title = go.name.Trim('-', ' ').ToUpperInvariant();
        Color color = ColorFor(title);

        // Cover the default row (icon + name), keep a small margin
        Rect bar = new Rect(rect.x - 2f, rect.y + 1f, rect.width + 4f, rect.height - 2f);
        EditorGUI.DrawRect(bar, color);
        EditorGUI.DrawRect(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), color * 0.7f);

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
            };
            labelStyle.normal.textColor = Color.white;
        }

        GUI.Label(bar, title, labelStyle);
    }

    // Stable, pleasant color per category name
    static Color ColorFor(string title)
    {
        int hash = 17;
        foreach (char c in title)
            hash = hash * 31 + c;

        float hue = Mathf.Abs(hash % 360) / 360f;
        Color color = Color.HSVToRGB(hue, 0.45f, EditorGUIUtility.isProSkin ? 0.42f : 0.62f);
        color.a = 1f;
        return color;
    }

    [MenuItem("GameObject/Create Separator", false, 0)]
    static void CreateSeparator(MenuCommand command)
    {
        GameObject go = new GameObject("--- NEW CATEGORY ---");
        go.tag = "EditorOnly";
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Separator");
        Selection.activeObject = go;
    }
}
