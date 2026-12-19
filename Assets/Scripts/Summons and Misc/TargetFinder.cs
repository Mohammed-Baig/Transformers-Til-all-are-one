using UnityEngine;

// Finds the nearest enemy for AI to go after. "Enemy" means any living Health on a different team.
// Shared by summons like the spider and by corrupted turrets.
public static class TargetFinder
{
    // Returns the nearest enemy's Health (or null if none are in range), and the collider that was
    // closest, so the caller can measure a distance to the edge of the target instead of its center.
    // "ignore" skips one Health, so a unit can look for enemies without picking itself.
    public static Health FindNearestEnemy(Vector3 origin, int team, float range, out Collider nearestCollider,
                                          Health ignore = null)
    {
        nearestCollider = null;
        Health best = null;
        float bestDistance = float.MaxValue;

        Collider[] hits = Physics.OverlapSphere(origin, range, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h == ignore || h.team == team || h.IsDead) continue;

            float distance = (c.bounds.ClosestPoint(origin) - origin).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = h;
                nearestCollider = c;
            }
        }

        return best;
    }
}