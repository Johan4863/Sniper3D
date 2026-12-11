using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The surface the NPCs walk on (the table mat or the generated desk).
/// Used to push bodies that die near the edge off the table.
/// </summary>
public static class PlayArea
{
    private static Scene cachedScene;
    private static bool cachedFound;
    private static Bounds cachedBounds;

    public static bool TryGetBounds(out Bounds bounds)
    {
        LevelGenerator generator = LevelGenerator.Active;
        if (generator != null)
        {
            Vector3 c = generator.transform.position;
            bounds = new Bounds(new Vector3(c.x, generator.surfaceY, c.z), new Vector3(generator.size.x, 0.1f, generator.size.y));
            return true;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene != cachedScene)
        {
            cachedScene = scene;
            cachedFound = false;
            GameObject mat = GameObject.Find("Table Mat");
            if (mat != null)
            {
                if (mat.TryGetComponent(out Collider collider))
                {
                    cachedBounds = collider.bounds;
                    cachedFound = true;
                }
                else if (mat.TryGetComponent(out Renderer renderer))
                {
                    cachedBounds = renderer.bounds;
                    cachedFound = true;
                }
            }
        }
        bounds = cachedBounds;
        return cachedFound;
    }

    /// If the point is within margin of an edge, returns the outward direction of the nearest edge.
    public static bool TryEdgeDirection(Vector3 point, float margin, out Vector3 outward)
    {
        outward = Vector3.zero;
        if (!TryGetBounds(out Bounds b))
            return false;

        float left = point.x - b.min.x, right = b.max.x - point.x;
        float back = point.z - b.min.z, front = b.max.z - point.z;
        float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
        if (nearest > margin || nearest < -margin)
            return false;

        if (nearest == left) outward = Vector3.left;
        else if (nearest == right) outward = Vector3.right;
        else if (nearest == back) outward = Vector3.back;
        else outward = Vector3.forward;
        return true;
    }
}
