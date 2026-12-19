using System.Collections.Generic;
using UnityEngine;

// Optimus Prime's War Cry. For a few seconds, a circle around him rallies every ally inside it,
// himself included. While you're in the circle you:
//   - recover health over time
//   - take less damage
//   - deal more damage
// The circle follows Optimus. The buffs are re-applied every fraction of a second and fade shortly
// after you step out of it, so there's no need to track who is "in" or "out".
public class WarCryAbility : Ability
{
    [Header("War Cry")]
    public float radius = 10f;
    public float duration = 5f;
    [Tooltip("Health each ally in the circle recovers per second.")]
    public float healPerSecond = 10f;
    [Range(0f, 0.9f)]
    [Tooltip("Fraction of incoming damage removed. 0.3 = 30% less damage taken.")]
    public float damageReduction = 0.3f;
    [Tooltip("Extra damage allies deal. 0.25 = 25% more.")]
    public float damageBonus = 0.25f;

    [Header("Timing")]
    [Tooltip("Seconds between each rally (heal + buff refresh).")]
    public float tickInterval = 0.25f;
    [Tooltip("Seconds the buffs last after an ally leaves the circle.")]
    public float buffLinger = 0.5f;

    [Header("Visuals")]
    public Color ringColor = new Color(1f, 0.75f, 0.2f, 1f);

    private float endTime;
    private float nextTickTime;
    private LineRenderer ring;
    private static Material ringMaterial;

    public WarCryAbility()
    {
        slot = AbilitySlot.Ability1;
        cooldown = 16f;
    }

    protected override string DisplayName => "War Cry";
    protected override string ActiveStatus => $"ACTIVE {Mathf.Max(0f, endTime - Time.time):0.0}s";

    protected override void Activate()
    {
        IsActive = true;
        endTime = Time.time + duration;
        nextTickTime = Time.time; // rally right away
        CreateRing();
    }

    protected override void Tick()
    {
        if (Time.time >= endTime)
        {
            DestroyRing();
            Finish();
            return;
        }

        UpdateRing();

        if (Time.time >= nextTickTime)
        {
            nextTickTime = Time.time + tickInterval;
            Rally();
        }
    }

    protected override void OnInterrupted()
    {
        DestroyRing();
    }

    // Heals and buffs every ally in the circle (Optimus himself is one of them)
    void Rally()
    {
        int myTeam = self != null ? self.team : 0;
        Collider[] hits = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> handled = new HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team != myTeam) continue;
            if (!h.drainable) continue;                 // walls and shields aren't rallied
            if (!handled.Add(h)) continue;

            h.Heal(healPerSecond * tickInterval);

            // Keyed by this ability, so re-applying just refreshes the same buff instead of stacking it
            StatModifiers.Apply(h, this, 1f + damageBonus, 1f - damageReduction, tickInterval + buffLinger);
        }
    }

    // ---------- The circle on the ground ----------

    void CreateRing()
    {
        GameObject go = new GameObject("WarCryRing");
        ring = go.AddComponent<LineRenderer>();
        ring.loop = true;
        ring.positionCount = 48;
        ring.useWorldSpace = true;
        ring.widthMultiplier = 0.35f;

        Material mat = GetRingMaterial();
        if (mat != null) ring.material = mat;

        UpdateRing();
    }

    void UpdateRing()
    {
        if (ring == null) return;

        // A gentle pulse so the circle feels alive, fading out over the last second
        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
        float fade = Mathf.Clamp01((endTime - Time.time) / 1f);
        Color c = new Color(ringColor.r, ringColor.g, ringColor.b, ringColor.a * Mathf.Lerp(0.2f, 1f, fade));
        ring.startColor = c;
        ring.endColor = c;

        Vector3 center = transform.position + Vector3.up * 0.15f;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i / (float)ring.positionCount * Mathf.PI * 2f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius * pulse;
            ring.SetPosition(i, center + offset);
        }
    }

    void DestroyRing()
    {
        if (ring != null) Destroy(ring.gameObject);
        ring = null;
    }

    static Material GetRingMaterial()
    {
        if (ringMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) ringMaterial = new Material(shader);
        }
        return ringMaterial;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
