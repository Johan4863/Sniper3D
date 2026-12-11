using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelSettings : MonoBehaviour
{
    void Update()
    {
        // Restart the current level with F5 (or Back on a gamepad)
        if (GameInput.RestartPressed)
        {
            // Load by name so it also works when the scene is not in Build Settings
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
