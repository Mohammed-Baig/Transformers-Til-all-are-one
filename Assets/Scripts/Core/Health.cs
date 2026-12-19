using System;
using UnityEngine;

// Put this on anything that can take damage: players, turrets, barriers, shields.
// "Team" decides who can hurt whom: 0 = player side, 1 = enemy side.
public class Health : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("0 = player team, 1 = enemy team. Attacks and abilities only affect the opposite team.")]
    public int team = 0;
    [Tooltip("Can the Siphon ability drain this? Turn off for walls and shields.")]
    public bool drainable = true;

    [Header("Regeneration")]
    public float regenPerSecond = 0f;
    [Tooltip("Seconds without taking damage before regeneration starts.")]
    public float regenDelay = 3f;

    [Header("When It Hits Zero")]
    public bool destroyOnDeath = false;
    [Tooltip("Hide the object (renderers and colliders) while dead.")]
    public bool hideWhenDead = false;
    [Tooltip("Seconds until it comes back at full health. 0 = never.")]
    public float autoReviveDelay = 0f;

    [Header("Debug Health Bar")]
    public bool showBar = true;
    [Tooltip("Draw the bar in the bottom-left of the screen instead of over the object. Use this for the player.")]
    public bool barInScreenCorner = false;
    [Tooltip("How far above the object's position the bar floats.")]
    public float barHeight = 2.5f;

    public float Current { get; private set; }
    public bool IsDead { get; private set; }
    public event Action<Health> Died;

    // Raised whenever anything takes damage: (who was hurt, damage actually dealt, who caused it).
    // Ultimates listen to this to charge their meter.
    public static event Action<Health, float, GameObject> AnyDamaged;

    private float lastDamageTime = -999f;
    private Renderer[] renderers;
    private Collider[] colliders;
    private static GUIStyle labelStyle;

    void Awake()
    {
        Current = maxHealth;
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
    }

    void Update()
    {
        if (IsDead || regenPerSecond <= 0f || Current >= maxHealth) return;

        if (Time.time - lastDamageTime >= regenDelay)
        {
            Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
        }
    }

    // For objects created at runtime (like the barrier) that need custom values.
    public void Configure(float max, int newTeam)
    {
        maxHealth = max;
        team = newTeam;
        Current = max;
    }

    // Returns how much damage was actually dealt (can't be more than the health remaining).
    public float TakeDamage(float amount, GameObject source = null)
    {
        if (IsDead || amount <= 0f) return 0f;

        amount = ApplyDamageModifiers(amount, source);
        if (amount <= 0f) return 0f;

        float dealt = Mathf.Min(amount, Current);
        Current -= dealt;
        lastDamageTime = Time.time;

        AnyDamaged?.Invoke(this, dealt, source);

        if (Current <= 0f) Die();
        return dealt;
    }

    // Buffs and resistances (see StatModifiers): the attacker's damage bonus, then our own damage reduction.
    // Damage a unit does to itself (like a summon's lifespan draining away) ignores them.
    float ApplyDamageModifiers(float amount, GameObject source)
    {
        if (source == gameObject) return amount;

        if (source != null)
        {
            StatModifiers attacker = source.GetComponentInParent<StatModifiers>();
            if (attacker != null) amount *= attacker.DamageDealtMultiplier;
        }

        StatModifiers mine = GetComponent<StatModifiers>();
        if (mine != null) amount *= mine.DamageTakenMultiplier;

        return amount;
    }

    // Sets the current health directly (clamped to max). Used when changing max health.
    public void SetCurrent(float value)
    {
        Current = Mathf.Clamp(value, 0f, maxHealth);
    }

    // Returns how much was actually healed.
    public float Heal(float amount)
    {
        if (IsDead || amount <= 0f) return 0f;

        float healed = Mathf.Min(amount, maxHealth - Current);
        Current += healed;
        return healed;
    }

    public void Revive(float fraction = 1f)
    {
        CancelInvoke(nameof(AutoRevive));
        IsDead = false;
        Current = Mathf.Clamp01(fraction) * maxHealth;
        SetVisible(true);
    }

    private void AutoRevive()
    {
        Revive(1f);
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke(this);

        if (destroyOnDeath)
        {
            Destroy(gameObject);
            return;
        }

        if (hideWhenDead) SetVisible(false);
        if (autoReviveDelay > 0f) Invoke(nameof(AutoRevive), autoReviveDelay);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers) if (r != null) r.enabled = visible;
        foreach (Collider c in colliders) if (c != null) c.enabled = visible;
    }

    void OnGUI()
    {
        if (!showBar || IsDead || Event.current.type != EventType.Repaint) return;

        float s = Screen.height / 1080f; // scale so it looks right at any resolution
        Rect rect;

        if (barInScreenCorner)
        {
            rect = new Rect(30f * s, Screen.height - 50f * s, 320f * s, 22f * s);
        }
        else
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 screenPoint = cam.WorldToScreenPoint(transform.position + Vector3.up * barHeight);
            if (screenPoint.z <= 0f) return; // behind the camera

            float w = 110f * s, h = 12f * s;
            rect = new Rect(screenPoint.x - w * 0.5f, Screen.height - screenPoint.y, w, h);
        }

        float t = Mathf.Clamp01(Current / maxHealth);
        Color old = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);

        GUI.color = Color.Lerp(Color.red, Color.green, t);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * t, rect.height - 4f), Texture2D.whiteTexture);

        GUI.color = old;

        if (barInScreenCorner)
        {
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = Mathf.RoundToInt(18f * s);
            labelStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(rect.x, rect.y - 28f * s, rect.width, 26f * s), $"HP {Current:0} / {maxHealth:0}", labelStyle);
        }
    }
}