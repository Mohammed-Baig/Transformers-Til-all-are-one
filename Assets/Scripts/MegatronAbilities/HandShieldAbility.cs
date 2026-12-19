using UnityEngine;

// Hold the slot's input (right-click by default) to raise a physical shield in front of you.
// It has its own health: it soaks up damage while raised, slowly recharges while lowered, and
// if it's broken it stays down for a few seconds before coming back at full strength.
public class HandShieldAbility : Ability
{
    [Header("Shield")]
    [Tooltip("Width, height, thickness.")]
    public Vector3 size = new Vector3(3f, 2.2f, 0.25f);
    [Tooltip("Where the shield sits relative to the character: X = right, Y = up, Z = forward.")]
    public Vector3 offset = new Vector3(0f, 1.2f, 1.4f);
    public float shieldHealth = 200f;
    public float regenPerSecond = 25f;
    [Tooltip("Seconds the shield stays down after being broken.")]
    public float brokenCooldown = 6f;
    public Color color = new Color(0.3f, 0.6f, 1f);

    [Header("Attacking")]
    [Tooltip("On = the character can't fire its weapon while the shield is up (Optimus). Off = it can (Megatron).")]
    public bool blocksAttacking = false;

    private Health shield;
    private GameObject shieldObject;
    private bool broken;
    private float brokenUntil;

    public HandShieldAbility()
    {
        slot = AbilitySlot.Secondary;
        cooldown = 0f;
    }

    protected override string DisplayName => "Hand Shield";

    public override bool BlocksAttacking => blocksAttacking && IsActive;

    public override string Status
    {
        get
        {
            if (broken) return $"BROKEN {Mathf.Max(0f, brokenUntil - Time.time):0.0}s";
            if (IsActive) return $"UP {shield.Current:0} hp";
            return $"{shield.Current:0}/{shield.maxHealth:0} hp";
        }
    }

    protected override void Awake()
    {
        base.Awake();

        shieldObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shieldObject.name = "HandShield";
        shieldObject.transform.SetParent(transform, false);
        shieldObject.transform.localPosition = offset;
        shieldObject.transform.localRotation = Quaternion.identity;
        shieldObject.transform.localScale = size;

        Renderer r = shieldObject.GetComponent<Renderer>();
        if (r != null) r.material.color = color;

        shield = shieldObject.AddComponent<Health>();
        shield.Configure(shieldHealth, self != null ? self.team : 0);
        shield.drainable = false;
        shield.barHeight = size.y * 0.5f + 0.3f;
        shield.Died += OnShieldBroken;

        shieldObject.SetActive(false);
    }

    // Hold-to-use abilities replace the normal press-to-activate Update
    protected override void Update()
    {
        bool wantUp = !IsDead && !IsStunned && AbilityInput.IsHeld(slot);

        if (broken && Time.time >= brokenUntil)
        {
            broken = false;
            shield.Revive(1f);
        }

        bool up = wantUp && !broken;
        if (shieldObject.activeSelf != up) shieldObject.SetActive(up);
        IsActive = up;

        // Recharge while lowered
        if (!up && !broken && shield.Current < shield.maxHealth)
        {
            shield.Heal(regenPerSecond * Time.deltaTime);
        }
    }

    // Not used: this ability works by holding the input (see Update)
    protected override void Activate() { }

    // Locked out (for example by transforming): lower the shield
    protected override void OnInterrupted()
    {
        if (shieldObject != null) shieldObject.SetActive(false);
    }

    void OnShieldBroken(Health h)
    {
        broken = true;
        brokenUntil = Time.time + brokenCooldown;
        shieldObject.SetActive(false);
    }
}