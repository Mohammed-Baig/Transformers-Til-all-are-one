using UnityEngine;

// A short-lived melee ally, like Megatron's dark energon spider. It runs at the nearest enemy,
// bites it, and each bite that lands heals its owner. It loses health constantly, so it only
// lasts a few seconds (lifespan is roughly Max Health divided by Health Decay Per Second).
// When there's nothing to fight, it stays near its owner.
//
// Make one by putting this on a prefab with a Health (team gets copied from the owner) and a
// CharacterController, then drag the prefab into whatever summons it (see BarrierAbility).
// Movement is a straight line toward the target: there's no pathfinding yet.
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(CharacterController))]
public class MeleeMinionAI : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 7f;
    [Tooltip("Degrees per second it can turn.")]
    public float turnSpeed = 720f;
    public float gravity = -25f;

    [Header("Targeting")]
    [Tooltip("How far away it notices enemies.")]
    public float detectionRange = 25f;
    [Tooltip("With no enemies around, it stays within this distance of its owner.")]
    public float followDistance = 4f;

    [Header("Attack")]
    public float attackRange = 1.6f;
    public float attackDamage = 12f;
    [Tooltip("Seconds between bites.")]
    public float attackCooldown = 0.7f;
    [Tooltip("Health the owner gets back for each bite that lands.")]
    public float healOwnerPerHit = 6f;

    [Header("Lifespan")]
    [Tooltip("Health lost every second. This is what keeps it short-lived.")]
    public float healthDecayPerSecond = 4f;
    [Tooltip("Seconds after spawning before it starts moving.")]
    public float spawnDelay = 0.4f;

    [Header("Visuals")]
    [Tooltip("Optional. The model, which does a little lunge when it attacks.")]
    public Transform visual;

    private Health health;
    private CharacterController controller;
    private Health ownerHealth;
    private Transform owner;
    private StunStatus stun;
    private Health target;
    private Collider targetCollider;
    private float verticalVelocity;
    private float activeTime;
    private float nextAttackTime;
    private float nextTargetSearch;
    private float lungeEndTime;
    private Vector3 baseVisualScale = Vector3.one;

    void Awake()
    {
        health = GetComponent<Health>();
        controller = GetComponent<CharacterController>();

        health.destroyOnDeath = true; // when it runs out of health, it's gone
        activeTime = Time.time + spawnDelay;
        if (visual != null) baseVisualScale = visual.localScale;
    }

    // Called by whatever summoned it. The minion joins the owner's team.
    public void Initialize(Health owningHealth)
    {
        ownerHealth = owningHealth;
        if (owningHealth != null)
        {
            owner = owningHealth.transform;
            health.team = owningHealth.team;
        }
        activeTime = Time.time + spawnDelay;
    }

    void Update()
    {
        if (health.IsDead) return;
        float dt = Time.deltaTime;

        // Short-lived: always losing health
        if (healthDecayPerSecond > 0f)
        {
            health.TakeDamage(healthDecayPerSecond * dt, gameObject);
            if (health.IsDead) return;
        }

        // A stunned minion stands still (it still loses health)
        if (stun == null) stun = GetComponent<StunStatus>();
        if (stun != null && stun.IsStunned) return;

        // Look for the nearest enemy a few times a second
        if (Time.time >= nextTargetSearch)
        {
            nextTargetSearch = Time.time + 0.25f;
            target = TargetFinder.FindNearestEnemy(transform.position, health.team, detectionRange, out targetCollider);
        }
        if (target != null && (target.IsDead || targetCollider == null))
        {
            target = null;
            targetCollider = null;
        }

        Vector3 moveDirection = Vector3.zero;

        if (Time.time >= activeTime)
        {
            if (target != null)
            {
                Vector3 toTarget = targetCollider.bounds.ClosestPoint(transform.position) - transform.position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;

                FaceDirection(toTarget, dt);
                if (distance > attackRange * 0.8f) moveDirection = toTarget.normalized;
                if (distance <= attackRange && Time.time >= nextAttackTime) Attack();
            }
            else if (owner != null)
            {
                Vector3 toOwner = owner.position - transform.position;
                toOwner.y = 0f;

                FaceDirection(toOwner, dt);
                if (toOwner.magnitude > followDistance) moveDirection = toOwner.normalized;
            }
        }

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        controller.Move((moveDirection * moveSpeed + Vector3.up * verticalVelocity) * dt);
    }

    void Attack()
    {
        nextAttackTime = Time.time + attackCooldown;
        lungeEndTime = Time.time + 0.12f;

        float dealt = target.TakeDamage(attackDamage, gameObject);
        if (dealt > 0f && ownerHealth != null)
        {
            ownerHealth.Heal(healOwnerPerHit);
        }
    }

    void FaceDirection(Vector3 direction, float dt)
    {
        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion desired = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * dt);
    }

    // A quick scale pulse when it bites, so you can see attacks happening
    void LateUpdate()
    {
        if (visual == null) return;

        float scale = Time.time < lungeEndTime ? 1.35f : 1f;
        visual.localScale = Vector3.Lerp(visual.localScale, baseVisualScale * scale, 25f * Time.deltaTime);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}