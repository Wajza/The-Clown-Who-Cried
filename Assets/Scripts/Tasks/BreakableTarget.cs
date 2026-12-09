using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Something Pip breaks for a task: P3's balloons (popped by Star Coins), P4's pots (smashed by
/// the mallet). My teammate's coins and mallet hit anything with the IDamageable interface, so
/// they work on this without knowing what it is.
///
/// WHEN IT BREAKS (after Hits To Break hits)
///   - sends its task signal (e.g. "p3_balloon"), which a SignalObjective counts,
///   - remembers it in the save (flag "broken_[Save Id]"), so it stays broken after a reload,
///   - switches itself off.
///
/// Only While Task Active: if set, hits do nothing until that task is running. Otherwise a
/// balloon popped before talking to the vendor would be lost for good and the count could
/// never reach 8.
///
/// Break Effect / Break Sound: the particles and sound when it breaks (balloons pop, pots smash).
///
/// Mallet Only: if set, only mallet swings count (P4's pots); coins and other hits are ignored
/// completely, with no flash and no break.
///
/// Setup: a GameObject with a Collider2D (the part that can be hit), a sprite child, and this
/// script. For P4's last pot, also give it the "Pogo" tag so the mallet's down-swing bounces.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BreakableTarget : MonoBehaviour, IDamageable
{
    [SerializeField, Tooltip("Task signal sent when it breaks, e.g. 'p3_balloon'.")]
    private string signalKey;

    [SerializeField, Tooltip("Unique name in the whole game, e.g. 'tumbleton_balloon_3'. Used to remember it's broken.")]
    private string saveId;

    [SerializeField, Min(1)] private int hitsToBreak = 1;

    [SerializeField, Tooltip("Optional: ignore hits until this task is running.")]
    private TaskData onlyWhileTaskActive;

    [SerializeField, Tooltip("Only the mallet can break it (coins and other hits are ignored).")]
    private bool malletOnly;

    [SerializeField, Tooltip("Optional: flashes white when hit.")]
    private SpriteRenderer sprite;

    [Header("When it breaks")]
    [SerializeField, Tooltip("Particles: Balloon = rubber scraps, Pot = shards and dust.")]
    private BreakBurst.Style breakEffect = BreakBurst.Style.None;

    [SerializeField, Tooltip("Particles take the sprite's own color. Untick to use Particle Color.")]
    private bool colorFromSprite = true;

    [SerializeField] private Color particleColor = Color.white;

    [SerializeField, Tooltip("Sound id from SoundIds, e.g. sfx_balloon_pop, sfx_pot_break.")]
    private string breakSound = SoundIds.Break;

    // ------------------------------------------------------------------ Public API

    /// <summary>Fired with this target when it breaks.</summary>
    public event Action<BreakableTarget> Broken;

    public string SaveId => saveId;
    public int HitsLeft { get; private set; }
    public bool IsBroken => IsBrokenInSave(saveId);

    /// <summary>Can hits break it right now?</summary>
    public bool AcceptsHits =>
        onlyWhileTaskActive == null || (TaskManager.Instance != null && TaskManager.Instance.IsActive(onlyWhileTaskActive));

    public void TakeDamage(DamageInfo info)
    {
        if (!isActiveAndEnabled || !AcceptsHits)
            return;
        if (malletOnly && info.Type != DamageType.Mallet)
            return;

        HitsLeft -= Mathf.Max(1, info.Amount);
        if (HitsLeft > 0)
        {
            if (sprite != null)
                StartCoroutine(Flash());
            return;
        }

        if (GameManager.Instance != null)
            GameManager.Instance.Save.SetFlag(BrokenFlag(saveId));
        AudioManager.Play(string.IsNullOrEmpty(breakSound) ? SoundIds.Break : breakSound);
        SpawnBreakEffect();
        Broken?.Invoke(this);
        GameEvents.RaiseTaskSignal(signalKey);
        gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ Unity lifecycle

    private void Awake() => HitsLeft = hitsToBreak;

    private void OnEnable() => GameEvents.SceneLoaded += OnSceneLoaded;
    private void OnDisable() => GameEvents.SceneLoaded -= OnSceneLoaded;

    private void Start() => HideIfBroken();

    // The save is only ready by SceneLoaded when Play starts in this scene in the Editor.
    private void OnSceneLoaded(string sceneName, string spawnPointId) => HideIfBroken();

    // ------------------------------------------------------------------ Helpers

    private void HideIfBroken()
    {
        if (IsBroken)
            gameObject.SetActive(false);
    }

    private void SpawnBreakEffect()
    {
        if (breakEffect == BreakBurst.Style.None)
            return;
        Color color = colorFromSprite ? BreakBurst.AverageColor(sprite, particleColor) : particleColor;
        Vector3 center = sprite != null ? sprite.bounds.center : transform.position;
        BreakBurst.Spawn(breakEffect, center, color, sprite);
    }

    private static string BrokenFlag(string id) => $"broken_{id}";

    private static bool IsBrokenInSave(string id)
    {
        GameManager gm = GameManager.Instance;
        return gm != null && !string.IsNullOrEmpty(id) && gm.Save.HasFlag(BrokenFlag(id));
    }

    private IEnumerator Flash()
    {
        Color original = sprite.color;
        sprite.color = Color.white;
        yield return new WaitForSeconds(0.08f);
        sprite.color = original;
    }
}
