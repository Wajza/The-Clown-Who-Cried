using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays a list of sprites on a UI Image, like a tiny animation (e.g. Pip idling on the title screen).
/// Uses unscaled time, so it keeps playing while the game is paused.
///
/// Setup: on an Image; fill Frames in order and pick the speed.
/// </summary>
[RequireComponent(typeof(Image))]
public class UiFlipbook : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 12f;
    [SerializeField, Tooltip("A slow up-and-down bob on top of the animation (UI units). 0 = none.")]
    private float bob = 0f;
    [SerializeField, Min(0.1f)] private float bobSeconds = 2.5f;

    private Image _image;
    private RectTransform _rect;
    private Vector2 _basePosition;

    private void Awake()
    {
        _image = GetComponent<Image>();
        _rect = transform as RectTransform;
        if (_rect != null)
            _basePosition = _rect.anchoredPosition;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (frames != null && frames.Length > 0)
        {
            int index = (int)(t * framesPerSecond) % frames.Length;
            if (frames[index] != null && _image.sprite != frames[index])
                _image.sprite = frames[index];
        }

        if (bob > 0f && _rect != null)
            _rect.anchoredPosition = _basePosition + Vector2.up * (Mathf.Sin(t * Mathf.PI * 2f / bobSeconds) * bob);
    }
}
