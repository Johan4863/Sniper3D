using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The alarm. NPCs and cameras request it with a delay (e.g. a shot guard calls it in
/// after 3 s). If the caller dies before the delay runs out, the request is cancelled.
/// Ticked by MissionManager.
/// </summary>
public static class AlarmManager
{
    private class Request
    {
        public Object caller;
        public EnemyController callerNpc;
        public float remaining;
        public string reason;
    }

    private static readonly List<Request> pending = new List<Request>();

    public static bool IsRaised { get; private set; }
    public static string RaisedReason { get; private set; }

    public static bool HasPending => pending.Count > 0;

    /// Seconds until the earliest pending request goes off, or -1 if none.
    public static float NextPendingTime
    {
        get
        {
            float best = -1f;
            foreach (Request r in pending)
                if (best < 0f || r.remaining < best)
                    best = r.remaining;
            return best;
        }
    }

    /// Reason of the earliest pending request.
    public static string NextPendingReason
    {
        get
        {
            Request best = null;
            foreach (Request r in pending)
                if (best == null || r.remaining < best.remaining)
                    best = r;
            return best?.reason;
        }
    }

    /// Ask for the alarm. delay 0 raises it immediately.
    public static void RequestAlarm(Component caller, float delay, string reason)
    {
        if (IsRaised)
            return;

        if (delay <= 0f)
        {
            Raise(reason);
            return;
        }

        foreach (Request r in pending)
        {
            if (r.caller == caller)
                return; // already calling it in
        }

        pending.Add(new Request
        {
            caller = caller,
            callerNpc = caller != null ? caller.GetComponentInParent<EnemyController>() : null,
            remaining = delay,
            reason = reason,
        });
        GameEvents.RaiseAlarmPending(reason, delay);
    }

    public static void Tick(float deltaTime)
    {
        if (IsRaised)
            return;

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Request r = pending[i];

            // Silenced: the caller was killed or removed before finishing the call
            if (r.caller == null || (r.callerNpc != null && !r.callerNpc.IsAlive))
            {
                pending.RemoveAt(i);
                continue;
            }

            r.remaining -= deltaTime;
            if (r.remaining <= 0f)
            {
                Raise(r.reason);
                return;
            }
        }
    }

    public static void Raise(string reason)
    {
        if (IsRaised)
            return;

        IsRaised = true;
        RaisedReason = reason;
        pending.Clear();
        GameEvents.RaiseAlarmRaised(reason);
    }

    static void ResetState()
    {
        pending.Clear();
        IsRaised = false;
        RaisedReason = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        ResetState();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ResetState();
}
