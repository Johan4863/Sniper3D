using UnityEngine;

/// <summary>
/// Places the sniper's viewpoints (the CameraSwitcher cameras) around a table, in order,
/// each at its own distance and height. Used by hand-made levels; LevelGenerator
/// calls Place with the level's random seed.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class ViewpointRing : MonoBehaviour
{
    public CameraSwitcher cameraSwitcher;
    [Tooltip("Size of the table top (x, z), centred on this object.")]
    public Vector2 size = new Vector2(4f, 6f);
    public float surfaceY = 0.3751f;
    public float minDistance = 1.0f, maxDistance = 2.2f;
    public float minHeight = 1.1f, maxHeight = 3.0f;
    [Tooltip("Same seed = same viewpoints every time.")]
    public int seed = 1;

    void Awake()
    {
        Vector3 c = transform.position;
        Place(cameraSwitcher, new Vector3(c.x, surfaceY, c.z), size, minDistance, maxDistance, minHeight, maxHeight, new System.Random(seed));
    }

    public static void Place(CameraSwitcher switcher, Vector3 center, Vector2 size, float minDistance, float maxDistance,
        float minHeight, float maxHeight, System.Random random)
    {
        if (switcher == null || switcher.cameras == null)
            return;

        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

        Camera[] cams = switcher.cameras;
        int n = cams.Length;
        float startAngle = Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            if (cams[i] == null)
                continue;
            // Around the table in order, each spot pushed in or out, up or down
            float angle = (startAngle - i * 360f / n + Range(-12f, 12f)) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            // Distance from the centre to the table edge in this direction
            float edge = Mathf.Min(size.x * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.x)), size.y * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.z)));
            float distance = edge + Range(minDistance, maxDistance);
            float height = Range(minHeight, maxHeight);
            Vector3 position = center + dir * distance + Vector3.up * height;

            // Look at a point between the centre and the near half of the table
            Vector3 look = center + dir * edge * Range(0.05f, 0.45f);
            cams[i].transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position));
            cams[i].farClipPlane = Mathf.Max(cams[i].farClipPlane, 40f);
        }
    }
}
