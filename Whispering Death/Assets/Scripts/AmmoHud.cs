using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Magazine + reserve ammo. Reloading is only possible after the last round of
/// the magazine has been fired. Shows one bullet icon per round in the magazine.
/// </summary>
public class AmmoHud : MonoBehaviour
{
    // Bullet icons shown in the HUD (one per round)
    public Image[] bulletImages;

    [Tooltip("Magazine size and reserve come from the active ModeRules.")]
    public bool ammoFromRules = true;

    public int maxAmmo = 10;        // magazine size
    public int currentAmmo = 0;     // rounds in the magazine
    public int reserveAmmo = 0;     // rounds left outside the magazine
    public float reloadTime = 1.5f;

    public bool IsReloading { get; private set; }
    public float ReloadProgress { get; private set; }

    public bool HasAmmo => currentAmmo > 0 && !IsReloading;
    public bool CanReload => currentAmmo == 0 && reserveAmmo > 0 && !IsReloading;
    public int TotalAmmo => currentAmmo + reserveAmmo;

    void Start()
    {
        if (ammoFromRules)
        {
            ModeRules rules = ModeRules.Active;
            maxAmmo = rules.magazineSize;
            reserveAmmo = rules.reserveAmmo;
            reloadTime = rules.reloadTime;
        }

        currentAmmo = maxAmmo;
        UpdateAmmoUI();
    }

    // Consumes one round. Returns false when the magazine is empty.
    public bool TryConsumeAmmo()
    {
        if (!HasAmmo)
            return false;

        currentAmmo--;
        UpdateAmmoUI();
        return true;
    }

    // Starts a reload. Only allowed once the magazine is empty.
    public bool TryStartReload()
    {
        if (!CanReload)
            return false;

        StartCoroutine(Reload());
        return true;
    }

    IEnumerator Reload()
    {
        IsReloading = true;
        ReloadProgress = 0f;

        float time = 0f;
        while (time < reloadTime)
        {
            time += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(time / reloadTime);
            yield return null;
        }

        int rounds = Mathf.Min(maxAmmo, reserveAmmo);
        reserveAmmo -= rounds;
        currentAmmo = rounds;
        IsReloading = false;
        ReloadProgress = 1f;
        UpdateAmmoUI();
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

    // Show one bullet icon per round in the magazine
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
