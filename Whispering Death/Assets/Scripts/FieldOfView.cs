using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vision cone of an NPC. Looks for dead bodies and reports them to the owning
/// EnemyController (guards then raise the alarm, civilians panic).
/// </summary>
public class FieldOfView : MonoBehaviour
{
    public float radius;
    [Range(0, 360)]
    public float angle;

    public GameObject playerRef;

    public LayerMask targetMask;
    public LayerMask obstructionMask;

    public bool canSeePlayer;

    [Tooltip("Report dead bodies seen inside the cone.")]
    public bool detectBodies = true;

    private EnemyController owner;
    private readonly HashSet<EnemyController> reportedBodies = new HashSet<EnemyController>();

    private void Start()
    {
        owner = GetComponentInParent<EnemyController>();
        if (playerRef == null)
            playerRef = GameObject.FindGameObjectWithTag("Player");
        StartCoroutine(FOVRoutine());
    }

    private IEnumerator FOVRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(0.2f);

        while (true)
        {
            yield return wait;
            FieldOfViewCheck();
            if (detectBodies)
                BodyCheck();
        }
    }

    private void FieldOfViewCheck()
    {
        Collider[] rangeChecks = Physics.OverlapSphere(transform.position, radius, targetMask);

        if (rangeChecks.Length != 0)
        {
            Transform target = rangeChecks[0].transform;
            Vector3 directionToTarget = (target.position - transform.position).normalized;

            if (Vector3.Angle(transform.forward, directionToTarget) < angle / 2)
            {
                float distanceToTarget = Vector3.Distance(transform.position, target.position);
                canSeePlayer = !Physics.Raycast(transform.position, directionToTarget, distanceToTarget, obstructionMask);
            }
            else
                canSeePlayer = false;
        }
        else if (canSeePlayer)
            canSeePlayer = false;
    }

    private void BodyCheck()
    {
        if (owner == null || !owner.IsAlive)
            return;

        foreach (EnemyController body in EnemyController.All)
        {
            if (body == owner || body.IsAlive || reportedBodies.Contains(body))
                continue;

            if (CanSee(transform, radius, angle, body))
            {
                reportedBodies.Add(body);
                if (!body.KilledByAccident)
                    GameEvents.RaiseBodyFound(owner, body);
                owner.OnBodySpotted(body);
            }
        }
    }

    /// True if the body is inside the cone (horizontal angle) and not hidden behind anything.
    public static bool CanSee(Transform eye, float viewRadius, float viewAngle, EnemyController body)
    {
        if (body.IsHidden)
            return false;
        Vector3 point = BodyPoint(body);
        Vector3 toBody = point - eye.position;
        float distance = toBody.magnitude;
        if (distance > viewRadius || distance < 0.0001f)
            return false;

        Vector3 flatForward = eye.forward;
        flatForward.y = 0f;
        Vector3 flatToBody = toBody;
        flatToBody.y = 0f;
        if (flatForward.sqrMagnitude > 0.0001f && flatToBody.sqrMagnitude > 0.0001f
            && Vector3.Angle(flatForward, flatToBody) > viewAngle * 0.5f)
            return false;

        if (Physics.Raycast(eye.position, toBody / distance, out RaycastHit hit, distance + 0.02f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<EnemyController>() == body;
        }
        return true;
    }

    static Vector3 BodyPoint(EnemyController body)
    {
        foreach (Collider c in body.Colliders)
        {
            if (c != null)
                return c.bounds.center;
        }
        return body.transform.position;
    }
}
