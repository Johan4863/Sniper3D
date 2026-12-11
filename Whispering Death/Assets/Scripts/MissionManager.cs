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

    public enum State { Briefing, Playing, Won, Failed }

    public static MissionManager Instance { get; private set; }

    /// True while the player can act. Also true in scenes without a mission.
    public static bool IsPlaying => Instance == null
        || (Instance.state == State.Playing && Time.frameCount > Instance.briefClosedFrame);

    /// True while the mission brief is shown (the game is paused).
    public bool InBrief => state == State.Briefing;

    private ModeRules rules;
    private State state = State.Playing;
    private float startTime;
    private float endTime;
    private float escapeTimer = -1f;
    private float outOfAmmoTimer;
    private float resultsDelay;
    private MissionResult result;
    private AmmoHud ammoHud;
    private int briefClosedFrame = -1;
    private SideObjectives objectives;
    private IntelView intel;

    // Stats
    private int guardsKilled, civiliansKilled, spiesKilled, additionalKilled, headshots, shotsFired, shotsHit;
    private int accidentKills, hiddenBodies, bodiesFound, comboBonus, bestCombo, combo;
    private float lastKillTime = -100f;
    private bool alarmEverRaised;
    private KillCam killCam;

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
        Time.timeScale = 1f;
        intel = gameObject.AddComponent<IntelView>();
        gameObject.AddComponent<ScorePopups>();
        killCam = gameObject.AddComponent<KillCam>();
    }

    void Start()
    {
        ammoHud = FindFirstObjectByType<AmmoHud>();

        MissionSetup.Apply(rules);
        objectives = new SideObjectives(rules);
        objectives.Subscribe();

        if (rules.showBrief)
        {
            state = State.Briefing;
            Time.timeScale = 0f;
        }
    }

    void OnDestroy()
    {
        objectives?.Unsubscribe();
        Time.timeScale = 1f;
    }

    void EndBrief()
    {
        state = State.Playing;
        Time.timeScale = 1f;
        startTime = Time.time;
        briefClosedFrame = Time.frameCount; // the key that closed the brief must not also shoot
    }

    void OnEnable()
    {
        GameEvents.ShotFired += OnShotFired;
        GameEvents.NpcWounded += OnNpcWounded;
        GameEvents.NpcKilled += OnNpcKilled;
        GameEvents.AlarmPending += OnAlarmPending;
        GameEvents.AlarmRaised += OnAlarmRaised;
        GameEvents.BodyHidden += OnBodyHidden;
        GameEvents.BodyFound += OnBodyFound;
    }

    void OnDisable()
    {
        GameEvents.ShotFired -= OnShotFired;
        GameEvents.NpcWounded -= OnNpcWounded;
        GameEvents.NpcKilled -= OnNpcKilled;
        GameEvents.AlarmPending -= OnAlarmPending;
        GameEvents.AlarmRaised -= OnAlarmRaised;
        GameEvents.BodyHidden -= OnBodyHidden;
        GameEvents.BodyFound -= OnBodyFound;

        if (Instance == this)
            Instance = null;
    }

    // ---- Loop ----

    void Update()
    {
        if (state == State.Briefing)
        {
            if (GameInput.ConfirmPressed || GameInput.FirePressed || GameInput.StartPressed)
                EndBrief();
            return;
        }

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

    void OnBodyHidden(EnemyController npc)
    {
        if (state != State.Playing)
            return;
        hiddenBodies++;
        ScorePopups.Show(npc.transform.position, $"BODY HIDDEN  +{rules.hiddenBodyPoints}", ScorePopups.Blue);
    }

    void OnBodyFound(Component finder, EnemyController body)
    {
        bodiesFound++;
    }

    /// Floating score text and combos for a kill.
    void ShowKillPopups(EnemyController npc, bool headshot)
    {
        Vector3 at = npc.transform.position + Vector3.up * 0.12f;
        bool isCivilian = npc.Role == NpcRole.Civilian && !npc.IsAdditionalTarget;

        if (isCivilian)
        {
            ScorePopups.Show(at, $"CIVILIAN  -{Mathf.RoundToInt(rules.civilianPenalty * 100f)}%", ScorePopups.Red);
            combo = 0;
            return;
        }

        string what = npc.Role == NpcRole.Target ? $"TARGET  +{rules.targetPoints}"
            : npc.IsAdditionalTarget ? $"ADDITIONAL TARGET  +{rules.additionalTargetPoints}"
            : npc.Role == NpcRole.Spy ? $"SPY  +{rules.spyPoints}"
            : $"GUARD  +{rules.guardPoints}";
        ScorePopups.Show(at, what, npc.IsTargetRole ? ScorePopups.Gold : ScorePopups.White);

        if (npc.KilledByAccident)
            ScorePopups.Show(at, $"ACCIDENT  +{rules.accidentPoints}", ScorePopups.Gold);
        else if (headshot)
            ScorePopups.Show(at, $"HEADSHOT  +{rules.headshotBonus}", ScorePopups.Gold);

        // Kills close together chain into a combo
        float now = Time.time;
        combo = now - lastKillTime <= rules.comboWindow ? combo + 1 : 1;
        lastKillTime = now;
        if (combo > 1)
        {
            comboBonus += rules.comboPoints * (combo - 1);
            bestCombo = Mathf.Max(bestCombo, combo);
            ScorePopups.Show(at, $"COMBO x{combo}  +{rules.comboPoints * (combo - 1)}", ScorePopups.Green);
        }
    }

    void OnNpcKilled(EnemyController npc, bool headshot)
    {
        if (headshot)
            headshots++;
        if (npc.KilledByAccident)
            accidentKills++;
        if (state == State.Playing)
            ShowKillPopups(npc, headshot);

        if (npc.IsAdditionalTarget)
        {
            additionalKilled++;
            Flash(intel != null && intel.AdditionalTargetsRevealed ? "Additional target eliminated" : $"{npc.DisplayName} was an additional target!");
        }
        else
        {
            switch (npc.Role)
            {
                case NpcRole.Guard: guardsKilled++; break;
                case NpcRole.Civilian: civiliansKilled++; Flash("Civilian killed: score penalty"); break;
                case NpcRole.Spy:
                    spiesKilled++;
                    Flash(intel != null ? intel.RevealIntel() : "Spy eliminated");
                    break;
            }
        }

        // A shooting scares people nearby; an "accident" does not
        if (!npc.KilledByAccident)
            PanicNearbyCivilians(npc.transform.position);

        if (state == State.Playing && npc.Role == NpcRole.Target && !AnyTargetAlive())
        {
            if (killCam != null)
                killCam.Play(npc.transform);
            Win();
        }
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

        if (additionalKilled > 0)
        {
            score += additionalKilled * rules.additionalTargetPoints;
            lines.Add($"Additional targets x{additionalKilled}  +{additionalKilled * rules.additionalTargetPoints}");
        }
        if (spiesKilled > 0)
        {
            score += spiesKilled * rules.spyPoints;
            lines.Add($"Spies x{spiesKilled}  +{spiesKilled * rules.spyPoints}");
        }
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
        if (accidentKills > 0)
        {
            score += accidentKills * rules.accidentPoints;
            lines.Add($"Accidents x{accidentKills}  +{accidentKills * rules.accidentPoints}");
        }
        if (hiddenBodies > 0)
        {
            score += hiddenBodies * rules.hiddenBodyPoints;
            lines.Add($"Bodies hidden x{hiddenBodies}  +{hiddenBodies * rules.hiddenBodyPoints}");
        }
        if (comboBonus > 0)
        {
            score += comboBonus;
            lines.Add($"Combos (best x{bestCombo})  +{comboBonus}");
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

        objectives.Refresh(true, elapsed);
        int done = objectives.CountDone();
        if (done > 0)
        {
            score += done * rules.objectivePoints;
            lines.Add($"Side objectives x{done}  +{done * rules.objectivePoints}");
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
        if (!success)
            objectives.Refresh(true, endTime - startTime);
        if (intel != null)
            intel.SetActive(false);

        foreach (SideObjectives.Objective objective in objectives.All)
            lines.Add($"{SideObjectives.Mark(objective.status)} {objective.description}");

        lines.Add($"Time  {FormatTime(endTime - startTime)}");
        lines.Add($"Shots  {shotsFired}   Hits  {shotsHit}");
        if (success)
            lines.Insert(0, Rating(endTime - startTime));
        if (LevelGenerator.Active != null)
            lines.Add($"Layout  #{LevelGenerator.Active.Seed}");
        if (success && GameSettings.SubmitScore(SceneManager.GetActiveScene().name, score))
            lines.Add("<color=#ffd21a>New best score</color>");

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
        // Same layout again; a run started from the menu rolls a new one
        LevelGenerator.RepeatLastSeed = true;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    public void GoToMenu()
    {
        LoadingScreen.Load(MenuSceneName);
    }

    static int GuardCount()
    {
        int n = 0;
        foreach (EnemyController npc in EnemyController.All)
            if (npc.Role == NpcRole.Guard && !npc.IsAdditionalTarget) n++;
        return n;
    }

    /// Professional rating from how clean the job was.
    string Rating(float elapsed)
    {
        int stars = 5;
        if (alarmEverRaised) stars -= 2;
        if (bodiesFound > 0) stars -= 1;
        stars -= Mathf.Min(2, civiliansKilled);
        if (shotsFired > 0 && shotsHit * 2 < shotsFired) stars -= 1;   // more misses than hits
        if (accidentKills > 0 || hiddenBodies > 0) stars += 1;
        if (elapsed <= rules.objectiveTime && !alarmEverRaised) stars += 1;
        stars = Mathf.Clamp(stars, 1, 5);

        string[] titles = { "", "Butcher", "Loud Amateur", "Contractor", "Professional", "Ghost" };
        string filled = new string('#', stars), empty = new string('-', 5 - stars);
        return $"<color=#ffd21a><b>RATING  {titles[stars].ToUpperInvariant()}</b>   [{filled}<color=#666666>{empty}</color>]</color>";
    }

    // ---- HUD ----

    public void Flash(string message)
    {
        flashMessage = message;
        flashUntil = Time.time + 2.5f;
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{s / 60}:{s % 60:00}";
    }

    private GUIStyle textStyle, bigStyle, centerStyle, briefStyle;
    private Texture2D panelTexture;

    void EnsureStyles(float scale)
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            bigStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            centerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true };
            briefStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
            panelTexture.Apply();
        }
        textStyle.fontSize = Mathf.RoundToInt(20 * scale);
        bigStyle.fontSize = Mathf.RoundToInt(44 * scale);
        centerStyle.fontSize = Mathf.RoundToInt(22 * scale);
        briefStyle.fontSize = Mathf.RoundToInt(21 * scale);
    }

    void OnGUI()
    {
        if (LoadingScreen.IsLoading)
            return;
        float scale = Screen.height / 1080f;
        EnsureStyles(scale);

        if (state == State.Briefing)
            DrawBrief(scale);
        else if (state == State.Playing)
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

        y += lineHeight;
        if (intel != null && !IntelView.Active)
            Label(new Rect(pad, y, 600 * scale, lineHeight), "[V / Y] INTEL", new Color(1f, 1f, 1f, 0.55f));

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

    // ---- Brief ----

    /// Lines of the mission brief. With live, side objectives show their current status.
    public List<string> BriefLines(bool live)
    {
        var lines = new List<string>();
        if (LevelGenerator.Active != null)
            lines.Add($"<color=#9aa4b0>LAYOUT  #{LevelGenerator.Active.Seed}  -  {GuardCount()} guards on patrol</color>");
        foreach (EnemyController npc in EnemyController.All)
            if (npc.Role == NpcRole.Target)
                lines.Add($"<color=#ffd21a>TARGET</color>  {npc.DisplayName}{(npc.IsAlive ? "" : "  (dead)")}");

        foreach (EnemyController npc in EnemyController.All)
        {
            if (!npc.IsAdditionalTarget)
                continue;
            string who = intel != null && intel.AdditionalTargetsRevealed ? npc.DisplayName : $"name starts with \"{NameHint(npc)}\"";
            lines.Add($"<color=#ff7a10>ADDITIONAL</color>  {who}{(npc.IsAlive ? "" : "  (dead)")}");
        }

        int spies = 0, spiesAlive = 0;
        foreach (EnemyController npc in EnemyController.All)
            if (npc.Role == NpcRole.Spy)
            {
                spies++;
                if (npc.IsAlive) spiesAlive++;
            }
        if (spies > 0)
            lines.Add($"<color=#b04dff>SPIES</color>  {spiesAlive} of {spies} hidden among civilians - a dead spy gives intel");

        if (objectives != null && objectives.All.Count > 0)
        {
            lines.Add("");
            lines.Add("<b>Side objectives</b>");
            foreach (SideObjectives.Objective objective in objectives.All)
                lines.Add(live ? $"{SideObjectives.Mark(objective.status)} {objective.description}" : $"- {objective.description}");
        }
        return lines;
    }

    // Shortest prefix of the name that no other NPC shares (at least 2 letters)
    static string NameHint(EnemyController npc)
    {
        string name = npc.DisplayName;
        for (int length = 2; length < name.Length; length++)
        {
            string prefix = name.Substring(0, length);
            bool unique = true;
            foreach (EnemyController other in EnemyController.All)
                if (other != npc && other.DisplayName.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    unique = false;
            if (unique)
                return prefix;
        }
        return name;
    }

    void DrawBrief(float scale)
    {
        List<string> lines = BriefLines(false);
        float width = 820 * scale;
        float lineHeight = 32 * scale;
        float height = (150 + lines.Count * 32 + 70) * scale;
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), panelTexture);
        GUI.DrawTexture(panel, panelTexture);

        float x = panel.x + 40 * scale;
        float y = panel.y + 24 * scale;
        GUI.Label(new Rect(panel.x, y, width, 60 * scale), "MISSION BRIEF", bigStyle);
        y += 64 * scale;
        GUI.Label(new Rect(x, y, width - 80 * scale, 50 * scale), $"Mode: {rules.displayName}. Eliminate the target. Keep it quiet: wounded guards, found bodies and the alarm button bring the alarm.", briefStyle);
        y += 62 * scale;

        foreach (string line in lines)
        {
            GUI.Label(new Rect(x, y, width - 80 * scale, lineHeight), line, briefStyle);
            y += lineHeight;
        }

        bool blink = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
        GUI.color = blink ? Color.white : new Color(1f, 1f, 1f, 0.5f);
        GUI.Label(new Rect(panel.x, panel.yMax - 56 * scale, width, 40 * scale), "Press Enter / A to start      V / Y: intel during the mission", centerStyle);
        GUI.color = Color.white;
    }

    void DrawResults(float scale)
    {
        float width = 700 * scale;
        // Shrink the lines when there are many, so the panel fits on screen
        float lineHeight = Mathf.Min(34f, (Screen.height / scale * 0.92f - 300f) / Mathf.Max(1, result.breakdown.Count)) * scale;
        float height = 300 * scale + lineHeight * result.breakdown.Count;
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
            GUI.Label(new Rect(panel.x, y, width, lineHeight), line, centerStyle);
            y += lineHeight;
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
