using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelSettings : MonoBehaviour
{
    void Update()
    {
        // Restart the current level with R
        if (Input.GetKeyDown(KeyCode.R))
        {
            // Load by name so it also works when the scene is not in Build Settings
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
