using System;
using UnityEngine;

/// <summary>
/// Global gameplay events. Score, objectives, HUD and random events listen here
/// instead of being called directly by gameplay code.
/// </summary>
public static class GameEvents
{
    /// A shot was fired. Argument: true if it hit an NPC.
    public static event Action<bool> ShotFired;
    /// An NPC was hit but survived.
    public static event Action<EnemyController> NpcWounded;
    /// An NPC died. Arguments: the NPC, headshot.
    public static event Action<EnemyController, bool> NpcKilled;
    /// A body fell somewhere nobody will find it (off the table).
    public static event Action<EnemyController> BodyHidden;
    /// Someone found a body. Arguments: finder (NPC or camera), body.
    public static event Action<Component, EnemyController> BodyFound;
    /// Someone started raising the alarm. Arguments: reason, delay in seconds.
    public static event Action<string, float> AlarmPending;
    /// The alarm went off. Argument: reason.
    public static event Action<string> AlarmRaised;
    /// The mission ended.
    public static event Action<MissionResult> MissionEnded;

    public static void RaiseShotFired(bool hitNpc) => ShotFired?.Invoke(hitNpc);
    public static void RaiseNpcWounded(EnemyController npc) => NpcWounded?.Invoke(npc);
    public static void RaiseNpcKilled(EnemyController npc, bool headshot) => NpcKilled?.Invoke(npc, headshot);
    public static void RaiseBodyHidden(EnemyController npc) => BodyHidden?.Invoke(npc);
    public static void RaiseBodyFound(Component finder, EnemyController body) => BodyFound?.Invoke(finder, body);
    public static void RaiseAlarmPending(string reason, float delay) => AlarmPending?.Invoke(reason, delay);
    public static void RaiseAlarmRaised(string reason) => AlarmRaised?.Invoke(reason);
    public static void RaiseMissionEnded(MissionResult result) => MissionEnded?.Invoke(result);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        ShotFired = null;
        NpcWounded = null;
        NpcKilled = null;
        BodyFound = null;
        BodyHidden = null;
        AlarmPending = null;
        AlarmRaised = null;
        MissionEnded = null;
    }
}
