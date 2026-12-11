using UnityEngine;

/// <summary>
/// Hides the old world-space name plates. Names and roles are now drawn by the
/// IntelView (V / Y), which also covers NPCs spawned at runtime.
/// </summary>
public class ToggleNPCNamesVisibility : MonoBehaviour
{
    public GameObject[] npcNames; // NPC name labels

    void Start()
    {
        if (npcNames != null)
            foreach (GameObject npcName in npcNames)
                if (npcName != null)
                    npcName.SetActive(false);

        // Plates copied onto spawned civilians
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("NamePlate "))
                t.gameObject.SetActive(false);
    }
}
