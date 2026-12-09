using UnityEngine;

/// <summary>
/// Marks a collider (e.g. the floating platforms in Chortle's arena) that Chortle's attacks
/// ignore completely: pies, rubber chickens and Punchline Bombs fly and fall straight through it.
/// Pip still stands on it as normal.
///
/// The projectiles use the casts below instead of plain Physics2D casts.
/// </summary>
public class BossPassThrough : MonoBehaviour
{
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[16];
    private static readonly Collider2D[] Overlaps = new Collider2D[16];

    /// <summary>True if attacks should pass through this collider.</summary>
    public static bool Ignores(Collider2D collider) =>
        collider != null && collider.GetComponentInParent<BossPassThrough>() != null;

    /// <summary>Like Physics2D.CircleCast, but skips pass-through colliders.</summary>
    public static RaycastHit2D CircleCast(Vector2 origin, float radius, Vector2 direction, float distance, LayerMask mask)
    {
        var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
        filter.SetLayerMask(mask);

        int count = Physics2D.CircleCast(origin, radius, direction, filter, Hits, distance);
        RaycastHit2D best = default;
        for (int i = 0; i < count; i++)
        {
            if (Ignores(Hits[i].collider))
                continue;
            if (best.collider == null || Hits[i].distance < best.distance)
                best = Hits[i];
        }
        return best;
    }

    /// <summary>Like Physics2D.OverlapCircle, but skips pass-through colliders.</summary>
    public static Collider2D OverlapCircle(Vector2 point, float radius, LayerMask mask)
    {
        var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
        filter.SetLayerMask(mask);

        int count = Physics2D.OverlapCircle(point, radius, filter, Overlaps);
        for (int i = 0; i < count; i++)
            if (!Ignores(Overlaps[i]))
                return Overlaps[i];
        return null;
    }
}
