using UnityEngine;

/// <summary>
/// A civilian who, when panicking, runs to the nearest point next to the alarm
/// button. Reaching it raises the alarm.
/// </summary>
public class CivilianAI : MonoBehaviour
{
    public Transform[] waypoints; // Points next to the alarm button
    public float runSpeed = 10f;
    [Tooltip("Distance at which the civilian counts as having reached the button.")]
    public float arriveDistance = 0.02f;

    public bool canRun = false; // True while the civilian is panicking

    private bool reachedButton = false;
    private Transform destination;

    void Update()
    {
        if (!canRun || reachedButton || waypoints == null || waypoints.Length == 0 || CompareTag("DeadEnemy"))
            return;

        if (destination == null)
            destination = FindNearestWaypoint();
        if (destination == null)
            return;

        // Turn towards the destination without tilting
        Vector3 direction = destination.position - transform.position;
        direction.y = 0f;
        if (direction != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(direction);

        transform.position = Vector3.MoveTowards(transform.position, destination.position, runSpeed * Time.deltaTime);

        if (Vector3.Distance(transform.position, destination.position) <= arriveDistance)
        {
            reachedButton = true;
            canRun = false;
            if (ModeRules.Active.civilianRaisesAlarmAtButton)
                AlarmManager.RequestAlarm(this, 0f, $"{(GetComponent<EnemyController>() is EnemyController npc ? npc.DisplayName : name)} pressed the alarm button");
        }
    }

    Transform FindNearestWaypoint()
    {
        Transform nearestWaypoint = null;
        float shortestDistance = Mathf.Infinity;

        foreach (Transform waypoint in waypoints)
        {
            if (waypoint == null)
                continue;

            float distance = (transform.position - waypoint.position).sqrMagnitude;
            if (distance < shortestDistance)
            {
                shortestDistance = distance;
                nearestWaypoint = waypoint;
            }
        }

        return nearestWaypoint;
    }

    /// Start running to the alarm button.
    public void Panic()
    {
        if (!reachedButton)
            canRun = true;
    }

    public void SetCanRun(bool value)
    {
        if (value)
            Panic();
        else
            canRun = false;
    }
}
