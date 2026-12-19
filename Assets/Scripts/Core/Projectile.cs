using System.Collections.Generic;
using UnityEngine;

// Travels via its Rigidbody velocity (set by whoever fires it) and explodes when it hits
// something or after maxDistance. The explosion damages every enemy-team Health in range
// that it has a clear line to, so walls and shields shield what's behind them.
// Friendly objects (your own barrier, shield, turret) are passed straight through.
[RequireComponent(typeof(Rigidbody))]
public class Projectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    public float maxDistance = 60f;
    public float explosionRadius = 3f;
    public float damage = 20f;
    public GameObject explosionEffectPrefab;

    private int team;
    private GameObject owner;
    private Vector3 startPosition;
    private Rigidbody rb;
    private Collider myCollider;
    private Vector3 velocityBeforePhysics;
    private bool exploded;

    // Call right after spawning so the projectile knows who fired it.
    public void Initialize(int ownerTeam, GameObject ownerObject, float damageOverride = -1f)
    {
        team = ownerTeam;
        owner = ownerObject;
        if (damageOverride >= 0f) damage = damageOverride;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        myCollider = GetComponent<Collider>();
        rb.useGravity = false;
        // Continuous detection stops a fast projectile from tunneling through thin colliders
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    void Start()
    {
        startPosition = transform.position;
    }

    void FixedUpdate()
    {
        // Remember our speed from before physics runs, so we can restore it if we
        // bump into something friendly and need to keep flying.
        velocityBeforePhysics = rb.linearVelocity;
    }

    void Update()
    {
        if (Vector3.Distance(startPosition, transform.position) >= maxDistance)
        {
            Explode();
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        Health other = collision.collider.GetComponentInParent<Health>();
        if (other != null && other.team == team)
        {
            // Friendly object: ignore it and keep going
            Physics.IgnoreCollision(myCollider, collision.collider);
            rb.linearVelocity = velocityBeforePhysics;
            return;
        }

        Explode();
    }

    void Explode()
    {
        if (exploded) return;
        exploded = true;

        // Turn our own collider off so it can't get in the way of the checks below
        if (myCollider != null) myCollider.enabled = false;

        Vector3 center = transform.position;
        if (explosionEffectPrefab != null) Instantiate(explosionEffectPrefab, center, Quaternion.identity);

        Collider[] hits = Physics.OverlapSphere(center, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> toDamage = new HashSet<Health>();

        foreach (Collider hit in hits)
        {
            Health h = hit.GetComponentInParent<Health>();
            if (h == null || h.team == team || h.IsDead || toDamage.Contains(h)) continue;

            if (!IsBlocked(center, hit.bounds, h)) toDamage.Add(h);
        }

        foreach (Health h in toDamage)
        {
            h.TakeDamage(damage, owner);
        }

        Destroy(gameObject);
    }

    // Is there something solid between the explosion and the target?
    bool IsBlocked(Vector3 origin, Bounds targetBounds, Health target)
    {
        Vector3 point = targetBounds.ClosestPoint(origin);
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        if (distance < 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, toPoint / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit rh in hits)
        {
            Health blocker = rh.collider.GetComponentInParent<Health>();
            if (blocker == target) continue;                         // that's the target itself
            if (blocker != null && blocker.team == team) continue;   // friendly objects don't block
            if (rh.collider.transform.IsChildOf(transform)) continue; // ourselves
            return true;
        }
        return false;
    }
}
