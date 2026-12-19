using System.Collections.Generic;
using UnityEngine;

// For a few seconds, every enemy within range loses health each second and the user
// heals for a portion of what was drained.
public class SiphonAbility : Ability
{
    [Header("Siphon")]
    public float radius = 8f;
    public float duration = 4f;
    [Tooltip("Health drained per second from EACH enemy in range.")]
    public float drainPerSecond = 20f;
    [Tooltip("How much of the drained health the user gets back. 1 = all of it.")]
    [Range(0f, 1f)] public float healRatio = 0.75f;

    [Header("Visuals")]
    public Color beamColor = new Color(0.75f, 0.2f, 1f);

    private float endTime;
    private readonly Dictionary<Health, LineRenderer> beams = new Dictionary<Health, LineRenderer>();
    private static Material beamMaterial;

    public SiphonAbility()
    {
        slot = AbilitySlot.Ability1;
        cooldown = 12f;
    }

    protected override string DisplayName => "Siphon";
    protected override string ActiveStatus => $"ACTIVE {Mathf.Max(0f, endTime - Time.time):0.0}s";

    protected override void Awake()
    {
        base.Awake();
        if (self == null) Debug.LogWarning("SiphonAbility: add a Health component to this character so it can heal.");
    }

    protected override void Activate()
    {
        IsActive = true;
        endTime = Time.time + duration;
    }

    protected override void Tick()
    {
        if (Time.time >= endTime)
        {
            ClearBeams();
            Finish();
            return;
        }

        Drain();
    }

    protected override void OnInterrupted()
    {
        ClearBeams();
    }

    void Drain()
    {
        Vector3 center = transform.position + Vector3.up * 1f;
        Collider[] hits = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);

        HashSet<Health> inRange = new HashSet<Health>();
        float totalDrained = 0f;

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h == self || h.IsDead || !h.drainable) continue;
            if (self != null && h.team == self.team) continue;
            if (!inRange.Add(h)) continue; // already handled this one via another collider

            totalDrained += h.TakeDamage(drainPerSecond * Time.deltaTime, gameObject);
            UpdateBeam(h, center);
        }

        if (self != null && totalDrained > 0f)
        {
            self.Heal(totalDrained * healRatio);
        }

        // Remove beams for anything that left range or died
        List<Health> stale = new List<Health>();
        foreach (KeyValuePair<Health, LineRenderer> pair in beams)
        {
            if (pair.Key == null || pair.Key.IsDead || !inRange.Contains(pair.Key)) stale.Add(pair.Key);
        }
        foreach (Health h in stale) RemoveBeam(h);
    }

    void UpdateBeam(Health target, Vector3 from)
    {
        if (!beams.TryGetValue(target, out LineRenderer beam) || beam == null)
        {
            GameObject go = new GameObject("SiphonBeam");
            beam = go.AddComponent<LineRenderer>();
            beam.positionCount = 2;
            beam.startWidth = 0.15f;
            beam.endWidth = 0.05f;
            beam.startColor = beamColor;
            beam.endColor = beamColor;

            Material mat = GetBeamMaterial();
            if (mat != null) beam.material = mat;

            beams[target] = beam;
        }

        beam.SetPosition(0, from);
        beam.SetPosition(1, target.transform.position + Vector3.up * 1f);
    }

    void RemoveBeam(Health target)
    {
        if (beams.TryGetValue(target, out LineRenderer beam) && beam != null) Destroy(beam.gameObject);
        beams.Remove(target);
    }

    void ClearBeams()
    {
        foreach (LineRenderer beam in beams.Values)
        {
            if (beam != null) Destroy(beam.gameObject);
        }
        beams.Clear();
    }

    static Material GetBeamMaterial()
    {
        if (beamMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) beamMaterial = new Material(shader);
        }
        return beamMaterial;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.75f, 0.2f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 1f, radius);
    }
}