using UnityEngine;
using System;
using StarterAssets;

// Grimlock's main ability: 3 quick stabs in a cone. Each stab heals him.
// Hitting enemies reduces the cooldown of this ability.
// If an enemy is below a health threshold or dies to the attack it resets.
[RequireComponent(typeof(ThirdPersonController))]
public class GrimlockMainAbility : Ability, IMeleeSwingListener
{
    // Required by Ability base class
    protected override string DisplayName => "Rage Stabs";

    [Header("Stabs")]
    [Tooltip("How many stabs.")]
    public int stabCount = 3;
    [Tooltip("Seconds between stabs.")]
    public float stabInterval = 0.15f;
    [Tooltip("Range of the stabs.")]
    public float stabRange = 4f;
    [Tooltip("Full width of the stab cone in degrees.")]
    public float stabAngle = 60f;
    [Tooltip("Damage per stab.")]
    public float stabDamage = 25f;
    [Tooltip("Health healed per stab per target hit.")]
    public float healPerStabPerTarget = 8f;
    [Tooltip("Knockback per stab.")]
    public float stabKnockback = 4f;

    [Header("Cooldown Reduction")]
    [Tooltip("Seconds of cooldown reduced per enemy hit by a stab.")]
    public float cooldownReductionPerHit = 0.5f;
    [Tooltip("Seconds of cooldown reduced by each melee weapon swing that hits.")]
    public float cooldownReductionPerSwing = 0.5f;
    [Tooltip("If an enemy is below this health % when hit, reset the cooldown entirely.")]
    [Range(0f, 1f)] public float executeThreshold = 0.3f;
    [Tooltip("Extra heal per stab when enemy is at/below execute threshold or dies.")]
    public float executeHealBonus = 9f; // 16 + 9 = 25 total on executes

    [Header("Visuals")]
    public Color stabColor = new Color(1f, 0.5f, 0.1f, 1f);

    private ThirdPersonController controller;
    private int stabsDone;
    private float nextStabTime;
    private float endTime;
    private bool executed;          // did this cast earn a full reset?
    private float pendingReduction; // cooldown reduction earned while still stabbing

    protected override void Awake()
    {
        base.Awake();
        controller = GetComponent<ThirdPersonController>();
        slot = AbilitySlot.Ability1; // Q
        cooldown = 8f;
    }

    protected override void Activate()
    {
        IsActive = true;
        stabsDone = 0;
        executed = false;
        pendingReduction = 0f;
        nextStabTime = Time.time;
        endTime = Time.time + stabCount * stabInterval;
    }

    protected override void Tick()
    {
        if (stabsDone >= stabCount)
        {
            if (Time.time >= endTime)
            {
                Finish();

                // Applied after Finish() so starting the cooldown can't overwrite it
                if (executed) ResetCooldown();
                else if (pendingReduction > 0f) ReduceCooldown(pendingReduction);
            }
            return;
        }

        if (Time.time >= nextStabTime)
        {
            DoStab();
            stabsDone++;
            nextStabTime = Time.time + stabInterval;
        }
    }

    void DoStab()
    {
        int myTeam = self != null ? self.team : 0;
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        flatForward.Normalize();
        float halfAngle = stabAngle * 0.5f;

        // Visual pulse wave
        Vector3 arcOrigin = new Vector3(origin.x, transform.position.y + 0.9f, origin.z);
        PulseWave.Spawn(arcOrigin, flatForward, halfAngle, stabRange, stabColor, stabRange / 0.15f, 1, 0.15f);

        // Find enemies in cone
        Collider[] hits = Physics.OverlapSphere(origin, stabRange, ~0, QueryTriggerInteraction.Ignore);
        var handled = new System.Collections.Generic.HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == myTeam || handled.Contains(h)) continue;

            Vector3 point = c.bounds.ClosestPoint(origin);
            if (!InCone(origin, flatForward, point, halfAngle)) continue;
            if (IsBlockedByGeometry(origin, point)) continue;

            handled.Add(h);

            float dealt = h.TakeDamage(stabDamage, gameObject);
            if (dealt > 0f)
            {
                // Heal Grimlock
                if (self != null)
                {
                    float heal = healPerStabPerTarget;

                    // Execute check: earn a reset if enemy is below threshold or dies
                    bool isExecute = h.Current / h.maxHealth <= executeThreshold || h.IsDead;
                    if (isExecute)
                    {
                        heal += executeHealBonus;
                        executed = true;
                    }

                    self.Heal(heal);
                }

                // Cooldown reduction for landing a stab
                ReduceOrQueue(cooldownReductionPerHit);
            }

            if (stabKnockback > 0f) Push(h);
        }
    }

    // Called by WeaponData.Swing() when this character's swing hits something
    public void OnMeleeSwing()
    {
        ReduceOrQueue(cooldownReductionPerSwing);
    }

    void ReduceOrQueue(float seconds)
    {
        if (IsActive) pendingReduction += seconds;
        else ReduceCooldown(seconds);
    }

    void Push(Health target)
    {
        Vector3 away = target.transform.position - transform.position;
        away.y = 0f;
        away.Normalize();

        ThirdPersonController controller = target.GetComponent<ThirdPersonController>();
        if (controller != null) controller.AddExternalVelocity(away * stabKnockback);

        Rigidbody rb = target.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce((away + Vector3.up * 0.3f).normalized * stabKnockback, ForceMode.VelocityChange);
        }
    }

    static bool InCone(Vector3 origin, Vector3 flatForward, Vector3 point, float halfAngle)
    {
        Vector3 flat = point - origin;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return true;
        return Vector3.Angle(flatForward, flat) <= halfAngle;
    }

    bool IsBlockedByGeometry(Vector3 origin, Vector3 point)
    {
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        if (distance < 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, toPoint / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit rh in hits)
        {
            if (rh.collider.transform.IsChildOf(transform)) continue;
            if (rh.collider.GetComponentInParent<Health>() != null) continue;
            return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.8f);
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        float half = stabAngle * 0.5f;
        Vector3 left = Quaternion.AngleAxis(-half, Vector3.up) * forward;
        Vector3 right = Quaternion.AngleAxis(half, Vector3.up) * forward;
        Gizmos.DrawLine(origin, origin + left * stabRange);
        Gizmos.DrawLine(origin, origin + right * stabRange);
        Gizmos.DrawLine(origin + left * stabRange, origin + right * stabRange);
    }
}