using UnityEngine;

public class NPCNameFacingCamera : MonoBehaviour
{
    void LateUpdate()
    {
        // Use the camera the player is looking through, not just Camera.main
        Camera activeCamera = CameraUtils.ActiveCamera;
        if (activeCamera == null)
            return;

        Quaternion camRotation = activeCamera.transform.rotation;
        transform.LookAt(transform.position + camRotation * Vector3.forward, camRotation * Vector3.up);
    }
}
