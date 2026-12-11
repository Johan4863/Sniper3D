using UnityEngine;
using UnityEngine.SceneManagement;
using Cinemachine;

/// <summary>
/// Menu intro: on Start (Space / A / Start) the camera moves to the table,
/// then the level is loaded.
/// </summary>
public class SwitchCamera : MonoBehaviour
{
    public CinemachineVirtualCamera visualCamera;
    public float switchDelay = 2f;
    [Tooltip("Scene loaded after the intro. Leave empty to stay in the menu.")]
    public string levelScene = "sample";
    public float loadDelay = 4f;

    bool switched = false;

    void Update()
    {
        if (!switched && GameInput.StartPressed)
        {
            switched = true;
            Invoke(nameof(SwitchToVisualCamera), switchDelay);
            if (!string.IsNullOrEmpty(levelScene))
                Invoke(nameof(LoadLevel), loadDelay);
        }
    }

    void SwitchToVisualCamera()
    {
        if (visualCamera != null)
        {
            if (Camera.main != null)
                Camera.main.enabled = false;
            visualCamera.enabled = true;
        }
    }

    void LoadLevel()
    {
        SceneManager.LoadScene(levelScene);
    }
}
