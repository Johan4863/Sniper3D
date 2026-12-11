using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a random layout for a big desk level every time it loads:
/// desk clutter (cover that blocks shots and sight lines), guard patrols,
/// the target's walk and escape route, civilians, security cameras, decoys,
/// the alarm button and the sniper's viewpoints.
///
/// The desk is a grid of cells. Props fill cells while every free cell stays
/// reachable; routes are shortest paths between random free cells.
/// Retry keeps the layout (same seed); a new run from the menu rolls a new one.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class LevelGenerator : MonoBehaviour
{
    [Header("Desk")]
    [Tooltip("Size of the playable surface (x, z), centred on this object.")]
    public Vector2 size = new Vector2(6f, 9f);
    public float cellSize = 0.5f;
    [Tooltip("Height of the desk surface.")]
    public float surfaceY = 0.3751f;
    [Range(0.05f, 0.5f)] public float clutter = 0.3f;
    [Tooltip("0 = a new layout every run.")]
    public int seed = 0;

    [Header("Population (min, max)")]
    public Vector2Int guards = new Vector2Int(3, 5);
    public Vector2Int civilians = new Vector2Int(3, 6);
    public Vector2Int securityCameras = new Vector2Int(1, 3);
    public Vector2Int decoys = new Vector2Int(1, 2);
    public float guardSpeed = 0.3f;

    [Header("Scene objects")]
    public EnemyController guardTemplate;
    public EnemyController target;
    public EnemyController civilian;
    public SecurityCamera securityCameraTemplate;
    public Decoy decoyTemplate;
    public Transform alarmBox;
    public CameraSwitcher cameraSwitcher;
    public MissionSetup missionSetup;

    [Header("Viewpoints")]
    public float viewMinDistance = 1.2f;
    public float viewMaxDistance = 2.6f;
    public float viewMinHeight = 1.3f;
    public float viewMaxHeight = 3.6f;

    public static LevelGenerator Active { get; private set; }
    public int Seed { get; private set; }

    /// Set by Retry so the reloaded level keeps its layout.
    public static bool RepeatLastSeed;
    private static int lastSeed;

    private System.Random random;
    private int nx, nz;
    private bool[,] blocked;
    private bool[,] reserved;
    private Transform root;
    private int hazards;
    public int HazardCount => hazards;
    private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

    private static readonly string[] GuardNames =
    {
        "Brock Ironside", "Duke Mallory", "Vance Kowalski", "Rex Tanner", "Gus Hammer",
        "Boris Steel", "Hank Morrow", "Igor Pell", "Sal Brigg", "Clint Doyle",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active = null;
        RepeatLastSeed = false;
        lastSeed = 0;
    }

    void Awake()
    {
        Active = this;
        Seed = seed != 0 ? seed : (RepeatLastSeed && lastSeed != 0 ? lastSeed : new System.Random().Next(1, 999999));
        RepeatLastSeed = false;
        lastSeed = Seed;
        random = new System.Random(Seed);

        root = new GameObject("Generated Layout").transform;
        nx = Mathf.Max(4, Mathf.RoundToInt(size.x / cellSize));
        nz = Mathf.Max(4, Mathf.RoundToInt(size.y / cellSize));
        blocked = new bool[nx, nz];
        reserved = new bool[nx, nz];

        PlaceAlarm();
        PlaceProps();
        PlaceTarget();
        PlaceGuards();
        PlaceCivilians();
        PlaceSecurityCameras();
        PlaceDecoys();
        ScatterDecorations();
        PlaceViewpoints();

        if (missionSetup != null)
            missionSetup.randomSeed = Seed * 31 + 7;
    }

    void OnDestroy()
    {
        if (Active == this)
            Active = null;
    }

    // ---- Grid ----

    Vector3 CellCenter(Vector2Int c, float y)
    {
        Vector3 o = transform.position;
        return new Vector3(o.x - size.x * 0.5f + (c.x + 0.5f) * cellSize, y, o.z - size.y * 0.5f + (c.y + 0.5f) * cellSize);
    }

    bool Inside(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < nx && c.y < nz;
    bool Free(Vector2Int c) => Inside(c) && !blocked[c.x, c.y];
    bool Border(Vector2Int c) => c.x == 0 || c.y == 0 || c.x == nx - 1 || c.y == nz - 1;

    int Range(Vector2Int r) => random.Next(r.x, r.y + 1);
    float RangeF(float a, float b) => a + (float)random.NextDouble() * (b - a);

    static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    int FreeCount()
    {
        int n = 0;
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
                if (!blocked[x, z]) n++;
        return n;
    }

    /// True when every free cell can reach every other.
    bool Connected()
    {
        Vector2Int start = new Vector2Int(-1, -1);
        for (int x = 0; x < nx && start.x < 0; x++)
            for (int z = 0; z < nz; z++)
                if (!blocked[x, z]) { start = new Vector2Int(x, z); break; }
        if (start.x < 0)
            return false;

        var seen = new bool[nx, nz];
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        seen[start.x, start.y] = true;
        int count = 1;
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            foreach (Vector2Int s in Steps)
            {
                Vector2Int n = c + s;
                if (Free(n) && !seen[n.x, n.y])
                {
                    seen[n.x, n.y] = true;
                    count++;
                    queue.Enqueue(n);
                }
            }
        }
        return count == FreeCount();
    }

    List<Vector2Int> Path(Vector2Int from, Vector2Int to)
    {
        var previous = new Dictionary<Vector2Int, Vector2Int>();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        previous[from] = from;
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            if (c == to)
                break;
            // Shuffle the step order a little so paths are not all the same shape
            int offset = random.Next(4);
            for (int i = 0; i < 4; i++)
            {
                Vector2Int n = c + Steps[(i + offset) % 4];
                if (Free(n) && !previous.ContainsKey(n))
                {
                    previous[n] = c;
                    queue.Enqueue(n);
                }
            }
        }
        var path = new List<Vector2Int>();
        if (!previous.ContainsKey(to))
            return path;
        for (Vector2Int c = to; c != from; c = previous[c])
            path.Add(c);
        path.Add(from);
        path.Reverse();
        return path;
    }

    /// Keeps only the cells where the path turns.
    static List<Vector2Int> Corners(List<Vector2Int> path)
    {
        var corners = new List<Vector2Int>();
        for (int i = 0; i < path.Count; i++)
        {
            if (i == 0 || i == path.Count - 1)
            {
                corners.Add(path[i]);
                continue;
            }
            if (path[i] - path[i - 1] != path[i + 1] - path[i])
                corners.Add(path[i]);
        }
        return corners;
    }

    Vector2Int RandomFreeCell(bool avoidReserved = true, bool interior = false)
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            var c = new Vector2Int(random.Next(nx), random.Next(nz));
            if (Free(c) && (!avoidReserved || !reserved[c.x, c.y]) && (!interior || !Border(c)))
                return c;
        }
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
                if (!blocked[x, z]) return new Vector2Int(x, z);
        return Vector2Int.zero;
    }

    // ---- Props ----

    void PlaceProps()
    {
        int target = Mathf.RoundToInt(nx * nz * clutter);
        int placed = 0;
        Vector2Int[] footprints =
        {
            new Vector2Int(1, 1), new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(2, 1),
            new Vector2Int(1, 2), new Vector2Int(3, 1), new Vector2Int(1, 3), new Vector2Int(2, 3),
        };

        for (int attempt = 0; attempt < 600 && placed < target; attempt++)
        {
            Vector2Int f = footprints[random.Next(footprints.Length)];
            // Keep the outer ring free: it is the main walkway
            var origin = new Vector2Int(random.Next(1, nx - f.x), random.Next(1, nz - f.y));
            if (!AreaFree(origin, f))
                continue;

            SetArea(origin, f, true);
            if (!Connected())
            {
                SetArea(origin, f, false);
                continue;
            }
            placed += f.x * f.y;
            BuildProp(origin, f);
        }
    }

    bool AreaFree(Vector2Int origin, Vector2Int f)
    {
        for (int x = 0; x < f.x; x++)
            for (int z = 0; z < f.y; z++)
            {
                var c = origin + new Vector2Int(x, z);
                if (!Free(c) || reserved[c.x, c.y])
                    return false;
            }
        return true;
    }

    void SetArea(Vector2Int origin, Vector2Int f, bool value)
    {
        for (int x = 0; x < f.x; x++)
            for (int z = 0; z < f.y; z++)
                blocked[origin.x + x, origin.y + z] = value;
    }

    void BuildProp(Vector2Int origin, Vector2Int f)
    {
        Vector3 a = CellCenter(origin, surfaceY);
        Vector3 b = CellCenter(origin + f - Vector2Int.one, surfaceY);
        Vector3 center = (a + b) * 0.5f;
        float w = f.x * cellSize * 0.85f;
        float d = f.y * cellSize * 0.85f;
        bool alongZ = f.y > f.x;

        if (f.x == 1 && f.y == 1)
        {
            switch (random.Next(4))
            {
                case 0: Mug(center); break;
                case 1: PencilCup(center); break;
                case 2: BookTower(center, w, d); break;
                default: Can(center); break;
            }
        }
        else if (f.x >= 3 || f.y >= 3)
        {
            if (random.Next(2) == 0) Binders(center, w, d, alongZ);
            else Ruler(center, w, d, alongZ);
        }
        else
        {
            switch (random.Next(4))
            {
                case 0: Laptop(center, w, d, alongZ); break;
                case 1: Box(center, w, d); break;
                case 2: Monitor(center, w, d, alongZ); break;
                default: BookTower(center, w, d); break;
            }
        }
    }

    static readonly Color[] BookColors =
    {
        new Color(0.5f, 0.08f, 0.08f), new Color(0.1f, 0.18f, 0.45f), new Color(0.85f, 0.8f, 0.65f),
        new Color(0.15f, 0.35f, 0.2f), new Color(0.45f, 0.3f, 0.1f), new Color(0.25f, 0.25f, 0.28f),
    };

    Color Pick(Color[] colors) => colors[random.Next(colors.Length)];

    Material Mat(Color color)
    {
        if (!materials.TryGetValue(color, out Material m))
        {
            m = new Material(Shader.Find("Standard")) { color = color };
            m.SetFloat("_Glossiness", 0.35f);
            materials[color] = m;
        }
        return m;
    }

    GameObject Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color, bool solid, float yaw = 0f)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = Mat(color);
        Collider c = go.GetComponent<Collider>();
        if (!solid)
            Destroy(c);
        else if (type != PrimitiveType.Cube)
        {
            // Simple box colliders for everything solid
            Destroy(c);
            go.AddComponent<BoxCollider>();
        }
        go.layer = solid ? LayerMask.NameToLayer("Walls") : 0;
        if (go.layer < 0) go.layer = 0;
        return go;
    }

    Transform Group(string name, Vector3 position)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.position = position;
        return t;
    }

    void BookTower(Vector3 c, float w, float d)
    {
        Transform g = Group("Book Tower", c);
        int books = random.Next(2, 8);
        float y = c.y;
        for (int i = 0; i < books; i++)
        {
            float h = RangeF(0.05f, 0.1f);
            Part(g, PrimitiveType.Cube, new Vector3(c.x + RangeF(-0.02f, 0.02f), y + h * 0.5f, c.z + RangeF(-0.02f, 0.02f)),
                new Vector3(w * RangeF(0.75f, 0.95f), h, d * RangeF(0.7f, 0.9f)), Pick(BookColors), true, RangeF(-8f, 8f));
            y += h;
        }

        // Tall towers can be shot over onto whoever walks past
        float height = y - c.y;
        if (height > 0.3f && random.NextDouble() < 0.75)
            AddHazard(g, Hazard.Kind.Topple, height, Mathf.Min(w, d), "Book tower");
    }

    void AddHazard(Transform group, Hazard.Kind kind, float reach, float width, string label)
    {
        Hazard hazard = group.gameObject.AddComponent<Hazard>();
        hazard.kind = kind;
        hazard.reach = reach;
        hazard.width = width;
        hazard.label = label;
        hazards++;
    }

    void Mug(Vector3 c)
    {
        Transform g = Group("Mug", c);
        Color color = Pick(new[] { new Color(0.9f, 0.9f, 0.88f), new Color(0.7f, 0.15f, 0.1f), new Color(0.15f, 0.3f, 0.55f) });
        Part(g, PrimitiveType.Cylinder, c + Vector3.up * 0.13f, new Vector3(0.24f, 0.13f, 0.24f), color, true);
        Part(g, PrimitiveType.Cylinder, c + Vector3.up * 0.255f, new Vector3(0.21f, 0.003f, 0.21f), new Color(0.18f, 0.09f, 0.04f), false);
        Part(g, PrimitiveType.Cube, c + new Vector3(0.14f, 0.13f, 0f), new Vector3(0.05f, 0.14f, 0.03f), color, false);
    }

    void Can(Vector3 c)
    {
        Transform g = Group("Soda Can", c);
        Part(g, PrimitiveType.Cylinder, c + Vector3.up * 0.12f, new Vector3(0.14f, 0.12f, 0.14f), Pick(new[] { Color.red * 0.8f, new Color(0.1f, 0.5f, 0.2f), new Color(0.9f, 0.6f, 0.1f) }), true);
    }

    void PencilCup(Vector3 c)
    {
        Transform g = Group("Pencil Cup", c);
        Part(g, PrimitiveType.Cylinder, c + Vector3.up * 0.11f, new Vector3(0.17f, 0.11f, 0.17f), new Color(0.15f, 0.3f, 0.25f), true);
        for (int i = 0; i < 4; i++)
        {
            GameObject p = Part(g, PrimitiveType.Cylinder, c + new Vector3(RangeF(-0.03f, 0.03f), 0.27f, RangeF(-0.03f, 0.03f)),
                new Vector3(0.016f, 0.13f, 0.016f), Pick(new[] { new Color(0.95f, 0.75f, 0.1f), new Color(0.2f, 0.4f, 0.9f), Color.red }), false);
            p.transform.rotation = Quaternion.Euler(RangeF(-10f, 10f), 0f, RangeF(-10f, 10f));
        }
    }

    void Laptop(Vector3 c, float w, float d, bool alongZ)
    {
        Transform g = Group("Laptop", c);
        float yaw = (alongZ ? 90f : 0f) + (random.Next(2) == 0 ? 0f : 180f);
        g.rotation = Quaternion.Euler(0f, yaw, 0f);
        float lw = Mathf.Min(alongZ ? d : w, 0.75f), ld = Mathf.Min(alongZ ? w : d, 0.5f);
        Color silver = new Color(0.62f, 0.63f, 0.66f);
        GameObject b = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(lw, 0.03f, ld), silver, true);
        b.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        b.transform.localRotation = Quaternion.identity;
        GameObject lid = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(lw, ld * 0.9f, 0.02f), silver, true);
        lid.transform.localPosition = new Vector3(0f, 0.03f + ld * 0.43f, ld * 0.5f);
        lid.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        GameObject screen = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(lw * 0.9f, ld * 0.75f, 0.004f), new Color(0.05f, 0.1f, 0.2f), false);
        screen.transform.SetParent(lid.transform, true);
        screen.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        if (random.NextDouble() < 0.6)
            AddHazard(g, Hazard.Kind.Electric, 0.5f, 0f, "Frayed laptop cable");
    }

    void Box(Vector3 c, float w, float d)
    {
        Transform g = Group("Box", c);
        float h = RangeF(0.2f, 0.45f);
        Color cardboard = new Color(0.62f, 0.45f, 0.27f);
        Part(g, PrimitiveType.Cube, c + Vector3.up * (h * 0.5f), new Vector3(w * 0.9f, h, d * 0.9f), cardboard, true, RangeF(-6f, 6f));
        Part(g, PrimitiveType.Cube, c + Vector3.up * (h + 0.002f), new Vector3(w * 0.9f, 0.004f, 0.06f), new Color(0.75f, 0.68f, 0.5f), false);
    }

    void Monitor(Vector3 c, float w, float d, bool alongZ)
    {
        Transform g = Group("Monitor", c);
        g.rotation = Quaternion.Euler(0f, alongZ ? 90f : 0f, 0f);
        float mw = Mathf.Max(w, d) * 0.9f;
        Color black = new Color(0.08f, 0.08f, 0.09f);
        GameObject foot = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.02f, 0.2f), black, false);
        foot.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        foot.transform.localRotation = Quaternion.identity;
        GameObject neck = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(0.05f, 0.2f, 0.04f), black, false);
        neck.transform.localPosition = new Vector3(0f, 0.11f, 0f);
        neck.transform.localRotation = Quaternion.identity;
        GameObject panel = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(mw, mw * 0.58f, 0.04f), black, true);
        panel.transform.localPosition = new Vector3(0f, 0.2f + mw * 0.29f, 0f);
        panel.transform.localRotation = Quaternion.identity;
        if (random.NextDouble() < 0.6)
            AddHazard(g, Hazard.Kind.Electric, 0.5f, 0f, "Faulty monitor");
    }

    void Binders(Vector3 c, float w, float d, bool alongZ)
    {
        Transform g = Group("Binders", c);
        float length = alongZ ? d : w;
        int count = Mathf.Max(3, Mathf.RoundToInt(length / 0.09f));
        float step = length / count;
        for (int i = 0; i < count; i++)
        {
            float offset = -length * 0.5f + step * (i + 0.5f);
            float h = RangeF(0.3f, 0.4f);
            Vector3 p = c + (alongZ ? new Vector3(0f, h * 0.5f, offset) : new Vector3(offset, h * 0.5f, 0f));
            Vector3 s = alongZ ? new Vector3(0.28f, h, step * 0.92f) : new Vector3(step * 0.92f, h, 0.28f);
            Part(g, PrimitiveType.Cube, p, s, Pick(BookColors), true);
        }
    }

    void Ruler(Vector3 c, float w, float d, bool alongZ)
    {
        // A low wall: a ruler standing on its edge between two staplers
        Transform g = Group("Ruler Wall", c);
        float length = (alongZ ? d : w) * 1.05f;
        Part(g, PrimitiveType.Cube, c + Vector3.up * 0.13f, alongZ ? new Vector3(0.02f, 0.26f, length) : new Vector3(length, 0.26f, 0.02f), new Color(0.85f, 0.75f, 0.35f), true);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 end = c + (alongZ ? new Vector3(0f, 0.04f, s * length * 0.45f) : new Vector3(s * length * 0.45f, 0.04f, 0f));
            Part(g, PrimitiveType.Cube, end, alongZ ? new Vector3(0.09f, 0.08f, 0.3f) : new Vector3(0.3f, 0.08f, 0.09f), new Color(0.7f, 0.08f, 0.06f), true);
        }
    }

    void ScatterDecorations()
    {
        // Flat things that do not block anything: notes, coins, paper clips, pens
        int count = nx * nz / 6;
        for (int i = 0; i < count; i++)
        {
            Vector2Int cell = RandomFreeCell(false);
            Vector3 p = CellCenter(cell, surfaceY) + new Vector3(RangeF(-0.2f, 0.2f), 0f, RangeF(-0.2f, 0.2f));
            switch (random.Next(4))
            {
                case 0: Part(root, PrimitiveType.Cube, p + Vector3.up * 0.002f, new Vector3(0.18f, 0.004f, 0.18f), Pick(new[] { new Color(1f, 0.9f, 0.3f), new Color(1f, 0.55f, 0.7f), new Color(0.5f, 0.9f, 0.6f) }), false, RangeF(0f, 360f)); break;
                case 1: Part(root, PrimitiveType.Cylinder, p + Vector3.up * 0.004f, new Vector3(0.07f, 0.004f, 0.07f), new Color(0.75f, 0.6f, 0.3f), false); break;
                case 2: Part(root, PrimitiveType.Cube, p + Vector3.up * 0.003f, new Vector3(0.3f, 0.006f, 0.42f), new Color(0.93f, 0.92f, 0.88f), false, RangeF(-25f, 25f)); break;
                default:
                    GameObject pen = Part(root, PrimitiveType.Cylinder, p + Vector3.up * 0.012f, new Vector3(0.022f, 0.12f, 0.022f), Pick(new[] { new Color(0.1f, 0.2f, 0.7f), Color.black, Color.red }), false);
                    pen.transform.rotation = Quaternion.Euler(90f, RangeF(0f, 360f), 0f);
                    break;
            }
        }
    }

    // ---- People and routes ----

    Transform[] MakeRoute(string name, List<Vector2Int> cells, float y)
    {
        Transform container = Group(name, Vector3.zero);
        var points = new Transform[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            var p = new GameObject("Point " + (i + 1)).transform;
            p.SetParent(container, false);
            p.position = CellCenter(cells[i], y);
            points[i] = p;
        }
        return points;
    }

    /// A closed patrol through a few random cells, reduced to its corners.
    List<Vector2Int> PatrolLoop(Vector2Int start, int stops, int maxDistance)
    {
        var loop = new List<Vector2Int>();
        Vector2Int from = start;
        var stopsList = new List<Vector2Int> { start };
        for (int i = 0; i < stops; i++)
        {
            Vector2Int next = from;
            for (int attempt = 0; attempt < 50; attempt++)
            {
                Vector2Int c = RandomFreeCell(false);
                int dist = Mathf.Abs(c.x - from.x) + Mathf.Abs(c.y - from.y);
                if (dist >= 3 && dist <= maxDistance)
                {
                    next = c;
                    break;
                }
            }
            stopsList.Add(next);
            from = next;
        }
        stopsList.Add(start);

        for (int i = 0; i < stopsList.Count - 1; i++)
        {
            List<Vector2Int> leg = Path(stopsList[i], stopsList[i + 1]);
            for (int j = (i == 0 ? 0 : 1); j < leg.Count; j++)
                loop.Add(leg[j]);
        }
        if (loop.Count > 1 && loop[loop.Count - 1] == loop[0])
            loop.RemoveAt(loop.Count - 1);
        List<Vector2Int> corners = Corners(loop);
        return corners.Count >= 2 ? corners : new List<Vector2Int> { start, Neighbour(start) };
    }

    Vector2Int Neighbour(Vector2Int c)
    {
        foreach (Vector2Int s in Steps)
            if (Free(c + s)) return c + s;
        return c;
    }

    void PlaceTarget()
    {
        if (target == null)
            return;
        Vector2Int start = RandomFreeCell(true, true);
        List<Vector2Int> loop = PatrolLoop(start, 3, 7);
        float y = target.transform.position.y;
        target.transform.position = CellCenter(loop[0], y);

        // Escape to the far side of the desk
        Vector2Int exit = start;
        int best = -1;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Vector2Int c = RandomFreeCell(false);
            if (!Border(c)) continue;
            int dist = Mathf.Abs(c.x - start.x) + Mathf.Abs(c.y - start.y);
            if (dist > best) { best = dist; exit = c; }
        }

        SimpleAI ai = target.GetComponent<SimpleAI>();
        if (ai != null)
        {
            ai.waypoints = MakeRoute("Target Route", loop, PointY(y));
            ai.alertedRoute = MakeRoute("Escape Route", Corners(Path(start, exit)), PointY(y));
        }
        foreach (Vector2Int c in loop)
            reserved[c.x, c.y] = true;
    }

    float PointY(float npcY) => npcY - 0.035f;

    void PlaceGuards()
    {
        if (guardTemplate == null)
            return;
        int count = Range(guards);
        var names = new List<string>(GuardNames);
        float y = guardTemplate.transform.position.y;

        for (int i = 0; i < count; i++)
        {
            EnemyController guard = i == 0 ? guardTemplate : Instantiate(guardTemplate, guardTemplate.transform.parent);
            List<Vector2Int> loop = PatrolLoop(RandomFreeCell(true), random.Next(2, 5), 12);
            guard.transform.position = CellCenter(loop[0], y);

            SimpleAI ai = guard.GetComponent<SimpleAI>();
            if (ai != null)
            {
                ai.waypoints = MakeRoute("Guard Route " + (i + 1), loop, PointY(y));
                ai.alertedRoute = new Transform[0];
                ai.speed = guardSpeed * RangeF(0.8f, 1.2f);
                ai.alertedSpeed = ai.speed * 2.2f;
                ai.delayBetweenWaypoints = RangeF(0.5f, 2f);
            }
            // Desk clutter must block their sight
            foreach (FieldOfView fov in guard.GetComponentsInChildren<FieldOfView>(true))
                fov.obstructionMask |= LayerMask.GetMask("Walls", "Objects");

            if (i > 0)
            {
                string n = names[random.Next(names.Count)];
                names.Remove(n);
                Rename(guard, n);
            }
        }
    }

    void PlaceCivilians()
    {
        int count = Range(civilians);
        if (civilian != null)
            civilian.transform.position = CellCenter(RandomFreeCell(true), civilian.transform.position.y);
        if (missionSetup == null)
            return;
        var spots = new Vector3[Mathf.Max(0, count - 1)];
        float y = civilian != null ? civilian.transform.position.y : surfaceY + 0.13f;
        for (int i = 0; i < spots.Length; i++)
        {
            Vector2Int c = RandomFreeCell(true);
            reserved[c.x, c.y] = true;
            spots[i] = CellCenter(c, y);
        }
        missionSetup.extraCivilianSpots = spots;
    }

    static void Rename(EnemyController npc, string newName)
    {
        npc.displayName = newName;
        npc.name = npc.name.Replace("(Clone)", "").Trim() + " " + newName;
        foreach (Transform t in npc.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("NamePlate"))
                continue;
            t.name = "NamePlate " + newName;
            foreach (Component c in t.GetComponents<Component>())
            {
                System.Reflection.PropertyInfo text = c != null ? c.GetType().GetProperty("text") : null;
                if (text != null && text.PropertyType == typeof(string) && text.CanWrite)
                    text.SetValue(c, newName);
            }
        }
    }

    // ---- Devices ----

    Vector3 EdgePoint(float t, int side, float outset)
    {
        Vector3 o = transform.position;
        float hx = size.x * 0.5f + outset, hz = size.y * 0.5f + outset;
        switch (side)
        {
            case 0: return new Vector3(o.x + Mathf.Lerp(-hx, hx, t), 0f, o.z - hz);
            case 1: return new Vector3(o.x + hx, 0f, o.z + Mathf.Lerp(-hz, hz, t));
            case 2: return new Vector3(o.x + Mathf.Lerp(hx, -hx, t), 0f, o.z + hz);
            default: return new Vector3(o.x - hx, 0f, o.z + Mathf.Lerp(hz, -hz, t));
        }
    }

    void PlaceAlarm()
    {
        if (alarmBox == null)
            return;

        // Alarm button on an inner cell near one of the long edges
        int side = random.Next(2) == 0 ? 0 : nx - 1;
        var cell = new Vector2Int(side == 0 ? 1 : nx - 2, random.Next(2, nz - 2));
        Vector3 newPos = CellCenter(cell, alarmBox.position.y);
        Vector3 delta = newPos - alarmBox.position;
        alarmBox.position = newPos;
        blocked[cell.x, cell.y] = true;
        reserved[cell.x, cell.y] = true;

        // The civilians' "next to the button" points move with it
        var moved = new HashSet<Transform>();
        foreach (CivilianAI c in FindObjectsByType<CivilianAI>(FindObjectsSortMode.None))
        {
            if (c.waypoints == null)
                continue;
            foreach (Transform p in c.waypoints)
                if (p != null && moved.Add(p) && !p.IsChildOf(alarmBox))
                    p.position += delta;
        }
    }

    void PlaceSecurityCameras()
    {
        if (securityCameraTemplate == null)
            return;
        int count = Range(securityCameras);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = EdgePoint(RangeF(0.1f, 0.9f), random.Next(4), 0.05f);
            p.y = surfaceY + RangeF(0.35f, 0.6f);
            Vector3 aim = CellCenter(RandomFreeCell(false, true), surfaceY);
            Vector3 flat = aim - p;
            flat.y = 0f;
            Quaternion rotation = Quaternion.LookRotation(flat) * Quaternion.Euler(12f, 0f, 0f);
            SecurityCamera cam = i == 0 ? securityCameraTemplate : Instantiate(securityCameraTemplate, securityCameraTemplate.transform.parent);
            cam.transform.SetPositionAndRotation(p, rotation);
            cam.viewDistance = Mathf.Max(cam.viewDistance, 3f);
        }
    }

    void PlaceDecoys()
    {
        if (decoyTemplate == null)
            return;
        int count = Range(decoys);
        for (int i = 0; i < count; i++)
        {
            Decoy decoy = i == 0 ? decoyTemplate : Instantiate(decoyTemplate, decoyTemplate.transform.parent);
            Vector2Int c = RandomFreeCell(true);
            reserved[c.x, c.y] = true;
            decoy.transform.SetPositionAndRotation(CellCenter(c, surfaceY), Quaternion.Euler(0f, RangeF(0f, 360f), 0f));
        }
    }

    // ---- Sniper viewpoints ----

    void PlaceViewpoints()
    {
        if (cameraSwitcher == null || cameraSwitcher.cameras == null)
            return;
        Camera[] cams = cameraSwitcher.cameras;
        int n = cams.Length;
        float startAngle = RangeF(0f, 360f);
        Vector3 center = new Vector3(transform.position.x, surfaceY, transform.position.z);

        for (int i = 0; i < n; i++)
        {
            if (cams[i] == null)
                continue;
            // Around the desk in order, each spot pushed in or out, up or down
            float angle = (startAngle - i * 360f / n + RangeF(-12f, 12f)) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            // Distance from the centre to the desk edge in this direction
            float edge = Mathf.Min(size.x * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.x)), size.y * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.z)));
            float distance = edge + RangeF(viewMinDistance, viewMaxDistance);
            float height = RangeF(viewMinHeight, viewMaxHeight);
            Vector3 position = center + dir * distance + Vector3.up * height;

            // Look at a point between the centre and the near half of the desk
            Vector3 look = center + dir * edge * RangeF(0.05f, 0.45f);
            cams[i].transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position));
            cams[i].farClipPlane = Mathf.Max(cams[i].farClipPlane, 40f);
        }

    }
}
