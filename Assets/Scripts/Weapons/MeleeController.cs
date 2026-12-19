using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Punches on left-click. A short delay after the click, everything inside a
// sphere in front of the character gets hit. Physics objects get shoved.
// There's no health system yet, so "damage" just prints to the Console.
public class MeleeController : MonoBehaviour
{
    [Header("Punch")]
    [Tooltip("Where the punch lands, relative to the character: X = right, Y = up, Z = forward.")]
    public Vector3 punchOffset = new Vector3(0f, 1.2f, 1f);
    public float punchRadius = 1f;
    [Tooltip("Seconds between clicking and the punch actually connecting. Match this to your animation later.")]
    public float hitDelay = 0.15f;
    [Tooltip("Seconds before you can punch again.")]
    public float cooldown = 0.45f;
    public float damage = 15f;
    public float knockbackForce = 8f;

    [Header("Optional")]
    public GameObject hitEffectPrefab;
    public LayerMask hitLayers = ~0;

    private float nextPunchTime;

    void Update()
    {
        bool punchPressed = Mouse.current != null && Mouse.current.leftButton.isPressed;

        if (punchPressed && Time.time >= nextPunchTime)
        {
            nextPunchTime = Time.time + cooldown;
            StartCoroutine(PunchRoutine());
        }
    }

    IEnumerator PunchRoutine()
    {
        // Later: trigger your punch animation here, then wait for the fist to land.
        yield return new WaitForSeconds(hitDelay);
        DoHit();
    }

    void DoHit()
    {
        Vector3 center = transform.TransformPoint(punchOffset);
        Collider[] hits = Physics.OverlapSphere(center, punchRadius, hitLayers, QueryTriggerInteraction.Ignore);

        // One target can have several colliders, so only count each one once
        HashSet<Transform> alreadyHit = new HashSet<Transform>();

        foreach (Collider hit in hits)
        {
            // Don't punch yourself
            if (hit.transform.IsChildOf(transform)) continue;

            Rigidbody rb = hit.attachedRigidbody;
            Transform target = rb != null ? rb.transform : hit.transform;
            if (!alreadyHit.Add(target)) continue;

            Debug.Log($"Punch hit {target.name} for {damage} damage");
            // Once you have a health system:
            // target.GetComponent<IDamageable>()?.TakeDamage(damage);

            if (rb != null)
            {
                // Shove them forward and a little up
                Vector3 direction = (transform.forward + Vector3.up * 0.3f).normalized;
                rb.AddForce(direction * knockbackForce, ForceMode.Impulse);
            }

            if (hitEffectPrefab != null)
            {
                Instantiate(hitEffectPrefab, hit.ClosestPoint(center), Quaternion.identity);
            }
        }
    }

    // Shows the punch area as a red sphere when the character is selected in the editor
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0f, 0f, 0.4f);
        Gizmos.DrawSphere(transform.TransformPoint(punchOffset), punchRadius);
    }
}