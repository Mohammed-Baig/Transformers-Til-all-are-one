using UnityEngine;
using StarterAssets;

// Grimlock's T-Rex alternate form. Keeps robot movement, gains extra health.
// Abilities on this form's prefab are only active while the form is active.
public class GrimlockTrexForm : AltForm
{
    [Header("Health")]
    [Tooltip("Max health while in T-Rex form.")]
    public float trexMaxHealth = 500f;

    [Header("Speed Control")]
    [Tooltip("Multiplier for movement speed in T-Rex form.")]
    public float moveSpeedMultiplier = 0.8f;

    [Header("Muzzle")]
    [Tooltip("Optional: child Transform on T-Rex head for fire breath origin.")]
    public Transform muzzlePoint;

    private Health rootHealth;
    private float originalMaxHealth;

    public override Vector3 Velocity
    {
        get
        {
            var cc = GetComponentInParent<CharacterController>();
            if (cc != null)
            {
                Vector3 baseVel = cc.velocity;
                return baseVel * moveSpeedMultiplier;
            }
            return Vector3.zero;
        }
    }

    public override bool UsesThirdPersonMovement => true;

    public override void Enter(Vector3 velocity, float yaw)
    {
        Bind();
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        var cc = GetComponentInParent<CharacterController>();
        if (cc != null)
        {
            cc.height = EffectiveHeight;
            cc.radius = hitboxRadius;
            cc.center = new Vector3(0f, EffectiveHeight * 0.5f, 0f);
        }
        if (rootHealth != null)
        {
            originalMaxHealth = rootHealth.maxHealth;
            rootHealth.maxHealth = trexMaxHealth;
            rootHealth.SetCurrent(trexMaxHealth);
        }
        // Weapon override is handled by FormController's ActiveWeapon property
    }

    public override void Exit()
    {
        if (rootHealth != null)
        {
            rootHealth.maxHealth = originalMaxHealth;
            rootHealth.SetCurrent(Mathf.Min(rootHealth.Current, originalMaxHealth));
        }
    }

    void Bind()
    {
        rootHealth = GetComponentInParent<Health>();
    }
}
