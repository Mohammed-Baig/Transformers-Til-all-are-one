using UnityEngine;
using StarterAssets;

// Optimus Prime's Axe Frenzy, in two parts:
//   1. The opener: he leaps forward and slams the ground where he lands, hitting every enemy in
//      the circle with damage, a short stun, and a defense shred.
//   2. The frenzy: for a few seconds he swings an axe instead of firing his blaster. Each swing
//      cleaves everything in front of him; the axe weapon asset decides the damage, the healing
//      he gets back from each hit (lifesteal), and the shred it applies.
//
// From robot form he leaps. From his vehicle form, if he's going fast enough, he transforms into a
// robot mid-drive and the vehicle's momentum carries him into the slam.
[RequireComponent(typeof(ThirdPersonController))]
public class AxeFrenzyAbility : Ability
{
    [Header("Leap")]
    [Tooltip("How high he jumps. Set to 0 (and Leap Speed to 0) for a slam in place.")]
    public float jumpHeight = 2.2f;
    [Tooltip("Forward speed of the leap from robot form. About 4.5 meters of travel at 14.")]
    public float leapSpeed = 14f;
    [Tooltip("Safety net: if he somehow never lands, slam anyway after this many seconds.")]
    public float maxAirTime = 2f;

    [Header("Slam")]
    public StrikeSettings slam = new StrikeSettings
    {
        radius = 5f,
        impactDelay = 0f,
        telegraphTime = 0f,
        impactDamage = 40f,
        knockback = 8f,
        stunDuration = 0.8f,
        stunImmunity = 3f,
        shredAmount = 0.2f,
        shredDuration = 6f,
        visual = StrikeVisual.Shockwave,
        color = new Color(1f, 0.75f, 0.25f, 1f)
    };

    [Header("Frenzy")]
    [Tooltip("The melee weapon he swings during the frenzy. Make one with Assets > Create > Transformers > Weapon, set its Kind to Melee, and give it lifesteal and shred. Leave empty for a slam with no frenzy.")]
    public WeaponData axeWeapon;
    [Tooltip("How long the axe stays out after the slam.")]
    public float frenzyDuration = 5f;
    [Tooltip("Optional. An axe model (any child object) that's shown only during the frenzy.")]
    public GameObject axeVisual;

    [Header("From Vehicle Form")]
    [Tooltip("Can he use this from his truck? Doing so transforms him into a robot and slams.")]
    public bool usableFromVehicle = true;
    [Tooltip("Minimum vehicle speed in meters per second. A truck's top speed is about 14 and boost is 24.")]
    public float minVehicleSpeed = 10f;

    [Header("Testing")]
    [Tooltip("Also stun yourself when the slam lands, so you can check what being stunned looks like.")]
    public bool stunSelfForTesting = false;

    private enum Phase { Leaping, Frenzy }

    private Phase phase;
    private ThirdPersonController controller;
    private FormController forms;
    private WeaponController weapons;
    private float startTime;
    private float frenzyEndTime;

    public AxeFrenzyAbility()
    {
        slot = AbilitySlot.Ability2;
        cooldown = 16f; // starts when the frenzy ends
    }

    protected override string DisplayName => "Axe Frenzy";

    protected override string ActiveStatus
    {
        get
        {
            if (phase == Phase.Leaping) return "LEAPING";
            return $"AXE {Mathf.Max(0f, frenzyEndTime - Time.time):0.0}s";
        }
    }

    public override string Status
    {
        get
        {
            bool inVehicle = forms != null && !forms.IsRobot;
            if (!IsActive && !OnCooldown && inVehicle)
            {
                if (!usableFromVehicle) return "locked in this form";

                if (VehicleSpeed() < minVehicleSpeed) return $"needs speed ({DisplayedSpeed(minVehicleSpeed):0}+)";
                return "READY (slam from vehicle)";
            }
            return base.Status;
        }
    }

    // The forms normally lock all abilities. This one stays available in a vehicle form.
    public override bool AllowedInAltForm(AltForm form)
    {
        return usableFromVehicle && form is GroundVehicleForm;
    }

    protected override void Awake()
    {
        base.Awake();
        controller = GetComponent<ThirdPersonController>();
        forms = GetComponent<FormController>();
        weapons = GetComponent<WeaponController>();

        if (axeVisual != null) axeVisual.SetActive(false);
    }

    protected override bool CanUse()
    {
        bool inRobot = forms == null || forms.IsRobot;

        // Once it has started it only counts as a robot (transforming mid-ability cancels it)
        if (IsActive) return inRobot;

        if (inRobot) return controller.Grounded;

        // From a vehicle: only when going fast enough
        return usableFromVehicle && VehicleSpeed() >= minVehicleSpeed;
    }

    protected override void Activate()
    {
        IsActive = true;
        phase = Phase.Leaping;
        startTime = Time.time;

        bool fromVehicle = forms != null && !forms.IsRobot;
        if (fromVehicle)
        {
            // Transform out of the vehicle mid-drive. The robot keeps the vehicle's momentum,
            // so the speed itself carries the leap and there's no extra push.
            forms.SwitchTo(-1);
        }

        controller.SetVerticalVelocity(Mathf.Sqrt(2f * jumpHeight * -controller.Gravity));

        if (!fromVehicle)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            controller.AddExternalVelocity(forward * leapSpeed);
        }
    }

    protected override void Tick()
    {
        if (phase == Phase.Leaping)
        {
            float airTime = Time.time - startTime;

            // Wait a moment before checking for the ground so we don't "land" the instant we jump
            if ((controller.Grounded && airTime > 0.25f) || airTime >= maxAirTime)
            {
                Slam();
            }
            return;
        }

        if (Time.time >= frenzyEndTime) EndFrenzy();
    }

    protected override void OnInterrupted()
    {
        RemoveAxe();
    }

    void Slam()
    {
        int team = self != null ? self.team : 0;
        GroundStrike.Spawn(slam, transform.position, team, gameObject);

        if (stunSelfForTesting && self != null) StunStatus.TryApply(self, slam.stunDuration, 0f);

        StartFrenzy();
    }

    // The slam is done: pull out the axe
    void StartFrenzy()
    {
        if (axeWeapon == null || weapons == null)
        {
            Debug.LogWarning("AxeFrenzyAbility: no Axe Weapon assigned (or no WeaponController), so there's no frenzy after the slam.");
            Finish();
            return;
        }

        phase = Phase.Frenzy;
        frenzyEndTime = Time.time + frenzyDuration;
        weapons.SetTemporaryWeapon(axeWeapon);
        if (axeVisual != null) axeVisual.SetActive(true);
    }

    void EndFrenzy()
    {
        RemoveAxe();
        Finish();
    }

    void RemoveAxe()
    {
        if (weapons != null) weapons.ClearTemporaryWeapon();
        if (axeVisual != null) axeVisual.SetActive(false);
    }

    float VehicleSpeed()
    {
        if (forms == null || forms.ActiveForm == null) return 0f;

        Vector3 velocity = forms.ActiveForm.Velocity;
        velocity.y = 0f;
        return velocity.magnitude;
    }

    // Shown in the same units as the speedometer
    float DisplayedSpeed(float metersPerSecond)
    {
        GroundVehicleForm vehicle = forms != null ? forms.ActiveForm as GroundVehicleForm : null;
        float multiplier = vehicle != null ? vehicle.speedDisplayMultiplier : 3.6f;
        return metersPerSecond * multiplier;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.25f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, slam.radius);
    }
}