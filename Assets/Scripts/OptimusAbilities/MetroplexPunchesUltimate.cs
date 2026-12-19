using UnityEngine;

// Optimus Prime's ultimate. Press the key (with a full meter) to enter aim mode, left-click to
// call Metroplex down on the spot under your reticle. He lands three punches on it, about a second
// apart, each one with its own warning ring. Cancel by pressing the key again: the meter is refunded.
// Only the click spends the charge for good.
// Each punch is its own set of numbers in the list below, so you can change how many there are,
// how hard each one hits, and when they land.
public class MetroplexPunchesUltimate : UltimateAbility
{
    [Header("Aiming")]
    [Tooltip("How far from Optimus Metroplex can be called in.")]
    public float aimRange = 45f;
    public Color previewColor = new Color(0.6f, 0.75f, 1f, 1f);

    [Header("Punches (in order)")]
    public StrikeSettings[] punches = new StrikeSettings[]
    {
        new StrikeSettings
        {
            radius = 7f, impactDelay = 1.4f, telegraphTime = 1f,
            impactDamage = 40f, knockback = 6f,
            visual = StrikeVisual.FallingFist, color = new Color(0.55f, 0.65f, 0.85f, 1f)
        },
        new StrikeSettings
        {
            radius = 7f, impactDelay = 2.4f, telegraphTime = 1f,
            impactDamage = 40f, knockback = 6f,
            visual = StrikeVisual.FallingFist, color = new Color(0.55f, 0.65f, 0.85f, 1f)
        },
        new StrikeSettings
        {
            radius = 8f, impactDelay = 3.4f, telegraphTime = 1f,
            impactDamage = 100f, knockback = 12f, destroysStructures = true,
            visual = StrikeVisual.FallingFist, color = new Color(0.85f, 0.45f, 0.35f, 1f)
        }
    };

    private readonly GroundTargeter targeter = new GroundTargeter();

    protected override string DisplayName => "Metroplex";
    protected override string ActiveStatus => $"AIMING: click to call Metroplex, {AbilityInput.Label(slot)} to cancel";

    // While aiming, the weapon stays quiet so the confirming click doesn't also fire a shot
    public override bool BlocksAttacking => targeter.BlocksAttacking;

    // The meter has already been emptied by the press, so cancelling gives it back
    protected override void OnUltimateStart()
    {
        float widest = 0f;
        foreach (StrikeSettings p in punches) widest = Mathf.Max(widest, p.radius);

        targeter.Begin(widest, aimRange, previewColor);
    }

    protected override void Tick()
    {
        if (!targeter.Update(transform)) return;

        // Confirmed: every punch is called now; each one lands on its own timer
        int team = self != null ? self.team : 0;
        foreach (StrikeSettings p in punches)
        {
            GroundStrike.Spawn(p, targeter.Point, team, gameObject);
        }

        targeter.End();
        Finish();
    }

    protected override void OnPressedWhileActive()
    {
        targeter.End();
        IsActive = false;
        AddCharge(chargeMax);
    }

    protected override void OnInterrupted()
    {
        targeter.End();
        AddCharge(chargeMax);
    }
}
