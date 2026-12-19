using System.Collections.Generic;
using UnityEngine;

// Base class for any alternate form: vehicle, jet, beast...
// Put a subclass (like GroundVehicleForm) on the ROOT of a form prefab, then drag that
// prefab into a character's FormController. The form is self-contained: while it's
// active, it drives the character's CharacterController itself.
public abstract class AltForm : MonoBehaviour
{
    [Header("Camera (optional)")]
    [Tooltip("Optional camera offset when in this form. (x, y, z) in world units.")]
    public Vector3 cameraOffset = Vector3.zero;

    [Header("Hitbox (applied to the character's CharacterController in this form)")]
    public float hitboxRadius = 0.8f;
    [Tooltip("Can't be less than twice the radius.")]
    public float hitboxHeight = 1.6f;

    [Header("Model")]
    [Tooltip("Turns off any colliders on the form's model, so the CharacterController is the only hitbox.")]
    public bool disableModelColliders = true;

    [Header("Abilities")]
    [Tooltip("Locks the character's other abilities (siphon, barrier, hover, shield...) while in this form.")]
    public bool lockAbilities = true;
    [Tooltip("Abilities available ONLY in this form. These replace/disable robot abilities while active.")]
    public Ability[] abilityOverrides;

    [Header("Weapon (optional)")]
    [Tooltip("A different weapon to use in this form, like a tank's heavy cannon. Leave empty to keep the character's normal weapon.")]
    public WeaponData weaponOverride;

    public float EffectiveHeight => Mathf.Max(hitboxHeight, hitboxRadius * 2f);

    // Current velocity in world space. Used to carry momentum from one form to the next.
    public abstract Vector3 Velocity { get; }

    // Text shown in the ability HUD while in this form (for example, boost remaining).
    public virtual string StatusText => "";

    // Called when switching INTO this form. velocity = how the character was moving,
    // yaw = which way it should face.
    public abstract void Enter(Vector3 velocity, float yaw);

    // Called when switching OUT of this form.
    public virtual void Exit() { }

    // Should the ThirdPersonController keep controlling movement in this form?
    // Vehicle forms override to false; beast/humanoid forms can keep it true.
    public virtual bool UsesThirdPersonMovement => false;

    protected virtual void Awake()
    {
        if (!disableModelColliders) return;

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
        }
    }

    void OnValidate()
    {
        hitboxHeight = Mathf.Max(hitboxHeight, hitboxRadius * 2f);
    }
}