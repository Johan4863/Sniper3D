using UnityEngine;

public class ToggleNPCNamesVisibility : MonoBehaviour
{
    public GameObject[] npcNames; // NPC name labels

    private bool namesVisible = false;

    void Start()
    {
        SetNPCNamesVisibility(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.V))
            SetNPCNamesVisibility(!namesVisible);
    }

    void SetNPCNamesVisibility(bool isVisible)
    {
        namesVisible = isVisible;

        if (npcNames == null)
            return;

        foreach (GameObject npcName in npcNames)
        {
            if (npcName != null)
                npcName.SetActive(isVisible);
        }
    }
}
