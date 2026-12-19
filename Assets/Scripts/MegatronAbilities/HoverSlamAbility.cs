using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

// First press: rise into the air and hover for a few seconds (you can still move around).
// Second press: slam straight down. Landing sends out a damaging shockwave.
// If you never press again, the hover just ends and you fall normally.
[RequireComponent(typeof(ThirdPersonController))]
public class HoverSlamAbility : Ability
{
    [Header("Hover")]
    public float hoverHeight = 4f;
    public float hoverDuration = 3f;
    [Tooltip("How fast you rise to hover height.")]
    public float riseSpeed = 8f;
    [Tooltip("If on, running out of hover time triggers the slam automatically.")]
    public bool autoSlamWhenExpired = false;
    [Tooltip("Extra damage allies deal. 0.25 = 25% more.")]
    public float damageBonus = 0.25f;

    [Header("Slam")]
    public float slamSpeed = 35f;
    public float slamRadius = 6f;
    public float slamDamage = 40f;
    [Tooltip("How hard loose physics objects get shoved away.")]
    public float slamKnockback = 12f;
    public GameObject impactEffectPrefab;

    private enum Phase { Hovering, Slamming }

    private Phase phase;
    private ThirdPersonController controller;
    private FormController forms;
    private float hoverEndTime;
    private float slamStartTime;
    private float targetY;

    public HoverSlamAbility()
    {
        slot = AbilitySlot.Ability3;
        cooldown = 10f;
    }

    protected override string DisplayName => "Hover/Slam";

    protected override string ActiveStatus
    {
        get
        {
            if (phase == Phase.Slamming) return "SLAMMING";
            return $"HOVER {Mathf.Max(0f, hoverEndTime - Time.time):0.0}s (press again to slam)";
        }
    }

    protected override void Awake()
    {
        base.Awake();
        controller = GetComponent<ThirdPersonController>();
        forms = GetComponent<FormController>();
    }

    // Hovering only works in robot form. Transforming mid-hover cancels it.
    protected override bool CanUse()
    {
        return forms == null || forms.IsRobot;
    }

    protected override void Activate()
    {
        IsActive = true;
        phase = Phase.Hovering;
        hoverEndTime = Time.time + hoverDuration;
        targetY = transform.position.y + hoverHeight;
        controller.SuspendGravity = true;
    }

    protected override void OnPressedWhileActive()
    {
        if (phase == Phase.Hovering) BeginSlam();
    }

    protected override void Tick()
    {
        if (phase == Phase.Hovering)
        {
            HoldHeight();
            RefreshHoverDamageBuff();

            if (Time.time >= hoverEndTime)
            {
                if (autoSlamWhenExpired) BeginSlam();
                else EndHover();
            }
        }
        else if (controller.Grounded && Time.time - slamStartTime > 0.1f)
        {
            // Wait a moment before checking for the ground so we don't "land" the instant we start
            Impact();
        }
    }

    void RefreshHoverDamageBuff()
    {
        if (self == null || damageBonus <= 0f) return;

        // Short duration refreshed each tick so the buff ends cleanly once no longer hovering
        StatModifiers.Apply(self, this, 1f + damageBonus, 1f, 0.2f);
    }

    protected override void OnInterrupted()
    {
        if (controller != null) controller.SuspendGravity = false;
    }

    void HoldHeight()
    {
        // Steer vertical speed toward the target height, so we rise smoothly and then hold
        float error = targetY - transform.position.y;
        controller.SetVerticalVelocity(Mathf.Clamp(error * 4f, -riseSpeed, riseSpeed));
    }

    void BeginSlam()
    {
        phase = Phase.Slamming;
        slamStartTime = Time.time;
        controller.SuspendGravity = false;
        controller.SetVerticalVelocity(-slamSpeed);
    }

    void EndHover()
    {
        controller.SuspendGravity = false;
        Finish();
    }

    void Impact()
    {
        Vector3 center = transform.position;
        if (impactEffectPrefab != null) Instantiate(impactEffectPrefab, center, Quaternion.identity);

        Collider[] hits = Physics.OverlapSphere(center, slamRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> hurt = new HashSet<Health>();
        HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h != null && h != self && !h.IsDead && (self == null || h.team != self.team) && hurt.Add(h))
            {
                h.TakeDamage(slamDamage, gameObject);
            }

            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic && !c.transform.IsChildOf(transform)
                && rb.GetComponent<Projectile>() == null && pushed.Add(rb))
            {
                Vector3 away = rb.position - center;
                away.y = 0f;
                Vector3 direction = (away.normalized + Vector3.up * 0.5f).normalized;
                rb.AddForce(direction * slamKnockback, ForceMode.Impulse);
            }
        }

        Debug.Log($"Slam impact hit {hurt.Count} target(s) with health");
        Finish();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, slamRadius);
    }
}