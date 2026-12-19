using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// Grimlock's robot-form dash strike. Press the key to dash in the direction you're looking.
// Deals damage to the first enemy hit. Only usable in robot form.
public class GrimlockDashStrike : Ability
{
    [Header("Dash Strike")]
    [Tooltip("Distance of the dash.")]
    public float dashDistance = 8f;
    [Tooltip("Speed of the dash.")]
    public float dashSpeed = 25f;
    [Tooltip("Damage dealt on hit.")]
    public float damage = 30f;
    [Tooltip("Knockback applied to hit enemy.")]
    public float knockback = 8f;
    [Tooltip("Radius of the dash hitbox.")]
    public float hitRadius = 1.5f;

    [Header("Visuals")]
    [Tooltip("Color of the dash trail.")]
    public Color trailColor = new Color(1f, 0.5f, 0.1f, 0.8f);
    [Tooltip("Trail duration (seconds).")]
    public float trailDuration = 0.3f;

    [Header("Form Restriction")]
    [Tooltip("If set, this ability ONLY works when this form type is active (robot form = null/ground).")]
    public System.Type onlyUsableInForm = null; // null = robot form only

    private ThirdPersonController controller;
    private CharacterController characterController;
    private Camera aimCamera;
    private FormController forms;
    private float dashEndTime;
    private Vector3 dashDirection;
    private Vector3 dashStartPos;
    private TrailRenderer trail;
    private bool hasHit;

    protected override string DisplayName => "Dash Strike";

    protected override void Awake()
    {
        base.Awake();
        slot = AbilitySlot.Ability3; // F key
        cooldown = 8f;

        controller = GetComponent<ThirdPersonController>();
        characterController = GetComponent<CharacterController>();
        aimCamera = Camera.main;
        forms = GetComponent<FormController>();
    }

    // Only usable in robot form (no form active)
    protected override bool CanUse()
    {
        if (forms == null) forms = GetComponent<FormController>();
        if (forms == null) return true; // No form controller = robot form
        return forms.IsRobot; // Only usable in robot form
    }

    // For HUD status display
    public override bool AllowedInAltForm(AltForm form)
    {
        return false; // Never allowed in alt forms
    }

    protected override void Activate()
    {
        IsActive = true;
        hasHit = false;

        // Get dash direction from camera
        if (aimCamera != null)
        {
            Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            Ray aimRay = aimCamera.ScreenPointToRay(screenCenter);
            dashDirection = aimRay.direction;
        }
        else
        {
            dashDirection = transform.forward;
        }

        dashDirection.y = 0f;
        dashDirection.Normalize();

        dashStartPos = transform.position;
        dashEndTime = Time.time + dashDistance / dashSpeed;

        // Create trail effect
        CreateTrail();

        // Disable normal movement during dash
        if (controller != null) controller.ControlsMovement = false;
    }

    void CreateTrail()
    {
        var go = new GameObject("DashTrail");
        go.transform.SetParent(transform, false);
        go.transform.position = transform.position;

        trail = go.AddComponent<TrailRenderer>();
        trail.time = trailDuration;
        trail.startWidth = 1f;
        trail.endWidth = 0f;
        trail.material = GetTrailMaterial();
        trail.startColor = trailColor;
        trail.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
    }

    Material GetTrailMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null) return new Material(shader);
        return null;
    }

    protected override void Tick()
    {
        if (!IsActive) return;

        // Move forward during dash using CharacterController directly
        if (characterController != null)
        {
            characterController.Move(dashDirection * dashSpeed * Time.deltaTime);
        }

        // Check for collisions during dash
        CheckHit();

        // End dash when distance reached or time up
        float distanceTraveled = (transform.position - dashStartPos).magnitude;
        if (distanceTraveled >= dashDistance || Time.time >= dashEndTime)
        {
            Finish();
        }
    }

    void CheckHit()
    {
        if (hasHit) return;

        Collider[] hits = Physics.OverlapSphere(transform.position, hitRadius, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead) continue;

            int myTeam = self != null ? self.team : 0;
            if (h.team == myTeam) continue;

            // Hit enemy
            hasHit = true;
            h.TakeDamage(damage, gameObject);

            // Knockback
            if (knockback > 0f)
            {
                Vector3 away = h.transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                away.Normalize();

                Rigidbody rb = h.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.AddForce((away + Vector3.up * 0.3f).normalized * knockback, ForceMode.VelocityChange);
                }
            }

            // Stop dash on hit
            Finish();
            break;
        }
    }

    protected override void OnInterrupted()
    {
        Cleanup();
        base.OnInterrupted();
    }

    protected override void OnDisable()
    {
        Cleanup();
        base.OnDisable();
    }

    void Cleanup()
    {
        if (trail != null) Destroy(trail.gameObject, trailDuration);
        if (controller != null) controller.ControlsMovement = true;
    }

    new void Finish()
    {
        Cleanup();
        base.Finish();
    }
}