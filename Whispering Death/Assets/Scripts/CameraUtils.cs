using UnityEngine;

/// <summary>
/// Shared helper for finding the camera the player is currently looking through.
/// The game switches between several cameras, so Camera.main is not reliable.
/// The result is cached once per frame to avoid repeated allocations.
/// </summary>
public static class CameraUtils
{
    private static Camera cachedCamera;
    private static int cachedFrame = -1;

    public static Camera ActiveCamera
    {
        get
        {
            if (cachedFrame == Time.frameCount && cachedCamera != null && cachedCamera.isActiveAndEnabled)
                return cachedCamera;

            cachedFrame = Time.frameCount;
            cachedCamera = null;

            foreach (Camera camera in Camera.allCameras)
            {
                if (camera.isActiveAndEnabled)
                {
                    cachedCamera = camera;
                    break;
                }
            }

            if (cachedCamera == null)
                cachedCamera = Camera.main;

            return cachedCamera;
        }
    }
}
