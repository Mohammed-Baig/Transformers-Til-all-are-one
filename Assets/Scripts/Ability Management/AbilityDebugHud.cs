using UnityEngine;

// Abilities implement this so the debug HUD can show their state.
public interface IAbilityStatus
{
    string AbilityName { get; }
    string Status { get; }
}

// Put this on the character prefab. Draws a little box in the bottom-left of the
// screen listing every ability on the character and whether it's ready, active, or on cooldown.
public class AbilityDebugHud : MonoBehaviour
{
    private IAbilityStatus[] abilities;
    private GUIStyle style;

    void Awake()
    {
        abilities = GetComponents<IAbilityStatus>();
    }

    void OnGUI()
    {
        if (abilities == null || abilities.Length == 0 || Event.current.type != EventType.Repaint) return;

        float s = Screen.height / 1080f;
        float lineHeight = 28f * s;
        float width = 440f * s;
        float height = lineHeight * abilities.Length + 12f * s;
        Rect box = new Rect(30f * s, Screen.height - 130f * s - height, width, height);

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = old;

        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.RoundToInt(20f * s);
        style.normal.textColor = Color.white;

        for (int i = 0; i < abilities.Length; i++)
        {
            Rect line = new Rect(box.x + 10f * s, box.y + 6f * s + i * lineHeight, width, lineHeight);
            IAbilityStatus ability = abilities[i];
            bool locked = ability is Behaviour behaviour && !behaviour.enabled;
            string status = locked ? "locked in this form" : ability.Status;
            GUI.Label(line, $"{ability.AbilityName}: {status}", style);
        }
    }
}