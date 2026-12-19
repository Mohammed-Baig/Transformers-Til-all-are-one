using System;
using UnityEngine;

// Added at runtime to anything hit by Megatron's dark energon pulses (it's never placed by hand).
// Each hit builds a stack; stacks fade if the hits stop. At max stacks the target becomes
// CORRUPTED for a while: it's tinted purple and, in step 2, will fight its own side and explode on death.
// Controller is whoever corrupted it, so we know which team it now answers to.
public class CorruptionStatus : MonoBehaviour
{
    public int Stacks { get; private set; }
    public bool IsCorrupted { get; private set; }
    public Health Controller { get; private set; }

    // The team of whoever corrupted this unit. It keeps working even if the controller is gone.
    public int ControllerTeam { get; private set; } = -1;

    public event Action<CorruptionStatus> BecameCorrupted;
    public event Action<CorruptionStatus> Cleansed;

    private Health health;
    private int maxStacks = 5;
    private float stackFadeTime = 2f;
    private float corruptedDuration = 4f;
    private float lastStackTime;
    private float corruptedEndTime;

    private Renderer[] renderers;
    private Color[] originalColors;
    private MaterialPropertyBlock block;
    private float lastTint = -1f;

    private static readonly Color Purple = new Color(0.65f, 0.15f, 0.95f);

    // The way to apply stacks: finds or adds the status on the target, then adds stacks to it.
    public static CorruptionStatus AddStacks(Health target, Health controller, int amount,
                                             int maxStacks, float stackFadeTime, float corruptedDuration)
    {
        CorruptionStatus status = target.GetComponent<CorruptionStatus>();
        if (status == null) status = target.gameObject.AddComponent<CorruptionStatus>();

        status.Add(controller, amount, maxStacks, stackFadeTime, corruptedDuration);
        return status;
    }

    void Awake()
    {
        health = GetComponent<Health>();
        if (health != null) health.Died += OnTargetDied;

        // Remember the original colors so the purple tint can blend from them
        block = new MaterialPropertyBlock();
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        }
        renderers = list.ToArray();
        originalColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material m = renderers[i].sharedMaterial;
            if (m == null) originalColors[i] = Color.white;
            else if (m.HasProperty("_BaseColor")) originalColors[i] = m.GetColor("_BaseColor");
            else if (m.HasProperty("_Color")) originalColors[i] = m.GetColor("_Color");
            else originalColors[i] = Color.white;
        }
    }

    void Add(Health controller, int amount, int max, float fadeTime, float duration)
    {
        Controller = controller;
        ControllerTeam = controller != null ? controller.team : 0;
        maxStacks = Mathf.Max(1, max);
        stackFadeTime = fadeTime;
        corruptedDuration = duration;

        if (IsCorrupted)
        {
            // Already corrupted: more hits keep it going
            corruptedEndTime = Time.time + corruptedDuration;
            return;
        }

        Stacks = Mathf.Min(maxStacks, Stacks + amount);
        lastStackTime = Time.time;

        if (Stacks >= maxStacks) BecomeCorrupted();
    }

    void BecomeCorrupted()
    {
        IsCorrupted = true;
        corruptedEndTime = Time.time + corruptedDuration;
        BecameCorrupted?.Invoke(this);
    }

    void Update()
    {
        if (IsCorrupted)
        {
            if (Time.time >= corruptedEndTime) Clear();
        }
        else if (Stacks > 0 && Time.time - lastStackTime >= stackFadeTime)
        {
            // Stacks fade one at a time if the hits stop
            Stacks--;
            lastStackTime = Time.time;
        }

        UpdateTint();
    }

    void Clear()
    {
        bool wasCorrupted = IsCorrupted;
        Stacks = 0;
        IsCorrupted = false;
        if (wasCorrupted) Cleansed?.Invoke(this);
    }

    void OnTargetDied(Health h)
    {
        Clear();
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnTargetDied;
    }

    // Blends toward purple as stacks build, fully purple while corrupted
    void UpdateTint()
    {
        float t = IsCorrupted ? 1f : (Stacks / (float)maxStacks) * 0.6f;
        if (Mathf.Approximately(t, lastTint)) return;
        lastTint = t;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            if (t <= 0f)
            {
                r.SetPropertyBlock(null);
                continue;
            }

            Color c = Color.Lerp(originalColors[i], Purple, t);
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }
    }

    // A small purple bar under the health bar: fills with stacks, full while corrupted
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if ((Stacks <= 0 && !IsCorrupted) || (health != null && health.IsDead)) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        float barHeight = health != null ? health.barHeight : 2.5f;
        Vector3 screenPoint = cam.WorldToScreenPoint(transform.position + Vector3.up * barHeight);
        if (screenPoint.z <= 0f) return;

        float s = Screen.height / 1080f;
        float w = 110f * s;
        float h = 8f * s;
        Rect rect = new Rect(screenPoint.x - w * 0.5f, Screen.height - screenPoint.y + 14f * s, w, h);

        float fill = IsCorrupted ? 1f : Stacks / (float)maxStacks;

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = IsCorrupted ? new Color(0.85f, 0.35f, 1f) : Purple;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * fill, rect.height - 4f), Texture2D.whiteTexture);
        GUI.color = old;
    }
}