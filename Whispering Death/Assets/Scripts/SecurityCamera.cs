using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Indestructible security camera. Pans left and right and raises the alarm when it
/// sees a dead body inside its view cone. A red spotlight shows what it covers.
/// Builds its own simple model at runtime, so it only needs this component.
/// </summary>
public class SecurityCamera : MonoBehaviour
{
    [Header("Vision")]
    public float viewDistance = 1.8f;
    [Range(5f, 170f)] public float viewAngle = 55f;
    public float scanInterval = 0.25f;

    [Header("Panning")]
    public float panAngle = 35f;
    public float panSpeed = 0.25f; // full sweeps per second

    [Header("Look")]
    public bool buildModel = true;
    public bool showCoverageLight = true;
    public Color coverageColor = new Color(1f, 0.25f, 0.2f);

    private Quaternion baseRotation;
    private Transform head;
    private float nextScan;
    private Light coverageLight;
    private readonly HashSet<EnemyController> reported = new HashSet<EnemyController>();

    void Start()
    {
        baseRotation = transform.rotation;
        head = transform;

        if (buildModel)
            BuildModel();
    }

    void Update()
    {
        // Slow pan around the starting direction
        float yaw = Mathf.Sin(Time.time * panSpeed * Mathf.PI * 2f) * panAngle;
        transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * baseRotation;

        if (coverageLight != null)
            coverageLight.intensity = AlarmManager.IsRaised ? 3f + Mathf.Sin(Time.time * 12f) * 1.5f : 1.5f;

        if (Time.time < nextScan)
            return;
        nextScan = Time.time + scanInterval;

        foreach (EnemyController body in EnemyController.All)
        {
            if (body.IsAlive || reported.Contains(body))
                continue;

            if (FieldOfView.CanSee(head, viewDistance, viewAngle, body) && WithinVerticalCone(body))
            {
                reported.Add(body);
                if (body.KilledByAccident)
                    continue;
                GameEvents.RaiseBodyFound(this, body);
                AlarmManager.RequestAlarm(this, ModeRules.Active.cameraAlarmDelay, "A security camera spotted a body");
            }
        }
    }

    // FieldOfView.CanSee checks the horizontal angle; cameras also look down, so check the full cone
    bool WithinVerticalCone(EnemyController body)
    {
        Vector3 point = body.Colliders.Length > 0 && body.Colliders[0] != null ? body.Colliders[0].bounds.center : body.transform.position;
        return Vector3.Angle(transform.forward, point - transform.position) <= viewAngle * 0.5f + 10f;
    }

    void BuildModel()
    {
        float s = 0.05f;

        // Pole down (raycast first, before the model parts exist) to the surface below, if there is one
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            float length = hit.distance;
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = name + " Pole";
            Destroy(pole.GetComponent<Collider>());
            pole.transform.position = transform.position + Vector3.down * (length * 0.5f);
            pole.transform.localScale = new Vector3(s * 0.25f, length * 0.5f, s * 0.25f);
            pole.GetComponent<Renderer>().material.color = new Color(0.3f, 0.3f, 0.32f);
            // Not parented: it must not pan with the head
            pole.transform.SetParent(transform.parent, true);
        }

        CreatePart(PrimitiveType.Cube, "Housing", new Vector3(0f, 0f, -s * 0.4f), new Vector3(s * 1.2f, s, s * 2.2f), new Color(0.15f, 0.15f, 0.17f));
        GameObject lens = CreatePart(PrimitiveType.Cylinder, "Lens", new Vector3(0f, 0f, s * 0.75f), new Vector3(s * 0.7f, s * 0.12f, s * 0.7f), new Color(0.6f, 0.05f, 0.05f));
        lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        if (showCoverageLight)
        {
            GameObject lightObject = new GameObject("Coverage Light");
            lightObject.transform.SetParent(transform, false);
            coverageLight = lightObject.AddComponent<Light>();
            coverageLight.type = LightType.Spot;
            coverageLight.range = viewDistance * 1.3f;
            coverageLight.spotAngle = viewAngle;
            coverageLight.color = coverageColor;
            coverageLight.intensity = 1.5f;
            coverageLight.shadows = LightShadows.None;
        }
    }

    GameObject CreatePart(PrimitiveType type, string partName, Vector3 localPosition, Vector3 localScale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        // No collider: the camera can't be shot or block shots
        Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().material.color = color;
        return part;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(transform.position, Vector3.one * 0.05f);

        Vector3 forward = transform.forward * viewDistance;
        foreach (Vector3 axis in new[] { transform.up, transform.right })
        {
            Gizmos.DrawLine(transform.position, transform.position + Quaternion.AngleAxis(viewAngle * 0.5f, axis) * forward);
            Gizmos.DrawLine(transform.position, transform.position + Quaternion.AngleAxis(-viewAngle * 0.5f, axis) * forward);
        }
    }
}
