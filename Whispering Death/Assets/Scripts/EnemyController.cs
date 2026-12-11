using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Health, role and reactions of an NPC (target, guard, civilian, spy).
/// Health comes from the active ModeRules.
/// </summary>
public class EnemyController : MonoBehaviour
{
    [Tooltip("Auto = derived from the tag (Target, Soldier = Guard, Civilian).")]
    public NpcRole role = NpcRole.Auto;
    [Tooltip("Name shown in the intel view. Empty = taken from a 'NamePlate ...' child, else the GameObject name.")]
    public string displayName = "";
    [Tooltip("Take health from the active ModeRules instead of the values below.")]
    public bool healthFromRules = true;

    public float health = 2f;
    public float maxHP = 2f;
    public float recordedHP;

    private bool isAlive = true;
    private SimpleAI ai;
    private CivilianAI civilianAI;

    public bool IsAlive => isAlive;
    public NpcRole Role { get; private set; }
    public bool KilledByHeadshot { get; private set; }

    // All active NPCs (used by aim assist, detection and the mission)
    private static readonly List<EnemyController> all = new List<EnemyController>();
    public static IReadOnlyList<EnemyController> All => all;

    // Body and head colliders of this NPC
    public Collider[] Colliders { get; private set; } = new Collider[0];

    public bool IsTargetRole => Role == NpcRole.Target || IsAdditionalTarget;

    /// Secondary target. Keeps the behaviour (and health) of its cover role.
    public bool IsAdditionalTarget { get; private set; }
    /// The role other characters (and the intel view) believe this NPC has.
    public NpcRole CoverRole => Role == NpcRole.Spy ? NpcRole.Civilian : Role;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    /// Turns this NPC into a spy (hidden among civilians).
    public void MakeSpy()
    {
        Role = NpcRole.Spy;
        if (healthFromRules)
        {
            maxHP = ModeRules.Active.HealthFor(Role);
            health = maxHP;
        }
    }

    /// Marks this NPC as an additional target.
    public void MakeAdditionalTarget()
    {
        IsAdditionalTarget = true;
    }

    private void Awake()
    {
        Colliders = GetComponentsInChildren<Collider>();
        ai = GetComponent<SimpleAI>();
        civilianAI = GetComponent<CivilianAI>();
        Role = role != NpcRole.Auto ? role : RoleFromTag();
        if (Role == NpcRole.AdditionalTarget)
        {
            // Legacy setup value: an additional target that behaves like a guard
            Role = NpcRole.Guard;
            IsAdditionalTarget = true;
        }

        if (string.IsNullOrEmpty(displayName))
            displayName = NameFromPlate();
    }

    string NameFromPlate()
    {
        const string prefix = "NamePlate ";
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith(prefix))
                return child.name.Substring(prefix.Length).Trim();
        }
        return "";
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
            all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    private void Start()
    {
        if (healthFromRules)
        {
            maxHP = ModeRules.Active.HealthFor(Role);
            health = maxHP;
        }
        recordedHP = health;
    }

    NpcRole RoleFromTag()
    {
        if (CompareTag("Target")) return NpcRole.Target;
        if (CompareTag("Civilian")) return NpcRole.Civilian;
        return NpcRole.Guard;
    }

    public void TakeDamage(float damage)
    {
        TakeDamage(damage, false);
    }

    public void TakeDamage(float damage, bool headshot)
    {
        if (!isAlive)
            return;

        health -= damage;
        recordedHP = health;

        if (health <= 0)
            Die(headshot);
        else
            OnWounded();
    }

    void OnWounded()
    {
        ModeRules rules = ModeRules.Active;
        GameEvents.RaiseNpcWounded(this);

        switch (Role)
        {
            case NpcRole.Guard:
                // Runs a new route faster and calls the alarm in after a delay
                if (ai != null)
                    ai.OnShot(rules.shotGuardSpeedMultiplier);
                AlarmManager.RequestAlarm(this, rules.shotGuardAlarmDelay, $"{DisplayName} was shot and called it in");
                break;

            case NpcRole.Target:
                if (ai != null)
                    ai.Flee();
                AlarmManager.RequestAlarm(this, rules.shotGuardAlarmDelay, $"{DisplayName} was shot and called for help");
                break;

            default:
                Panic();
                break;
        }
    }

    /// Called by FieldOfView when this NPC sees a dead body.
    public void OnBodySpotted(EnemyController body)
    {
        if (!isAlive)
            return;

        ModeRules rules = ModeRules.Active;
        switch (Role)
        {
            case NpcRole.Guard:
                // Stays in place and calls reinforcements
                if (ai != null)
                    ai.Freeze();
                AlarmManager.RequestAlarm(this, rules.bodyFoundAlarmDelay, $"{DisplayName} found a body");
                break;

            case NpcRole.Target:
                if (ai != null)
                    ai.Flee();
                AlarmManager.RequestAlarm(this, rules.bodyFoundAlarmDelay, $"{DisplayName} found a body");
                break;

            default:
                Panic();
                break;
        }
    }

    /// Civilians and spies run to the alarm button.
    public void Panic()
    {
        if (isAlive && civilianAI != null)
            civilianAI.Panic();
    }

    void Die(bool headshot)
    {
        isAlive = false;
        KilledByHeadshot = headshot;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        // Make the enemy fall backward when shot
        const float fallForce = 0.3f;
        rb.AddForce(-transform.forward * fallForce, ForceMode.Impulse);

        // Mark as dead (used by AI and detection)
        gameObject.tag = "DeadEnemy";
        if (ai != null)
            ai.Kill();

        GameEvents.RaiseNpcKilled(this, headshot);
    }
}
