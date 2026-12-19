using UnityEngine;

// Places a wall in front of you. It's a solid physical barrier with its own health: it blocks
// enemy shots and movement, and disappears when it runs out of time or its health is shot away.
public class BarrierAbility : Ability
{
    [Header("Barrier")]
    [Tooltip("Optional. Leave empty to use a plain cube. If you use your own prefab it needs a collider.")]
    public GameObject barrierPrefab;
    [Tooltip("Width, height, thickness.")]
    public Vector3 size = new Vector3(5f, 3f, 0.5f);
    public float placeDistance = 4f;
    public float duration = 8f;
    public float barrierHealth = 100f;
    public Color color = new Color(0.2f, 0.8f, 1f);

    [Header("When Destroyed")]
    [Tooltip("Spawned only if the barrier is destroyed by damage. A barrier that just expires spawns nothing. Leave empty for no summon.")]
    public MeleeMinionAI summonOnDestroyed;
    [Tooltip("How many to spawn. Keep it at 1 for now; raise it later for more.")]
    public int summonCount = 1;
    [Tooltip("Distance between them along the wall when there's more than one.")]
    public float summonSpacing = 1.5f;

    private Health current;
    private float expireTime;
    private float groundYAtPlacement;

    public BarrierAbility()
    {
        slot = AbilitySlot.Ability2;
        cooldown = 12f;
    }

    protected override string DisplayName => "Barrier";

    public override string Status
    {
        get
        {
            if (current != null && !current.IsDead)
                return $"UP {Mathf.Max(0f, expireTime - Time.time):0.0}s, {current.Current:0} hp";
            return base.Status;
        }
    }

    // Instant ability: place the wall and start the cooldown straight away
    protected override void Activate()
    {
        PlaceBarrier();
        StartCooldown();
    }

    // The barrier ran out of health. (A barrier that just expires is removed without raising this.)
    void OnBarrierDestroyed(Health barrier)
    {
        barrier.Died -= OnBarrierDestroyed;

        // The owner may be gone by now (character swapped), and there may be nothing to summon
        if (this == null || summonOnDestroyed == null) return;

        Transform wall = barrier.transform;
        Vector3 right = wall.right;
        right.y = 0f;
        right.Normalize();
        Vector3 forward = wall.forward;
        forward.y = 0f;

        int count = Mathf.Max(1, summonCount);
        for (int i = 0; i < count; i++)
        {
            // Spread them out along the wall's width, centered on the wall
            float offset = (i - (count - 1) * 0.5f) * summonSpacing;
            Vector3 position = wall.position + right * offset;
            position.y = groundYAtPlacement + 0.1f;

            MeleeMinionAI minion = Instantiate(summonOnDestroyed, position, Quaternion.LookRotation(forward));
            minion.Initialize(self);
        }
    }

    void OnDestroy()
    {
        if (current != null) current.Died -= OnBarrierDestroyed;
    }

    void PlaceBarrier()
    {
        // Replace any barrier that's still standing
        if (current != null)
        {
            current.Died -= OnBarrierDestroyed;
            current.gameObject.SetActive(false);
            Destroy(current.gameObject);
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 position = transform.position + forward * placeDistance;

        // Find the ground at that spot so the wall stands on it
        float groundY = transform.position.y;
        if (Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
        }
        position.y = groundY + size.y * 0.5f;

        Quaternion rotation = Quaternion.LookRotation(forward);

        GameObject wall;
        if (barrierPrefab != null)
        {
            wall = Instantiate(barrierPrefab, position, rotation);
        }
        else
        {
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "EnergyBarrier";
            wall.transform.SetPositionAndRotation(position, rotation);
            wall.transform.localScale = size;

            Renderer r = wall.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
        }

        Health health = wall.GetComponent<Health>();
        if (health == null) health = wall.AddComponent<Health>();
        health.Configure(barrierHealth, self != null ? self.team : 0);
        health.drainable = false;
        health.destroyOnDeath = true;
        health.barHeight = size.y * 0.5f + 0.6f;
        health.Died += OnBarrierDestroyed;
        groundYAtPlacement = groundY;

        current = health;
        expireTime = Time.time + duration;

        Destroy(wall, duration);
    }
}