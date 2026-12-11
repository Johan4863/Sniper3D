using UnityEngine;

public class LaserController : MonoBehaviour
{
    public LineRenderer lineRenderer; // Laser sight line
    public float maxDistance = 1000f; // Maximum distance the laser can travel
    public float laserOffset = 0.5f; // Vertical offset for the start of the laser line
    public float ballSize = 0.1f; // Size of the aim marker on a body
    public float ballHeadSize = 0.1f; // Size of the aim marker on a head
    public Color ballColor = Color.red; // Color of the aim marker
    public float forceMagnitude = 1f; // Reserved for knockback tuning

    public AudioClip shootingSound;
    public float shootingCooldown = 1.0f; // Cooldown between shots

    public AmmoHud ammoHud;

    private const string LaserLayerName = "LaserLayer";

    private Camera playerCamera;
    private GameObject ballObject; // Aim marker, created once and reused
    private Renderer ballRenderer;
    private float lastShootTime;
    private AudioSource audioSource;
    private int laserLayer = -1;

    void Start()
    {
        laserLayer = LayerMask.NameToLayer(LaserLayerName);
        if (laserLayer >= 0)
            lineRenderer.gameObject.layer = laserLayer;
        else
            Debug.LogWarning($"Layer '{LaserLayerName}' is missing. The laser will be visible to all cameras.");

        audioSource = GetComponent<AudioSource>();
        lastShootTime = -shootingCooldown; // Allow shooting immediately
    }

    void Update()
    {
        Camera activeCamera = CameraUtils.ActiveCamera;
        if (activeCamera == null)
            return;

        playerCamera = activeCamera;
        // Cheap, and robust against anything else touching camera culling masks
        UpdateLaserVisibility();

        bool hasHit = CastLaserRay(out RaycastHit hit);

        if (!MissionManager.IsPlaying)
            return;

        if (GameInput.ReloadPressed && ammoHud != null)
            ammoHud.TryStartReload();

        if (GameInput.FirePressed && CanShoot())
            Shoot(hasHit, hit);
    }

    bool CanShoot()
    {
        return ammoHud != null
            && ammoHud.HasAmmo
            && Time.time >= lastShootTime + shootingCooldown;
    }

    // Updates the laser line and aim marker. Returns true if something was hit.
    bool CastLaserRay(out RaycastHit hit)
    {
        Ray ray = playerCamera.ScreenPointToRay(GameInput.AimScreenPosition);
        Vector3 laserStartPosition = playerCamera.transform.position - playerCamera.transform.up * laserOffset;
        lineRenderer.SetPosition(0, laserStartPosition);

        if (Physics.Raycast(ray, out hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            lineRenderer.SetPosition(1, hit.point);

            if (IsBody(hit.collider))
                ShowBall(hit.collider.transform.position, ballSize);
            else if (IsHead(hit.collider))
                ShowBall(hit.collider.transform.position, ballHeadSize);
            else
                HideBall();

            return true;
        }

        lineRenderer.SetPosition(1, ray.origin + ray.direction * maxDistance);
        HideBall();
        return false;
    }

    void Shoot(bool hasHit, RaycastHit hit)
    {
        if (!ammoHud.TryConsumeAmmo())
            return;

        lastShootTime = Time.time;

        if (audioSource != null && shootingSound != null)
            audioSource.PlayOneShot(shootingSound);

        Collider hitCollider = hasHit ? hit.collider : null;

        // Colliders for heads may be child objects, so look up the hierarchy
        EnemyController enemy = hitCollider != null ? hitCollider.GetComponentInParent<EnemyController>() : null;

        // Bullet magnetism: a narrow miss is redirected to the nearest visible target
        if (enemy == null || !enemy.IsAlive)
        {
            float radius = Screen.height * (GameInput.UsingGamepad ? AimAssist.GamepadBulletRadius : AimAssist.MouseBulletRadius);
            if (AimAssist.TryFindTarget(playerCamera, GameInput.AimScreenPosition, radius, out AimAssist.Target target))
            {
                hitCollider = target.collider;
                enemy = target.enemy;
            }
        }

        bool hitNpc = enemy != null && enemy.IsAlive;
        GameEvents.RaiseShotFired(hitNpc);
        if (!hitNpc)
            return;

        ModeRules rules = ModeRules.Active;
        bool headshot = IsHead(hitCollider);
        enemy.TakeDamage(headshot ? rules.headDamage : rules.bodyDamage, headshot);
    }

    static bool IsBody(Collider collider)
    {
        return collider.CompareTag("Soldier") || collider.CompareTag("Target") || collider.CompareTag("Civilian");
    }

    static bool IsHead(Collider collider)
    {
        return collider.CompareTag("SoldierHead") || collider.CompareTag("CivilianHead") || collider.CompareTag("TargetHead");
    }

    void ShowBall(Vector3 position, float size)
    {
        if (ballObject == null)
        {
            ballObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballObject.name = "AimMarker";
            // The marker must never block the laser ray
            Destroy(ballObject.GetComponent<Collider>());
            ballRenderer = ballObject.GetComponent<Renderer>();
            ballRenderer.material.color = ballColor;
            if (laserLayer >= 0)
                ballObject.layer = laserLayer;
        }

        ballObject.SetActive(true);
        ballObject.transform.position = position;
        ballObject.transform.localScale = Vector3.one * size;
    }

    void HideBall()
    {
        if (ballObject != null)
            ballObject.SetActive(false);
    }

    // The laser is only visible to the camera the player is currently using
    void UpdateLaserVisibility()
    {
        if (laserLayer < 0)
            return;

        int laserMask = 1 << laserLayer;
        foreach (Camera camera in Camera.allCameras)
        {
            if (camera == playerCamera)
                camera.cullingMask |= laserMask;
            else
                camera.cullingMask &= ~laserMask;
        }
    }

    void OnDestroy()
    {
        if (ballObject != null)
            Destroy(ballObject);
    }
}
