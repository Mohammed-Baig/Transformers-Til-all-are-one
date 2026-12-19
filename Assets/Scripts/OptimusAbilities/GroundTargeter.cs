using UnityEngine;
using UnityEngine.InputSystem;

// Aim mode for ground-targeted abilities. Not a component: an ability creates one and drives it.
//
//   Activate():  targeter.Begin(radius, range, color);           // press the ability key: enter aim mode
//   Tick():      if (targeter.Update(transform)) { ... }          // true on the frame you left-click a valid spot
//   cancel:      targeter.End();                                  // press the ability key again
//
// While aiming, a ring on the ground follows the reticle. If the reticle is aimed at a unit, the
// ring goes on the floor under it. The spot is kept within the ability's range.
// Report BlocksAttacking from the ability, so the confirming click doesn't also fire the weapon.
public class GroundTargeter
{
    private const int RingPoints = 48;
    private static Material material;

    public bool IsAiming { get; private set; }
    public bool HasPoint { get; private set; }
    public Vector3 Point { get; private set; }

    private float radius;
    private float maxRange;
    private Color color;
    private LineRenderer ring;
    private bool swallowClick;

    // True while this wants the attack button for itself: while aiming, and until the
    // confirming click is let go of (so holding the button doesn't start firing right after).
    public bool BlocksAttacking
    {
        get
        {
            if (IsAiming) return true;

            if (swallowClick)
            {
                if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
                swallowClick = false;
            }
            return false;
        }
    }

    public void Begin(float strikeRadius, float range, Color previewColor)
    {
        radius = strikeRadius;
        maxRange = range;
        color = previewColor;
        IsAiming = true;
        HasPoint = false;
        swallowClick = false;

        if (ring == null)
        {
            GameObject go = new GameObject("AimPreview");
            ring = go.AddComponent<LineRenderer>();
            ring.loop = true;
            ring.positionCount = RingPoints;
            ring.useWorldSpace = true;
            ring.widthMultiplier = 0.3f;

            Material mat = GetMaterial();
            if (mat != null) ring.material = mat;
        }
        ring.enabled = false;
    }

    public void End()
    {
        IsAiming = false;
        HasPoint = false;
        swallowClick = false;

        if (ring != null)
        {
            Object.Destroy(ring.gameObject);
            ring = null;
        }
    }

    // Call every frame while aiming. Returns true on the frame the player confirms.
    public bool Update(Transform caster)
    {
        if (!IsAiming) return false;

        Vector3 spot;
        HasPoint = TryFindPoint(caster, out spot);
        Point = spot;

        if (ring != null)
        {
            ring.enabled = HasPoint;
            if (HasPoint) DrawRing(spot);
        }

        bool confirmed = HasPoint && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (confirmed) swallowClick = true;
        return confirmed;
    }

    bool TryFindPoint(Transform caster, out Vector3 point)
    {
        point = Vector3.zero;

        Camera cam = Camera.main;
        if (cam == null) return false;

        // What's under the center of the screen?
        Ray ray = cam.ScreenPointToRay(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        RaycastHit hit;
        if (!FirstSolidHit(ray, 300f, caster, false, out hit)) return false;

        // Put the ring on the floor: aiming at a unit should mark the ground beneath it
        Vector3 spot = hit.point;
        RaycastHit ground;
        if (FirstSolidHit(new Ray(spot + Vector3.up * 2f, Vector3.down), 60f, caster, true, out ground))
        {
            spot = ground.point;
        }

        // Keep it within range of the caster
        Vector3 flat = spot - caster.position;
        flat.y = 0f;
        if (flat.magnitude > maxRange)
        {
            Vector3 clamped = caster.position + flat.normalized * maxRange;
            RaycastHit down;
            if (!FirstSolidHit(new Ray(clamped + Vector3.up * 50f, Vector3.down), 120f, caster, true, out down)) return false;
            spot = down.point;
        }

        point = spot;
        return true;
    }

    // The nearest thing a ray hits, ignoring the caster and projectiles (and optionally units)
    static bool FirstSolidHit(Ray ray, float distance, Transform caster, bool skipUnits, out RaycastHit result)
    {
        result = default(RaycastHit);
        RaycastHit[] hits = Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(caster)) continue;
            if (h.collider.GetComponent<Projectile>() != null) continue;
            if (skipUnits && h.collider.GetComponentInParent<Health>() != null) continue;

            if (h.distance < nearest)
            {
                nearest = h.distance;
                result = h;
                found = true;
            }
        }
        return found;
    }

    void DrawRing(Vector3 center)
    {
        float pulse = 0.7f + Mathf.Sin(Time.time * 8f) * 0.15f;
        Color c = new Color(color.r, color.g, color.b, pulse);
        ring.startColor = c;
        ring.endColor = c;

        for (int i = 0; i < RingPoints; i++)
        {
            float angle = i / (float)RingPoints * Mathf.PI * 2f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            ring.SetPosition(i, center + offset + Vector3.up * 0.15f);
        }
    }

    static Material GetMaterial()
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) material = new Material(shader);
        }
        return material;
    }
}
