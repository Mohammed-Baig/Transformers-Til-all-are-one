using UnityEngine;

// Optimus Prime's orbital laser. Press the key to enter aim mode, left-click to call it down on
// the spot under your reticle (press the key again to cancel, which costs nothing). A warning ring
// fills in, then a beam lands: burst damage, a burn that lingers on anyone who stays, and any enemy
// barriers or shields in the circle are destroyed.
// All the numbers live in the Strike settings below.
public class OrbitalLaserAbility : Ability
{
    [Header("Aiming")]
    [Tooltip("How far from Optimus the laser can be called down.")]
    public float aimRange = 40f;
    public Color previewColor = new Color(1f, 0.55f, 0.25f, 1f);

    [Header("Laser")]
    public StrikeSettings strike = new StrikeSettings
    {
        radius = 4.5f,
        impactDelay = 1.5f,
        telegraphTime = 1.5f,
        impactDamage = 120f,
        burnDamagePerSecond = 25f,
        burnDuration = 3f,
        destroysStructures = true,
        visual = StrikeVisual.SkyBeam,
        color = new Color(1f, 0.35f, 0.15f, 1f)
    };

    private readonly GroundTargeter targeter = new GroundTargeter();

    public OrbitalLaserAbility()
    {
        slot = AbilitySlot.Ability3;
        cooldown = 25f;
    }

    protected override string DisplayName => "Orbital Laser";
    protected override string ActiveStatus => $"AIMING: click to fire, {AbilityInput.Label(slot)} to cancel";

    // While aiming, the weapon stays quiet so the confirming click doesn't also fire a shot
    public override bool BlocksAttacking => targeter.BlocksAttacking;

    // Pressing the key enters aim mode
    protected override void Activate()
    {
        IsActive = true;
        targeter.Begin(strike.radius, aimRange, previewColor);
    }

    protected override void Tick()
    {
        if (!targeter.Update(transform)) return;

        // Confirmed: call it down, and only now does the cooldown start
        int team = self != null ? self.team : 0;
        GroundStrike.Spawn(strike, targeter.Point, team, gameObject);
        targeter.End();
        Finish();
    }

    // Pressing the key again while aiming cancels, with no cooldown spent
    protected override void OnPressedWhileActive()
    {
        targeter.End();
        IsActive = false;
    }

    protected override void OnInterrupted()
    {
        targeter.End();
    }
}
