using UnityEngine;

// The visual for one pulse of the ultimate: a few purple arcs ("rings") that travel outward
// through the cone like a sound wave, fading in near the caster and out toward the edge.
// It's created in code by PulseWave.Spawn and removes itself when the last ring is out of range.
public class PulseWave : MonoBehaviour
{
    private const int Points = 28;
    private static Material material;

    private LineRenderer[] rings;
    private Vector3 origin;
    private Vector3 forward;
    private float halfAngle;
    private float range;
    private float speed;
    private float spacing;
    private float age;
    private float lifetime;
    private Color color;

    public static void Spawn(Vector3 origin, Vector3 forward, float halfAngle, float range, Color color,
                             float speed = 30f, int ringCount = 3, float ringSpacing = 1.5f)
    {
        GameObject go = new GameObject("PulseWave");
        PulseWave wave = go.AddComponent<PulseWave>();

        wave.origin = origin;
        wave.forward = forward;
        wave.halfAngle = halfAngle;
        wave.range = range;
        wave.color = color;
        wave.speed = Mathf.Max(1f, speed);
        wave.spacing = ringSpacing;

        int count = Mathf.Max(1, ringCount);

        // Done once the last (trailing) ring has traveled out of range
        wave.lifetime = (range + (count - 1) * ringSpacing) / wave.speed;

        Material mat = GetMaterial();
        wave.rings = new LineRenderer[count];
        for (int i = 0; i < count; i++)
        {
            GameObject child = new GameObject("Ring");
            child.transform.SetParent(go.transform, false);

            LineRenderer line = child.AddComponent<LineRenderer>();
            line.positionCount = Points;
            line.useWorldSpace = true;
            line.widthMultiplier = Mathf.Lerp(0.45f, 0.2f, count > 1 ? i / (float)(count - 1) : 0f);
            if (mat != null) line.material = mat;

            wave.rings[i] = line;
        }

        wave.Refresh();
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        Refresh();
    }

    void Refresh()
    {
        float front = speed * age;

        for (int i = 0; i < rings.Length; i++)
        {
            LineRenderer line = rings[i];
            float radius = front - i * spacing;

            // Not out yet, or already past the edge of the cone
            if (radius < 0.5f || radius > range)
            {
                line.enabled = false;
                continue;
            }
            line.enabled = true;

            // Fade in near the caster, fade out toward the edge, and dimmer for trailing rings
            float fadeIn = Mathf.Clamp01((radius - 0.5f) / 1.5f);
            float fadeOut = Mathf.Clamp01((range - radius) / 3f);
            float alpha = color.a * fadeIn * fadeOut * Mathf.Pow(0.65f, i);

            Color c = new Color(color.r, color.g, color.b, alpha);
            line.startColor = c;
            line.endColor = c;

            for (int p = 0; p < Points; p++)
            {
                float angle = Mathf.Lerp(-halfAngle, halfAngle, p / (float)(Points - 1));
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                line.SetPosition(p, origin + direction * radius);
            }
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