using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A character's weapon. Attacks on left-click using a WeaponData asset: a gun fires projectiles
// (with a magazine and reloading), a melee weapon swings through a cone in front of the character.
// Gun shots are aimed at the reticle (or the center of the screen), so they follow the camera's up/down angle.
//
// Which weapon is in use, in order of priority:
//   1. a temporary weapon an ability put in his hands (Optimus's axe during Axe Frenzy)
//   2. the current form's weapon (AltForm > Weapon Override), like a tank's heavy cannon
//   3. the character's own Weapon
// Each weapon keeps its own ammo, so swapping never refills anything.
public class WeaponController : MonoBehaviour
{
    [Header("Weapon")]
    [Tooltip("The weapon used in robot form, and in any form that doesn't bring its own. Create one with Assets > Create > Transformers > Weapon.")]
    public WeaponData weapon;
    [Tooltip("An empty child object at the barrel tip, with its blue Z-arrow pointing forward. Only guns need it.")]
    public Transform muzzlePoint;
    public Key reloadKey = Key.R;
    public bool showAmmoHud = true;

    [Header("Aiming")]
    [Tooltip("Optional. Drag your UI reticle here and shots will aim at wherever it sits on screen. Leave empty to aim at the exact center of the screen.")]
    public RectTransform reticle;
    [Tooltip("How far the aim ray looks for something to hit. If nothing is hit, shots aim at a point this far away.")]
    public float aimMaxDistance = 100f;
    [Tooltip("Which layers the aim ray can hit. Leave on Everything unless you have a reason not to.")]
    public LayerMask aimLayers = ~0;

    private class AmmoState
    {
        public int magazine;
        public int reserve;
    }

    private Camera aimCamera;
    private Collider[] ownColliders;
    private Health ownHealth;
    private FormController forms;
    private Ability[] abilities;
    private StunStatus stun;
    private float nextFireTime;

    private readonly Dictionary<WeaponData, AmmoState> ammoByWeapon = new Dictionary<WeaponData, AmmoState>();
    private bool reloading;
    private WeaponData reloadingWeapon;
    private float reloadStartTime;
    private float reloadEndTime;

    // A melee swing lands a moment after the button is pressed
    private bool swingPending;
    private WeaponData swingWeapon;
    private float swingTime;
    // Reference to melee callback for cooldown reduction etc.
    private Action<float, int> meleeHitCallback;

    private WeaponData temporaryWeapon;

    private GUIStyle bigStyle;
    private GUIStyle smallStyle;

    // The weapon in use right now
    public WeaponData ActiveWeapon
    {
        get
        {
            if (temporaryWeapon != null) return temporaryWeapon;

            AltForm form = forms != null ? forms.ActiveForm : null;
            return (form != null && form.weaponOverride != null) ? form.weaponOverride : weapon;
        }
    }

    // Put a weapon in the character's hands until ClearTemporaryWeapon is called.
    public void SetTemporaryWeapon(WeaponData temporary)
    {
        temporaryWeapon = temporary;
    }

    public void ClearTemporaryWeapon()
    {
        temporaryWeapon = null;
    }

    void Start()
    {
        aimCamera = Camera.main;
        ownColliders = GetComponentsInChildren<Collider>();
        ownHealth = GetComponent<Health>();
        forms = GetComponent<FormController>();
        abilities = GetComponents<Ability>();

        if (weapon == null) Debug.LogWarning("WeaponController: assign a Weapon asset (Assets > Create > Transformers > Weapon).");

        // Wire up melee hit callback from weapon data
        if (weapon != null) meleeHitCallback = weapon.OnMeleeHit;
    }

    void Update()
    {
        WeaponData current = ActiveWeapon;
        if (current == null) return;

        // Switching weapons cancels a reload, or a swing that hasn't landed yet
        if (reloading && current != reloadingWeapon) reloading = false;
        if (swingPending && current != swingWeapon) swingPending = false;

        // A melee swing lands a moment after the button was pressed
        if (swingPending && Time.time >= swingTime)
        {
            swingPending = false;
            if (ownHealth == null || !ownHealth.IsDead)
            {
                swingWeapon.Swing(transform, ownHealth != null ? ownHealth.team : 0, gameObject, ownHealth);
                // Callback for cooldown reduction etc. (pass damage and targets count)
                meleeHitCallback?.Invoke(swingWeapon.damage, swingWeapon.meleeMaxTargets > 0 ? swingWeapon.meleeMaxTargets : 0);
            }
        }

        AmmoState ammo = GetAmmo(current);
        bool limited = current.magazineSize > 0;

        if (reloading && Time.time >= reloadEndTime) FinishReload(current, ammo);

        // Manual reload
        var kb = Keyboard.current;
        if (limited && !reloading && ammo.magazine < current.magazineSize && HasReserve(current, ammo)
            && kb != null && kb[reloadKey].wasPressedThisFrame)
        {
            StartReload(current);
        }

        bool firePressed = Mouse.current != null && Mouse.current.leftButton.isPressed;
        if (!firePressed || reloading || Time.time < nextFireTime || AttackBlocked()) return;

        // Melee: start a swing. It lands after the weapon's hit delay.
        if (current.kind == WeaponKind.Melee)
        {
            nextFireTime = Time.time + current.fireDelay;
            swingPending = true;
            swingWeapon = current;
            swingTime = Time.time + current.meleeHitDelay;
            return;
        }

        if (limited && ammo.magazine <= 0)
        {
            // Empty: reload instead of firing
            if (current.autoReload && HasReserve(current, ammo)) StartReload(current);
            return;
        }

        if (Fire(current))
        {
            nextFireTime = Time.time + current.fireDelay;
            if (limited) ammo.magazine--;
        }
    }

    // Is something stopping the character from attacking? Being stunned, or an ability
    // (a raised shield, an aim mode) asking the weapon to stay quiet.
    bool AttackBlocked()
    {
        // A stunned character can't fire
        if (stun == null) stun = GetComponent<StunStatus>();
        if (stun != null && stun.IsStunned) return true;

        foreach (Ability a in abilities)
        {
            if (a != null && a.enabled && a.BlocksAttacking) return true;
        }
        return false;
    }

    // ---------- Ammo ----------

    AmmoState GetAmmo(WeaponData w)
    {
        if (!ammoByWeapon.TryGetValue(w, out AmmoState state))
        {
            state = new AmmoState
            {
                magazine = Mathf.Max(0, w.magazineSize),
                reserve = w.infiniteReserve ? 0 : w.reserveAmmo
            };
            ammoByWeapon[w] = state;
        }
        return state;
    }

    bool HasReserve(WeaponData w, AmmoState ammo)
    {
        return w.infiniteReserve || ammo.reserve > 0;
    }

    void StartReload(WeaponData w)
    {
        reloading = true;
        reloadingWeapon = w;
        reloadStartTime = Time.time;
        reloadEndTime = Time.time + w.reloadTime;
    }

    void FinishReload(WeaponData w, AmmoState ammo)
    {
        int needed = w.magazineSize - ammo.magazine;
        int taken = w.infiniteReserve ? needed : Mathf.Min(needed, ammo.reserve);

        ammo.magazine += taken;
        if (!w.infiniteReserve) ammo.reserve -= taken;
        reloading = false;
    }

    // For ammo pickups later: adds to the current weapon's reserve (does nothing if the reserve is infinite).
    public void AddReserveAmmo(int amount)
    {
        WeaponData w = ActiveWeapon;
        if (w != null && !w.infiniteReserve) GetAmmo(w).reserve += amount;
    }

    // ---------- Aiming and firing (guns) ----------

    // Where on the screen (in pixels) the reticle is.
    Vector2 GetReticleScreenPoint()
    {
        if (reticle == null)
        {
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        Canvas canvas = reticle.GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas = canvas.rootCanvas;
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                Camera cam = canvas.worldCamera != null ? canvas.worldCamera : aimCamera;
                return RectTransformUtility.WorldToScreenPoint(cam, reticle.position);
            }
        }

        // Screen Space - Overlay canvases: the position is already in screen pixels
        return reticle.position;
    }

    // Finds the world-space point under the reticle.
    Vector3 GetAimPoint()
    {
        Ray ray = aimCamera.ScreenPointToRay(GetReticleScreenPoint());
        RaycastHit[] hits = Physics.RaycastAll(ray, aimMaxDistance, aimLayers, QueryTriggerInteraction.Ignore);

        float closest = Mathf.Infinity;
        Vector3 closestPoint = ray.GetPoint(aimMaxDistance);

        foreach (RaycastHit hit in hits)
        {
            // The camera sits behind the player, so the ray passes through our own body. Skip that.
            if (hit.collider.transform.IsChildOf(transform)) continue;
            // Skip projectiles that happen to be in flight
            if (hit.collider.GetComponent<Projectile>() != null) continue;
            // Skip our own team's objects (our barrier, shield...) so we can aim through them
            Health hitHealth = hit.collider.GetComponentInParent<Health>();
            if (hitHealth != null && ownHealth != null && hitHealth.team == ownHealth.team) continue;

            if (hit.distance < closest)
            {
                closest = hit.distance;
                closestPoint = hit.point;
            }
        }

        return closestPoint;
    }

    // Returns true if a shot was actually fired (so ammo is only used up by real shots).
    bool Fire(WeaponData current)
    {
        if (muzzlePoint == null || current.projectilePrefab == null)
        {
            Debug.LogWarning("WeaponController: needs a Muzzle Point, and the weapon needs a Projectile Prefab.");
            return false;
        }

        // Default to straight out of the muzzle, in case there's no camera
        Vector3 direction = muzzlePoint.forward;

        if (aimCamera != null)
        {
            Vector3 aimPoint = GetAimPoint();
            direction = (aimPoint - muzzlePoint.position).normalized;

            // If the aim point ended up behind the muzzle (e.g. a wall right behind us),
            // just use the camera's forward direction instead of firing backwards.
            if (Vector3.Dot(direction, aimCamera.transform.forward) < 0f)
            {
                direction = aimCamera.transform.forward;
            }
        }

        current.Shoot(muzzlePoint.position, direction, ownHealth != null ? ownHealth.team : 0, gameObject, ownColliders);
        return true;
    }

    // ---------- Ammo display ----------

    void OnGUI()
    {
        WeaponData current = ActiveWeapon;
        if (!showAmmoHud || current == null || current.magazineSize <= 0 || Event.current.type != EventType.Repaint) return;

        AmmoState ammo = GetAmmo(current);
        float s = Screen.height / 1080f;
        float width = 340f * s;
        float x = Screen.width - width - 40f * s;
        float y = Screen.height - 300f * s;

        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight };
        }

        bool low = ammo.magazine <= Mathf.Max(1, current.magazineSize / 4);
        bigStyle.fontSize = Mathf.RoundToInt(56f * s);
        bigStyle.normal.textColor = low ? new Color(1f, 0.4f, 0.3f) : Color.white;
        smallStyle.fontSize = Mathf.RoundToInt(22f * s);
        smallStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(x, y, width, 70f * s), $"{ammo.magazine} / {current.magazineSize}", bigStyle);

        string reserveText = current.infiniteReserve ? "∞" : ammo.reserve.ToString();
        string line;
        if (reloading) line = "RELOADING...";
        else if (ammo.magazine <= 0 && !HasReserve(current, ammo)) line = "NO AMMO";
        else line = $"Reserve {reserveText}    [{reloadKey}] reload";
        GUI.Label(new Rect(x, y + 66f * s, width, 28f * s), line, smallStyle);

        if (reloading)
        {
            float t = Mathf.Clamp01((Time.time - reloadStartTime) / Mathf.Max(0.01f, reloadEndTime - reloadStartTime));
            Rect bar = new Rect(x, y + 98f * s, width, 10f * s);

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * t, bar.height - 2f), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}