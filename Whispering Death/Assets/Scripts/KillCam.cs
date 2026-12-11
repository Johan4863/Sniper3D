using System.Collections;
using UnityEngine;

/// <summary>
/// Cinematic moments: the final target kill plays in slow motion while the camera
/// pushes in on the target; hazards shake the camera.
/// Runs after CameraSwitcher in LateUpdate and offsets the camera it placed.
/// Added by MissionManager.
/// </summary>
[DefaultExecutionOrder(1000)]
public class KillCam : MonoBehaviour
{
    public float slowMotionScale = 0.2f;
    public float duration = 1.6f;   // real seconds
    [Range(0f, 1f)] public float pushIn = 0.55f;

    public static KillCam Instance { get; private set; }

    private Transform subject;
    private float startTime = -100f;
    private float shake;
    private float letterbox;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool Playing => Time.unscaledTime - startTime < duration;

    public void Play(Transform target)
    {
        subject = target;
        startTime = Time.unscaledTime;
        StartCoroutine(SlowMotion());
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    IEnumerator SlowMotion()
    {
        Time.timeScale = slowMotionScale;
        Time.fixedDeltaTime = 0.02f * slowMotionScale;
        while (Playing)
            yield return null;
        // The results screen may have paused or reset time meanwhile; only undo our slow motion
        if (Mathf.Approximately(Time.timeScale, slowMotionScale))
            Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        Camera cam = CameraUtils.ActiveCamera;
        letterbox = Mathf.MoveTowards(letterbox, Playing ? 1f : 0f, dt * 4f);
        if (cam == null)
            return;

        // Push towards the target: move the camera along the line to it and narrow the view
        if (subject != null && letterbox > 0f)
        {
            float t = Mathf.SmoothStep(0f, 1f, letterbox);
            Vector3 focus = subject.position + Vector3.up * 0.05f;
            Vector3 from = cam.transform.position;
            Vector3 to = Vector3.Lerp(from, focus, pushIn * 0.6f);
            cam.transform.position = Vector3.Lerp(from, to, t);
            Quaternion look = Quaternion.LookRotation(focus - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, t);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, cam.fieldOfView * 0.6f, t);
        }

        if (shake > 0f)
        {
            cam.transform.position += Random.insideUnitSphere * shake * 0.03f;
            cam.transform.rotation *= Quaternion.Euler(Random.insideUnitSphere * shake * 1.5f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.2f);
        }
    }

    void OnGUI()
    {
        if (letterbox <= 0f || LoadingScreen.IsLoading)
            return;
        float bar = Screen.height * 0.1f * Mathf.SmoothStep(0f, 1f, letterbox);
        Color c = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, bar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
        GUI.color = c;
    }
}
