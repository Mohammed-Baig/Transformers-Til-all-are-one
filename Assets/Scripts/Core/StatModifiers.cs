using System.Collections.Generic;
using UnityEngine;

// Temporary damage buffs and resistances on a unit. It's added at runtime by whatever applies them
// (like Optimus's War Cry), so you never place it by hand. Health.TakeDamage reads it:
//   - the ATTACKER's DamageDealtMultiplier scales damage they deal (1.25 = 25% more)
//   - the VICTIM's DamageTakenMultiplier scales damage they take (0.7 = 30% less)
//
// Each modifier has a key (whoever applied it) and an expiry time. Applying the same key again
// just refreshes it, so an aura can re-apply every fraction of a second and the buff simply stops
// when the unit leaves the aura. Modifiers from different keys multiply together.
public class StatModifiers : MonoBehaviour
{
    private class Modifier
    {
        public object key;
        public float dealt = 1f;
        public float taken = 1f;
        public float expireTime;
    }

    private readonly List<Modifier> modifiers = new List<Modifier>();
    private Health health;
    private GUIStyle style;

    public float DamageDealtMultiplier
    {
        get
        {
            float result = 1f;
            foreach (Modifier m in modifiers)
            {
                if (Time.time < m.expireTime) result *= m.dealt;
            }
            return result;
        }
    }

    public float DamageTakenMultiplier
    {
        get
        {
            float result = 1f;
            foreach (Modifier m in modifiers)
            {
                if (Time.time < m.expireTime) result *= m.taken;
            }
            return result;
        }
    }

    // The way to apply a modifier: finds or adds the component on the target, then sets (or refreshes) it.
    public static StatModifiers Apply(Health target, object key, float damageDealtMultiplier,
                                      float damageTakenMultiplier, float duration)
    {
        StatModifiers mods = target.GetComponent<StatModifiers>();
        if (mods == null) mods = target.gameObject.AddComponent<StatModifiers>();

        mods.Set(key, damageDealtMultiplier, damageTakenMultiplier, duration);
        return mods;
    }

    void Set(object key, float dealt, float taken, float duration)
    {
        foreach (Modifier m in modifiers)
        {
            if (m.key.Equals(key))
            {
                m.dealt = dealt;
                m.taken = taken;
                m.expireTime = Time.time + duration;
                return;
            }
        }

        modifiers.Add(new Modifier { key = key, dealt = dealt, taken = taken, expireTime = Time.time + duration });
    }

    void Awake()
    {
        health = GetComponent<Health>();
    }

    void Update()
    {
        modifiers.RemoveAll(m => Time.time >= m.expireTime);
    }

    // A small gold line of text under the health bar while a modifier is active, so you can see it working
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (health == null || health.IsDead) return;

        float dealt = DamageDealtMultiplier;
        float taken = DamageTakenMultiplier;
        bool hasDealt = Mathf.Abs(dealt - 1f) > 0.001f;
        bool hasTaken = Mathf.Abs(taken - 1f) > 0.001f;
        if (!hasDealt && !hasTaken) return;

        string text = "";
        if (hasDealt) text += "Damage " + FormatPercent(dealt - 1f);
        if (hasTaken) text += (text.Length > 0 ? "   " : "") + "Taken " + FormatPercent(taken - 1f);

        float s = Screen.height / 1080f;
        Rect rect;

        if (health.barInScreenCorner)
        {
            rect = new Rect(30f * s, Screen.height - 28f * s, 520f * s, 26f * s);
        }
        else
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 screenPoint = cam.WorldToScreenPoint(transform.position + Vector3.up * health.barHeight);
            if (screenPoint.z <= 0f) return;
            rect = new Rect(screenPoint.x - 130f * s, Screen.height - screenPoint.y + 24f * s, 260f * s, 24f * s);
        }

        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.alignment = health.barInScreenCorner ? TextAnchor.UpperLeft : TextAnchor.UpperCenter;
        style.fontSize = Mathf.RoundToInt(16f * s);
        style.normal.textColor = new Color(1f, 0.8f, 0.3f);

        GUI.Label(rect, text, style);
    }

    static string FormatPercent(float fraction)
    {
        string sign = fraction >= 0f ? "+" : "-";
        return sign + Mathf.Abs(fraction * 100f).ToString("0") + "%";
    }
}
