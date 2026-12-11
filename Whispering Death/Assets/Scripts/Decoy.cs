using UnityEngine;

/// <summary>
/// Something to shoot to cause a distraction (a toy car by default). The first hit
/// sends the nearest patrolling guard over to check it out; he stays a while
/// (ModeRules.decoyStayTime) and then returns to his patrol.
/// Builds a simple car model at runtime unless buildModel is off.
/// </summary>
public class Decoy : MonoBehaviour
{
    public string displayName = "car";
    [Tooltip("Build a simple toy car out of primitives (with colliders).")]
    public bool buildModel = true;
    public Color bodyColor = new Color(0.15f, 0.35f, 0.8f);
    [Tooltip("How close to the decoy the guard stops.")]
    public float inspectDistance = 0.12f;

    public bool Used { get; private set; }

    private Renderer[] renderers;

    void Start()
    {
        if (buildModel)
            BuildModel();
        renderers = GetComponentsInChildren<Renderer>();
    }

    /// Called by the laser when the decoy is shot.
    public void OnShot()
    {
        if (Used)
            return;
        Used = true;

        SimpleAI guard = FindNearestGuard();
        if (guard != null)
        {
            Vector3 toGuard = guard.transform.position - transform.position;
            toGuard.y = 0f;
            Vector3 point = transform.position + (toGuard.sqrMagnitude > 0.0001f ? toGuard.normalized : Vector3.forward) * inspectDistance;
            guard.Investigate(point, ModeRules.Active.decoyStayTime);

            EnemyController npc = guard.GetComponent<EnemyController>();
            MissionManager.Instance?.Flash($"{(npc != null ? npc.DisplayName : guard.name)} goes to check the {displayName}");
        }
        else
        {
            MissionManager.Instance?.Flash($"Nobody noticed the {displayName}");
        }

        // Show that it has been used: knock it slightly and darken it
        transform.Rotate(0f, 12f, 0f, Space.World);
        if (renderers != null)
            foreach (Renderer r in renderers)
                r.material.color *= 0.55f;
    }

    SimpleAI FindNearestGuard()
    {
        SimpleAI best = null;
        float bestDistance = float.MaxValue;
        foreach (EnemyController npc in EnemyController.All)
        {
            if (!npc.IsAlive || npc.CoverRole != NpcRole.Guard)
                continue;
            SimpleAI ai = npc.GetComponent<SimpleAI>();
            if (ai == null || !ai.CanBeDistracted)
                continue;

            float d = (npc.transform.position - transform.position).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = ai;
            }
        }
        return best;
    }

    void BuildModel()
    {
        Part(PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.045f, 0.1f), bodyColor, true);
        Part(PrimitiveType.Cube, new Vector3(-0.015f, 0.068f, 0f), new Vector3(0.1f, 0.035f, 0.085f), bodyColor * 0.8f + new Color(0.1f, 0.1f, 0.1f), true);
        Part(PrimitiveType.Cube, new Vector3(-0.015f, 0.068f, 0f), new Vector3(0.102f, 0.022f, 0.087f), new Color(0.6f, 0.8f, 0.95f), false); // windows
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            GameObject wheel = Part(PrimitiveType.Cylinder, new Vector3(0.062f * x, 0.014f, 0.05f * z), new Vector3(0.032f, 0.008f, 0.032f), new Color(0.08f, 0.08f, 0.08f), false);
            wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }

    GameObject Part(PrimitiveType type, Vector3 position, Vector3 scale, Color color, bool keepCollider)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = type == PrimitiveType.Cylinder ? "Wheel" : "Body";
        part.transform.SetParent(transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().material.color = color;
        if (!keepCollider)
            Destroy(part.GetComponent<Collider>());
        return part;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = bodyColor;
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.04f, new Vector3(0.2f, 0.08f, 0.1f));
    }
}
