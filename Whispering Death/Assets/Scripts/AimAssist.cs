using UnityEngine;

/// <summary>
/// Screen-space aim assist.
///
/// Gamepad (applied to the virtual crosshair in GameInput):
///   - Friction:   the crosshair slows down over a target
///   - Magnetism:  while the stick moves, the crosshair is gently pulled towards a target
///   - Tracking:   when the crosshair is on a target, it follows the target's on-screen
///                 movement (NPC walking or the camera walking around the table)
/// Mouse and gamepad:
///   - Bullet magnetism: a shot that narrowly misses is redirected to the nearest target
///
/// Only living, visible soldiers and targets are assisted. Civilians are ignored by
/// default so the assist never helps you shoot them by accident.
/// Radii are fractions of the screen height so the feel is the same at any resolution.
/// </summary>
public static class AimAssist
{
    public static bool Enabled = true;
    public static bool AssistCivilians = false;

    // Gamepad
    public static float GamepadRadius = 0.07f;      // area where friction/magnetism act
    public static float GamepadSlowdown = 0.4f;     // speed multiplier at the target center
    public static float GamepadMagnetism = 0.45f;   // pull strength while the stick moves
    public static float TrackingRadius = 0.04f;     // crosshair must be this close to follow a target
    public static float TrackingStrength = 0.9f;    // share of the target's screen motion followed

    // Bullet magnetism
    public static float MouseBulletRadius = 0.012f;
    public static float GamepadBulletRadius = 0.03f;

    public struct Target
    {
        public EnemyController enemy;
        public Collider collider;
        public Vector2 screenPosition;
        public float screenDistance;
    }

    /// Finds the closest visible, assistable target point (body or head) to a screen position.
    public static bool TryFindTarget(Camera camera, Vector2 screenPosition, float radiusPixels, out Target best)
    {
        best = default;
        if (!Enabled || camera == null)
            return false;

        float bestDistance = radiusPixels;
        bool found = false;

        foreach (EnemyController enemy in EnemyController.All)
        {
            if (!IsAssistable(enemy))
                continue;

            foreach (Collider collider in enemy.Colliders)
            {
                if (collider == null || !collider.enabled)
                    continue;

                Vector3 point = camera.WorldToScreenPoint(collider.bounds.center);
                if (point.z <= 0f)
                    continue; // behind the camera

                float distance = Vector2.Distance(screenPosition, point);
                if (distance > bestDistance)
                    continue;

                if (!IsVisible(camera, collider, enemy))
                    continue;

                bestDistance = distance;
                best = new Target
                {
                    enemy = enemy,
                    collider = collider,
                    screenPosition = point,
                    screenDistance = distance,
                };
                found = true;
            }
        }

        return found;
    }

    public static bool IsAssistable(EnemyController enemy)
    {
        if (enemy == null || !enemy.IsAlive || !enemy.isActiveAndEnabled)
            return false;

        return AssistCivilians || !enemy.CompareTag("Civilian");
    }

    /// Screen position of a collider's center, or false if it is behind the camera.
    public static bool TryGetScreenPosition(Camera camera, Collider collider, out Vector2 screenPosition)
    {
        screenPosition = default;
        if (camera == null || collider == null)
            return false;

        Vector3 point = camera.WorldToScreenPoint(collider.bounds.center);
        if (point.z <= 0f)
            return false;

        screenPosition = point;
        return true;
    }

    // True if nothing else blocks the line of sight from the camera to the collider
    static bool IsVisible(Camera camera, Collider collider, EnemyController enemy)
    {
        Vector3 origin = camera.transform.position;
        Vector3 toTarget = collider.bounds.center - origin;

        if (Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, toTarget.magnitude + 0.05f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<EnemyController>() == enemy;
        }

        return true;
    }
}
