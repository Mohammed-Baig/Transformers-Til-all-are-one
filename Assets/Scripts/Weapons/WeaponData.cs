using System;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

using Random = UnityEngine.Random; // avoid System.Random conflict from System namespace in GrimlockMainAbility

public enum WeaponKind
{
    Projectile,   // fires projectiles (a gun)
    Melee         // swings through a cone in front of the wielder (an axe, fists)
}

// Put this on any component that wants to know when its character's melee swing hits something
public interface IMeleeSwingListener
{
    void OnMeleeSwing();
}

// A weapon as a reusable asset. Create one with: right-click in the Project panel >
// Create > Transformers > Weapon. Then drag it into a character's WeaponController, a form's
// "Weapon Override", an ability that swaps weapons, or a turret. Several characters can share one
// weapon asset, and you can duplicate an asset (Ctrl+D) to make a variant.
//
// The asset only holds settings. Each shooter keeps its own ammo count.
[CreateAssetMenu(fileName = "NewWeapon", menuName = "Transformers/Weapon")]
public class WeaponData : ScriptableObject
{
    // Fired when a melee swing hits at least one target. (damageDealt, targetsHit)
    public static event Action<float, int> OnAnyMeleeHit;

    // Optional: the ability to call when melee swings hit (for cooldown reduction, etc.)
    // Set this on a character's WeaponController or ability that wants to react to melee hits.
    public Action<float, int> OnMeleeHit; // damageDealt, targetsHit

    [Header("Type")]
    public WeaponKind kind = WeaponKind.Projectile;

    [Header("Damage and Rate")]
    [Tooltip("Damage of each projectile, or of each target a melee swing hits.")]
    public float damage = 20f;
    [Tooltip("Seconds between shots (or swings). Bigger = slower.")]
    public float fireDelay = 0.4f;

    [Header("Projectile (Projectile weapons)")]
    public GameObject projectilePrefab;
    public float projectileSpeed = 40f;
    [Tooltip("Projectiles per shot. 3 = a triple shot, shotgun-style.")]
    public int projectilesPerShot = 1;
    [Tooltip("Random aim error in degrees. Mostly useful with several projectiles per shot.")]
    public float spreadDegrees = 0f;

    [Header("Swing (Melee weapons)")]
    [Tooltip("How far the swing reaches, in meters.")]
    public float meleeRange = 3.5f;
    [Tooltip("Full width of the swing in degrees.")]
    public float meleeAngle = 110f;
    [Tooltip("Seconds between pressing attack and the hit landing. Match this to the swing animation later.")]
    public float meleeHitDelay = 0.12f;
    [Tooltip("Most targets one swing can hit. 0 = every enemy in the arc (a cleave).")]
    public int meleeMaxTargets = 0;
    [Tooltip("Push speed away from the wielder, in meters per second.")]
    public float meleeKnockback = 0f;
    [Tooltip("Fraction of the damage dealt to units that the wielder heals. 0.25 = 25%. 0 = none.")]
    [Range(0f, 1f)] public float lifestealFraction = 0f;
    [Tooltip("The most health a single swing can heal.")]
    public float lifestealCapPerSwing = 25f;
    [Tooltip("Extra damage targets take after being hit. 0.2 = 20% more. 0 = none.")]
    public float shredAmount = 0f;
    public float shredDuration = 6f;
    public Color swingColor = new Color(1f, 0.85f, 0.5f, 1f);

    [Header("Ammo (players only; leave the magazine at 0 for melee)")]
    [Tooltip("Shots per magazine. 0 = unlimited ammo, no reloading.")]
    public int magazineSize = 12;
    public float reloadTime = 1.8f;
    [Tooltip("On = you can always reload (hero-shooter style). Off = a limited reserve.")]
    public bool infiniteReserve = true;
    [Tooltip("Starting reserve ammo. Only used when Infinite Reserve is off.")]
    public int reserveAmmo = 48;
    [Tooltip("Start reloading automatically when the magazine runs out.")]
    public bool autoReload = true;

    // ---------- Projectile weapons ----------

    // The one place that fires a projectile weapon. Players and enemy turrets both use it.
    // extraSpreadDegrees lets a shooter add its own inaccuracy on top of the weapon's.
    public void Shoot(Vector3 origin, Vector3 direction, int team, GameObject owner,
                      Collider[] ignoreColliders, float extraSpreadDegrees = 0f)
    {
        if (projectilePrefab == null)
        {
            Debug.LogWarning($"Weapon '{name}' has no Projectile Prefab assigned.");
            return;
        }

        int count = Mathf.Max(1, projectilesPerShot);
        float spread = spreadDegrees + extraSpreadDegrees;
        Quaternion aim = Quaternion.LookRotation(direction);

        for (int i = 0; i < count; i++)
        {
            Vector3 shotDirection = direction;
            if (spread > 0f)
            {
                // Spread is applied around the aim direction, not around the world axes
                shotDirection = aim * Quaternion.Euler(
                    Random.Range(-spread, spread),
                    Random.Range(-spread, spread),
                    0f) * Vector3.forward;
            }

            GameObject proj = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(shotDirection));

            // Tell the projectile who fired it so it damages the right team
            Projectile projectile = proj.GetComponent<Projectile>();
            if (projectile != null) projectile.Initialize(team, owner, damage);

            // Don't let the shot collide with whoever fired it
            Collider projCollider = proj.GetComponent<Collider>();
            if (projCollider != null && ignoreColliders != null)
            {
                foreach (Collider c in ignoreColliders)
                {
                    if (c != null) Physics.IgnoreCollision(projCollider, c);
                }
            }

            Rigidbody rb = proj.GetComponent<Rigidbody>();
            if (rb != null) rb.linearVelocity = shotDirection * projectileSpeed;
        }
    }

    // ---------- Melee weapons ----------

    // The one place that resolves a melee swing: hits every enemy in a cone in front of the attacker
    // (or just the nearest few, if Melee Max Targets is set). Level geometry blocks it; units don't.
    // Heals ownerHealth if the weapon has lifesteal, and returns the total damage dealt.
    public float Swing(Transform attacker, int team, GameObject owner, Health ownerHealth)
    {
        Vector3 origin = attacker.position + Vector3.up * 1.2f;
        Vector3 forward = attacker.forward;
        forward.y = 0f;
        forward.Normalize();
        float halfAngle = meleeAngle * 0.5f;

        // The visual: a quick arc sweeping through the cone
        Vector3 arcOrigin = new Vector3(origin.x, attacker.position.y + 0.9f, origin.z);
        PulseWave.Spawn(arcOrigin, forward, halfAngle, meleeRange, swingColor, meleeRange / 0.2f, 1, 1f);

        // Find every enemy in the cone, remembering how far away each one is
        Dictionary<Health, float> found = new Dictionary<Health, float>();
        Collider[] hits = Physics.OverlapSphere(origin, meleeRange, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.team == team) continue;

            Vector3 point = c.bounds.ClosestPoint(origin);
            if (!InCone(origin, forward, point, halfAngle)) continue;
            if (IsBlockedByGeometry(origin, point, attacker)) continue;

            float distance = (point - origin).magnitude;
            if (!found.TryGetValue(h, out float best) || distance < best) found[h] = distance;
        }

        // Nearest first, so a limited number of targets goes to the closest ones
        List<KeyValuePair<Health, float>> targets = new List<KeyValuePair<Health, float>>(found);
        targets.Sort((a, b) => a.Value.CompareTo(b.Value));
        int limit = meleeMaxTargets > 0 ? Mathf.Min(meleeMaxTargets, targets.Count) : targets.Count;

        float totalDealt = 0f;
        float healable = 0f;

        for (int i = 0; i < limit; i++)
        {
            Health h = targets[i].Key;

            float dealt = h.TakeDamage(damage, owner);
            totalDealt += dealt;
            if (h.drainable) healable += dealt; // barriers and shields don't feed lifesteal

            // All shreds share one key, so a new hit refreshes the old shred instead of stacking
            if (shredAmount > 0f && !h.IsDead) StatModifiers.Apply(h, "Shred", 1f, 1f + shredAmount, shredDuration);

            if (meleeKnockback > 0f) Push(h, attacker.position);
        }

        if (lifestealFraction > 0f && ownerHealth != null && healable > 0f)
        {
            ownerHealth.Heal(Mathf.Min(healable * lifestealFraction, lifestealCapPerSwing));
        }

        if (totalDealt > 0f)
        {
            OnAnyMeleeHit?.Invoke(totalDealt, limit);
            OnMeleeHit?.Invoke(totalDealt, limit);

            // Tell the wielder's abilities that this swing landed (once per swing, not per target)
            if (owner != null)
            {
                foreach (IMeleeSwingListener listener in owner.GetComponents<IMeleeSwingListener>())
                    listener.OnMeleeSwing();
            }
        }

        return totalDealt;
    }

    void Push(Health target, Vector3 from)
    {
        Vector3 away = target.transform.position - from;
        away.y = 0f;
        away.Normalize();

        ThirdPersonController controller = target.GetComponent<ThirdPersonController>();
        if (controller != null) controller.AddExternalVelocity(away * meleeKnockback);

        Rigidbody rb = target.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce((away + Vector3.up * 0.3f).normalized * meleeKnockback, ForceMode.VelocityChange);
        }
    }

    // Horizontal angle only, so height differences don't matter
    static bool InCone(Vector3 origin, Vector3 flatForward, Vector3 point, float halfAngle)
    {
        Vector3 flat = point - origin;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return true;
        return Vector3.Angle(flatForward, flat) <= halfAngle;
    }

    // Level geometry stops a swing. Units and barriers don't, so one swing can cleave through a group.
    static bool IsBlockedByGeometry(Vector3 origin, Vector3 point, Transform attacker)
    {
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        if (distance < 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, toPoint / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit rh in hits)
        {
            if (rh.collider.transform.IsChildOf(attacker)) continue;
            if (rh.collider.GetComponentInParent<Health>() != null) continue;
            return true;
        }
        return false;
    }
}