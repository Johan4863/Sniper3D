using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-level mission setup, run by the MissionManager when the level starts:
/// spawns extra civilians (copies of an existing one), then picks the spies and the
/// additional targets at random, so every run plays a little differently.
/// Levels without this component still get spies and additional targets picked
/// from the NPCs already placed.
/// </summary>
public class MissionSetup : MonoBehaviour
{
    [Tooltip("Extra civilians are copies of this one. Empty = the first civilian in the level.")]
    public EnemyController civilianTemplate;
    [Tooltip("World positions of extra civilians (y is taken from the template).")]
    public Vector3[] extraCivilianSpots = new Vector3[0];
    [Tooltip("Names given to spawned civilians.")]
    public string[] namePool =
    {
        "Mira Holt", "Pavel Ruzek", "Ines Calder", "Otto Brandt",
        "Lena Voss", "Teodor Malin", "Greta Lund", "Abel Sorin",
    };
    [Tooltip("0 = different every run.")]
    public int randomSeed = 0;

    /// Applies the setup of this level, or the defaults when the level has none.
    public static void Apply(ModeRules rules)
    {
        MissionSetup setup = FindFirstObjectByType<MissionSetup>();
        if (setup != null)
            setup.Run(rules);
        else
            PickRoles(rules, new System.Random());
    }

    void Run(ModeRules rules)
    {
        var random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        SpawnCivilians(random);
        PickRoles(rules, random);
    }

    void SpawnCivilians(System.Random random)
    {
        EnemyController template = civilianTemplate;
        if (template == null)
        {
            foreach (EnemyController npc in EnemyController.All)
                if (npc.Role == NpcRole.Civilian)
                {
                    template = npc;
                    break;
                }
        }
        if (template == null || extraCivilianSpots == null)
            return;

        var names = new List<string>(namePool);
        foreach (EnemyController npc in EnemyController.All)
            names.Remove(npc.DisplayName);

        for (int i = 0; i < extraCivilianSpots.Length; i++)
        {
            Vector3 position = extraCivilianSpots[i];
            position.y = template.transform.position.y;
            Quaternion rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);

            EnemyController copy = Instantiate(template, position, rotation, template.transform.parent);
            string displayName = names.Count > 0 ? names[random.Next(names.Count)] : $"Civilian {i + 2}";
            names.Remove(displayName);
            copy.displayName = displayName;
            copy.name = $"Civilian ({displayName})";
        }
    }

    // Spies come from the civilians (at least one real civilian stays), additional
    // targets from the remaining guards and civilians.
    static void PickRoles(ModeRules rules, System.Random random)
    {
        var civilians = new List<EnemyController>();
        var others = new List<EnemyController>();
        foreach (EnemyController npc in EnemyController.All)
        {
            if (npc.Role == NpcRole.Civilian) civilians.Add(npc);
            else if (npc.Role == NpcRole.Guard && !npc.IsAdditionalTarget) others.Add(npc);
        }

        int spies = Mathf.Min(rules.spyCount, civilians.Count - 1);
        for (int i = 0; i < spies; i++)
        {
            int index = random.Next(civilians.Count);
            civilians[index].MakeSpy();
            civilians.RemoveAt(index);
        }

        // Keep at least one ordinary civilian so "don't kill civilians" stays meaningful
        if (civilians.Count > 0)
            civilians.RemoveAt(random.Next(civilians.Count));
        others.AddRange(civilians);

        int additional = Mathf.Min(rules.additionalTargetCount, others.Count);
        for (int i = 0; i < additional; i++)
        {
            int index = random.Next(others.Count);
            others[index].MakeAdditionalTarget();
            others.RemoveAt(index);
        }
    }

    void OnDrawGizmos()
    {
        if (extraCivilianSpots == null)
            return;
        Gizmos.color = new Color(0.25f, 0.5f, 1f, 0.8f);
        foreach (Vector3 spot in extraCivilianSpots)
            Gizmos.DrawWireSphere(spot, 0.06f);
    }
}
