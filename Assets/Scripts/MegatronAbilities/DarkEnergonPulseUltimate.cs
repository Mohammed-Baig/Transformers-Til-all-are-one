using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

// Megatron's ultimate. For a few seconds he sends purple pulses through a cone in front of him
// (moving at reduced speed). Each pulse is a wave that travels outward, and as it reaches a target:
//   - an enemy takes damage and gains a corruption stack (see CorruptionStatus)
//   - an ally is healed (Megatron himself too, if Heal Self is on)
// Waves are blocked by level geometry and by enemy barriers or shields, but never by units.
[RequireComponent(typeof(ThirdPersonController))]
public class DarkEnergonPulseUltimate : UltimateAbility
{
    [Header("Pulses")]
    [Tooltip("How long the ultimate lasts.")]
    public float duration = 4f;
    [Tooltip("Seconds between pulses. 4 seconds at 0.5 = 8 pulses.")]
    public float pulseInterval = 0.5f;
    public float coneRange = 14f;
    [Tooltip("Full width of the cone in degrees.")]
    public float coneAngle = 70f;
    public float pulseDamage = 6f;
    [Tooltip("Corruption stacks each pulse adds to every enemy it hits.")]
    public int stacksPerPulse = 1;

    [Header("Healing")]
    [Tooltip("Health each pulse gives every ally in the cone.")]
    public float allyHealPerPulse = 5f;
    [Tooltip("Does Megatron heal himself too?")]
    public bool healSelf = true;

    [Header("Corruption")]
    [Tooltip("Stacks needed to corrupt an enemy.")]
    public int maxStacks = 5;
    [Tooltip("Seconds without a hit before a stack fades.")]
    public float stackFadeTime = 2f;
    [Tooltip("How long an enemy stays corrupted (more pulses keep it going).")]
    public float corruptedDuration = 4f;

    [Header("While Channeling")]
    [Range(0.1f, 1f)]
    [Tooltip("Movement speed while the ultimate runs. 0.5 = half speed.")]
    public float moveSpeedMultiplier = 0.5f;

    [Header("Waves")]
    [Tooltip("How fast the waves travel outward, in meters per second. Targets are hit when a wave reaches them. 0 = everything in the cone is hit instantly.")]
    public float waveSpeed = 30f;
    [Tooltip("Rings in each pulse.")]
    public int ringCount = 3;
    [Tooltip("Distance between the rings of one pulse.")]
    public float ringSpacing = 1.5f;
    public Color waveColor = new Color(0.65f, 0.15f, 0.95f, 1f);

    private struct PendingHit
    {
        public Health target;
        public float time;
        public bool isAlly;
    }

    private ThirdPersonController controller;
    private float endTime;
    private float nextPulseTime;
    private readonly List<PendingHit> pending = new List<PendingHit>();

    protected override string DisplayName => "Dark Energon Pulse";
    protected override string ActiveStatus => $"CHANNELING {Mathf.Max(0f, endTime - Time.time):0.0}s";

    protected override void Awake()
    {
        base.Awake();
        controller = GetComponent<ThirdPersonController>();
    }

    protected override void OnUltimateStart()
    {
        endTime = Time.time + duration;
        nextPulseTime = Time.time; // first pulse right away
        pending.Clear();
        controller.SpeedMultiplier = moveSpeedMultiplier;
    }

    protected override void Tick()
    {
        bool pulsing = Time.time < endTime;

        if (pulsing)
        {
            if (Time.time >= nextPulseTime)
            {
                nextPulseTime += pulseInterval;
                Pulse();
            }
        }
        else
        {
            // Done channeling. We only stay active to let the last waves reach their targets.
            controller.SpeedMultiplier = 1f;
        }

        ProcessPending();

        if (!pulsing && pending.Count == 0) Finish();
    }

    protected override void OnInterrupted()
    {
        pending.Clear();
        if (controller != null) controller.SpeedMultiplier = 1f;
    }

    void Pulse()
    {
        int myTeam = self != null ? self.team : 0;
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        flatForward.Normalize();
        float halfAngle = coneAngle * 0.5f;

        // The rings travel along the ground. (If waves are instant, they still sweep out quickly.)
        Vector3 ringOrigin = new Vector3(origin.x, transform.position.y + 0.2f, origin.z);
        float visualSpeed = waveSpeed > 0f ? waveSpeed : 60f;
        PulseWave.Spawn(ringOrigin, flatForward, halfAngle, coneRange, waveColor, visualSpeed, ringCount, ringSpacing);

        Collider[] hits = Physics.OverlapSphere(origin, coneRange, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Health> handled = new HashSet<Health>();

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead || handled.Contains(h)) continue;
            if (!h.drainable) continue;               // walls and shields aren't affected
            if (h == self && !healSelf) continue;

            // Use the nearest point of the collider, so a big target counts as soon as any part is in the cone
            Vector3 point = c.bounds.ClosestPoint(origin);
            if (!InCone(origin, flatForward, point, halfAngle)) continue;
            if (h != self && IsBlocked(origin, point, h, myTeam)) continue;

            handled.Add(h);
            bool isAlly = h.team == myTeam;

            // The wave takes a moment to reach targets that are further away
            float delay = waveSpeed > 0f ? FlatDistance(origin, point) / waveSpeed : 0f;
            if (delay <= 0.01f)
            {
                ApplyHit(h, isAlly);
            }
            else
            {
                pending.Add(new PendingHit { target = h, time = Time.time + delay, isAlly = isAlly });
            }
        }
    }

    void ProcessPending()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            PendingHit hit = pending[i];
            if (Time.time < hit.time) continue;

            pending.RemoveAt(i);
            ApplyHit(hit.target, hit.isAlly);
        }
    }

    void ApplyHit(Health h, bool isAlly)
    {
        if (h == null || h.IsDead) return;

        if (isAlly)
        {
            h.Heal(allyHealPerPulse);
        }
        else
        {
            h.TakeDamage(pulseDamage, gameObject);
            CorruptionStatus.AddStacks(h, self, stacksPerPulse, maxStacks, stackFadeTime, corruptedDuration);
        }
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        d.y = 0f;
        return d.magnitude;
    }

    // Horizontal angle only, so height differences don't matter
    static bool InCone(Vector3 origin, Vector3 flatForward, Vector3 point, float halfAngle)
    {
        Vector3 flat = point - origin;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return true;
        return Vector3.Angle(flatForward, flat) <= halfAngle;
    }

    // Is something solid between us and the target? Level geometry and enemy barriers/shields
    // block the wave. Units never block it, and neither do our own barriers.
    bool IsBlocked(Vector3 origin, Vector3 point, Health target, int myTeam)
    {
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        if (distance < 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, toPoint / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit rh in hits)
        {
            if (rh.collider.transform.IsChildOf(transform)) continue;

            Health blocker = rh.collider.GetComponentInParent<Health>();
            if (blocker == target) continue;

            if (blocker != null)
            {
                bool isStructure = !blocker.drainable;
                if (!isStructure || blocker.team == myTeam) continue;
            }

            return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.65f, 0.15f, 0.95f, 0.8f);
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        float half = coneAngle * 0.5f;
        Vector3 left = Quaternion.AngleAxis(-half, Vector3.up) * forward;
        Vector3 right = Quaternion.AngleAxis(half, Vector3.up) * forward;
        Gizmos.DrawLine(origin, origin + left * coneRange);
        Gizmos.DrawLine(origin, origin + right * coneRange);
        Gizmos.DrawLine(origin + left * coneRange, origin + right * coneRange);
    }
}