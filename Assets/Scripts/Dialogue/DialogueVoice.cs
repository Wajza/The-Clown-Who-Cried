using UnityEngine;

/// <summary>
/// The little "ni ni ni" voice while a line types out (like many cosy games). Each speaker has
/// their own syllable and pitch (DialogueSpeaker > Voice). A syllable plays every few letters,
/// never faster than Min Gap, and skips spaces and punctuation, so it stays gentle.
/// Narration (no speaker) is silent.
///
/// Used by DialogueRunner: one per line, told each time more letters appear.
/// </summary>
public class DialogueVoice
{
    private const int LettersPerSyllable = 3;
    private const float MinGap = 0.075f;      // Seconds between syllables, at most ~13 per second.
    private const float PitchWobble = 0.05f;  // Small random change per syllable, so it sounds alive.

    private readonly DialogueSpeaker _speaker;
    private int _lettersSinceLast = LettersPerSyllable; // First letter speaks straight away.
    private float _lastTime = -1f;

    public DialogueVoice(DialogueSpeaker speaker) => _speaker = speaker;

    public void LettersShown(DialogueUI ui, int from, int to)
    {
        if (_speaker == null || string.IsNullOrEmpty(_speaker.voiceSound) || _speaker.voiceVolume <= 0f)
            return;

        bool speak = false;
        for (int i = from; i < to; i++)
        {
            if (!char.IsLetterOrDigit(ui.CharacterAt(i)))
                continue;
            _lettersSinceLast++;
            if (_lettersSinceLast >= LettersPerSyllable)
                speak = true;
        }
        if (!speak || Time.unscaledTime - _lastTime < MinGap)
            return;

        _lettersSinceLast = 0;
        _lastTime = Time.unscaledTime;
        float pitch = _speaker.voicePitch * (1f + Random.Range(-PitchWobble, PitchWobble));
        AudioManager.Play(_speaker.voiceSound, _speaker.voiceVolume, pitch);
    }
}
