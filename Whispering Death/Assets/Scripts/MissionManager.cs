using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Outcome of a mission, shown on the results screen.</summary>
public struct MissionResult
{
    public bool success;
    public string reason;
    public int score;
    public float time;
    public List<string> breakdown;
}

/// <summary>
/// Runs a mission: ticks the alarm, decides win/lose, keeps score and draws the
/// mission HUD and results screen. Created automatically in any scene with NPCs.
///
/// Win:  the target dies.
/// Lose: the alarm goes off and the target escapes (or the alarm alone, if the rules say so),
///       you run out of ammo, or the time limit runs out.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public const string MenuSceneName = "menu";

    public enum State { Playing, Won, Failed }

    public static MissionManager Instance { get; private set; }

    /// True while the player can act. Also true in scenes without a mission.
    public static bool IsPlaying => Instance == null || Instance.state == State.Playing;

    private ModeRules rules;
    private State state = State.Playing;
    private float startTime;
    private float endTime;
    private float escapeTimer = -1f;
    private float outOfAmmoTimer;
    private float resultsDelay;
    private MissionResult result;
    private AmmoHud ammoHud;

    // Stats
    private int guardsKilled, civiliansKilled, spiesKilled, headshots, shotsFired, shotsHit;
    private bool alarmEverRaised;

    // Messages shown briefly in the HUD
    private string flashMessage;
    private float flashUntil;

    // ---- Setup ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            CreateIfNeeded();
    }

    // The editor does not always report the first scene of a play session through
    // sceneLoaded, so check again once it is loaded.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateIfNeeded()
    {
        if (Instance != null)
            return;

        if (FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Length > 0)
            new GameObject("Mission Manager").AddComponent<MissionManager>();
    }

    void Awake()
    {
        Instance = this;
        rules = ModeRules.Active;
        startTime = Time.time;
    }

    void Start()
    {
        ammoHud = FindFirstObjectByType<AmmoHud>();
    }

    void OnEnable()
    {
        GameEvents.ShotFired += OnShotFired;
        GameEvents.NpcWounded += OnNpcWounded;
        GameEvents.NpcKilled += OnNpcKilled;
        GameEvents.AlarmPending += OnAlarmPending;
        GameEvents.AlarmRaised += OnAlarmRaised;
    }

    void OnDisable()
    {
        GameEvents.ShotFired -= OnShotFired;
        GameEvents.NpcWounded -= OnNpcWounded;
        GameEvents.NpcKilled -= OnNpcKilled;
        GameEvents.AlarmPending -= OnAlarmPending;
        GameEvents.AlarmRaised -= OnAlarmRaised;

        if (Instance == this)
            Instance = null;
    }

    // ---- Loop ----

    void Update()
    {
        if (state == State.Playing)
        {
            AlarmManager.Tick(Time.deltaTime);
            CheckLoseConditions();
        }
        else
        {
            resultsDelay -= Time.unscaledDeltaTime;
            if (resultsDelay <= 0f)
            {
                Cursor.visible = true;
                if (GameInput.ConfirmPressed)
                    Retry();
                else if (GameInput.BackPressed)
                    GoToMenu();
            }
        }
    }

    void CheckLoseConditions()
    {
        float elapsed = Time.time - startTime;

        if (rules.timeLimit > 0f && elapsed >= rules.timeLimit)
        {
            Fail("Time is up");
            return;
        }

        if (escapeTimer >= 0f)
        {
            escapeTimer -= Time.deltaTime;
            if (escapeTimer <= 0f)
            {
                Fail("The target escaped");
                return;
            }
        }

        if (ammoHud != null && ammoHud.TotalAmmo == 0 && !ammoHud.IsReloading && AnyTargetAlive())
        {
            outOfAmmoTimer += Time.deltaTime;
            if (outOfAmmoTimer > 1.5f)
                Fail("Out of ammo");
        }
        else
        {
            outOfAmmoTimer = 0f;
        }
    }

    static bool AnyTargetAlive()
    {
        foreach (EnemyController npc in EnemyController.All)
            if (npc.IsAlive && npc.Role == NpcRole.Target)
                return true;
        return false;
    }

    // ---- Events ----

    void OnShotFired(bool hitNpc)
    {
        shotsFired++;
        if (hitNpc)
            shotsHit++;
    }

    void OnNpcWounded(EnemyController npc)
    {
        PanicNearbyCivilians(npc.transform.position);
    }

    void OnNpcKilled(EnemyController npc, bool headshot)
    {
        if (headshot)
            headshots++;

        switch (npc.Role)
        {
            case NpcRole.Guard: guardsKilled++; break;
            case NpcRole.Civilian: civiliansKilled++; Flash("Civilian killed: score penalty"); break;
            case NpcRole.Spy: spiesKilled++; break;
        }

        PanicNearbyCivilians(npc.transform.position);

        if (state == State.Playing && npc.Role == NpcRole.Target && !AnyTargetAlive())
            Win();
    }

    void PanicNearbyCivilians(Vector3 position)
    {
        float radius = rules.civilianPanicRadius;
        foreach (EnemyController npc in EnemyController.All)
        {
            if (npc.IsAlive && (npc.Role == NpcRole.Civilian || npc.Role == NpcRole.Spy)
                && Vector3.Distance(npc.transform.position, position) <= radius)
            {
                npc.Panic();
            }
        }
    }

    void OnAlarmPending(string reason, float delay)
    {
        Flash(reason + "...");
    }

    void OnAlarmRaised(string reason)
    {
        alarmEverRaised = true;
        if (state != State.Playing)
            return;

        if (rules.alarmFailsMission)
        {
            Fail("Alarm: " + reason);
            return;
        }

        // Everyone with an escape route runs, the target tries to get away
        foreach (SimpleAI ai in FindObjectsByType<SimpleAI>(FindObjectsSortMode.None))
            if (ai.alertedRoute != null && ai.alertedRoute.Length > 0)
                ai.Flee();

        foreach (EnemyController npc in EnemyController.All)
            if (npc.IsAlive && (npc.Role == NpcRole.Civilian || npc.Role == NpcRole.Spy))
                npc.Panic();

        if (AnyTargetAlive())
            escapeTimer = rules.targetEscapeTime;
    }

    // ---- End of mission ----

    void Win()
    {
        var lines = new List<string>();
        float elapsed = Time.time - startTime;

        int score = rules.targetPoints;
        lines.Add($"Target eliminated  +{rules.targetPoints}");

        if (guardsKilled > 0)
        {
            score += guardsKilled * rules.guardPoints;
            lines.Add($"Guards x{guardsKilled}  +{guardsKilled * rules.guardPoints}");
        }
        if (headshots > 0)
        {
            score += headshots * rules.headshotBonus;
            lines.Add($"Headshots x{headshots}  +{headshots * rules.headshotBonus}");
        }
        if (!alarmEverRaised)
        {
            score += rules.silentBonus;
            lines.Add($"Silent (no alarm)  +{rules.silentBonus}");
        }

        int timeBonus = Mathf.RoundToInt(rules.timeBonusMax * Mathf.Clamp01(1f - elapsed / Mathf.Max(1f, rules.timeBonusWindow)));
        if (timeBonus > 0)
        {
            score += timeBonus;
            lines.Add($"Time bonus  +{timeBonus}");
        }

        if (civiliansKilled > 0)
        {
            float multiplier = Mathf.Pow(1f - rules.civilianPenalty, civiliansKilled);
            score = Mathf.RoundToInt(score * multiplier);
            lines.Add($"Civilians killed x{civiliansKilled}  x{multiplier:0.00}");
        }

        End(true, "Target eliminated", score, lines);
    }

    void Fail(string reason)
    {
        End(false, reason, 0, new List<string>());
    }

    void End(bool success, string reason, int score, List<string> lines)
    {
        if (state != State.Playing)
            return;

        state = success ? State.Won : State.Failed;
        endTime = Time.time;

        lines.Add($"Time  {FormatTime(endTime - startTime)}");
        lines.Add($"Shots  {shotsFired}   Hits  {shotsHit}");

        result = new MissionResult
        {
            success = success,
            reason = reason,
            score = score,
            time = endTime - startTime,
            breakdown = lines,
        };

        resultsDelay = success ? 1.5f : 1f; // let the last moment play out
        GameEvents.RaiseMissionEnded(result);
    }

    public void Retry()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToMenu()
    {
        SceneManager.LoadScene(MenuSceneName);
    }

    // ---- HUD ----

    void Flash(string message)
    {
        flashMessage = message;
        flashUntil = Time.time + 2.5f;
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{s / 60}:{s % 60:00}";
    }

    private GUIStyle textStyle, bigStyle, centerStyle;
    private Texture2D panelTexture;

    void EnsureStyles(float scale)
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            bigStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            centerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
            panelTexture.Apply();
        }
        textStyle.fontSize = Mathf.RoundToInt(20 * scale);
        bigStyle.fontSize = Mathf.RoundToInt(44 * scale);
        centerStyle.fontSize = Mathf.RoundToInt(22 * scale);
    }

    void OnGUI()
    {
        float scale = Screen.height / 1080f;
        EnsureStyles(scale);

        if (state == State.Playing)
            DrawHud(scale);
        else if (resultsDelay <= 0f)
            DrawResults(scale);
    }

    void DrawHud(float scale)
    {
        float pad = 20f * scale;
        float lineHeight = 30f * scale;
        float y = pad;

        // Timer
        float elapsed = Time.time - startTime;
        string timer = rules.timeLimit > 0f ? $"TIME LEFT {FormatTime(rules.timeLimit - elapsed)}" : $"TIME {FormatTime(elapsed)}";
        Label(new Rect(pad, y, 600 * scale, lineHeight), timer, Color.white);
        y += lineHeight;

        // Ammo
        if (ammoHud != null)
        {
            string ammo = $"AMMO {ammoHud.currentAmmo} / {ammoHud.reserveAmmo}";
            if (ammoHud.IsReloading)
                ammo += $"   RELOADING {Mathf.RoundToInt(ammoHud.ReloadProgress * 100f)}%";
            else if (ammoHud.CanReload)
                ammo += "   RELOAD [R / X]";
            else if (ammoHud.TotalAmmo == 0)
                ammo += "   OUT OF AMMO";
            Label(new Rect(pad, y, 900 * scale, lineHeight), ammo, ammoHud.currentAmmo == 0 ? new Color(1f, 0.6f, 0.2f) : Color.white);
        }

        // Alarm banner
        Rect banner = new Rect(Screen.width * 0.5f - 400 * scale, pad, 800 * scale, 40 * scale);
        if (AlarmManager.IsRaised)
        {
            bool blink = Mathf.Repeat(Time.time, 0.6f) < 0.4f;
            string text = escapeTimer > 0f ? $"ALARM! TARGET ESCAPING IN {escapeTimer:0.0}s" : "ALARM!";
            CenterLabel(banner, text, blink ? new Color(1f, 0.15f, 0.1f) : new Color(1f, 0.5f, 0.4f), true);
        }
        else if (AlarmManager.HasPending)
        {
            CenterLabel(banner, $"{AlarmManager.NextPendingReason} - ALARM IN {AlarmManager.NextPendingTime:0.0}s", new Color(1f, 0.75f, 0.2f), true);
        }
        else if (flashMessage != null && Time.time < flashUntil)
        {
            CenterLabel(banner, flashMessage, Color.white, true);
        }
    }

    void DrawResults(float scale)
    {
        float width = 700 * scale;
        float height = (300 + 34 * result.breakdown.Count) * scale;
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.DrawTexture(panel, panelTexture);

        float y = panel.y + 20 * scale;
        Color titleColor = result.success ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);
        GUI.color = titleColor;
        GUI.Label(new Rect(panel.x, y, width, 60 * scale), result.success ? "MISSION COMPLETE" : "MISSION FAILED", bigStyle);
        GUI.color = Color.white;
        y += 60 * scale;

        GUI.Label(new Rect(panel.x, y, width, 34 * scale), result.reason, centerStyle);
        y += 44 * scale;

        foreach (string line in result.breakdown)
        {
            GUI.Label(new Rect(panel.x, y, width, 34 * scale), line, centerStyle);
            y += 34 * scale;
        }

        if (result.success)
        {
            GUI.color = new Color(1f, 0.9f, 0.4f);
            GUI.Label(new Rect(panel.x, y + 6 * scale, width, 50 * scale), $"SCORE {result.score}", bigStyle);
            GUI.color = Color.white;
        }

        float buttonWidth = 260 * scale;
        float buttonHeight = 50 * scale;
        float buttonY = panel.yMax - buttonHeight - 20 * scale;
        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(20 * scale) };
        if (GUI.Button(new Rect(panel.center.x - buttonWidth - 10 * scale, buttonY, buttonWidth, buttonHeight), "Retry  [Enter / A]", buttonStyle))
            Retry();
        if (GUI.Button(new Rect(panel.center.x + 10 * scale, buttonY, buttonWidth, buttonHeight), "Menu  [Esc / B]", buttonStyle))
            GoToMenu();
    }

    void Label(Rect rect, string text, Color color)
    {
        // Simple drop shadow for readability
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, textStyle);
        GUI.color = color;
        GUI.Label(rect, text, textStyle);
        GUI.color = Color.white;
    }

    void CenterLabel(Rect rect, string text, Color color, bool withPanel)
    {
        if (withPanel)
            GUI.DrawTexture(rect, panelTexture);
        GUI.color = color;
        GUI.Label(rect, text, centerStyle);
        GUI.color = Color.white;
    }
}
