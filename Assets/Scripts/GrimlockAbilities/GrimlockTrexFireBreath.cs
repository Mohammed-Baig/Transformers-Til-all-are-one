using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// Grimlock's T-Rex fire breath. Hold right-click to fire a laser beam from the muzzle.
// Only usable in T-Rex form. Right-click is shared with robot form's shield ability.
public class GrimlockTrexFireBreath : Ability
{
    [Header("Fire Breath")]
    [Tooltip("Range of the laser beam.")]
    public float range = 20f;
    [Tooltip("Damage per second.")]
    public float damagePerSecond = 40f;
    [Tooltip("How often damage is applied (seconds).")]
    public float tickInterval = 0.1f;
    [Tooltip("Knockback applied to enemies hit.")]
    public float knockback = 3f;
    [Tooltip("Radius of the laser cylinder.")]
    public float beamRadius = 1f;

    [Header("Visuals")]
    [Tooltip("Color of the laser beam.")]
    public Color fireColor = new Color(1f, 0.4f, 0.1f, 0.9f);
    [Tooltip("Width of the laser beam.")]
    public float beamWidth = 0.5f;
    [Tooltip("Horizontal offset from aim center (positive = right, negative = left).")]
    public float aimHorizontalOffset = -0.2f;

    [Header("Form Restriction")]
    [Tooltip("If set, this ability ONLY works when this form type is active.")]
    public System.Type onlyUsableInForm = typeof(GrimlockTrexForm);

    private float nextTick;
    private GrimlockTrexForm trexForm;
    private FormController forms;
    private Camera aimCamera;
    private LineRenderer beam;

    protected override string DisplayName => "Fire Breath";

    // Only usable when the required form is active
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
        slot = AbilitySlot.Secondary;
        cooldown = 0f;

        nextTick = Time.time;
        forms = GetComponent<FormController>();
        aimCamera = Camera.main;

        CreateBeam();
    }

    void CreateBeam()
    {
        GameObject go = new GameObject("FireLaserBeam");
        go.transform.SetParent(transform, false);

        beam = go.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.loop = false;

        Material mat = GetBeamMaterial();
        if (mat != null) beam.material = mat;

        beam.enabled = false;
    }

    static Material GetBeamMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null) return new Material(shader);
        return null;
    }

    protected override void Activate()
    {
        IsActive = true;
        beam.enabled = true;
    }

    protected override void Tick()
    {
        // Hold right-click to fire laser
        bool holding = Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (!holding)
        {
            Finish();
            return;
        }

        UpdateBeam();

        if (Time.time >= nextTick)
        {
            DoDamage();
            nextTick = Time.time + tickInterval;
        }
    }

    void UpdateBeam()
    {
        if (beam == null) return;

        // Get origin from muzzle
        Vector3 origin;
        Vector3 aimDirection;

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

        // Get aim direction from camera (tracks where player is looking)
        if (aimCamera != null)
        {
            Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            Ray aimRay = aimCamera.ScreenPointToRay(screenCenter);
            aimDirection = aimRay.direction;
        }
        else
        {
            aimDirection = transform.forward;
        }

        // Apply horizontal offset (positive = right from camera perspective)
        if (aimCamera != null && Mathf.Abs(aimHorizontalOffset) > 0.001f)
        {
            aimDirection = (aimDirection + aimCamera.transform.right * aimHorizontalOffset).normalized;
        }

        aimDirection.Normalize();
        Vector3 end = origin + aimDirection * range;

        // Update line renderer
        beam.SetPosition(0, origin);
        beam.SetPosition(1, end);
        beam.startWidth = beamWidth;
        beam.endWidth = beamWidth;
        beam.enabled = true;

        // Color with flicker
        float flicker = 0.9f + Mathf.Sin(Time.time * 50f) * 0.1f;
        Color c = new Color(fireColor.r, fireColor.g, fireColor.b, 0.9f) * flicker;
        beam.startColor = c;
        beam.endColor = c * 0.7f;
    }

    void DoDamage()
    {
        int myTeam = self != null ? self.team : 0;

        Vector3 origin;
        Vector3 aimDirection;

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

        // Get aim direction from camera
        if (aimCamera != null)
        {
            Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            Ray aimRay = aimCamera.ScreenPointToRay(screenCenter);
            aimDirection = aimRay.direction;
        }
        else
        {
            aimDirection = transform.forward;
        }

        aimDirection.Normalize();

        // Apply horizontal offset (positive = right from camera perspective)
        if (aimCamera != null && Mathf.Abs(aimHorizontalOffset) > 0.001f)
        {
            aimDirection = (aimDirection + aimCamera.transform.right * aimHorizontalOffset).normalized;
        }

        // Cylinder cast for damage
        RaycastHit[] hits = Physics.CapsuleCastAll(
            origin,
            origin + aimDirection * range,
            beamRadius,
            aimDirection,
            range,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        var handled = new System.Collections.Generic.HashSet<Health>();

        foreach (RaycastHit hit in hits)
        {
            Health h = hit.collider.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == myTeam || handled.Contains(h)) continue;

            handled.Add(h);

            // Apply damage
            float damage = damagePerSecond * tickInterval;
            h.TakeDamage(damage, gameObject);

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
                    rb.AddForce((away + Vector3.up * 0.2f).normalized * knockback, ForceMode.VelocityChange);
                }
            }
        }
    }

    protected override void OnPressedWhileActive() { }

    protected override void OnInterrupted()
    {
        if (beam != null) beam.enabled = false;
        base.OnInterrupted();
    }

    protected override void OnDisable()
    {
        if (beam != null) beam.enabled = false;
        base.OnDisable();
    }

    void Finish()
    {
        if (beam != null) beam.enabled = false;
        base.Finish();
    }
}