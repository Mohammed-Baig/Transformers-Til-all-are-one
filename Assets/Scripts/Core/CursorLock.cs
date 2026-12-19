using UnityEngine;
using UnityEngine.InputSystem;

// Captures the mouse for gameplay: hides the cursor and keeps it inside the game window.
// Esc frees the mouse (to reach the Editor or a menu). Clicking in the game window captures it again.
// Put this on any object in the scene. It isn't tied to a character, so it survives character swaps.
public class CursorLock : MonoBehaviour
{
    public bool lockOnStart = true;
    public Key releaseKey = Key.Escape;

    public static bool IsLocked => Cursor.lockState == CursorLockMode.Locked;

    private bool wantLocked;

    void Start()
    {
        if (lockOnStart) SetLocked(true);
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (IsLocked && kb != null && kb[releaseKey].wasPressedThisFrame)
        {
            SetLocked(false);
        }
        else if (!IsLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            SetLocked(true);
        }
    }

    // Coming back to the game window after alt-tabbing: capture the mouse again
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && wantLocked) SetLocked(true);
    }

    public void SetLocked(bool locked)
    {
        wantLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
