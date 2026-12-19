using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// Grimlock's explosive throw. Press the key to enter aim mode, left-click to throw an explosive
// that arcs and explodes on impact. Press the key again to cancel.
public class GrimlockExplosiveAttack : Ability
{
    [Header("Aiming")]
    [Tooltip("How far the explosive can be thrown.")]
    public float throwRange = 30f;
    public Color previewColor = new Color(1f, 0.3f, 0.1f, 1f);

    [Header("Explosive")]
    public GameObject explosivePrefab;
    [Tooltip("Explosion radius in meters.")]
    public float explosionRadius = 5f;
    public float explosionDamage = 60f;
    [Tooltip("Knockback from the explosion.")]
    public float explosionKnockback = 15f;
    [Tooltip("Time before the explosive detonates after landing. 0 = on impact.")]
    public float fuseTime = 0f;

    private readonly GroundTargeter targeter = new GroundTargeter();

    public GrimlockExplosiveAttack()
    {
        slot = AbilitySlot.Ability3; // F
        cooldown = 12f;
    }

    protected override string DisplayName => "Explosive Throw";
    protected override string ActiveStatus => $"AIMING: click to throw, {AbilityInput.Label(slot)} to cancel";

    // While aiming, the weapon stays quiet so the confirming click doesn't also fire a shot
    public override bool BlocksAttacking => targeter.BlocksAttacking;

    protected override void Activate()
    {
        IsActive = true;
        targeter.Begin(explosionRadius, throwRange, previewColor);
    }

    protected override void Tick()
    {
        if (!targeter.Update(transform)) return;

        // Confirmed: throw the explosive
        ThrowExplosive(targeter.Point);
        targeter.End();
        Finish();
    }

    protected override void OnPressedWhileActive()
    {
        targeter.End();
        IsActive = false;
    }

    protected override void OnInterrupted()
    {
        targeter.End();
    }

    void ThrowExplosive(Vector3 targetPoint)
    {
        if (explosivePrefab == null)
        {
            Debug.LogWarning("GrimlockExplosiveAttack: no explosive prefab assigned.");
            return;
        }

        Vector3 origin = transform.position + Vector3.up * 2f;
        Vector3 toTarget = targetPoint - origin;

        float speed = 25f;

        // Solve for the angle that reaches the target. It's often NEGATIVE (throwing slightly
        // downward at close targets), so only fall back to 45 if the target is out of reach.
        if (!TryCalculateArcAngle(origin, targetPoint, speed, out float angle)) angle = 45f;

        Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
        Vector3 velocity = flatDir * (speed * Mathf.Cos(angle * Mathf.Deg2Rad)) + Vector3.up * (speed * Mathf.Sin(angle * Mathf.Deg2Rad));

        GameObject explosive = Instantiate(explosivePrefab, origin, Quaternion.LookRotation(flatDir));

        // Make sure it can actually fly and collide
        if (explosive.GetComponentInChildren<Collider>() == null) explosive.AddComponent<SphereCollider>();
        Rigidbody rb = explosive.GetComponent<Rigidbody>();
        if (rb == null) rb = explosive.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearDamping = 0f; // drag would make it land short
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = velocity;

        // Don't let it blow up on Grimlock himself
        foreach (Collider mine in GetComponentsInChildren<Collider>())
        {
            foreach (Collider theirs in explosive.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(theirs, mine);
        }

        // Add the explosive component if not present
        var expl = explosive.GetComponent<GrimlockExplosive>();
        if (expl == null) expl = explosive.AddComponent<GrimlockExplosive>();
        expl.Initialize(explosionRadius, explosionDamage, explosionKnockback, fuseTime, self != null ? self.team : 0, gameObject);
    }

    // Solve quadratic for projectile angle
    bool TryCalculateArcAngle(Vector3 origin, Vector3 target, float speed, out float angle)
    {
        Vector3 delta = target - origin;
        float dx = new Vector3(delta.x, 0f, delta.z).magnitude;
        float dy = delta.y;
        float gravity = Physics.gravity.magnitude;
        float v2 = speed * speed;
        float v4 = v2 * v2;
        float underRoot = v4 - gravity * (gravity * dx * dx + 2f * dy * v2);
        angle = 0f;
        if (underRoot < 0f) return false;
        angle = Mathf.Atan2(v2 - Mathf.Sqrt(underRoot), gravity * dx) * Mathf.Rad2Deg;
        return true;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, throwRange);
    }
}

// Explosive component that detonates after landing or on timer
public class GrimlockExplosive : MonoBehaviour
{
    private float explosionRadius;
    private float explosionDamage;
    private float explosionKnockback;
    private float fuseTime;
    private int team;
    private GameObject owner;
    private bool hasLanded;
    private Rigidbody rb;

    public void Initialize(float radius, float damage, float knockback, float fuse, int teamId, GameObject ownerObj)
    {
        explosionRadius = radius;
        explosionDamage = damage;
        explosionKnockback = knockback;
        fuseTime = fuse;
        team = teamId;
        owner = ownerObj;
        rb = GetComponent<Rigidbody>();
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = false;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (hasLanded) return;
        hasLanded = true;

        if (fuseTime <= 0f)
        {
            Detonate();
        }
        else
        {
            // Stop movement, wait for fuse
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            Invoke(nameof(Detonate), fuseTime); // the fuse starts on landing
        }
    }

    void Detonate()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
        var handled = new System.Collections.Generic.HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == team || handled.Contains(h)) continue;

            handled.Add(h);
            h.TakeDamage(explosionDamage, owner);

            if (explosionKnockback > 0f)
            {
                Vector3 away = h.transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                away.Normalize();

                ThirdPersonController controller = h.GetComponent<ThirdPersonController>();
                if (controller != null) controller.AddExternalVelocity(away * explosionKnockback);

                Rigidbody rb = h.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.AddForce((away + Vector3.up * 0.5f).normalized * explosionKnockback, ForceMode.VelocityChange);
                }
            }
        }

        // Visual effect - simple particle burst
        GameObject boom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        boom.transform.position = transform.position;
        boom.transform.localScale = Vector3.one * explosionRadius * 2f;
        Destroy(boom.GetComponent<Collider>());
        var renderer = boom.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = new Color(1f, 0.5f, 0.1f, 0.8f);
        }
        Destroy(boom, 0.2f);

        Destroy(gameObject);
    }
}