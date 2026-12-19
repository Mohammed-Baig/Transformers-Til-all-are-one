using UnityEngine;
using StarterAssets;

// T-Rex radial melee attack. All enemies in a radius around Grimlock take damage.
public class GrimlockTrexMelee : Ability
{
    [Header("Melee")]
    public float radius = 6f;
    public float damage = 40f;
    public float knockback = 8f;
    public Color attackColor = new Color(1f, 0.3f, 0.1f, 1f);

    [Header("Cooldown Reduction")]
    [Tooltip("Seconds of cooldown reduced per enemy hit by the melee.")]
    public float cooldownReductionPerHit = 0.5f;

    protected override string DisplayName => "T-Rex Bite";

    public GrimlockTrexMelee()
    {
        slot = AbilitySlot.Ability1;
        cooldown = 2f;
    }

    public override bool AllowedInAltForm(AltForm form) => true;

    protected override void Awake()
    {
        base.Awake();
        slot = AbilitySlot.Ability1;
        cooldown = 2f;
    }

    protected override void Activate()
    {
        DoMelee();
        Finish();
    }

    void DoMelee()
    {
        int myTeam = self != null ? self.team : 0;
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Collider[] hits = Physics.OverlapSphere(origin, radius, ~0, QueryTriggerInteraction.Ignore);
        var handled = new System.Collections.Generic.HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == myTeam || handled.Contains(h)) continue;
            handled.Add(h);

            float dealt = h.TakeDamage(damage, gameObject);
            if (dealt > 0f)
            {
                // Reduce cooldown of the chomp ability
                var chomp = GetComponent<GrimlockTrexChomp>();
                if (chomp != null) chomp.OnMeleeSwing();
            }

            if (knockback > 0f)
            {
                Vector3 away = h.transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                away.Normalize();
                Rigidbody rb = h.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic) rb.AddForce((away + Vector3.up * 0.3f).normalized * knockback, ForceMode.VelocityChange);
            }
        }

        // Visual
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = origin;
        sphere.transform.localScale = Vector3.one * radius * 2f;
        Destroy(sphere.GetComponent<Collider>());
        var r = sphere.GetComponent<Renderer>();
        if (r != null) r.material.color = new Color(attackColor.r, attackColor.g, attackColor.b, 0.3f);
        Destroy(sphere, 0.2f);
    }
}