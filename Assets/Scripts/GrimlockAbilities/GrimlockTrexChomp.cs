using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// Grimlock's T-Rex chomp. Press the key to chomp in a cone in front.
// Only usable in T-Rex form. Shares Q key with robot triple stab.
public class GrimlockTrexChomp : Ability, IMeleeSwingListener
{
    [Header("Chomp")]
    [Tooltip("Range of the chomp cone.")]
    public float range = 5f;
    [Tooltip("Full angle of the chomp cone in degrees. Larger = wider 3D cone.")]
    public float coneAngle = 120f;
    [Tooltip("Damage of the chomp.")]
    public float damage = 60f;
    [Tooltip("Health healed per enemy hit.")]
    public float healPerTarget = 25f;
    [Tooltip("Knockback applied to enemies hit.")]
    public float knockback = 6f;

    [Header("Cooldown Reduction")]
    [Tooltip("Seconds of cooldown reduced per enemy hit by the chomp.")]
    public float cooldownReductionPerHit = 1f;
    [Tooltip("Seconds of cooldown reduced by each dino melee swing that hits.")]
    public float cooldownReductionPerMeleeSwing = 0.5f;

    [Header("Execute")]
    [Tooltip("If an enemy is below this health % when hit, reset the cooldown entirely.")]
    [Range(0f, 1f)] public float executeThreshold = 0.3f;
    [Tooltip("Extra heal per enemy hit when enemy is at/below execute threshold or dies.")]
    public float executeHealBonus = 15f;

    [Header("Visuals")]
    [Tooltip("Color of the chomp effect.")]
    public Color chompColor = new Color(1f, 0.3f, 0.1f, 1f);

    [Header("Form Restriction")]
    [Tooltip("This ability ONLY works in T-Rex form.")]
    public System.Type onlyUsableInForm = typeof(GrimlockTrexForm);

    private FormController forms;
    private GrimlockTrexForm trexForm;
    private Camera aimCamera;

    // Deferred cooldown changes (applied after Finish)
    private bool executed;
    private float pendingReduction;

    protected override string DisplayName => "T-Rex Chomp";

    // Only usable in T-Rex form
    protected override bool CanUse()
    {
        if (onlyUsableInForm == null) return base.CanUse();

        if (forms == null) forms = GetComponent<FormController>();
        if (forms == null) return false;

        var activeForm = forms.ActiveForm;
        if (activeForm == null) return false;

        return onlyUsableInForm.IsInstanceOfType(activeForm);
    }

    // For HUD status display - ability is "locked" if not in required form
    public override bool AllowedInAltForm(AltForm form)
    {
        if (onlyUsableInForm == null) return true;
        return onlyUsableInForm.IsInstanceOfType(form);
    }

    protected override void Awake()
    {
        base.Awake();
        slot = AbilitySlot.Ability1; // Q key - same as robot triple stab
        cooldown = 6f;

        forms = GetComponent<FormController>();
        aimCamera = Camera.main;
    }

    // Called by the T-Rex weapon override when its swing hits something
    public void OnMeleeSwing()
    {
        ReduceCooldown(cooldownReductionPerMeleeSwing);
    }

    protected override void Activate()
    {
        executed = false;
        pendingReduction = 0f;
        DoChomp();
        // Apply deferred cooldown changes before Finish
        if (executed) ResetCooldown();
        else if (pendingReduction > 0f) ReduceCooldown(pendingReduction);
        Finish();
    }

    void DoChomp()
    {
        int myTeam = self != null ? self.team : 0;

        Vector3 origin;
        Vector3 forward;

        // Get origin from T-Rex form muzzle/head
        if (trexForm == null && forms != null && forms.ActiveForm is GrimlockTrexForm tf)
        {
            trexForm = tf;
        }

        if (trexForm != null && trexForm.muzzlePoint != null)
        {
            origin = trexForm.muzzlePoint.position;
        }
        else
        {
            origin = transform.position + Vector3.up * 2f;
        }

        // Get aim direction from camera (tracks where player is looking, including up/down)
        if (aimCamera != null)
        {
            Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            Ray aimRay = aimCamera.ScreenPointToRay(screenCenter);
            forward = aimRay.direction;
        }
        else
        {
            forward = transform.forward;
        }

        forward.Normalize();
        float halfAngle = coneAngle * 0.5f;

        // Visual chomp effect
        ShowChompEffect(origin, forward, halfAngle);

        // Find enemies in 3D cone (includes vertical angle)
        Collider[] hits = Physics.OverlapSphere(origin, range, ~0, QueryTriggerInteraction.Ignore);
        var handled = new System.Collections.Generic.HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == myTeam || handled.Contains(h)) continue;

            Vector3 point = c.bounds.ClosestPoint(origin);
            Vector3 toPoint = point - origin;
            float distance = toPoint.magnitude;
            if (distance < 0.01f)
            {
                handled.Add(h);
            }
            else
            {
                // Check 3D angle (includes vertical)
                float angle = Vector3.Angle(forward, toPoint.normalized);
                if (angle > halfAngle) continue;
            }

            // Check line of sight
            if (IsBlockedByGeometry(origin, point)) continue;

            handled.Add(h);

            // Apply damage
            float dealt = h.TakeDamage(damage, gameObject);
            if (dealt > 0f)
            {
                // Execute check: reset cooldown if enemy is below threshold or dies
                bool isExecute = h.Current / h.maxHealth <= executeThreshold || h.IsDead;

                // Heal Grimlock
                if (self != null)
                {
                    float heal = healPerTarget;
                    if (isExecute) heal += executeHealBonus;
                    self.Heal(heal);
                }

                // Execute: defer cooldown reset until after Finish
                if (isExecute)
                {
                    executed = true;
                }
                else
                {
                    // Cooldown reduction per enemy hit (deferred)
                    pendingReduction += cooldownReductionPerHit;
                }

                // Knockback
                if (knockback > 0f)
                {
                    Vector3 away = h.transform.position - origin;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    away.Normalize();

                    Rigidbody rb = h.GetComponent<Rigidbody>();
                    if (rb != null && !rb.isKinematic)
                    {
                        rb.AddForce((away + Vector3.up * 0.3f).normalized * knockback, ForceMode.VelocityChange);
                    }
                }
            }
        }
    }

    void ShowChompEffect(Vector3 origin, Vector3 forward, float halfAngle)
    {
        // Visual cone indicator using a scaled cylinder
        GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cone.transform.position = origin + forward * (range * 0.5f);
        cone.transform.rotation = Quaternion.LookRotation(forward);
        cone.transform.localScale = new Vector3(range * Mathf.Tan(halfAngle * Mathf.Deg2Rad) * 2f, range * 0.5f, range * Mathf.Tan(halfAngle * Mathf.Deg2Rad) * 2f);
        Destroy(cone.GetComponent<Collider>());

        var renderer = cone.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = new Color(chompColor.r, chompColor.g, chompColor.b, 0.3f);
        }
        Destroy(cone, 0.15f);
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
}