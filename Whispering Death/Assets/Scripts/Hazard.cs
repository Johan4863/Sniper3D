using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Something in the level that can be shot to cause an "accident":
///   Topple   - a tall stack tips over towards the nearest person and crushes whoever is under it.
///   Electric - a device shorts out and shocks everyone standing close to it.
/// Accident victims raise no alarm when found (guards only come to look).
/// The laser dot turns yellow over a hazard; the intel view (V) marks all of them.
/// </summary>
public class Hazard : MonoBehaviour
{
    public enum Kind { Topple, Electric }

    public Kind kind = Kind.Topple;
    [Tooltip("Topple: length of the fall (usually the object's height). Electric: shock radius.")]
    public float reach = 0.4f;
    [Tooltip("Topple: width of the strip it falls on.")]
    public float width = 0.3f;
    public string label = "Unstable stack";

    private static readonly List<Hazard> all = new List<Hazard>();
    public static IReadOnlyList<Hazard> All => all;

    public bool Used { get; private set; }
    private float hoverUntil;

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    /// Called by the laser while its dot is on this hazard.
    public void Hover() => hoverUntil = Time.unscaledTime + 0.1f;

    /// Called when shot. Returns false if already used.
    public bool Trigger()
    {
        if (Used)
            return false;
        Used = true;
        StartCoroutine(kind == Kind.Topple ? Topple() : Shock());
        return true;
    }

    // ---- Topple ----

    IEnumerator Topple()
    {
        Vector3 basePoint = transform.position;
        Vector3 direction = FallDirection(basePoint);
        Vector3 axis = Vector3.Cross(Vector3.up, direction);
        Vector3 pivot = basePoint + direction * (width * 0.5f);

        // Wobble, then fall faster and faster
        float wobble = 0.25f;
        for (float t = 0f; t < wobble; t += Time.deltaTime)
        {
            transform.RotateAround(pivot, axis, Mathf.Sin(t / wobble * Mathf.PI * 3f) * 25f * Time.deltaTime);
            yield return null;
        }

        float angle = 0f, speed = 30f;
        while (angle < 88f)
        {
            speed += 900f * Time.deltaTime;
            float step = Mathf.Min(speed * Time.deltaTime, 88f - angle);
            transform.RotateAround(pivot, axis, step);
            angle += step;
            yield return null;
        }

        // Crush everyone in the strip it landed on
        Vector3 end = basePoint + direction * (reach + width * 0.5f);
        foreach (EnemyController npc in new List<EnemyController>(EnemyController.All))
        {
            if (!npc.IsAlive)
                continue;
            if (DistanceToSegment(Flat(npc.transform.position), Flat(basePoint), Flat(end)) <= width * 0.5f + 0.07f)
                npc.KillByAccident("crushed by " + label.ToLowerInvariant());
        }
        CameraShake();
    }

    Vector3 FallDirection(Vector3 from)
    {
        // Towards the nearest living person within reach, otherwise away from the sniper
        EnemyController best = null;
        float bestDistance = reach + width;
        foreach (EnemyController npc in EnemyController.All)
        {
            if (!npc.IsAlive)
                continue;
            float d = Vector3.Distance(Flat(npc.transform.position), Flat(from));
            if (d < bestDistance)
            {
                bestDistance = d;
                best = npc;
            }
        }

        Vector3 dir;
        if (best != null)
            dir = Flat(best.transform.position) - Flat(from);
        else
        {
            Camera cam = CameraUtils.ActiveCamera;
            dir = cam != null ? Flat(from) - Flat(cam.transform.position) : Vector3.forward;
        }
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
    }

    // ---- Electric ----

    IEnumerator Shock()
    {
        Vector3 centre = transform.position + Vector3.up * 0.1f;
        var lightGo = new GameObject("Shock Light");
        lightGo.transform.position = centre + Vector3.up * 0.15f;
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.55f, 0.75f, 1f);
        light.range = reach * 3f;

        var sparks = new List<Transform>();
        var sparkMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.8f, 0.9f, 1f) };
        for (int i = 0; i < 10; i++)
        {
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(spark.GetComponent<Collider>());
            spark.GetComponent<Renderer>().sharedMaterial = sparkMaterial;
            spark.transform.localScale = Vector3.one * 0.015f;
            spark.transform.position = centre;
            sparks.Add(spark.transform);
        }

        bool killed = false;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            light.intensity = Random.value > 0.4f ? Random.Range(3f, 8f) : 0.2f;
            foreach (Transform s in sparks)
                s.position = centre + Random.insideUnitSphere * reach * 0.6f + Vector3.up * Random.Range(0f, 0.2f);

            if (!killed && t > 0.2f)
            {
                killed = true;
                foreach (EnemyController npc in new List<EnemyController>(EnemyController.All))
                    if (npc.IsAlive && Vector3.Distance(Flat(npc.transform.position), Flat(transform.position)) <= reach)
                        npc.KillByAccident("electrocuted by " + label.ToLowerInvariant());
            }
            yield return null;
        }

        foreach (Transform s in sparks)
            Destroy(s.gameObject);
        Destroy(lightGo);
        Destroy(sparkMaterial);

        // The device is dead now
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            r.material.color *= 0.4f;
    }

    // ---- Helpers ----

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    static void CameraShake()
    {
        if (KillCam.Instance != null)
            KillCam.Instance.Shake(0.25f);
    }

    // ---- Marker ----

    void OnGUI()
    {
        if (Used || LoadingScreen.IsLoading)
            return;
        bool hovered = Time.unscaledTime < hoverUntil;
        if (!hovered && !IntelView.Active)
            return;

        Camera cam = CameraUtils.ActiveCamera;
        if (cam == null)
            return;
        Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * (kind == Kind.Topple ? reach + 0.1f : 0.35f));
        if (screen.z <= 0f)
            return;

        float scale = Screen.height / 1080f;
        var style = new GUIStyle(GUI.skin.label)
        {
            font = WorldLabel.SharedFont, fontSize = Mathf.RoundToInt((hovered ? 20 : 16) * scale), fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.85f, 0.2f, hovered ? 1f : 0.8f) },
        };
        string text = hovered ? $"ACCIDENT\n<size={Mathf.RoundToInt(14 * scale)}>{label}</size>" : "!";
        style.richText = true;
        var rect = new Rect(screen.x - 120 * scale, Screen.height - screen.y - 30 * scale, 240 * scale, 50 * scale);
        Color c = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        var shadowStyle = new GUIStyle(style) { normal = { textColor = Color.black } };
        GUI.Label(new Rect(rect.x + 1.5f * scale, rect.y + 1.5f * scale, rect.width, rect.height), text, shadowStyle);
        GUI.color = c;
        GUI.Label(rect, text, style);
    }
}
