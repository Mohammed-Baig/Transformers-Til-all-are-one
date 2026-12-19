using UnityEngine;
using StarterAssets;

// A stun. It's added at runtime to whatever gets stunned (never placed by hand). While stunned:
//   - a player-style character ignores its movement, sprint and jump controls (gravity and
//     momentum still work, so a stunned character in the air still falls)
//   - it can't fire its weapon, start abilities, or transform (those scripts check IsStunned)
//   - turrets and minions stop acting
// Abilities that are already running carry on, and the camera still turns.
//
// Diminishing returns: once a stun ends, the target can't be stunned again for a while
// (stunImmunity), so a team can't chain-stun someone forever.
public class StunStatus : MonoBehaviour
{
    public bool IsStunned => Time.time < stunnedUntil;
    public float Remaining => Mathf.Max(0f, stunnedUntil - Time.time);

    private Health health;
    private ThirdPersonController controller;
    private float stunnedUntil;
    private float immuneUntil;
    private GUIStyle style;

    // The way to stun something. Returns false if the target was immune (stunned too recently).
    public static bool TryApply(Health target, float duration, float immunityAfter)
    {
        StunStatus status = target.GetComponent<StunStatus>();
        if (status == null) status = target.gameObject.AddComponent<StunStatus>();

        return status.TryStun(duration, immunityAfter);
    }

    bool TryStun(float duration, float immunityAfter)
    {
        // Covers both "already stunned" and "just got out of a stun"
        if (Time.time < immuneUntil) return false;

        stunnedUntil = Time.time + duration;
        immuneUntil = stunnedUntil + immunityAfter;

        if (controller != null) controller.ControlsMovement = false;
        return true;
    }

    void Awake()
    {
        health = GetComponent<Health>();
        controller = GetComponent<ThirdPersonController>();
    }

    void Update()
    {
        if (controller != null && !controller.ControlsMovement && !IsStunned)
        {
            controller.ControlsMovement = true;
        }
    }

    void OnDestroy()
    {
        if (controller != null) controller.ControlsMovement = true;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !IsStunned) return;
        if (health != null && health.IsDead) return;

        float s = Screen.height / 1080f;
        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = new Color(1f, 0.9f, 0.2f);

        // The player (the one with the corner health bar): a big message in the middle of the screen
        if (health != null && health.barInScreenCorner)
        {
            style.fontSize = Mathf.RoundToInt(48f * s);
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 70f * s), $"STUNNED  {Remaining:0.0}", style);
            return;
        }

        // Everyone else: a label over their head
        Camera cam = Camera.main;
        if (cam == null) return;

        float barHeight = health != null ? health.barHeight : 2.5f;
        Vector3 screenPoint = cam.WorldToScreenPoint(transform.position + Vector3.up * barHeight);
        if (screenPoint.z <= 0f) return;

        style.fontSize = Mathf.RoundToInt(18f * s);
        GUI.Label(new Rect(screenPoint.x - 100f * s, Screen.height - screenPoint.y + 44f * s, 200f * s, 26f * s), "STUNNED", style);
    }
}
