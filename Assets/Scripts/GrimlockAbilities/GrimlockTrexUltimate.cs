using UnityEngine;
using StarterAssets;

// Grimlock's ultimate: transforms him into T-Rex form.
// Uses Ultimate charge meter (fills over time and by dealing/taking data).
// When charged, press Ultimate key to transform into T-Rex form for duration.
// Auto-reverts to robot when duration expires OR when form is switched off.

public class GrimlockTrexUltimate : UltimateAbility
{
    [Header("Transformation")]
    [Tooltip("Index of the T-Rex form in FormController's Alt Forms list.")]
    public int trexFormIndex = 0;
    [Tooltip("How long the T-Rex form lasts before reverting (seconds).")]
    public float duration = 15f;

    private FormController forms;
    private float revertTime;
    private bool transformed;
    private bool formWasActiveLastCheck;

    // Lock robot abilities when in T-Rex form, but keep this ultimate enabled
    public override bool AllowedInAltForm(AltForm form) => form is GrimlockTrexForm;

    protected override string DisplayName => "T-Rex Form";
    protected override string ActiveStatus => transformed
        ? $"T-REX: {Mathf.CeilToInt(revertTime - Time.time)}s remaining"
        : base.ActiveStatus;

    protected override void Awake()
    {
        base.Awake();
        forms = GetComponent<FormController>();
        formWasActiveLastCheck = false;
    }

    protected override void OnUltimateStart()
    {
        if (forms == null)
        {
            Debug.LogWarning("GrimlockTrexUltimate: no FormController found.");
            Finish();
            return;
        }

        forms.SwitchTo(trexFormIndex);
        transformed = true;
        revertTime = Time.time + duration;
        formWasActiveLastCheck = true;
    }

    protected override void Update()
    {
        base.Update();

        // Fallback: if form is no longer active but we're still "transformed", revert
        if (transformed && forms != null && forms.ActiveIndex != trexFormIndex)
        {
            transformed = false;
            Finish();
        }
    }

    protected override void Tick()
    {
        if (!transformed) { Finish(); return; }

        // Check if duration has expired
        if (Time.time >= revertTime)
        {
            forms.SwitchTo(-1); // back to robot
            transformed = false;
            Finish();
            return;
        }

        // Also check if form was deactivated (safety net)
        if (formWasActiveLastCheck && forms != null && forms.ActiveIndex != trexFormIndex)
        {
            transformed = false;
            Finish();
        }
        formWasActiveLastCheck = forms != null && forms.ActiveIndex == trexFormIndex;
    }

    protected override void OnInterrupted()
    {
        if (transformed && forms != null) forms.SwitchTo(-1);
        transformed = false;
        // Re-enable ALL abilities when leaving T-Rex form
        var wc = GetComponent<WeaponController>();
        if (wc != null) wc.weapon = null; // reset weapon
        base.OnInterrupted();
    }

    // Extra safety: make sure we revert if the component is disabled
    protected override void OnDisable()
    {
        if (transformed && forms != null) forms.SwitchTo(-1);
        transformed = false;
        base.OnDisable();
    }
}