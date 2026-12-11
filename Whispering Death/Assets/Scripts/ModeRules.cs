using UnityEngine;

/// <summary>
/// All tunable rules of a game mode. Modes (Basic, SA Extreme, Night Hunt...) are
/// different assets of this type instead of separate code paths.
/// The active rules are loaded from Resources/Modes/Basic unless set explicitly.
/// </summary>
[CreateAssetMenu(menuName = "Sniper3D/Mode Rules", fileName = "ModeRules")]
public class ModeRules : ScriptableObject
{
    public string displayName = "Basic";

    [Header("NPC health")]
    public float targetHP = 1f;
    public float guardHP = 5f;
    public float civilianHP = 1f;
    public float spyHP = 1f;
    public float additionalTargetHP = 1f;

    [Header("Damage")]
    public float bodyDamage = 1f;
    public float headDamage = 3f;

    [Header("Guards")]
    [Tooltip("Speed multiplier for a guard that has been shot.")]
    public float shotGuardSpeedMultiplier = 1.8f;
    [Tooltip("Seconds until a shot (but living) guard raises the alarm.")]
    public float shotGuardAlarmDelay = 3f;
    [Tooltip("Seconds until an NPC that found a body raises the alarm.")]
    public float bodyFoundAlarmDelay = 3f;
    [Tooltip("Seconds until a security camera that sees a body raises the alarm.")]
    public float cameraAlarmDelay = 1f;

    [Header("Civilians")]
    [Tooltip("Civilians closer than this to a shot NPC panic and run to the alarm button.")]
    public float civilianPanicRadius = 0.6f;
    public bool civilianRaisesAlarmAtButton = true;

    [Header("Alarm")]
    [Tooltip("If true, the alarm immediately fails the mission.")]
    public bool alarmFailsMission = false;
    [Tooltip("After the alarm, the target escapes (mission failed) after this many seconds.")]
    public float targetEscapeTime = 10f;

    [Header("Ammo")]
    public int magazineSize = 6;
    public int reserveAmmo = 6;
    public float reloadTime = 1.5f;

    [Header("Time")]
    [Tooltip("0 = no time limit.")]
    public float timeLimit = 0f;

    [Header("Score")]
    public int targetPoints = 1000;
    public int guardPoints = 100;
    public int headshotBonus = 50;
    public int silentBonus = 500;
    public int timeBonusMax = 300;
    [Tooltip("Time bonus drops to zero over this many seconds.")]
    public float timeBonusWindow = 180f;
    [Tooltip("Each civilian kill multiplies the final score by (1 - penalty).")]
    [Range(0f, 1f)] public float civilianPenalty = 0.2f;

    public float HealthFor(NpcRole role)
    {
        switch (role)
        {
            case NpcRole.Target: return targetHP;
            case NpcRole.Guard: return guardHP;
            case NpcRole.Civilian: return civilianHP;
            case NpcRole.Spy: return spyHP;
            case NpcRole.AdditionalTarget: return additionalTargetHP;
            default: return guardHP;
        }
    }

    private static ModeRules active;

    /// The rules of the mode being played.
    public static ModeRules Active
    {
        get
        {
            if (active == null)
            {
                active = Resources.Load<ModeRules>("Modes/Basic");
                if (active == null)
                    active = CreateInstance<ModeRules>();
            }
            return active;
        }
        set => active = value;
    }
}
