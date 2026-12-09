using UnityEngine;

/// <summary>
/// Particle effects for things that happen all over the world, hooked to their events here so the
/// objects themselves don't need to know about effects (like WorldSounds does for sounds).
///   - Picking something up: a sparkle in the pickup's colour (confetti for the party popper).
///
/// Runs by itself when the game starts (no setup).
/// </summary>
public static class WorldFx
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Pickup.AnyCollected -= OnPickup;
        Pickup.AnyCollected += OnPickup;
    }

    private static void OnPickup(Pickup pickup)
    {
        Vector2 at = pickup.transform.position;
        switch (pickup)
        {
            case CottonCandy _: Fx.Sparkle(at, new Color(1f, 0.7f, 0.85f), 14); break;
            case ConfettiPopper _: Fx.Confetti(at, 20); break;
            case BalloonShield _: Fx.Sparkle(at, new Color(0.6f, 0.85f, 1f), 14); break;
            case StarFragment _: Fx.Sparkle(at, new Color(1f, 0.9f, 0.4f), 18); break;
            default: Fx.Sparkle(at, Color.white, 10); break;
        }
    }
}
