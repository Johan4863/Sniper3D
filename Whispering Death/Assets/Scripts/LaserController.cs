using UnityEngine;

public class LaserController : MonoBehaviour
{
    [Header("Beam")]
    public LineRenderer lineRenderer; // Laser sight line
    public Color laserColor = new Color(1f, 0.08f, 0.05f, 1f);
    [Tooltip("Where the beam starts, in viewport coordinates (0-1). Slightly off-screen reads as a rifle below the view.")]
    public Vector2 muzzleViewport = new Vector2(0.62f, -0.04f);
    [Tooltip("Distance in front of the camera where the beam starts.")]
    public float muzzleDistance = 0.4f;
    [Tooltip("Beam width as a fraction of the distance to the camera, so it looks the same from every viewpoint.")]
    public float beamWidth = 0.0025f;
    [Tooltip("How far the beam travels when it hits nothing.")]
    public float missLength = 6f;
    public float maxDistance = 1000f; // Maximum raycast distance

    [Header("Dot")]
    [Tooltip("Dot size as a fraction of its distance to the camera (constant on-screen size).")]
    public float dotSize = 0.012f;
    [Tooltip("Dot size multiplier while it is on an NPC.")]
    public float dotOnTargetScale = 1.6f;

    [Header("Shooting")]
    public AudioClip shootingSound;
    public float shootingCooldown = 1.0f; // Cooldown between shots

    public AmmoHud ammoHud;

    private const string LaserLayerName = "LaserLayer";

    private Camera playerCamera;
    private GameObject dotObject; // Aim dot, created once and reused
    private Material beamMaterial;
    private Material dotMaterial;
    private float lastShootTime;
    private float flash; // 1 right after a shot, fades to 0
    private AudioSource audioSource;
    private int laserLayer = -1;

    void Start()
    {
        laserLayer = LayerMask.NameToLayer(LaserLayerName);
        if (laserLayer >= 0)
            lineRenderer.gameObject.layer = laserLayer;
        else
            Debug.LogWarning($"Layer '{LaserLayerName}' is missing. The laser will be visible to all cameras.");

        SetUpBeam();

        audioSource = GetComponent<AudioSource>();
        lastShootTime = -shootingCooldown; // Allow shooting immediately
    }

    static Material CreateUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Hidden/Internal-Colored");
        var material = new Material(shader) { color = color, renderQueue = 3100 };
        return material;
    }

    // The scene's line uses a lit material, which renders the beam dark. Configure it in code instead.
    void SetUpBeam()
    {
        beamMaterial = CreateUnlitMaterial(Color.white);
        lineRenderer.sharedMaterial = beamMaterial;
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.alignment = LineAlignment.View;
        lineRenderer.numCapVertices = 2;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
        lineRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        lineRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        lineRenderer.widthMultiplier = 1f;
        lineRenderer.enabled = true;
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

    // Updates the laser beam and aim dot. Returns true if something was hit.
    bool CastLaserRay(out RaycastHit hit)
    {
        Vector3 aim = GameInput.AimScreenPosition;
        aim.x = Mathf.Clamp(aim.x, 0f, Screen.width);
        aim.y = Mathf.Clamp(aim.y, 0f, Screen.height);
        Ray ray = playerCamera.ScreenPointToRay(aim);

        Vector3 start = playerCamera.ViewportToWorldPoint(new Vector3(muzzleViewport.x, muzzleViewport.y, muzzleDistance));
        bool hasHit = Physics.Raycast(ray, out hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Vector3 end = hasHit ? hit.point : ray.origin + ray.direction * missLength;

        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
        bool onNpc = hasHit && (IsBody(hit.collider) || IsHead(hit.collider));
        Hazard hazard = hasHit ? hit.collider.GetComponentInParent<Hazard>() : null;
        bool onHazard = hazard != null && !hazard.Used;
        if (onHazard)
            hazard.Hover();

        Vector3 camPos = playerCamera.transform.position;
        float startWidth = beamWidth * Vector3.Distance(camPos, start) * (1f + flash * 2f);
        float endWidth = beamWidth * Vector3.Distance(camPos, end) * (1f + flash * 2f);
        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(1, end);
        lineRenderer.startWidth = startWidth;
        lineRenderer.endWidth = hasHit ? endWidth : startWidth;

        Color bright = Color.Lerp(onHazard ? HazardColor : laserColor, Color.white, flash * 0.6f);
        Color faint = bright; faint.a = 0.08f;
        Color tip = bright; tip.a = hasHit ? (onNpc ? 1f : 0.75f) : 0f;
        lineRenderer.startColor = faint;
        lineRenderer.endColor = tip;

        if (hasHit)
            ShowDot(hit.point, hit.normal, onNpc, onHazard);
        else
            HideDot();

        return hasHit;
    }

    void Shoot(bool hasHit, RaycastHit hit)
    {
        if (!ammoHud.TryConsumeAmmo())
            return;

        lastShootTime = Time.time;
        flash = 1f;

        if (audioSource != null && shootingSound != null)
            audioSource.PlayOneShot(shootingSound);

        Collider hitCollider = hasHit ? hit.collider : null;

        // Decoys (e.g. a toy car) distract a guard instead of hurting anyone
        Decoy decoy = hitCollider != null ? hitCollider.GetComponentInParent<Decoy>() : null;
        if (decoy != null)
        {
            decoy.OnShot();
            GameEvents.RaiseShotFired(false);
            return;
        }

        // Hazards cause an "accident" (falling stack, electric shock)
        Hazard hazard = hitCollider != null ? hitCollider.GetComponentInParent<Hazard>() : null;
        if (hazard != null && hazard.Trigger())
        {
            GameEvents.RaiseShotFired(false);
            return;
        }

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

    static readonly Color HazardColor = new Color(1f, 0.8f, 0.1f);

    void ShowDot(Vector3 point, Vector3 normal, bool onNpc, bool onHazard)
    {
        if (dotObject == null)
        {
            dotObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dotObject.name = "Laser Dot";
            // The dot must never block the laser ray
            Destroy(dotObject.GetComponent<Collider>());
            var dotRenderer = dotObject.GetComponent<Renderer>();
            dotMaterial = CreateUnlitMaterial(laserColor);
            dotRenderer.sharedMaterial = dotMaterial;
            dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dotRenderer.receiveShadows = false;
            if (laserLayer >= 0)
                dotObject.layer = laserLayer;
        }

        float distance = Vector3.Distance(playerCamera.transform.position, point);
        float size = dotSize * distance * (onNpc || onHazard ? dotOnTargetScale : 1f) * (1f + flash);

        dotObject.SetActive(true);
        // Lift the dot off the surface a little so it does not sink into it
        dotObject.transform.position = point + normal * size * 0.25f;
        dotObject.transform.localScale = Vector3.one * size;
        dotMaterial.color = onHazard ? HazardColor : Color.Lerp(laserColor, Color.white, onNpc ? 0.35f : flash * 0.6f);
    }

    void HideDot()
    {
        if (dotObject != null)
            dotObject.SetActive(false);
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
        if (dotObject != null)
            Destroy(dotObject);
        if (beamMaterial != null)
            Destroy(beamMaterial);
        if (dotMaterial != null)
            Destroy(dotMaterial);
    }
}
