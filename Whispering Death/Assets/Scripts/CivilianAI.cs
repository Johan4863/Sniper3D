using UnityEngine;

public class CivilianAI : MonoBehaviour
{
    public Transform[] waypoints; // Possible destinations (e.g. alarm buttons)
    public float runSpeed = 10f;

    public bool canRun = false; // Set to true when the civilian panics

    void Update()
    {
        if (!canRun || waypoints == null || waypoints.Length == 0 || CompareTag("DeadEnemy"))
            return;

        Transform nearestWaypoint = FindNearestWaypoint();
        if (nearestWaypoint == null)
            return;

        // Turn towards the destination without tilting
        Vector3 direction = nearestWaypoint.position - transform.position;
        direction.y = 0f;
        if (direction != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(direction);

        transform.position = Vector3.MoveTowards(transform.position, nearestWaypoint.position, runSpeed * Time.deltaTime);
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

    public void SetCanRun(bool value)
    {
        canRun = value;
    }
}
