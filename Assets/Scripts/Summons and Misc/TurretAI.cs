using UnityEngine;

// A simple test turret: finds the player (tagged "Player"), turns its head toward them,
// and fires its weapon. It will shoot at walls and shields in the way, but not through
// level geometry. Needs a Health component on the same object (set Team to 1).
// It uses the same WeaponData assets as the players, so any weapon can go on a turret.
//
// When Megatron's ultimate corrupts it (see CorruptionStatus), it stops shooting the player and
// turns on its own side: it targets the nearest other unit that isn't on the corrupter's team,
// and its shots hurt that side instead of the corrupter's.
[RequireComponent(typeof(Health))]
public class TurretAI : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The part that rotates to aim.")]
    public Transform head;
    [Tooltip("An empty object at the barrel tip, with its blue Z-arrow pointing forward.")]
    public Transform muzzle;

    [Header("Weapon")]
    [Tooltip("Create one with Assets > Create > Transformers > Weapon. Ammo settings are ignored: turrets never run out.")]
    public WeaponData weapon;

    [Header("Behavior")]
    public float range = 25f;
    [Tooltip("Degrees per second the head can turn.")]
    public float turnSpeed = 150f;
    [Tooltip("This turret's own aim error, added to the weapon's spread, so the player can dodge.")]
    public float aimSpreadDegrees = 2f;
    [Tooltip("How far above the player's feet the turret aims.")]
    public float aimHeight = 1f;
    public bool requireLineOfSight = true;

    private Health health;
    private Collider[] ownColliders;
    private CorruptionStatus corruption;
    private StunStatus stun;

    // Normal target: the player
    private Transform target;
    private Health targetHealth;
    private float nextSearchTime;
    private bool warnedNoTarget;

    // Target while corrupted: the nearest unit on its own former side
    private Health corruptedTarget;
    private Collider corruptedCollider;
    private float nextCorruptedSearch;

    private float nextFireTime;

    void Awake()
    {
        health = GetComponent<Health>();
        ownColliders = GetComponentsInChildren<Collider>();
        if (head == null) head = transform;
    }

    void Update()
    {
        if (health.IsDead || weapon == null) return;

        // A stunned turret does nothing
        if (stun == null) stun = GetComponent<StunStatus>();
        if (stun != null && stun.IsStunned) return;

        // The corruption status is added the first time a pulse hits us, so look for it as we go
        if (corruption == null) corruption = GetComponent<CorruptionStatus>();
        bool corrupted = corruption != null && corruption.IsCorrupted;

        // A corrupted turret fires for the team that corrupted it
        int shotTeam = corrupted ? corruption.ControllerTeam : health.team;

        Vector3 aimPoint;
        bool hasTarget = corrupted ? GetCorruptedTarget(shotTeam, out aimPoint) : GetPlayerTarget(out aimPoint);
        if (!hasTarget) return;

        Vector3 toTarget = aimPoint - head.position;
        if (toTarget.sqrMagnitude > range * range || toTarget.sqrMagnitude < 0.01f) return;

        Quaternion desired = Quaternion.LookRotation(toTarget);
        head.rotation = Quaternion.RotateTowards(head.rotation, desired, turnSpeed * Time.deltaTime);

        bool aimed = Quaternion.Angle(head.rotation, desired) < 5f;
        if (aimed && Time.time >= nextFireTime && HasLineOfSight(aimPoint))
        {
            Fire(aimPoint, shotTeam);
            nextFireTime = Time.time + weapon.fireDelay;
        }
    }

    // ---------- Targets ----------

    bool GetPlayerTarget(out Vector3 aimPoint)
    {
        aimPoint = Vector3.zero;

        // The player can be swapped for a different character, so re-check regularly
        if (Time.time >= nextSearchTime)
        {
            nextSearchTime = Time.time + 0.5f;
            FindPlayer();
        }

        if (target == null || !target.gameObject.activeInHierarchy) return false;
        if (targetHealth != null && targetHealth.IsDead) return false;

        aimPoint = target.position + Vector3.up * aimHeight;
        return true;
    }

    void FindPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            target = null;
            if (!warnedNoTarget)
            {
                Debug.LogWarning("TurretAI: couldn't find any object tagged 'Player'. Make sure your character prefab has the Player tag.");
                warnedNoTarget = true;
            }
            return;
        }

        target = player.transform;
        targetHealth = player.GetComponent<Health>();
    }

    // The nearest unit that isn't on the corrupter's team (and isn't this turret): that's its old side
    bool GetCorruptedTarget(int controllerTeam, out Vector3 aimPoint)
    {
        aimPoint = Vector3.zero;

        if (Time.time >= nextCorruptedSearch)
        {
            nextCorruptedSearch = Time.time + 0.25f;
            corruptedTarget = TargetFinder.FindNearestEnemy(head.position, controllerTeam, range, out corruptedCollider, health);
        }

        if (corruptedTarget == null || corruptedTarget.IsDead || corruptedCollider == null || !corruptedCollider.enabled)
        {
            corruptedTarget = null;
            return false;
        }

        aimPoint = corruptedCollider.bounds.center;
        return true;
    }

    // ---------- Shooting ----------

    // Level geometry blocks the turret's view, but anything with Health (a unit, a barrier,
    // a shield) doesn't, so it will happily shoot those.
    bool HasLineOfSight(Vector3 aimPoint)
    {
        if (!requireLineOfSight) return true;

        Vector3 origin = (muzzle != null ? muzzle : head).position;
        Vector3 direction = aimPoint - origin;
        float distance = direction.magnitude;
        if (distance < 0.1f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, direction / distance, distance, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        Collider nearestCollider = null;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponent<Projectile>() != null) continue;

            if (h.distance < nearest)
            {
                nearest = h.distance;
                nearestCollider = h.collider;
            }
        }

        if (nearestCollider == null) return true;
        return nearestCollider.GetComponentInParent<Health>() != null;
    }

    void Fire(Vector3 aimPoint, int shotTeam)
    {
        Transform origin = muzzle != null ? muzzle : head;
        Vector3 direction = (aimPoint - origin.position).normalized;
        weapon.Shoot(origin.position, direction, shotTeam, gameObject, ownColliders, aimSpreadDegrees);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, range);
    }
}