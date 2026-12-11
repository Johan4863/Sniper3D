using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks the side objectives of a mission from the GameEvents bus.
/// Each objective is Pending while it can still go either way, then Done or Failed.
/// Owned by the MissionManager; evaluated for good when the mission ends.
/// </summary>
public class SideObjectives
{
    public enum Status { Pending, Done, Failed }

    public class Objective
    {
        public SideObjectiveType type;
        public string description;
        public Status status;
    }

    private readonly ModeRules rules;
    private readonly List<Objective> objectives = new List<Objective>();

    private int civiliansKilled;
    private int nonTargetKills;
    private bool detected;
    private bool spyKilled;
    private bool targetKilledBeforeGuards;
    private float targetKillTime = -1f;

    public IReadOnlyList<Objective> All => objectives;

    public SideObjectives(ModeRules rules)
    {
        this.rules = rules;
        if (rules.sideObjectives == null)
            return;

        foreach (SideObjectiveType type in rules.sideObjectives)
        {
            if (type == SideObjectiveType.SpyWithoutCivilians && !AnySpy())
                continue; // impossible in this level
            objectives.Add(new Objective { type = type, description = Describe(type), status = Status.Pending });
        }
    }

    public void Subscribe()
    {
        GameEvents.NpcKilled += OnNpcKilled;
        GameEvents.AlarmPending += OnAlarmPending;
        GameEvents.AlarmRaised += OnAlarmRaised;
    }

    public void Unsubscribe()
    {
        GameEvents.NpcKilled -= OnNpcKilled;
        GameEvents.AlarmPending -= OnAlarmPending;
        GameEvents.AlarmRaised -= OnAlarmRaised;
    }

    string Describe(SideObjectiveType type)
    {
        switch (type)
        {
            case SideObjectiveType.NoCivilianKills: return "Don't kill any civilians";
            case SideObjectiveType.UnderTime: return $"Finish in under {Mathf.RoundToInt(rules.objectiveTime)} s";
            case SideObjectiveType.OnlyTheTarget: return "Kill only the target";
            case SideObjectiveType.EveryoneButCiviliansUndetected: return "Kill everyone but civilians, undetected";
            case SideObjectiveType.TargetAfterAllGuards: return "Kill the target after all guards";
            case SideObjectiveType.SpyWithoutCivilians: return "Kill the spy without killing civilians";
            default: return type.ToString();
        }
    }

    static bool AnySpy()
    {
        foreach (EnemyController npc in EnemyController.All)
            if (npc.Role == NpcRole.Spy)
                return true;
        return false;
    }

    static bool AnyAlive(System.Func<EnemyController, bool> predicate)
    {
        foreach (EnemyController npc in EnemyController.All)
            if (npc.IsAlive && predicate(npc))
                return true;
        return false;
    }

    // ---- Events ----

    void OnNpcKilled(EnemyController npc, bool headshot)
    {
        if (npc.Role == NpcRole.Civilian && !npc.IsAdditionalTarget)
            civiliansKilled++;
        if (npc.Role != NpcRole.Target)
            nonTargetKills++;
        if (npc.Role == NpcRole.Spy)
            spyKilled = true;

        if (npc.Role == NpcRole.Target && targetKillTime < 0f)
        {
            targetKillTime = Time.time;
            targetKilledBeforeGuards = AnyAlive(n => n.Role == NpcRole.Guard);
        }
        Refresh(false, 0f);
    }

    void OnAlarmPending(string reason, float delay)
    {
        detected = true;
        Refresh(false, 0f);
    }

    void OnAlarmRaised(string reason)
    {
        detected = true;
        Refresh(false, 0f);
    }

    // ---- Evaluation ----

    /// Updates the live status. With missionOver, every pending objective is decided.
    public void Refresh(bool missionOver, float missionTime)
    {
        foreach (Objective objective in objectives)
        {
            if (objective.status != Status.Pending && !missionOver)
                continue;
            objective.status = Evaluate(objective.type, missionOver, missionTime);
        }
    }

    Status Evaluate(SideObjectiveType type, bool over, float time)
    {
        switch (type)
        {
            case SideObjectiveType.NoCivilianKills:
                if (civiliansKilled > 0) return Status.Failed;
                return over ? Status.Done : Status.Pending;

            case SideObjectiveType.UnderTime:
                if (over) return time <= rules.objectiveTime ? Status.Done : Status.Failed;
                return Status.Pending;

            case SideObjectiveType.OnlyTheTarget:
                if (nonTargetKills > 0) return Status.Failed;
                return over ? Status.Done : Status.Pending;

            case SideObjectiveType.EveryoneButCiviliansUndetected:
                if (detected) return Status.Failed;
                if (!over) return Status.Pending;
                return AnyAlive(n => n.Role != NpcRole.Civilian || n.IsAdditionalTarget) ? Status.Failed : Status.Done;

            case SideObjectiveType.TargetAfterAllGuards:
                if (targetKillTime >= 0f) return targetKilledBeforeGuards ? Status.Failed : Status.Done;
                return over ? Status.Failed : Status.Pending;

            case SideObjectiveType.SpyWithoutCivilians:
                if (civiliansKilled > 0) return Status.Failed;
                if (over) return spyKilled ? Status.Done : Status.Failed;
                return Status.Pending;

            default:
                return Status.Pending;
        }
    }

    public int CountDone()
    {
        int count = 0;
        foreach (Objective objective in objectives)
            if (objective.status == Status.Done)
                count++;
        return count;
    }

    public static string Mark(Status status)
    {
        switch (status)
        {
            case Status.Done: return "<color=#6f6>[x]</color>";
            case Status.Failed: return "<color=#f66>[-]</color>";
            default: return "<color=#aaa>[ ]</color>";
        }
    }
}
