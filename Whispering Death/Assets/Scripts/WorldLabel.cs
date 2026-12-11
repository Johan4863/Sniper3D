using UnityEngine;

/// <summary>
/// 3D text in the world (signs, notes, labels in the menu room). Built at runtime
/// with a system font, so no font asset is needed.
/// </summary>
public class WorldLabel : MonoBehaviour
{
    [TextArea(2, 10)] public string text = "Label";
    public Color color = Color.white;
    [Tooltip("World height of one line of text.")]
    public float lineHeight = 0.05f;
    public TextAnchor anchor = TextAnchor.MiddleCenter;
    public TextAlignment alignment = TextAlignment.Center;
    public bool bold = false;

    private TextMesh textMesh;

    private static Font font;

    public static Font SharedFont
    {
        get
        {
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial", "Helvetica" }, 64);
            return font;
        }
    }

    void Awake()
    {
        textMesh = gameObject.AddComponent<TextMesh>();
        textMesh.font = SharedFont;
        textMesh.fontSize = 64;
        // A line is about characterSize * fontSize / 10 units high
        textMesh.characterSize = lineHeight * 10f / textMesh.fontSize;
        textMesh.anchor = anchor;
        textMesh.alignment = alignment;
        textMesh.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        textMesh.richText = true;
        textMesh.color = color;
        textMesh.text = text;
        GetComponent<MeshRenderer>().sharedMaterial = SharedFont.material;
    }

    public void SetText(string value)
    {
        text = value;
        if (textMesh != null)
            textMesh.text = value;
    }

    public void SetColor(Color value)
    {
        color = value;
        if (textMesh != null)
            textMesh.color = value;
    }
}
