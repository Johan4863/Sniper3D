using System;
using UnityEngine;

/// <summary>
/// Central input layer: keyboard + mouse and gamepad (Xbox-style layout, legacy Input Manager).
/// Gameplay scripts ask this class instead of reading keys directly.
///
/// Gamepad layout:
///   Right stick / left stick  move the aim cursor (hold LT for precise aim and a steadier camera)
///   RT or A                   shoot
///   LB / RB                   previous / next camera
///   Y                         intel view (NPC names and role colors)
///   Back (View)               restart level
///   A or Start                start (menu)
///
/// The game switches to gamepad mode as soon as a stick, trigger or button is used,
/// and back to mouse mode when the mouse moves or is clicked.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GameInput : MonoBehaviour
{
    // Cursor speed in screen heights per second at full stick deflection
    public static float CursorSpeed = 1.1f;
    // Speed multiplier while LT (precise aim) is held
    public static float PreciseAimMultiplier = 0.3f;

    private const float StickDeadZone = 0.2f;
    private const float TriggerThreshold = 0.5f;

    private static GameInput instance;
    private static int updatedFrame = -1;
    private static bool usingGamepad;
    private static bool cursorInitialized;
    private static Vector2 virtualCursor;
    private static Vector3 lastMousePosition;
    private static bool rightTriggerHeld;
    private static bool rightTriggerPressedThisFrame;
    private static bool leftTriggerHeld;
    private static bool axesAvailable = true;

    // ---- Public API ----

    public static bool UsingGamepad { get { Refresh(); return usingGamepad; } }

    /// Screen position used for aiming (mouse or virtual gamepad cursor).
    public static Vector3 AimScreenPosition
    {
        get
        {
            Refresh();
            return usingGamepad ? (Vector3)virtualCursor : Input.mousePosition;
        }
    }

    public static bool FirePressed
    {
        get
        {
            Refresh();
            return Input.GetMouseButtonDown(0)
                || Input.GetKeyDown(KeyCode.JoystickButton0)
                || rightTriggerPressedThisFrame;
        }
    }

    /// Right mouse button or LT: steady the camera (hold breath) / precise aim.
    public static bool SteadyAimHeld
    {
        get
        {
            Refresh();
            return Input.GetMouseButton(1) || leftTriggerHeld;
        }
    }

    public static bool PreviousCameraPressed =>
        Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.JoystickButton4);

    public static bool NextCameraPressed =>
        Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.JoystickButton5);

    public static bool IntelViewPressed =>
        Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.JoystickButton3);

    public static bool RestartPressed =>
        Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton6);

    public static bool StartPressed =>
        Input.GetKeyDown(KeyCode.Space)
        || Input.GetKeyDown(KeyCode.JoystickButton0)
        || Input.GetKeyDown(KeyCode.JoystickButton7);

    // ---- Setup ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        updatedFrame = -1;
        usingGamepad = false;
        cursorInitialized = false;
        rightTriggerHeld = false;
        rightTriggerPressedThisFrame = false;
        leftTriggerHeld = false;
        axesAvailable = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateInstance()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("GameInput");
        instance = go.AddComponent<GameInput>();
        DontDestroyOnLoad(go);
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        lastMousePosition = Input.mousePosition;
    }

    void Update()
    {
        Refresh();
    }

    void OnDestroy()
    {
        if (instance == this)
            Cursor.visible = true;
    }

    // ---- Per-frame state ----

    // Runs at most once per frame, no matter which script asks first.
    static void Refresh()
    {
        if (updatedFrame == Time.frameCount)
            return;
        updatedFrame = Time.frameCount;

        Vector2 stick = ReadStick("GamepadAimX", "GamepadAimY") + ReadStick("GamepadMoveX", "GamepadMoveY");
        stick = Vector2.ClampMagnitude(stick, 1f);

        float rightTrigger = ReadAxis("GamepadTriggerRight");
        float leftTrigger = ReadAxis("GamepadTriggerLeft");

        bool rightHeldNow = rightTrigger > TriggerThreshold;
        rightTriggerPressedThisFrame = rightHeldNow && !rightTriggerHeld;
        rightTriggerHeld = rightHeldNow;
        leftTriggerHeld = leftTrigger > TriggerThreshold;

        // Decide which device is in use
        Vector3 mousePosition = Input.mousePosition;
        bool mouseUsed = (mousePosition - lastMousePosition).sqrMagnitude > 4f
            || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
        lastMousePosition = mousePosition;

        bool gamepadUsed = stick != Vector2.zero || rightHeldNow || leftTriggerHeld || AnyJoystickButtonDown();

        if (mouseUsed)
            SetGamepadMode(false);
        else if (gamepadUsed)
            SetGamepadMode(true);

        if (usingGamepad && stick != Vector2.zero)
        {
            // Squared response curve: fine control near the center, fast at full tilt
            Vector2 curved = stick * stick.magnitude;
            float speed = Screen.height * CursorSpeed * (leftTriggerHeld ? PreciseAimMultiplier : 1f);
            virtualCursor += curved * speed * Time.unscaledDeltaTime;
            virtualCursor.x = Mathf.Clamp(virtualCursor.x, 0f, Screen.width);
            virtualCursor.y = Mathf.Clamp(virtualCursor.y, 0f, Screen.height);
        }
    }

    static void SetGamepadMode(bool gamepad)
    {
        if (gamepad && !usingGamepad)
        {
            // Start the virtual cursor where the mouse was, or at the screen center
            if (!cursorInitialized)
            {
                Vector3 mouse = Input.mousePosition;
                bool mouseOnScreen = mouse.x >= 0 && mouse.y >= 0 && mouse.x <= Screen.width && mouse.y <= Screen.height;
                virtualCursor = mouseOnScreen ? (Vector2)mouse : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                cursorInitialized = true;
            }
        }

        usingGamepad = gamepad;
        Cursor.visible = !gamepad;
    }

    static bool AnyJoystickButtonDown()
    {
        for (int i = 0; i < 20; i++)
        {
            if (Input.GetKeyDown(KeyCode.JoystickButton0 + i))
                return true;
        }
        return false;
    }

    static Vector2 ReadStick(string xAxis, string yAxis)
    {
        Vector2 value = new Vector2(ReadAxis(xAxis), ReadAxis(yAxis));
        return value.magnitude < StickDeadZone ? Vector2.zero : value;
    }

    // Reads an Input Manager axis; if the gamepad axes are missing from the
    // project settings, gamepad support is disabled instead of throwing every frame.
    static float ReadAxis(string axisName)
    {
        if (!axesAvailable)
            return 0f;

        try
        {
            return Input.GetAxisRaw(axisName);
        }
        catch (ArgumentException)
        {
            axesAvailable = false;
            Debug.LogWarning($"Input axis '{axisName}' is not defined in Project Settings > Input Manager. Gamepad sticks/triggers are disabled.");
            return 0f;
        }
    }

    // ---- Crosshair for gamepad mode ----

    void OnGUI()
    {
        if (!usingGamepad || Event.current.type != EventType.Repaint)
            return;

        float x = virtualCursor.x;
        float y = Screen.height - virtualCursor.y; // GUI space has Y pointing down
        float size = Mathf.Max(10f, Screen.height * 0.015f);
        float thickness = Mathf.Max(2f, Screen.height * 0.002f);
        float gap = size * 0.35f;

        Color previous = GUI.color;
        GUI.color = new Color(1f, 0.15f, 0.15f, 0.9f);
        Texture2D tex = Texture2D.whiteTexture;
        GUI.DrawTexture(new Rect(x - size, y - thickness * 0.5f, size - gap, thickness), tex);
        GUI.DrawTexture(new Rect(x + gap, y - thickness * 0.5f, size - gap, thickness), tex);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y - size, thickness, size - gap), tex);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y + gap, thickness, size - gap), tex);
        GUI.color = previous;
    }
}
