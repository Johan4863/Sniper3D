using UnityEngine;

public class CameraSwitcher : MonoBehaviour
{
    public Camera[] cameras;
    // The first entry selects the camera the game starts with (defaults to 0)
    public int[] startingCameraIndexes;

    private int currentCameraIndex = 0;

    void Start()
    {
        if (cameras == null || cameras.Length == 0)
            return;

        int startIndex = 0;
        if (startingCameraIndexes != null && startingCameraIndexes.Length > 0)
            startIndex = Mathf.Clamp(startingCameraIndexes[0], 0, cameras.Length - 1);

        SwitchCamera(startIndex);
    }

    void Update()
    {
        if (cameras == null || cameras.Length == 0)
            return;

        // A / D (or LB / RB) cycle through cameras
        if (GameInput.PreviousCameraPressed)
            SwitchCamera((currentCameraIndex - 1 + cameras.Length) % cameras.Length);
        else if (GameInput.NextCameraPressed)
            SwitchCamera((currentCameraIndex + 1) % cameras.Length);
    }

    // Enables the selected camera and disables all others
    void SwitchCamera(int cameraIndex)
    {
        currentCameraIndex = cameraIndex;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
                cameras[i].gameObject.SetActive(i == cameraIndex);
        }
    }
}
