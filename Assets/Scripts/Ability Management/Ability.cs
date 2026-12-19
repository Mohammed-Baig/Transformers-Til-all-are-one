using UnityEngine;

// Base class for every ability. It handles the boring parts once: reading the input for the
// ability's slot, the cooldown, not working while dead, cleaning up when interrupted, and the
// HUD line. A new ability only has to say what it does.
//
// Instant ability (like placing a wall):
//     Activate() { DoTheThing(); StartCooldown(); }
//
// Ability that lasts a while (like a siphon):
//     Activate() { IsActive = true; ... }     Tick() { ...each frame...; when done: Finish(); }
//
// Abilities that implement IAbilityStatus (all of these do) are listed on the debug HUD and are
// locked automatically in alt forms that have "Lock Abilities" ticked.
public abstract class Ability : MonoBehaviour, IAbilityStatus
{
    [Header("Ability")]
    [Tooltip("Which input triggers this ability. Every character uses the same input for the same slot, so abilities can move between characters without rebinding.")]
    public AbilitySlot slot = AbilitySlot.Ability1;

    [Tooltip("Seconds before the ability can be used again.")]
    public float cooldown = 10f;

    protected Health self;
    private float nextUseTime;

    public bool IsActive { get; protected set; }
    public bool OnCooldown => Time.time < nextUseTime;
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);

    // Reduce cooldown by seconds. Cannot go below "ready right now".
    protected void ReduceCooldown(float seconds)
    {
        nextUseTime = Mathf.Max(Time.time, nextUseTime - seconds);
    }

    // Reset cooldown entirely.
    protected void ResetCooldown()
    {
        nextUseTime = Time.time;
    }
    protected bool IsDead => self != null && self.IsDead;

    // While stunned, an ability can't be started. (One that's already running carries on.)
    private StunStatus stun;
    protected bool IsStunned
    {
        get
        {
            if (stun == null) stun = GetComponent<StunStatus>();
            return stun != null && stun.IsStunned;
        }
    }

    // ---------- What the HUD shows ----------

    protected abstract string DisplayName { get; }
    public string AbilityName => $"{DisplayName} [{AbilityInput.Label(slot)}]";

    public virtual string Status
    {
        get
        {
            if (IsActive) return ActiveStatus;
            if (OnCooldown) return $"cooldown {CooldownRemaining:0.0}s";
            return "READY";
        }
    }

    protected virtual string ActiveStatus => "ACTIVE";

    // True while this ability wants the character's weapon to stay quiet (a raised shield,
    // or an aim mode that uses the click to confirm). WeaponController checks this.
    public virtual bool BlocksAttacking => false;

    // Can this ability keep working while the character is in this alt form? Normally not: forms lock
    // their character's abilities. An ability can opt in (Optimus's axe slam works from his truck).
    public virtual bool AllowedInAltForm(AltForm form) { return false; }

    // ---------- What an ability fills in ----------

    // The ability was triggered (input pressed, off cooldown, allowed to use).
    protected abstract void Activate();

    // Runs every frame while IsActive is true.
    protected virtual void Tick() { }

    // The input was pressed again while the ability was already active (hover -> slam).
    protected virtual void OnPressedWhileActive() { }

    // Extra rule for when the ability may be used. If this turns false while active, the ability is interrupted.
    protected virtual bool CanUse() { return true; }

    // The ability was cut short (died, locked out by a form change...). Clean up here.
    protected virtual void OnInterrupted() { }

    // ---------- Helpers for subclasses ----------

    protected void StartCooldown()
    {
        nextUseTime = Time.time + cooldown;
    }

    // End the ability normally and start the cooldown.
    protected void Finish()
    {
        IsActive = false;
        StartCooldown();
    }

    public void Interrupt()
    {
        if (!IsActive) return;

        OnInterrupted();
        Finish();
    }

    // ---------- Unity ----------

    protected virtual void Awake()
    {
        self = GetComponent<Health>();
    }

    protected virtual void Update()
    {
        if (IsDead || (IsActive && !CanUse()))
        {
            Interrupt();
            return;
        }

        if (AbilityInput.WasPressed(slot))
        {
            if (IsActive) OnPressedWhileActive();
            else if (!OnCooldown && CanUse() && !IsStunned) Activate();
        }

        if (IsActive) Tick();
    }

    // Also runs when a form locks this ability out
    protected virtual void OnDisable()
    {
        Interrupt();
    }
}