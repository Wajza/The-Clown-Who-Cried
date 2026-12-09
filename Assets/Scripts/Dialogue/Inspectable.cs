using UnityEngine;

/// <summary>
/// Something Pip can look at or use with Interact (F): a mirror, a sign, a poster...
/// It plays a conversation (usually Pip thinking out loud, or narration) and, when that's
/// finished, sends a task signal (e.g. "p1_mirror") that a SignalObjective can count.
///
/// Use the conversation's "Set Flag When Finished" if a door or NPC should react afterwards
/// (e.g. the front door opens once "p1_looked_in_mirror" is set).
///
/// Damage To Pip: if above 0, using it HURTS Pip instead (e.g. W2's cracked fake mirrors): she
/// loses that many hits and is knocked away from it; no conversation plays.
///
/// Setup: like an NPC: a sprite, a trigger Collider2D as the "use" range, this script, and
/// optionally a child prompt.
/// </summary>
public class Inspectable : Interactable
{
    [SerializeField, Tooltip("What Pip thinks/sees when she looks at it.")]
    private DialogueData dialogue;

    [SerializeField, Tooltip("Optional task signal sent after the conversation, e.g. 'p1_mirror'.")]
    private string signalKey;

    [SerializeField, Min(0), Tooltip("Above 0: using it hurts Pip (e.g. a cracked mirror) instead of talking.")]
    private int damageToPip;

    [SerializeField, Tooltip("Optional sound id played when it's used, e.g. sfx_mirror_crack.")]
    private string useSound;

    public override bool CanInteract =>
        damageToPip > 0 ||
        (dialogue != null && DialogueRunner.Instance != null && !DialogueRunner.Instance.IsRunning);

    public override void Interact()
    {
        if (!string.IsNullOrEmpty(useSound))
            AudioManager.Play(useSound);

        if (damageToPip > 0)
        {
            HurtPip();
            return;
        }

        DialogueRunner.Instance.StartDialogue(dialogue, onFinished: () =>
        {
            if (!string.IsNullOrEmpty(signalKey))
                GameEvents.RaiseTaskSignal(signalKey);
        });
    }

    private void HurtPip()
    {
        PlayerController pip = PlayerController.Current;
        PlayerHealth health = pip != null ? pip.GetComponent<PlayerHealth>() : null;
        if (health == null)
            return;
        Fx.Glass(GetComponent<Collider2D>() != null ? (Vector2)GetComponent<Collider2D>().bounds.center : (Vector2)transform.position);
        // Source = this object, so the knockback pushes Pip away from it.
        health.TakeDamage(new DamageInfo(damageToPip, Vector2.zero, transform.position, gameObject));
        if (!string.IsNullOrEmpty(signalKey))
            GameEvents.RaiseTaskSignal(signalKey);
    }
}
