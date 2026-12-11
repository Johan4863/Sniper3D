using System.Collections;
using UnityEngine;

/// <summary>
/// Movement brain of a guard or target, as a small state machine:
///
///   Patrol      - walks the patrol route (forwards, or backwards after being shot)
///   Investigate - walks to a point (e.g. a decoy), waits there, then returns to Patrol
///   Flee        - runs the escape route (alertedRoute)
///   Alarmed     - stands still and looks around (e.g. after finding a body)
///   Dead        - does nothing
/// </summary>
public class SimpleAI : MonoBehaviour
{
    public enum AiState { Patrol, Investigate, Flee, Alarmed, Dead }

    // Patrol route and escape route (used when alerted)
    public Transform[] waypoints;
    public Transform[] alertedRoute;

    // Speeds
    public float speed = 5f;
    public float alertedSpeed = 10f;

    // Waiting time at each waypoint
    public float delayBetweenWaypoints = 1f;
    public float delayBetweenAlertedWaypoints = 0.6f;

    // Toy-like wobble while walking
    public float rotationIntensity = 30f;
    public float rotationSpeed = 5f;

    [Tooltip("How fast an alarmed NPC turns its head while looking around, in degrees per second.")]
    public float lookAroundSpeed = 40f;

    public AiState State { get; private set; } = AiState.Patrol;
    public bool HasEscapeRoute => alertedRoute != null && alertedRoute.Length > 0;
    public bool CanBeDistracted => State == AiState.Patrol;

    private int patrolIndex;
    private int escapeIndex;
    private float waitTime;
    private bool reversePatrol;   // shot guard without an escape route runs the patrol backwards

    private Vector3 investigatePoint;
    private float investigateStay;
    private float investigateTimer;
    private bool investigateArrived;

    private Coroutine wobbleRoutine;

    void Start()
    {
        wobbleRoutine = StartCoroutine(WobblyMovement());
    }

    void Update()
    {
        if (State != AiState.Dead && CompareTag("DeadEnemy"))
            Kill();

        switch (State)
        {
            case AiState.Patrol:
                if (waypoints != null && waypoints.Length > 0)
                    FollowRoute(waypoints, ref patrolIndex, speed, delayBetweenWaypoints, reversePatrol);
                break;

            case AiState.Investigate:
                UpdateInvestigate();
                break;

            case AiState.Flee:
                if (HasEscapeRoute)
                    FollowRoute(alertedRoute, ref escapeIndex, alertedSpeed, delayBetweenAlertedWaypoints, false);
                break;

            case AiState.Alarmed:
                transform.Rotate(0f, Mathf.Sin(Time.time * 0.8f) * lookAroundSpeed * Time.deltaTime, 0f, Space.World);
                break;
        }
    }

    // ---- Commands ----

    /// A wounded guard speeds up and runs a new route (escape route, or the patrol backwards).
    public void OnShot(float speedMultiplier)
    {
        if (State == AiState.Dead)
            return;

        speed *= speedMultiplier;
        alertedSpeed *= speedMultiplier;

        if (HasEscapeRoute)
        {
            SetState(AiState.Flee);
        }
        else
        {
            reversePatrol = !reversePatrol;
            SetState(AiState.Patrol);
        }
    }

    /// Run along the escape route.
    public void Flee()
    {
        if (State != AiState.Dead && HasEscapeRoute)
            SetState(AiState.Flee);
    }

    /// Stop and look around.
    public void Freeze()
    {
        if (State != AiState.Dead)
            SetState(AiState.Alarmed);
    }

    /// Walk to a point, stay there for a while, then go back to patrolling.
    public void Investigate(Vector3 point, float stayTime)
    {
        if (State == AiState.Dead)
            return;

        point.y = transform.position.y;
        investigatePoint = point;
        investigateStay = stayTime;
        investigateTimer = 0f;
        investigateArrived = false;
        SetState(AiState.Investigate);
    }

    public void Kill()
    {
        SetState(AiState.Dead);
        if (wobbleRoutine != null)
        {
            StopCoroutine(wobbleRoutine);
            wobbleRoutine = null;
        }
    }

    void SetState(AiState state)
    {
        if (State == AiState.Dead)
            return;
        State = state;
        waitTime = 0f;
    }

    // ---- States ----

    void UpdateInvestigate()
    {
        if (!investigateArrived)
        {
            transform.position = Vector3.MoveTowards(transform.position, investigatePoint, speed * Time.deltaTime);
            RotateTowards(investigatePoint);
            if ((transform.position - investigatePoint).sqrMagnitude < 0.0001f)
                investigateArrived = true;
            return;
        }

        investigateTimer += Time.deltaTime;
        transform.Rotate(0f, Mathf.Sin(Time.time * 1.3f) * lookAroundSpeed * Time.deltaTime, 0f, Space.World);
        if (investigateTimer >= investigateStay)
        {
            // Resume the patrol at the closest waypoint
            patrolIndex = ClosestWaypoint();
            SetState(AiState.Patrol);
        }
    }

    int ClosestWaypoint()
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        if (waypoints == null)
            return 0;

        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null)
                continue;
            float d = (waypoints[i].position - transform.position).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    void FollowRoute(Transform[] route, ref int index, float moveSpeed, float delay, bool reverse)
    {
        index = Mathf.Clamp(index, 0, route.Length - 1);
        if (route[index] == null)
        {
            index = (index + 1) % route.Length;
            return;
        }

        Vector3 targetPosition = route[index].position;
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
        RotateTowards(targetPosition);

        if (transform.position == targetPosition)
        {
            waitTime += Time.deltaTime;
            if (waitTime >= delay)
            {
                index = reverse ? (index - 1 + route.Length) % route.Length : (index + 1) % route.Length;
                waitTime = 0f;
            }
        }
    }

    void RotateTowards(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0;
        if (direction != Vector3.zero)
        {
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, rotationSpeed * Time.deltaTime);
        }
    }

    IEnumerator WobblyMovement()
    {
        WaitForSeconds wait = new WaitForSeconds(0.5f);
        while (true)
        {
            if (State != AiState.Alarmed)
            {
                Vector3 randomRotation = new Vector3(Random.Range(-rotationIntensity, rotationIntensity), 0f, Random.Range(-rotationIntensity, rotationIntensity));
                transform.Rotate(randomRotation);
            }
            yield return wait;
        }
    }
}
