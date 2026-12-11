using UnityEngine;

/// <summary>
/// Switches between the viewpoints around the table (A / D or LB / RB).
///
/// With cinematic transitions on, one "operator" camera walks around the table
/// along an arc to the next viewpoint, easing in and out, with footstep bob,
/// sway and a subtle handheld wobble while standing still. The other cameras
/// only act as viewpoint markers.
/// Holding right mouse button / LT steadies the camera (holding breath).
/// </summary>
public class CameraSwitcher : MonoBehaviour
{
    public Camera[] cameras;
    // The first entry selects the camera the game starts with (defaults to 0)
    public int[] startingCameraIndexes;

    [Header("Cinematic transitions")]
    public bool cinematicTransitions = true;
    [Tooltip("Optional. Point the operator walks around. If empty, the center of all viewpoints is used.")]
    public Transform orbitCenter;
    [Tooltip("Walking speed along the path, in world units per second.")]
    public float walkSpeed = 1.6f;
    public float minTransitionTime = 0.8f;
    public float maxTransitionTime = 4f;

    [Header("Walking bob")]
    [Tooltip("Distance covered by one step, in world units.")]
    public float stepLength = 0.75f;
    public float bobHeight = 0.03f;
    public float bobSideways = 0.025f;
    public float bobRollDegrees = 0.8f;
    public float bobPitchDegrees = 0.6f;

    [Header("Handheld sway (standing)")]
    public float swayDegrees = 0.35f;
    public float swayPosition = 0.006f;
    public float swaySpeed = 0.35f;
    public float breathingHeight = 0.006f;
    public float breathingRate = 0.22f;
    [Tooltip("Sway multiplier while holding steady (right mouse button / LT).")]
    [Range(0f, 1f)] public float steadyAimSway = 0.25f;

    private int currentCameraIndex = 0;

    /// <summary>The camera the player is looking through, if a switcher exists in the scene.</summary>
    public static Camera Current { get; private set; }

    // Cinematic state
    private Camera operatorCamera;
    private Pose[] viewpoints;
    private float[] viewpointFov;
    private Vector3 center;

    private Pose basePose;          // pose without bob/sway
    private float baseFov;
    private bool transitioning;
    private float transitionTime;
    private float transitionDuration;
    private Pose fromPose;
    private float fromFov;
    private float fromAngle, deltaAngle, fromRadius, toRadius, fromHeight, toHeight;
    private float stepPhase;
    private float walkWeight;       // 0 standing .. 1 full walking speed
    private float swayWeight = 1f;
    private float noiseSeed;

    void Start()
    {
        if (cameras == null || cameras.Length == 0)
            return;

        int startIndex = 0;
        if (startingCameraIndexes != null && startingCameraIndexes.Length > 0)
            startIndex = Mathf.Clamp(startingCameraIndexes[0], 0, cameras.Length - 1);

        DisableStrayCameras();

        if (cinematicTransitions)
            SetupOperatorCamera(startIndex);
        else
            ActivateOnly(startIndex);
    }

    void OnDestroy()
    {
        Current = null;
    }

    // Other cameras that render to the screen would draw over the player's view
    // (and the laser would be aimed from the wrong one), so turn them off.
    void DisableStrayCameras()
    {
        foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (cam.targetTexture != null || System.Array.IndexOf(cameras, cam) >= 0)
                continue;
            if (cam.GetComponentInParent<Canvas>() != null)
                continue;
            cam.enabled = false;
        }
    }

    void Update()
    {
        if (cameras == null || cameras.Length == 0)
            return;

        if (GameInput.PreviousCameraPressed)
            GoTo((currentCameraIndex - 1 + cameras.Length) % cameras.Length);
        else if (GameInput.NextCameraPressed)
            GoTo((currentCameraIndex + 1) % cameras.Length);
    }

    void LateUpdate()
    {
        if (operatorCamera == null)
            return;

        UpdateTransition();
        ApplyCameraMotion();
    }

    void GoTo(int index)
    {
        currentCameraIndex = index;

        if (operatorCamera != null)
            StartTransition(index);
        else
            ActivateOnly(index);
    }

    // ---- Classic mode: hard cut between cameras ----

    void ActivateOnly(int cameraIndex)
    {
        currentCameraIndex = cameraIndex;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
                cameras[i].gameObject.SetActive(i == cameraIndex);
        }
        Current = cameras[cameraIndex];
    }

    // ---- Cinematic mode ----

    void SetupOperatorCamera(int startIndex)
    {
        // Remember every viewpoint before anything moves
        viewpoints = new Pose[cameras.Length];
        viewpointFov = new float[cameras.Length];
        Vector3 sum = Vector3.zero;
        int count = 0;

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == null)
                continue;
            Transform t = cameras[i].transform;
            viewpoints[i] = new Pose(t.position, t.rotation);
            viewpointFov[i] = cameras[i].fieldOfView;
            sum += t.position;
            count++;
        }

        if (count == 0)
            return;

        center = orbitCenter != null ? orbitCenter.position : sum / count;

        operatorCamera = cameras[startIndex];
        Current = operatorCamera;

        foreach (Camera cam in cameras)
        {
            if (cam != null)
                cam.gameObject.SetActive(cam == operatorCamera);
        }

        // Avoid two active AudioListeners (the scene may already have one elsewhere)
        AudioListener ownListener = operatorCamera.GetComponent<AudioListener>();
        if (ownListener != null)
        {
            foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (listener != ownListener && listener.enabled)
                {
                    ownListener.enabled = false;
                    break;
                }
            }
        }

        // Work in world space even if the operator camera has a parent
        operatorCamera.transform.SetParent(null, true);

        currentCameraIndex = startIndex;
        basePose = viewpoints[startIndex];
        baseFov = viewpointFov[startIndex];
        noiseSeed = Random.Range(0f, 100f);
        ApplyCameraMotion();
    }

    void StartTransition(int index)
    {
        // Start from where the operator is right now (also mid-walk)
        fromPose = basePose;
        fromFov = baseFov;

        Vector3 fromOffset = fromPose.position - center;
        Vector3 toOffset = viewpoints[index].position - center;

        fromAngle = Mathf.Atan2(fromOffset.z, fromOffset.x) * Mathf.Rad2Deg;
        float toAngle = Mathf.Atan2(toOffset.z, toOffset.x) * Mathf.Rad2Deg;
        deltaAngle = Mathf.DeltaAngle(fromAngle, toAngle);

        fromRadius = new Vector2(fromOffset.x, fromOffset.z).magnitude;
        toRadius = new Vector2(toOffset.x, toOffset.z).magnitude;
        fromHeight = fromPose.position.y;
        toHeight = viewpoints[index].position.y;

        // Approximate path length: arc plus radial and vertical change
        float avgRadius = (fromRadius + toRadius) * 0.5f;
        float arc = Mathf.Abs(deltaAngle) * Mathf.Deg2Rad * avgRadius;
        float pathLength = arc + Mathf.Abs(toRadius - fromRadius) + Mathf.Abs(toHeight - fromHeight);

        transitionDuration = Mathf.Clamp(pathLength / Mathf.Max(0.01f, walkSpeed), minTransitionTime, maxTransitionTime);
        transitionTime = 0f;
        transitioning = true;
    }

    void UpdateTransition()
    {
        if (!transitioning)
        {
            walkWeight = Mathf.MoveTowards(walkWeight, 0f, Time.deltaTime * 3f);
            return;
        }

        transitionTime += Time.deltaTime;
        float t = Mathf.Clamp01(transitionTime / transitionDuration);
        float eased = SmootherStep(t);

        // Walk along an arc around the table
        float angle = (fromAngle + deltaAngle * eased) * Mathf.Deg2Rad;
        float radius = Mathf.Lerp(fromRadius, toRadius, eased);
        float height = Mathf.Lerp(fromHeight, toHeight, eased);
        Vector3 position = new Vector3(center.x + Mathf.Cos(angle) * radius, height, center.z + Mathf.Sin(angle) * radius);

        // Keep the view on the table while walking, then settle on the target framing
        Pose target = viewpoints[currentCameraIndex];
        Quaternion rotation = Quaternion.Slerp(fromPose.rotation, target.rotation, eased);

        float previousSpeedFactor = walkWeight;
        float speedFactor = SmootherStepDerivative(t) / 1.875f; // 1 at the middle of the walk
        float distanceThisFrame = (position - basePose.position).magnitude;
        stepPhase += distanceThisFrame / Mathf.Max(0.01f, stepLength);
        walkWeight = Mathf.Lerp(previousSpeedFactor, speedFactor, 0.5f);

        basePose = new Pose(position, rotation);
        baseFov = Mathf.Lerp(fromFov, viewpointFov[currentCameraIndex], eased);

        if (t >= 1f)
        {
            transitioning = false;
            basePose = target;
            baseFov = viewpointFov[currentCameraIndex];
        }
    }

    void ApplyCameraMotion()
    {
        Transform cam = operatorCamera.transform;
        float time = Time.time;

        // Footsteps: one up/down per step, side-to-side once per two steps
        float stepAngle = stepPhase * Mathf.PI;
        float bobY = Mathf.Abs(Mathf.Sin(stepAngle)) * bobHeight * 2f - bobHeight;
        float bobX = Mathf.Sin(stepAngle) * bobSideways;
        float roll = Mathf.Sin(stepAngle) * bobRollDegrees;
        float pitch = Mathf.Cos(stepAngle * 2f) * bobPitchDegrees;

        Vector3 walkOffset = new Vector3(bobX, bobY, 0f) * walkWeight;
        Vector3 walkEuler = new Vector3(pitch, 0f, roll) * walkWeight;

        // Handheld sway and breathing, calmer while holding steady
        float targetSway = GameInput.SteadyAimHeld ? steadyAimSway : 1f;
        swayWeight = Mathf.MoveTowards(swayWeight, targetSway, Time.deltaTime * 2f);

        float n = time * swaySpeed;
        Vector3 swayEuler = new Vector3(
            Noise(n, 0f) * swayDegrees,
            Noise(n, 10f) * swayDegrees,
            Noise(n, 20f) * swayDegrees * 0.6f) * swayWeight;
        Vector3 swayOffset = new Vector3(
            Noise(n, 30f) * swayPosition,
            Noise(n, 40f) * swayPosition + Mathf.Sin(time * breathingRate * 2f * Mathf.PI) * breathingHeight,
            0f) * swayWeight;

        Quaternion rotation = basePose.rotation * Quaternion.Euler(walkEuler + swayEuler);
        cam.SetPositionAndRotation(basePose.position + basePose.rotation * (walkOffset + swayOffset), rotation);
        operatorCamera.fieldOfView = baseFov;
    }

    float Noise(float t, float offset)
    {
        return Mathf.PerlinNoise(t + noiseSeed + offset, noiseSeed * 0.5f + offset) * 2f - 1f;
    }

    static float SmootherStep(float t)
    {
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    static float SmootherStepDerivative(float t)
    {
        return 30f * t * t * (t - 1f) * (t - 1f);
    }
}
