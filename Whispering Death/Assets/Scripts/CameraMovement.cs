using UnityEngine;
using Cinemachine;

// Cycles between Cinemachine virtual cameras with A / D.
// Alternative to CameraSwitcher for scenes that use Cinemachine.
public class CameraMovement : MonoBehaviour
{
    public Camera mainCamera;
    public CinemachineVirtualCamera[] virtualCameras;

    private int currentCameraIndex = 0;

    void Start()
    {
        if (virtualCameras == null)
            return;

        // Only the first virtual camera starts active
        for (int i = 0; i < virtualCameras.Length; i++)
            virtualCameras[i].gameObject.SetActive(i == 0);
    }

    void Update()
    {
        if (virtualCameras == null || virtualCameras.Length == 0)
            return;

        if (GameInput.PreviousCameraPressed)
            Switch((currentCameraIndex - 1 + virtualCameras.Length) % virtualCameras.Length);
        else if (GameInput.NextCameraPressed)
            Switch((currentCameraIndex + 1) % virtualCameras.Length);
    }

    void Switch(int newIndex)
    {
        virtualCameras[currentCameraIndex].gameObject.SetActive(false);
        currentCameraIndex = newIndex;
        virtualCameras[currentCameraIndex].gameObject.SetActive(true);
    }
}
