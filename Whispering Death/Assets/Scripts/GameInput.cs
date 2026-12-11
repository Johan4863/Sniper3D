using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Central input layer: keyboard + mouse and gamepad.
/// Gameplay scripts ask this class instead of reading keys directly.
///
/// Uses the Input System package when it is enabled (works with Xbox, PlayStation,
/// Switch Pro and most other gamepads). Falls back to the legacy Input Manager,
/// where only XInput (Xbox) gamepads are mapped correctly.
/// Button names below use the Xbox layout (A = bottom face button, Y = top).
///
/// Gamepad layout:
///   Right stick / left stick  move the aim cursor (hold LT for precise aim and a steadier camera)
///   RT or A                   shoot
///   LB / RB                   previous / next camera
///   Y                         intel view (NPC names and role colors)
///   X                         reload (empty magazine only)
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
    private static Vector2 lastRawStick;

    // Aim assist state
    private static Collider trackedCollider;
    private static Vector2 trackedScreenPosition;
    private static bool assistOnTarget;
#pragma warning disable 0414 // only used by the legacy backend
    private static bool axesAvailable = true;
#pragma warning restore 0414

    // ---- Public API ----

    public static bool UsingGamepad { get { Refresh(); return usingGamepad; } }

    /// Screen position used for aiming (mouse or virtual gamepad cursor).
    public static Vector3 AimScreenPosition
    {
        get
        {
            Refresh();
            return usingGamepad ? (Vector3)virtualCursor : MousePosition();
        }
    }

    public static bool FirePressed
    {
        get
        {
            Refresh();
            return MouseLeftPressed()
                || PadPressed(PadButton.South)
                || rightTriggerPressedThisFrame;
        }
    }

    /// Right mouse button or LT: steady the camera (hold breath) / precise aim.
    public static bool SteadyAimHeld
    {
        get
        {
            Refresh();
            return MouseRightHeld() || leftTriggerHeld;
        }
    }

    public static bool PreviousCameraPressed =>
        KeyPressed(GameKey.A) || PadPressed(PadButton.LeftShoulder);

    public static bool NextCameraPressed =>
        KeyPressed(GameKey.D) || PadPressed(PadButton.RightShoulder);

    public static bool IntelViewPressed =>
        KeyPressed(GameKey.V) || PadPressed(PadButton.North);

    /// Reload (only works with an empty magazine).
    public static bool ReloadPressed =>
        KeyPressed(GameKey.R) || PadPressed(PadButton.West);

    public static bool RestartPressed =>
        KeyPressed(GameKey.F5) || PadPressed(PadButton.Select);

    /// Confirm on menus and the results screen.
    public static bool ConfirmPressed =>
        KeyPressed(GameKey.Enter) || KeyPressed(GameKey.Space) || PadPressed(PadButton.South);

    /// Back on menus and the results screen.
    public static bool BackPressed =>
        KeyPressed(GameKey.Escape) || PadPressed(PadButton.East);

    public static bool StartPressed =>
        KeyPressed(GameKey.Space)
        || PadPressed(PadButton.South)
        || PadPressed(PadButton.Start);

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
        trackedCollider = null;
        assistOnTarget = false;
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
        lastMousePosition = MousePosition();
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

        Vector2 stick = Vector2.ClampMagnitude(ApplyDeadZone(PadRightStick()) + ApplyDeadZone(PadLeftStick()), 1f);

        float rightTrigger = PadRightTrigger();
        float leftTrigger = PadLeftTrigger();

        bool rightHeldNow = rightTrigger > TriggerThreshold;
        rightTriggerPressedThisFrame = rightHeldNow && !rightTriggerHeld;
        rightTriggerHeld = rightHeldNow;
        bool leftHeldNow = leftTrigger > TriggerThreshold;
        bool leftTriggerPressedThisFrame = leftHeldNow && !leftTriggerHeld;
        leftTriggerHeld = leftHeldNow;

        // Only a *change* in stick input counts as "the player picked up the gamepad".
        // A stuck or mis-mapped axis (e.g. a trigger resting at -1 on a non-Xbox pad
        // with the legacy Input Manager) must never steal control from the mouse.
        bool stickMoved = stick != Vector2.zero && (stick - lastRawStick).magnitude > 0.15f;
        lastRawStick = stick;

        // Decide which device is in use
        Vector3 mousePosition = MousePosition();
        bool mouseUsed = (mousePosition - lastMousePosition).sqrMagnitude > 4f
            || MouseLeftPressed() || MouseRightPressed();
        lastMousePosition = mousePosition;

        bool gamepadUsed = stickMoved || rightTriggerPressedThisFrame || leftTriggerPressedThisFrame || AnyPadButtonPressed();

        if (mouseUsed)
            SetGamepadMode(false);
        else if (gamepadUsed)
            SetGamepadMode(true);

        if (usingGamepad)
            UpdateVirtualCursor(stick);
        else
            trackedCollider = null;
    }

    static void UpdateVirtualCursor(Vector2 stick)
    {
        float dt = Time.unscaledDeltaTime;
        Camera camera = CameraUtils.ActiveCamera;
        bool assist = AimAssist.Enabled && camera != null;

        // 1) Tracking: follow the on-screen motion of the target under the crosshair
        if (assist && trackedCollider != null)
        {
            EnemyController trackedEnemy = trackedCollider.GetComponentInParent<EnemyController>();
            if (AimAssist.IsAssistable(trackedEnemy)
                && AimAssist.TryGetScreenPosition(camera, trackedCollider, out Vector2 newPosition)
                && Vector2.Distance(virtualCursor, trackedScreenPosition) <= Screen.height * AimAssist.TrackingRadius)
            {
                virtualCursor += (newPosition - trackedScreenPosition) * AimAssist.TrackingStrength;
            }
        }

        // 2) Find the target near the crosshair
        AimAssist.Target target = default;
        bool hasTarget = assist && AimAssist.TryFindTarget(camera, virtualCursor, Screen.height * AimAssist.GamepadRadius, out target);
        float closeness = hasTarget ? 1f - target.screenDistance / (Screen.height * AimAssist.GamepadRadius) : 0f;

        // 3) Stick movement with friction and magnetism
        if (stick != Vector2.zero)
        {
            // Squared response curve: fine control near the center, fast at full tilt
            Vector2 curved = stick * stick.magnitude;
            float speed = Screen.height * CursorSpeed * (leftTriggerHeld ? PreciseAimMultiplier : 1f);

            if (hasTarget)
                speed *= Mathf.Lerp(1f, AimAssist.GamepadSlowdown, closeness);

            virtualCursor += curved * speed * dt;

            if (hasTarget)
            {
                Vector2 toTarget = target.screenPosition - virtualCursor;
                // Do not pull against a clear attempt to move away
                if (toTarget.sqrMagnitude > 0.01f && Vector2.Dot(stick.normalized, toTarget.normalized) > -0.3f)
                {
                    float pull = AimAssist.GamepadMagnetism * speed * stick.magnitude * closeness * dt;
                    virtualCursor += Vector2.ClampMagnitude(toTarget, pull);
                }
            }
        }

        virtualCursor.x = Mathf.Clamp(virtualCursor.x, 0f, Screen.width);
        virtualCursor.y = Mathf.Clamp(virtualCursor.y, 0f, Screen.height);

        // 4) Remember the target for next frame's tracking
        if (hasTarget)
        {
            trackedCollider = target.collider;
            trackedScreenPosition = target.screenPosition;
            assistOnTarget = Vector2.Distance(virtualCursor, target.screenPosition) <= Screen.height * AimAssist.TrackingRadius;
        }
        else
        {
            trackedCollider = null;
            assistOnTarget = false;
        }
    }

    static void SetGamepadMode(bool gamepad)
    {
        if (gamepad && !usingGamepad)
        {
            // Start the virtual cursor where the mouse is, or at the screen center
            Vector3 mouse = MousePosition();
            bool mouseOnScreen = mouse.x >= 0 && mouse.y >= 0 && mouse.x <= Screen.width && mouse.y <= Screen.height;
            virtualCursor = mouseOnScreen ? (Vector2)mouse : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            cursorInitialized = true;
            trackedCollider = null;
        }

        usingGamepad = gamepad;
        Cursor.visible = !gamepad;
    }

    static Vector2 ApplyDeadZone(Vector2 value)
    {
        return value.magnitude < StickDeadZone ? Vector2.zero : value;
    }

    // ---- Device backends ----

    enum GameKey { A, D, V, R, Space, Enter, Escape, F5 }
    enum PadButton { South, North, West, East, LeftShoulder, RightShoulder, Select, Start }

#if ENABLE_INPUT_SYSTEM
    // Input System package: any supported gamepad

    static bool KeyPressed(GameKey key)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        switch (key)
        {
            case GameKey.A: return keyboard.aKey.wasPressedThisFrame;
            case GameKey.D: return keyboard.dKey.wasPressedThisFrame;
            case GameKey.V: return keyboard.vKey.wasPressedThisFrame;
            case GameKey.R: return keyboard.rKey.wasPressedThisFrame;
            case GameKey.Space: return keyboard.spaceKey.wasPressedThisFrame;
            case GameKey.Enter: return keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            case GameKey.Escape: return keyboard.escapeKey.wasPressedThisFrame;
            case GameKey.F5: return keyboard.f5Key.wasPressedThisFrame;
            default: return false;
        }
    }

    static bool MouseLeftPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    static bool MouseRightPressed() => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
    static bool MouseRightHeld() => Mouse.current != null && Mouse.current.rightButton.isPressed;
    static Vector3 MousePosition() => Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero;

    static bool PadPressed(PadButton button)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null)
            return false;

        switch (button)
        {
            case PadButton.South: return pad.buttonSouth.wasPressedThisFrame;
            case PadButton.North: return pad.buttonNorth.wasPressedThisFrame;
            case PadButton.West: return pad.buttonWest.wasPressedThisFrame;
            case PadButton.East: return pad.buttonEast.wasPressedThisFrame;
            case PadButton.LeftShoulder: return pad.leftShoulder.wasPressedThisFrame;
            case PadButton.RightShoulder: return pad.rightShoulder.wasPressedThisFrame;
            case PadButton.Select: return pad.selectButton.wasPressedThisFrame;
            case PadButton.Start: return pad.startButton.wasPressedThisFrame;
            default: return false;
        }
    }

    static bool AnyPadButtonPressed()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null)
            return false;

        return pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
            || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
            || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
            || pad.selectButton.wasPressedThisFrame || pad.startButton.wasPressedThisFrame
            || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
            || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;
    }

    static Vector2 PadLeftStick() => Gamepad.current != null ? Gamepad.current.leftStick.ReadValue() : Vector2.zero;
    static Vector2 PadRightStick() => Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;
    static float PadLeftTrigger() => Gamepad.current != null ? Gamepad.current.leftTrigger.ReadValue() : 0f;
    static float PadRightTrigger() => Gamepad.current != null ? Gamepad.current.rightTrigger.ReadValue() : 0f;

#else
    // Legacy Input Manager: Xbox (XInput) layout on Windows

    static bool KeyPressed(GameKey key)
    {
        switch (key)
        {
            case GameKey.A: return Input.GetKeyDown(KeyCode.A);
            case GameKey.D: return Input.GetKeyDown(KeyCode.D);
            case GameKey.V: return Input.GetKeyDown(KeyCode.V);
            case GameKey.R: return Input.GetKeyDown(KeyCode.R);
            case GameKey.Space: return Input.GetKeyDown(KeyCode.Space);
            case GameKey.Enter: return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            case GameKey.Escape: return Input.GetKeyDown(KeyCode.Escape);
            case GameKey.F5: return Input.GetKeyDown(KeyCode.F5);
            default: return false;
        }
    }

    static bool MouseLeftPressed() => Input.GetMouseButtonDown(0);
    static bool MouseRightPressed() => Input.GetMouseButtonDown(1);
    static bool MouseRightHeld() => Input.GetMouseButton(1);
    static Vector3 MousePosition() => Input.mousePosition;

    static bool PadPressed(PadButton button)
    {
        switch (button)
        {
            case PadButton.South: return Input.GetKeyDown(KeyCode.JoystickButton0);
            case PadButton.North: return Input.GetKeyDown(KeyCode.JoystickButton3);
            case PadButton.West: return Input.GetKeyDown(KeyCode.JoystickButton2);
            case PadButton.East: return Input.GetKeyDown(KeyCode.JoystickButton1);
            case PadButton.LeftShoulder: return Input.GetKeyDown(KeyCode.JoystickButton4);
            case PadButton.RightShoulder: return Input.GetKeyDown(KeyCode.JoystickButton5);
            case PadButton.Select: return Input.GetKeyDown(KeyCode.JoystickButton6);
            case PadButton.Start: return Input.GetKeyDown(KeyCode.JoystickButton7);
            default: return false;
        }
    }

    static bool AnyPadButtonPressed()
    {
        for (int i = 0; i < 20; i++)
        {
            if (Input.GetKeyDown(KeyCode.JoystickButton0 + i))
                return true;
        }
        return false;
    }

    static Vector2 PadLeftStick() => new Vector2(ReadAxis("GamepadMoveX"), ReadAxis("GamepadMoveY"));
    static Vector2 PadRightStick() => new Vector2(ReadAxis("GamepadAimX"), ReadAxis("GamepadAimY"));
    static float PadLeftTrigger() => ReadAxis("GamepadTriggerLeft");
    static float PadRightTrigger() => ReadAxis("GamepadTriggerRight");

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
#endif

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
        // Brighter, warmer crosshair while aim assist is locked on
        GUI.color = assistOnTarget ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(1f, 0.15f, 0.15f, 0.9f);
        Texture2D tex = Texture2D.whiteTexture;
        GUI.DrawTexture(new Rect(x - size, y - thickness * 0.5f, size - gap, thickness), tex);
        GUI.DrawTexture(new Rect(x + gap, y - thickness * 0.5f, size - gap, thickness), tex);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y - size, thickness, size - gap), tex);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y + gap, thickness, size - gap), tex);
        GUI.color = previous;
    }
}
