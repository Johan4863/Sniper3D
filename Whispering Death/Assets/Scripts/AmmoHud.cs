using UnityEngine;
using UnityEngine.UI;

public class AmmoHud : MonoBehaviour
{
    // Bullet icons shown in the HUD (one per round)
    public Image[] bulletImages;

    public int maxAmmo = 10;
    public int currentAmmo = 0;

    public bool HasAmmo => currentAmmo > 0;

    void Start()
    {
        currentAmmo = maxAmmo;
        UpdateAmmoUI();
    }

    // Consumes one round. Returns false when the magazine is empty.
    public bool TryConsumeAmmo()
    {
        if (currentAmmo <= 0)
            return false;

        currentAmmo--;
        UpdateAmmoUI();
        return true;
    }

    // Kept for backwards compatibility with older callers.
    public void SetAmmo()
    {
        TryConsumeAmmo();
    }

    public int GetCurrentAmmo()
    {
        return currentAmmo;
    }

    // Show one bullet icon per remaining round
    void UpdateAmmoUI()
    {
        if (bulletImages == null)
            return;

        for (int i = 0; i < bulletImages.Length; i++)
        {
            if (bulletImages[i] != null)
                bulletImages[i].enabled = i < currentAmmo;
        }
    }
}
