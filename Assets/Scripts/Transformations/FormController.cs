using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// One entry in a character's list of alternate forms.
[Serializable]
public class FormSlot
{
    public string name = "Vehicle";
    [Tooltip("Drag a form PREFAB here: one with GroundVehicleForm (or another AltForm) on its root.")]
    public AltForm prefab;
    [Tooltip("Press to switch into this form. Press the same key again to go back to robot.")]
    public Key key = Key.T;
}

// Put this on a character's root. It loads each alt form prefab as a hidden child at startup,
// then switches between the robot and those forms. Everything that must survive a transform
// (health, abilities, input, camera) stays on the root, so nothing is lost when you switch.
// This replaces the old TransformAbility.
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ThirdPersonController))]
public class FormController : MonoBehaviour, IAbilityStatus
{
    [Header("Robot Form")]
    [Tooltip("Everything that makes up the robot's body, usually the 'Geometry' object. Hidden while in an alt form.")]
    public GameObject[] robotVisuals;
    [Header("Alt Forms")]
    public FormSlot[] altForms = new FormSlot[0];
    [Header("Manual Transform")]
    [Tooltip("Allow switching forms with the transform key. Turn off if forms should only change via code (e.g. ultimate).")]
    public bool allowManualTransform = true;
    public float transformCooldown = 1f;
    [Tooltip("Optional. A puff of smoke or flash spawned at the moment you switch.")]
    public GameObject transformEffectPrefab;

    // -1 means robot, otherwise the index into Alt Forms
    public int ActiveIndex { get; private set; } = -1;
    public bool IsRobot => ActiveIndex < 0;
    public AltForm ActiveForm => ActiveIndex >= 0 ? instances[ActiveIndex] : null;

    // (new form index, -1 = robot; velocity at the moment of switching). Handy for transform attacks later.
    public event Action<int, Vector3> FormChanged;

    private CharacterController controller;
    private ThirdPersonController tpc;
    private Health self;
    private StunStatus stun;
    private AltForm[] instances;
    private float robotHeight;
    private float robotRadius;
    private Vector3 robotCenter;
    private float nextTransformTime;
    private readonly List<Behaviour> lockedAbilities = new List<Behaviour>();

    public string AbilityName => "Form";
    public string Status
    {
        get
        {
            string text = IsRobot ? "ROBOT" : $"{altForms[ActiveIndex].name.ToUpper()} {ActiveForm.StatusText}";
            if (Time.time < nextTransformTime) text += $" (swap in {nextTransformTime - Time.time:0.0}s)";
            return text;
        }
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        tpc = GetComponent<ThirdPersonController>();
        self = GetComponent<Health>();

        // If no Robot Visuals were assigned, look for the Starter Assets body object by name
        bool hasVisuals = false;
        if (robotVisuals != null)
        {
            foreach (GameObject g in robotVisuals)
            {
                if (g != null) hasVisuals = true;
            }
        }

        if (!hasVisuals)
        {
            Transform geometry = transform.Find("Geometry");
            if (geometry != null)
            {
                robotVisuals = new[] { geometry.gameObject };
            }
            else
            {
                Debug.LogWarning("FormController: no Robot Visuals assigned and no child named 'Geometry' was found, so the robot won't hide in alt forms.");
            }
        }

        // Remember the robot's hitbox exactly as it's set up, so we can restore it later
        robotHeight = controller.height;
        robotRadius = controller.radius;
        robotCenter = controller.center;

        // Load every alt form now, hidden, so switching never has to spawn anything
        instances = new AltForm[altForms.Length];
        for (int i = 0; i < altForms.Length; i++)
        {
            if (altForms[i].prefab == null)
            {
                Debug.LogWarning($"FormController: Alt Form '{altForms[i].name}' has no prefab assigned.");
                continue;
            }

            AltForm form = Instantiate(altForms[i].prefab, transform);
            form.transform.localPosition = Vector3.zero;
            form.transform.localRotation = Quaternion.identity;
            form.gameObject.SetActive(false);
            instances[i] = form;
        }
    }

    void Update()
    {
        if (Time.time < nextTransformTime) return;
        if (self != null && self.IsDead) return;

        // A stunned character can't transform
        if (stun == null) stun = GetComponent<StunStatus>();
        if (stun != null && stun.IsStunned) return;

        if (!allowManualTransform) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        for (int i = 0; i < altForms.Length; i++)
        {
            if (instances[i] != null && altForms[i].key != Key.None && kb[altForms[i].key].wasPressedThisFrame)
            {
                // Same key again goes back to robot; another form's key goes straight to that form
                SwitchTo(i == ActiveIndex ? -1 : i);
                return;
            }
        }
    }

    // index -1 = robot
    public void SwitchTo(int index)
    {
        if (index == ActiveIndex) return;
        if (index >= instances.Length) return;
        if (index >= 0 && instances[index] == null) return;

        // Work out how we're moving right now, so the next form can keep the momentum
        Vector3 velocity = ActiveForm != null ? ActiveForm.Velocity : controller.velocity;
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        float yaw = flat.magnitude > 0.5f
            ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg
            : transform.eulerAngles.y;

        // Leave the current form
        if (ActiveForm != null)
        {
            ActiveForm.Exit();
            ActiveForm.gameObject.SetActive(false);
        }

        ActiveIndex = index;

        if (index < 0)
        {
            // Back to robot
            SetRobotVisible(true);
            ApplyHitbox(robotHeight, robotRadius, robotCenter);
            tpc.ControlsMovement = true;
            tpc.SetVerticalVelocity(velocity.y);

            // Keep the horizontal momentum too: it carries you forward and fades out over a moment
            tpc.AddExternalVelocity(new Vector3(velocity.x, 0f, velocity.z));
            SetAbilitiesLocked(false);
        }
        else
        {
            AltForm next = instances[index];
            SetRobotVisible(false);

            SetAbilitiesLocked(false);
            if (next.lockAbilities) SetAbilitiesLocked(true, next);

            // Keep ThirdPersonController movement unless the form explicitly opts out
            tpc.ControlsMovement = next.UsesThirdPersonMovement;
            ApplyHitbox(next.EffectiveHeight, next.hitboxRadius, new Vector3(0f, next.EffectiveHeight * 0.5f, 0f));
            next.gameObject.SetActive(true);
            next.Enter(velocity, yaw);
        }

        nextTransformTime = Time.time + 1f;

        if (transformEffectPrefab != null)
        {
            Instantiate(transformEffectPrefab, transform.position + Vector3.up, Quaternion.identity);
        }

        FormChanged?.Invoke(index, velocity);
    }

    // Locks (or unlocks) the character's other abilities: anything that shows up in the ability HUD,
    // like Siphon, Barrier, Hover/Slam and the hand shield. Whatever we lock, we unlock again later.
    void SetAbilitiesLocked(bool locked, AltForm form = null)
    {
        if (locked)
        {
            // Collect abilities from both the root and the active form
            var rootAbilities = GetComponents<IAbilityStatus>();
            var formAbilities = ActiveForm != null ? ActiveForm.GetComponentsInChildren<IAbilityStatus>() : new IAbilityStatus[0];

            var allAbilities = new List<IAbilityStatus>();
            foreach (var a in rootAbilities) allAbilities.Add(a);
            foreach (var a in formAbilities) allAbilities.Add(a);

            foreach (IAbilityStatus ability in allAbilities)
            {
                // Some abilities stay available in certain forms (like Optimus's slam from his truck)
                if (form != null && ability is Ability allowed && allowed.AllowedInAltForm(form)) continue;

                if (ability is Behaviour behaviour && behaviour != this && behaviour.enabled)
                {
                    behaviour.enabled = false;
                    lockedAbilities.Add(behaviour);
                }
            }
        }
        else
        {
            foreach (Behaviour behaviour in lockedAbilities)
            {
                if (behaviour != null) behaviour.enabled = true;
            }
            lockedAbilities.Clear();
        }
    }

    void SetRobotVisible(bool visible)
    {
        foreach (GameObject g in robotVisuals)
        {
            if (g != null) g.SetActive(visible);
        }
    }

    void ApplyHitbox(float height, float radius, Vector3 center)
    {
        controller.height = height;
        controller.radius = radius;
        controller.center = center;
    }
}