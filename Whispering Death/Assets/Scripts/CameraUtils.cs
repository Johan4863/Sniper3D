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

            Camera switcherCamera = CameraSwitcher.Current;
            if (switcherCamera != null && switcherCamera.isActiveAndEnabled)
            {
                cachedCamera = switcherCamera;
                return cachedCamera;
            }

            // Otherwise the screen shows the enabled camera with the highest depth
            foreach (Camera camera in Camera.allCameras)
            {
                if (!camera.isActiveAndEnabled || camera.targetTexture != null)
                    continue;
                if (cachedCamera == null || camera.depth >= cachedCamera.depth)
                    cachedCamera = camera;
            }

            if (cachedCamera == null)
                cachedCamera = Camera.main;

            return cachedCamera;
        }
    }
}
