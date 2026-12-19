using UnityEngine;
using StarterAssets;

// T-Rex enhanced triple chomp: larger cone, more healing, execute bonus.
public class GrimlockTrexStab : GrimlockMainAbility
{
    protected override void Awake()
    {
        base.Awake();
        stabRange = 6f;
        stabAngle = 90f;
        healPerStabPerTarget = 16f;
        stabDamage = 40f;
        executeHealBonus = 9f; // 16 + 9 = 25 on executes
        cooldownReductionPerHit = 0.5f;
        cooldownReductionPerSwing = 0.5f;
    }

    public override bool AllowedInAltForm(AltForm form) => true;
}