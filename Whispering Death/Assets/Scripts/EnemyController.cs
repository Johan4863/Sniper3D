using System.Collections.Generic;
using UnityEngine;

public class EnemyController : MonoBehaviour
{
    public float health = 2f;
    public float maxHP = 2f;
    public float recordedHP;

    private bool isAlive = true;

    public bool IsAlive => isAlive;

    // All active NPCs (used by aim assist)
    private static readonly List<EnemyController> all = new List<EnemyController>();
    public static IReadOnlyList<EnemyController> All => all;

    // Body and head colliders of this NPC
    public Collider[] Colliders { get; private set; } = new Collider[0];

    private void Awake()
    {
        Colliders = GetComponentsInChildren<Collider>();
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
            all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    private void Start()
    {
        recordedHP = maxHP;
    }

    public void TakeDamage(float damage)
    {
        if (!isAlive)
            return;

        health -= damage;
        recordedHP = health;

        if (health <= 0)
        {
            Die();
        }
        else if (health < maxHP)
        {
            // A wounded (but not killed) NPC raises the alarm
            AlertNPCs();
        }
    }

    // Alerts every NPC that has an escape route configured.
    // NPCs without one would just stop patrolling, so they are skipped.
    static void AlertNPCs()
    {
        foreach (SimpleAI ai in FindObjectsByType<SimpleAI>(FindObjectsSortMode.None))
        {
            if (ai.alertedRoute != null && ai.alertedRoute.Length > 0)
                ai.targetAlerted = true;
        }
    }

    void Die()
    {
        isAlive = false;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        // Make the enemy fall backward when shot
        const float fallForce = 0.3f;
        rb.AddForce(-transform.forward * fallForce, ForceMode.Impulse);

        // Mark as dead (used by AI and detection)
        gameObject.tag = "DeadEnemy";
    }
}
