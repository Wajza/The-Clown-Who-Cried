using UnityEngine;

/// <summary>
/// Sounds for things in the world that announce themselves with my teammate's STATIC events
/// (one event for every object of that kind):
///   Pickup.AnyCollected              -> pickup
///   PunchlineBomb.AnyExploded        -> bomb
///   RubberChickenCannon.AnyFired     -> cannon
/// plus my own GameEvents.CheckpointReached -> checkpoint.
///
/// Enemy pops have no static event (each enemy has its own Popped), so they're not here yet
/// (TEAMMATE_TODO #12).
///
/// Setup: on the GameSystems prefab (the builder adds it).
/// </summary>
public class WorldSounds : MonoBehaviour
{
    private void OnEnable()
    {
        global::Pickup.AnyCollected += OnPickup;
        PunchlineBomb.AnyExploded += OnBomb;
        RubberChickenCannon.AnyFired += OnCannon;
        GameEvents.CheckpointReached += OnCheckpoint;
    }

    private void OnDisable()
    {
        global::Pickup.AnyCollected -= OnPickup;
        PunchlineBomb.AnyExploded -= OnBomb;
        RubberChickenCannon.AnyFired -= OnCannon;
        GameEvents.CheckpointReached -= OnCheckpoint;
    }

    // Each pickup has its own sound. The Balloon Shield and Star Fragments already play theirs
    // from PlayerSounds (shield on / fragment collected), so they don't get a second one here.
    private static void OnPickup(global::Pickup pickup)
    {
        switch (pickup)
        {
            case CottonCandy _: AudioManager.Play(SoundIds.CottonCandy); break;
            case ConfettiPopper _: AudioManager.Play(SoundIds.Popper); break;
            case BalloonShield _:
            case StarFragment _: break;
            default: AudioManager.Play(SoundIds.Pickup); break;
        }
    }
    private static void OnBomb(Vector2 position) => AudioManager.Play(SoundIds.Bomb);
    private static void OnCannon(RubberChickenCannon cannon) => AudioManager.Play(SoundIds.Cannon);
    private static void OnCheckpoint(string id) => AudioManager.Play(SoundIds.Checkpoint);
}
