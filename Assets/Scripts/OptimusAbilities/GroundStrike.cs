using System;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

public enum StrikeVisual
{
    None,
    FallingFist,   // a big fist drops onto the spot (Metroplex)
    SkyBeam,       // a column of light from the sky (orbital laser)
    Shockwave      // a ring that rushes outward from the spot (a ground slam)
}

// All the numbers for one strike. An ability keeps one (or several) of these as a tunable
// field, so the orbital laser and Metroplex's punches are the same system with different numbers.
[Serializable]
public class StrikeSettings
{
    [Header("Area and timing")]
    public float radius = 5f;
    [Tooltip("Seconds from the strike being called to it landing.")]
    public float impactDelay = 1.5f;
    [Tooltip("How long before landing the warning ring shows. Capped at the impact delay.")]
    public float telegraphTime = 1.5f;

    [Header("Impact")]
    public float impactDamage = 100f;
    [Tooltip("Push speed in meters per second, away from the center. Moves loose objects and characters.")]
    public float knockback = 0f;
    [Tooltip("Destroys enemy barriers and shields inside the circle outright.")]
    public bool destroysStructures = false;
    [Tooltip("How long enemies are stunned (can't move, shoot or use abilities). 0 = no stun.")]
    public float stunDuration = 0f;
    [Tooltip("After a stun ends, how long that enemy can't be stunned again.")]
    public float stunImmunity = 3f;

    [Header("Lingering burn")]
    public float burnDamagePerSecond = 0f;
    [Tooltip("How long the burn lasts after landing. 0 = no burn.")]
    public float burnDuration = 0f;

    [Header("Defense shred (optional)")]
    [Tooltip("Extra damage enemies take after being hit. 0.2 = 20% more. 0 = none.")]
    public float shredAmount = 0f;
    public float shredDuration = 5f;

    [Header("Look")]
    public StrikeVisual visual = StrikeVisual.None;
    public Color color = new Color(1f, 0.4f, 0.2f, 1f);
}

// A strike called down on a spot. It's created in code by GroundStrike.Spawn and removes itself
// when it's finished. First a warning ring fills in on the ground, then it lands: damage and
// knockback to every enemy in the circle, then (if set) it keeps burning for a while.
// Only the OTHER team is hurt, and the ability that calls it provides the team and the owner.
public class GroundStrike : MonoBehaviour
{
    private const int RingPoints = 48;
    private const float FistHangHeight = 35f;
    private const float FistFallTime = 0.4f;
    private static Material lineMaterial;

    private StrikeSettings s;
    private Vector3 point;
    private int team;
    private GameObject owner;

    private float age;
    private bool impacted;
    private float impactAge;
    private float endAge;
    private float nextBurnTick;

    private LineRenderer outerRing;
    private LineRenderer fillRing;
    private LineRenderer beam;
    private Transform fist;
    private float fistHalfHeight;

    public static GroundStrike Spawn(StrikeSettings settings, Vector3 point, int team, GameObject owner)
    {
        GameObject go = new GameObject("GroundStrike");
        go.transform.position = point;

        GroundStrike strike = go.AddComponent<GroundStrike>();
        strike.s = settings;
        strike.point = point;
        strike.team = team;
        strike.owner = owner;
        strike.Begin();
        return strike;
    }

    void Begin()
    {
        outerRing = MakeRing("Ring", 0.3f);
        fillRing = MakeRing("Fill", 0.2f);
        SetCircle(outerRing, s.radius);
        SetCircle(fillRing, 0.05f);
        outerRing.enabled = false;
        fillRing.enabled = false;
    }

    void Update()
    {
        age += Time.deltaTime;

        if (!impacted)
        {
            UpdateTelegraph();
            UpdateFist();
            if (age >= s.impactDelay) Impact();
            return;
        }

        UpdateAfterImpact();
    }

    // ---------- Warning ----------

    void UpdateTelegraph()
    {
        float telegraph = Mathf.Min(s.telegraphTime, s.impactDelay);
        float start = s.impactDelay - telegraph;
        if (age < start) return;

        if (s.visual == StrikeVisual.FallingFist && fist == null) CreateFist();

        float t = telegraph > 0f ? Mathf.Clamp01((age - start) / telegraph) : 1f;
        outerRing.enabled = true;
        fillRing.enabled = true;

        // The outer ring marks the area; the inner ring grows until it meets the edge at the moment of impact
        Color c = new Color(s.color.r, s.color.g, s.color.b, Mathf.Lerp(0.35f, 1f, t));
        outerRing.startColor = c;
        outerRing.endColor = c;
        fillRing.startColor = c;
        fillRing.endColor = c;
        SetCircle(fillRing, Mathf.Max(0.05f, s.radius * t));
    }

    void CreateFist()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Fist";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, true);

        float size = s.radius * 0.9f;
        go.transform.localScale = new Vector3(size, size * 1.2f, size);
        fistHalfHeight = go.transform.localScale.y * 0.5f;
        go.transform.position = point + Vector3.up * (fistHalfHeight + FistHangHeight);

        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.material.color = new Color(s.color.r, s.color.g, s.color.b);

        fist = go.transform;
    }

    // The fist hangs high up, then drops during the last moment before impact
    void UpdateFist()
    {
        if (fist == null) return;

        float fallStart = s.impactDelay - FistFallTime;
        float height = FistHangHeight;
        if (age >= fallStart)
        {
            float t = Mathf.Clamp01((age - fallStart) / FistFallTime);
            height = Mathf.Lerp(FistHangHeight, 0f, t * t);
        }

        fist.position = point + Vector3.up * (fistHalfHeight + height);
    }

    // ---------- Landing ----------

    void Impact()
    {
        impacted = true;
        impactAge = age;

        float burn = Mathf.Max(0f, s.burnDuration);
        endAge = age + Mathf.Max(burn, 0.6f);
        nextBurnTick = age + 0.25f;

        DealImpactDamage();

        if (s.visual == StrikeVisual.FallingFist)
        {
            if (fist == null) CreateFist();
            fist.position = point + Vector3.up * fistHalfHeight;
        }
        if (s.visual == StrikeVisual.SkyBeam) CreateBeam();

        // The warning ring only stays if something is still burning
        fillRing.enabled = false;
        outerRing.enabled = burn > 0f;
        if (s.visual == StrikeVisual.Shockwave) fillRing.widthMultiplier = 0.5f;
    }

    void DealImpactDamage()
    {
        Collider[] hits = Physics.OverlapSphere(point, s.radius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> handled = new HashSet<Health>();
        HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            bool friendly = h != null && h.team == team;

            if (h != null && !friendly && !h.IsDead && handled.Add(h))
            {
                HitTarget(h);
            }

            // Shove loose physics objects (never our own side's)
            if (s.knockback > 0f && !friendly)
            {
                Rigidbody rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic && rb.GetComponent<Projectile>() == null && pushed.Add(rb))
                {
                    Vector3 away = rb.position - point;
                    away.y = 0f;
                    Vector3 direction = (away.normalized + Vector3.up * 0.3f).normalized;
                    rb.AddForce(direction * s.knockback, ForceMode.VelocityChange);
                }
            }
        }
    }

    void HitTarget(Health h)
    {
        // Barriers and shields: either destroyed outright, or they just take the damage like anything else
        if (!h.drainable && s.destroysStructures)
        {
            h.TakeDamage(100000f, owner);
            return;
        }

        h.TakeDamage(s.impactDamage, owner);

        if (s.stunDuration > 0f && !h.IsDead) StunStatus.TryApply(h, s.stunDuration, s.stunImmunity);

        // All shreds share one key, so a second shred refreshes the first instead of stacking
        if (s.shredAmount > 0f) StatModifiers.Apply(h, "Shred", 1f, 1f + s.shredAmount, s.shredDuration);

        if (s.knockback > 0f)
        {
            ThirdPersonController controller = h.GetComponent<ThirdPersonController>();
            if (controller != null)
            {
                Vector3 away = h.transform.position - point;
                away.y = 0f;
                controller.AddExternalVelocity(away.normalized * s.knockback);
            }
        }
    }

    // ---------- After landing ----------

    void UpdateAfterImpact()
    {
        float since = age - impactAge;

        if (s.burnDuration > 0f && since < s.burnDuration && age >= nextBurnTick)
        {
            nextBurnTick = age + 0.25f;
            Burn(0.25f);
        }

        if (outerRing.enabled)
        {
            float pulse = 0.55f + Mathf.Sin(age * 8f) * 0.2f;
            Color c = new Color(s.color.r, s.color.g, s.color.b, pulse);
            outerRing.startColor = c;
            outerRing.endColor = c;
        }

        if (s.visual == StrikeVisual.Shockwave)
        {
            // A ring that rushes outward from the center and fades
            float t = Mathf.Clamp01(since / 0.35f);
            fillRing.enabled = t < 1f;
            Color wave = new Color(s.color.r, s.color.g, s.color.b, 1f - t);
            fillRing.startColor = wave;
            fillRing.endColor = wave;
            SetCircle(fillRing, Mathf.Max(0.05f, s.radius * t));
        }

        UpdateBeam();

        if (age >= endAge) Destroy(gameObject);
    }

    // Burn damage for the last 'seconds' of time, to every enemy unit standing in the circle
    void Burn(float seconds)
    {
        Collider[] hits = Physics.OverlapSphere(point, s.radius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> handled = new HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == team || !h.drainable || !handled.Add(h)) continue;

            h.TakeDamage(s.burnDamagePerSecond * seconds, owner);
        }
    }

    void CreateBeam()
    {
        GameObject go = new GameObject("Beam");
        go.transform.SetParent(transform, false);

        beam = go.AddComponent<LineRenderer>();
        beam.positionCount = 2;
        beam.useWorldSpace = true;
        beam.SetPosition(0, point + Vector3.up * 90f);
        beam.SetPosition(1, point);

        Material mat = GetMaterial();
        if (mat != null) beam.material = mat;

        UpdateBeam();
    }

    // A big flash at the start, then a steady flickering column that fades out at the end
    void UpdateBeam()
    {
        if (beam == null) return;

        float since = age - impactAge;
        float duration = Mathf.Max(s.burnDuration, 0.6f);
        float flash = Mathf.Clamp01(1f - since / 0.25f);
        float fadeOut = Mathf.Clamp01((duration - since) / 0.5f);
        float flicker = 0.85f + Mathf.Sin(since * 40f) * 0.15f;

        beam.widthMultiplier = s.radius * Mathf.Lerp(0.45f, 1.3f, flash) * flicker;

        Color c = new Color(s.color.r, s.color.g, s.color.b, fadeOut);
        beam.startColor = c;
        beam.endColor = c;
    }

    // ---------- Drawing helpers ----------

    LineRenderer MakeRing(string ringName, float width)
    {
        GameObject go = new GameObject(ringName);
        go.transform.SetParent(transform, false);

        LineRenderer line = go.AddComponent<LineRenderer>();
        line.loop = true;
        line.positionCount = RingPoints;
        line.useWorldSpace = true;
        line.widthMultiplier = width;

        Material mat = GetMaterial();
        if (mat != null) line.material = mat;
        return line;
    }

    void SetCircle(LineRenderer line, float radius)
    {
        for (int i = 0; i < RingPoints; i++)
        {
            float angle = i / (float)RingPoints * Mathf.PI * 2f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            line.SetPosition(i, point + offset + Vector3.up * 0.1f);
        }
    }

    static Material GetMaterial()
    {
        if (lineMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) lineMaterial = new Material(shader);
        }
        return lineMaterial;
    }
}