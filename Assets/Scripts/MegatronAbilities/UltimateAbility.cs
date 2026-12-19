using UnityEngine;

// Base class for ultimates. Instead of a cooldown, an ultimate has a charge meter that fills
// over time and by dealing and taking damage. At full charge, pressing the Ultimate slot uses it
// and empties the meter. Subclasses fill in OnUltimateStart() and Tick() (and call Finish() when
// they're done), the same as any other ability.
//
// Damage counts as "dealt by this character" when Health.TakeDamage is called with this
// character (or one of its child objects) as the source.
public abstract class UltimateAbility : Ability
{
    [Header("Ultimate Charge")]
    public float chargeMax = 100f;
    [Tooltip("Charge the ultimate starts with. Set it to the max while testing.")]
    public float startingCharge = 0f;
    [Tooltip("Charge gained per second, just for being alive.")]
    public float chargePerSecond = 1f;
    [Tooltip("Charge per point of damage this character deals.")]
    public float chargePerDamageDealt = 0.1f;
    [Tooltip("Charge per point of damage this character takes.")]
    public float chargePerDamageTaken = 0.05f;
    [Tooltip("Keep charging while the ultimate is running?")]
    public bool chargeWhileActive = false;

    public float Charge { get; private set; }
    public bool IsCharged => Charge >= chargeMax;
    public float ChargePercent => chargeMax > 0f ? Charge / chargeMax : 1f;

    protected UltimateAbility()
    {
        slot = AbilitySlot.Ultimate;
        cooldown = 0f;
    }

    public override string Status
    {
        get
        {
            if (IsActive) return ActiveStatus;
            if (IsCharged) return "READY";
            return $"charging {ChargePercent * 100f:0}%";
        }
    }

    public void AddCharge(float amount)
    {
        Charge = Mathf.Clamp(Charge + amount, 0f, chargeMax);
    }

    // ---------- What an ultimate fills in ----------

    // The ultimate just started (the meter has already been emptied and IsActive is on).
    protected abstract void OnUltimateStart();

    // ---------- Ability hooks ----------

    // Needs a full meter to start. Once running, it's always allowed to keep going.
    protected override bool CanUse()
    {
        return IsActive || IsCharged;
    }

    protected override void Activate()
    {
        Charge = 0f;
        IsActive = true;
        OnUltimateStart();
    }

    // ---------- Charging ----------

    protected override void Awake()
    {
        base.Awake();
        Charge = Mathf.Clamp(startingCharge, 0f, chargeMax);
    }

    protected virtual void OnEnable()
    {
        Health.AnyDamaged += OnAnyDamaged;
    }

    protected override void OnDisable()
    {
        Health.AnyDamaged -= OnAnyDamaged;
        base.OnDisable();
    }

    protected override void Update()
    {
        // The slow trickle
        if (!IsDead && (!IsActive || chargeWhileActive))
        {
            AddCharge(chargePerSecond * Time.deltaTime);
        }

        base.Update();
    }

    void OnAnyDamaged(Health victim, float amount, GameObject source)
    {
        if (IsDead || (IsActive && !chargeWhileActive)) return;

        if (victim == self)
        {
            AddCharge(amount * chargePerDamageTaken);
            return;
        }

        bool dealtByUs = source != null && (source == gameObject || source.transform.IsChildOf(transform));
        if (dealtByUs) AddCharge(amount * chargePerDamageDealt);
    }
}
