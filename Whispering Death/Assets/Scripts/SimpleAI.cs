using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class SimpleAI : MonoBehaviour
{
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

    public bool targetAlerted = false;

    private int currentWaypointIndex = 0;
    private int currentEscapeRouteIndex = 0;
    private float waypointWaitTime = 0f;
    private float alertedWaypointWaitTime = 0f;
    private bool isDead = false;
    private bool frozen = false;          // stands still (e.g. after finding a body)
    private bool reversePatrol = false;   // shot guard without an escape route runs the patrol backwards
    private Coroutine wobbleRoutine;

    // ---- Shared "intel view" (V key) state ----
    // Every NPC has this component, so the toggle must run only once per key press,
    // otherwise an even number of NPCs would cancel each other out.
    private static bool highlightActive = false;
    private static int lastToggleFrame = -1;
    private static readonly Dictionary<Renderer, Color> originalColors = new Dictionary<Renderer, Color>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        highlightActive = false;
        lastToggleFrame = -1;
        originalColors.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        highlightActive = false;
        originalColors.Clear();
    }

    void Start()
    {
        wobbleRoutine = StartCoroutine(WobblyMovement());
    }

    void Update()
    {
        if (!isDead && CompareTag("DeadEnemy"))
            OnDeath();

        if (GameInput.IntelViewPressed && lastToggleFrame != Time.frameCount)
        {
            lastToggleFrame = Time.frameCount;
            ToggleHighlight();
        }

        if (isDead)
            return;

        if (frozen)
            return;

        if (targetAlerted && alertedRoute != null && alertedRoute.Length > 0)
            FollowRoute(alertedRoute, ref currentEscapeRouteIndex, ref alertedWaypointWaitTime, alertedSpeed, delayBetweenAlertedWaypoints);
        else if (waypoints != null && waypoints.Length > 0)
            FollowRoute(waypoints, ref currentWaypointIndex, ref waypointWaitTime, speed, delayBetweenWaypoints, reversePatrol);
    }

    /// A wounded guard speeds up and runs a new route (escape route, or the patrol backwards).
    public void OnShot(float speedMultiplier)
    {
        frozen = false;
        speed *= speedMultiplier;
        alertedSpeed *= speedMultiplier;

        if (alertedRoute != null && alertedRoute.Length > 0)
            targetAlerted = true;
        else
            reversePatrol = !reversePatrol;
    }

    /// Run along the escape route.
    public void Flee()
    {
        frozen = false;
        targetAlerted = true;
    }

    /// Stop and stay in place.
    public void Freeze()
    {
        frozen = true;
    }

    void FollowRoute(Transform[] route, ref int index, ref float waitTime, float moveSpeed, float delay, bool reverse = false)
    {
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

    void OnDeath()
    {
        isDead = true;
        if (wobbleRoutine != null)
        {
            StopCoroutine(wobbleRoutine);
            wobbleRoutine = null;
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
            Vector3 randomRotation = new Vector3(Random.Range(-rotationIntensity, rotationIntensity), 0f, Random.Range(-rotationIntensity, rotationIntensity));
            transform.Rotate(randomRotation);
            yield return wait;
        }
    }

    // Colors NPCs by role (soldiers red, target gold, civilians blue) and restores
    // their original colors when toggled off.
    static void ToggleHighlight()
    {
        highlightActive = !highlightActive;

        if (highlightActive)
        {
            ApplyColor(Color.red, "Soldier", "SoldierHead");
            ApplyColor(Color.yellow, "Target", "TargetHead");
            ApplyColor(Color.blue, "Civilian", "CivilianHead");
        }
        else
        {
            foreach (KeyValuePair<Renderer, Color> entry in originalColors)
            {
                if (entry.Key != null)
                    entry.Key.material.color = entry.Value;
            }
            originalColors.Clear();
        }
    }

    static void ApplyColor(Color color, params string[] tags)
    {
        foreach (string tag in tags)
        {
            foreach (GameObject obj in GameObject.FindGameObjectsWithTag(tag))
            {
                Renderer renderer = obj.GetComponent<Renderer>();
                if (renderer == null)
                    continue;

                if (!originalColors.ContainsKey(renderer))
                    originalColors[renderer] = renderer.material.color;

                renderer.material.color = color;
            }
        }
    }
}
