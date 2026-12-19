using UnityEngine;
using UnityEngine.InputSystem;

// Ability "slots". Every character uses the same input for the same slot, so an ability can
// move from one character to another without rebinding anything.
public enum AbilitySlot
{
    Ability1,   // Q
    Ability2,   // E
    Ability3,   // F
    Secondary,  // Right mouse button (usually hold-to-use)
    Ultimate    // X
}

// The ONE place that decides which input each slot uses. To rebind a slot, change it here.
public static class AbilityInput
{
    public static Key KeyFor(AbilitySlot slot)
    {
        switch (slot)
        {
            case AbilitySlot.Ability1: return Key.Q;
            case AbilitySlot.Ability2: return Key.E;
            case AbilitySlot.Ability3: return Key.F;
            case AbilitySlot.Ultimate: return Key.X;
            default: return Key.None;
        }
    }

    public static bool WasPressed(AbilitySlot slot)
    {
        if (slot == AbilitySlot.Secondary)
        {
            return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        }

        Keyboard kb = Keyboard.current;
        return kb != null && kb[KeyFor(slot)].wasPressedThisFrame;
    }

    public static bool IsHeld(AbilitySlot slot)
    {
        if (slot == AbilitySlot.Secondary)
        {
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
        }

        Keyboard kb = Keyboard.current;
        return kb != null && kb[KeyFor(slot)].isPressed;
    }

    // Short name for the HUD, like "Q" or "Right-Click"
    public static string Label(AbilitySlot slot)
    {
        if (slot == AbilitySlot.Secondary) return "Right-Click";
        return KeyFor(slot).ToString();
    }
}
