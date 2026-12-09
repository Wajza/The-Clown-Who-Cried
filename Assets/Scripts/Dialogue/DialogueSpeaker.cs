using UnityEngine;

/// <summary>
/// Who is talking: a name, a portrait and a name colour. One asset per character
/// (Pip, the Mayor, ...), reused by every line they say.
///
/// Create one: right-click in the Project window > Create > Clown Who Cried > Dialogue > Speaker.
///
/// Like DialogueData, this is a "data asset": its fields are public because they are only
/// information, and nothing needs to check them when they change.
/// </summary>
[CreateAssetMenu(menuName = "Clown Who Cried/Dialogue/Speaker", fileName = "Speaker_")]
public class DialogueSpeaker : ScriptableObject
{
    [Tooltip("Name shown above the text box.")]
    public string displayName = "Someone";

    [Tooltip("Optional face shown next to the text. Leave empty for no portrait.")]
    public Sprite portrait;

    [Tooltip("Colour of the name.")]
    public Color nameColor = Color.white;

    [Header("Voice (the little \"ni ni ni\" while they talk)")]
    [Tooltip("Sound id of one syllable: voice_ni (bright), voice_na (open), voice_no (round, deep). Empty = silent.")]
    public string voiceSound = SoundIds.VoiceNi;

    [Range(0.4f, 2f), Tooltip("1 = normal. Higher = smaller/squeakier, lower = bigger/deeper.")]
    public float voicePitch = 1f;

    [Range(0f, 1f)] public float voiceVolume = 0.6f;
}
