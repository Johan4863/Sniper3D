using UnityEngine;

/// <summary>
/// Player options, saved in PlayerPrefs and applied when the game starts.
/// </summary>
public static class GameSettings
{
    const string AimAssistKey = "settings.aimAssist";
    const string VolumeKey = "settings.volume";
    const string FullscreenKey = "settings.fullscreen";

    public static bool AimAssist
    {
        get => PlayerPrefs.GetInt(AimAssistKey, 1) == 1;
        set { PlayerPrefs.SetInt(AimAssistKey, value ? 1 : 0); Apply(); }
    }

    /// Master volume, 0..1.
    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); Apply(); }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0); Screen.fullScreen = value; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        global::AimAssist.Enabled = AimAssist;
        AudioListener.volume = Volume;
    }

    // ---- Best scores ----

    public static int BestScore(string scene) => PlayerPrefs.GetInt("best." + scene, 0);

    /// Saves the score if it beats the best. Returns true for a new best.
    public static bool SubmitScore(string scene, int score)
    {
        if (score <= BestScore(scene))
            return false;
        PlayerPrefs.SetInt("best." + scene, score);
        PlayerPrefs.Save();
        return true;
    }
}
