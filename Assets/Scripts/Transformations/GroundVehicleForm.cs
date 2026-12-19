using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

// An arcade-style ground vehicle (tank, car, truck, bike...). Put this on the root of a
// vehicle form prefab and tune the numbers: a tank and a sports car are the same script
// with different values.
//
// Steering works like the robot form: aim the camera where you want to go and press WASD.
// The vehicle turns toward that direction at a limited turn rate and builds up speed.
// Hold Shift to boost. Hitting enemies at speed rams them.
public class GroundVehicleForm : AltForm
{
    [Header("Driving")]
    public float maxSpeed = 14f;
    public float boostSpeed = 24f;
    public float acceleration = 18f;
    public float braking = 30f;
    [Tooltip("Degrees per second the vehicle can turn at low speed.")]
    public float turnRate = 220f;
    [Range(0.1f, 1f)]
    [Tooltip("Turn rate multiplier at top speed. Lower = wider turns when going fast.")]
    public float highSpeedTurnFactor = 0.45f;
    [Range(0f, 1f)]
    [Tooltip("How much top speed you keep while pointed the wrong way. Lower = you slow down more for U-turns.")]
    public float misalignedSpeedFactor = 0.3f;
    public float gravity = -20f;

    [Header("Boost (hold Shift)")]
    [Tooltip("Seconds of boost in a full meter.")]
    public float boostDuration = 2f;
    [Tooltip("Seconds of boost regained per second while not boosting.")]
    public float boostRecharge = 0.5f;

    [Header("Ram")]
    [Tooltip("Minimum speed for the front of the vehicle to hurt things.")]
    public float ramMinSpeed = 10f;
    public float ramDamage = 25f;
    public float ramKnockback = 12f;
    [Tooltip("Seconds before the same target can be rammed again.")]
    public float ramHitCooldown = 0.8f;
    [Tooltip("Where the ram zone sits, relative to the vehicle: X = right, Y = up, Z = forward.")]
    public Vector3 ramBoxCenter = new Vector3(0f, 0.7f, 1.2f);
    public Vector3 ramBoxSize = new Vector3(2f, 1.4f, 1.2f);

    [Header("Speedometer")]
    public bool showSpeedometer = true;
    [Tooltip("Converts meters per second into the number shown. 3.6 = km/h, 2.237 = mph.")]
    public float speedDisplayMultiplier = 3.6f;
    public string speedUnit = "km/h";

    private GUIStyle speedStyle;
    private GUIStyle unitStyle;

    private bool bound;
    private CharacterController controller;
    private StarterAssetsInputs input;
    private ThirdPersonController tpc;
    private Health rootHealth;
    private Transform rootTransform;
    private Camera cam;

    private float speed;
    private float yaw;
    private float verticalVelocity;
    private float boostMeter;
    private readonly Dictionary<Component, float> lastHitTime = new Dictionary<Component, float>();

    public override Vector3 Velocity
    {
        get
        {
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return forward * speed + Vector3.up * verticalVelocity;
        }
    }

    public override string StatusText => $"boost {boostMeter / boostDuration * 100f:0}%";

    public override void Enter(Vector3 velocity, float entryYaw)
    {
        Bind();

        yaw = entryYaw;
        speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        verticalVelocity = velocity.y;
        rootTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public override void Exit()
    {
        lastHitTime.Clear();
    }

    // Finds the character this form is attached to. Done on first use, once we're parented.
    void Bind()
    {
        if (bound) return;
        bound = true;

        controller = GetComponentInParent<CharacterController>();
        input = GetComponentInParent<StarterAssetsInputs>();
        tpc = GetComponentInParent<ThirdPersonController>();
        rootHealth = GetComponentInParent<Health>();
        rootTransform = controller.transform;
        cam = Camera.main;
        boostMeter = boostDuration;
    }

    void Update()
    {
        if (!bound) return;

        float dt = Time.deltaTime;

        bool locked = tpc != null && tpc.InputLocked; // stunned
        Vector2 move = (input != null && !locked) ? input.move : Vector2.zero;
        bool hasInput = move.sqrMagnitude > 0.01f;
        bool boosting = hasInput && input != null && input.sprint && boostMeter > 0f;

        // --- Steering and speed ---
        float targetSpeed = 0f;
        if (hasInput)
        {
            float camYaw = cam != null ? cam.transform.eulerAngles.y : yaw;
            Vector3 desired = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(move.x, 0f, move.y).normalized;
            float targetYaw = Mathf.Atan2(desired.x, desired.z) * Mathf.Rad2Deg;

            float turnFactor = Mathf.Lerp(1f, highSpeedTurnFactor, Mathf.Clamp01(speed / maxSpeed));
            yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, turnRate * turnFactor * dt);

            // The more we're pointed where the player wants to go, the more speed we keep
            Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float alignment = Mathf.Clamp01(Vector3.Dot(facing, desired));
            float topSpeed = boosting ? boostSpeed : maxSpeed;
            targetSpeed = topSpeed * Mathf.Lerp(misalignedSpeedFactor, 1f, alignment);
        }

        float rate = targetSpeed > speed ? acceleration : braking;
        speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt);

        // --- Boost meter ---
        if (boosting) boostMeter = Mathf.Max(0f, boostMeter - dt);
        else boostMeter = Mathf.Min(boostDuration, boostMeter + boostRecharge * dt);

        // --- Gravity ---
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;

        // --- Move ---
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        rootTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
        controller.Move((forward * speed + Vector3.up * verticalVelocity) * dt);

        // If we ran into a wall, lose speed instead of grinding against it at full throttle
        Vector3 actual = controller.velocity;
        actual.y = 0f;
        if (actual.magnitude < speed) speed = Mathf.Lerp(speed, actual.magnitude, 10f * dt);

        CheckRam();
    }

    void CheckRam()
    {
        if (speed < ramMinSpeed) return;

        Vector3 center = transform.TransformPoint(ramBoxCenter);
        Collider[] hits = Physics.OverlapBox(center, ramBoxSize * 0.5f, transform.rotation, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            if (c.transform.IsChildOf(rootTransform)) continue;

            Health h = c.GetComponentInParent<Health>();
            if (h != null)
            {
                if (h.IsDead || (rootHealth != null && h.team == rootHealth.team)) continue;
                if (CanHit(h)) h.TakeDamage(ramDamage, rootTransform.gameObject);
            }

            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.GetComponent<Projectile>() == null && CanHit(rb))
            {
                Vector3 direction = (transform.forward + Vector3.up * 0.3f).normalized;
                rb.AddForce(direction * ramKnockback, ForceMode.Impulse);
            }
        }
    }

    // Each target can only be hit once per ramHitCooldown
    bool CanHit(Component target)
    {
        if (lastHitTime.TryGetValue(target, out float last) && Time.time - last < ramHitCooldown) return false;
        lastHitTime[target] = Time.time;
        return true;
    }

    void OnDisable()
    {
        lastHitTime.Clear();
    }

    void OnGUI()
    {
        if (!bound || !showSpeedometer || Event.current.type != EventType.Repaint) return;

        float s = Screen.height / 1080f;
        float width = 340f * s;
        float x = Screen.width - width - 40f * s;
        float y = Screen.height - 200f * s;
        Color orange = new Color(1f, 0.6f, 0.15f);
        bool overNormalTop = speed > maxSpeed * 1.02f;

        if (speedStyle == null)
        {
            speedStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
            unitStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight };
        }
        speedStyle.fontSize = Mathf.RoundToInt(72f * s);
        speedStyle.normal.textColor = overNormalTop ? orange : Color.white;
        unitStyle.fontSize = Mathf.RoundToInt(24f * s);
        unitStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(x, y, width, 90f * s), $"{speed * speedDisplayMultiplier:0}", speedStyle);
        GUI.Label(new Rect(x, y + 88f * s, width, 30f * s), speedUnit, unitStyle);

        Color old = GUI.color;

        // Speed bar. The white tick marks where boost speed begins.
        Rect bar = new Rect(x, y + 125f * s, width, 14f * s);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = overNormalTop ? orange : Color.white;
        GUI.DrawTexture(new Rect(bar.x + 2f, bar.y + 2f, (bar.width - 4f) * Mathf.Clamp01(speed / boostSpeed), bar.height - 4f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        GUI.DrawTexture(new Rect(bar.x + bar.width * (maxSpeed / boostSpeed) - 1f, bar.y - 3f * s, 2f, bar.height + 6f * s), Texture2D.whiteTexture);

        // Boost meter
        Rect boostBar = new Rect(x, y + 146f * s, width, 8f * s);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(boostBar, Texture2D.whiteTexture);
        GUI.color = new Color(0.3f, 0.9f, 1f);
        GUI.DrawTexture(new Rect(boostBar.x + 1f, boostBar.y + 1f, (boostBar.width - 2f) * Mathf.Clamp01(boostMeter / boostDuration), boostBar.height - 2f), Texture2D.whiteTexture);

        GUI.color = old;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(ramBoxCenter, ramBoxSize);
    }
}