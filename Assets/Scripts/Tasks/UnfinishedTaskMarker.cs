using System.Collections;
using UnityEngine;

/// <summary>
/// A bubble that bobs above a door (e.g. the hub doors to W1-W4) while that area's task hasn't
/// been completed yet. It goes away for good once the task is done.
///
///   Door locked (its Requirement isn't met yet)  -> a padlock bubble, still (Locked Bubble).
///   Door open, task not done                      -> the "!" bubble, bobbing.
///   Task done                                     -> nothing.
///
/// The first time Pip sees a door that has just unlocked, the padlock pops into a "!" with
/// sparkles and a sound, so the player notices the next area is open. That moment is saved
/// (flag "door_unlocked_[scene]") so it only happens once.
///
/// Setup: put it on the door, pick the area's Task, the "!" sprite (Art/UI/Prompt_Bubble) and
/// the padlock sprite (Art/UI/Lock_Bubble). The bubble sits above the top of the door's collider.
/// Optionally set "Hide While Shown" to the door's own Interact prompt, so the two bubbles
/// never show at the same time.
/// </summary>
public class UnfinishedTaskMarker : MonoBehaviour
{
    [SerializeField, Tooltip("The task for the area behind this door.")]
    private TaskData task;
    [SerializeField, Tooltip("The \"!\" bubble picture (Art/UI/Prompt_Bubble).")]
    private Sprite bubble;
    [SerializeField, Tooltip("The padlock bubble shown while the door is locked (Art/UI/Lock_Bubble).")]
    private Sprite lockedBubble;
    [SerializeField, Tooltip("Gap between the top of the door and the bubble.")]
    private float gap = 0.5f;
    [SerializeField, Tooltip("Extra nudge for the bubble, if the collider doesn't match the door art.")]
    private Vector2 offset;
    [SerializeField, Min(0.1f)] private float scale = 0.9f;
    [SerializeField] private Color color = new Color(1f, 0.85f, 0.4f, 1f);
    [SerializeField, Tooltip("Colour of the padlock bubble.")]
    private Color lockedColor = new Color(0.8f, 0.75f, 0.8f, 0.9f);
    [SerializeField, Tooltip("Optional: hide the bubble while this is showing (the door's Interact prompt).")]
    private GameObject hideWhileShown;
    [SerializeField] private int sortingOrder = 20;

    private GameObject _bubble;
    private SpriteRenderer _renderer;
    private Vector3 _base;
    private Door _door;
    private bool _unlocking; // Playing the "just unlocked" pop.

    public bool Visible => _bubble != null && _bubble.activeSelf;

    /// <summary>True while the padlock is showing.</summary>
    public bool ShowingLock => Visible && _renderer.sprite == lockedBubble && lockedBubble != null;

    private bool Locked => _door != null && !_door.Requirement.IsMet;

    private void Start()
    {
        if (bubble == null || task == null)
            return;
        _door = GetComponent<Door>();

        Vector3 top = transform.position;
        var area = GetComponent<Collider2D>();
        if (area != null)
            top = new Vector3(area.bounds.center.x, area.bounds.max.y, 0f);

        float half = bubble.bounds.extents.y * scale;
        Vector3 world = top + new Vector3(offset.x, gap + half + offset.y, 0f);

        _bubble = new GameObject("TaskMarker");
        _bubble.transform.SetParent(transform, false);
        _bubble.transform.localScale = Vector3.one * scale;
        _base = transform.InverseTransformPoint(world);
        _bubble.transform.localPosition = _base;

        _renderer = _bubble.AddComponent<SpriteRenderer>();
        _renderer.sprite = bubble;
        _renderer.color = color;
        _renderer.sortingOrder = sortingOrder;
        _bubble.SetActive(false);

        // Did this door just unlock since Pip was last here? Celebrate it once.
        if (HasLock() && !Locked && !TaskManager.IsCompleted(task) && !UnlockSeen())
            StartCoroutine(PlayUnlock());
    }

    private void Update()
    {
        if (_bubble == null || _unlocking)
            return;

        bool show = !TaskManager.IsCompleted(task) && (hideWhileShown == null || !hideWhileShown.activeSelf);
        if (_bubble.activeSelf != show)
            _bubble.SetActive(show);
        if (!show)
            return;

        if (Locked && lockedBubble != null)
        {
            _renderer.sprite = lockedBubble;
            _renderer.color = lockedColor;
            _bubble.transform.localPosition = _base; // A locked door's bubble stays still.
        }
        else
        {
            _renderer.sprite = bubble;
            _renderer.color = color;
            _bubble.transform.localPosition = _base + Vector3.up * (Mathf.Sin(Time.time * 3.5f) * 0.08f);
        }
    }

    // ------------------------------------------------------------------ The "just unlocked" moment

    private bool HasLock() =>
        _door != null && (_door.Requirement.requiredTasks.Count > 0 || !string.IsNullOrEmpty(_door.Requirement.requiredFlag));

    private string UnlockFlag => "door_unlocked_" + (_door != null ? _door.Destination.sceneName : name);

    private bool UnlockSeen()
    {
        SaveData save = GameManager.Instance != null ? GameManager.Instance.Save : null;
        return save == null || save.HasFlag(UnlockFlag);
    }

    private IEnumerator PlayUnlock()
    {
        _unlocking = true;
        _bubble.SetActive(true);
        _renderer.sprite = lockedBubble != null ? lockedBubble : bubble;
        _renderer.color = lockedColor;
        _bubble.transform.localPosition = _base;

        // Wait for the scene to fade in, then a little shake...
        yield return new WaitForSeconds(0.8f);
        Vector3 size = Vector3.one * scale;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            _bubble.transform.localPosition = _base + new Vector3(Mathf.Sin(t * 60f) * 0.06f, 0f, 0f);
            yield return null;
        }

        // ...and the padlock pops into the "!".
        AudioManager.Play(SoundIds.Checkpoint);
        Fx.Sparkle(_bubble.transform.position, new Color(1f, 0.85f, 0.4f), 16);
        _renderer.sprite = bubble;
        _renderer.color = color;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = t / 0.3f;
            float pop = 1f + Mathf.Sin(k * Mathf.PI) * 0.45f;
            _bubble.transform.localScale = size * pop;
            _bubble.transform.localPosition = _base;
            yield return null;
        }
        _bubble.transform.localScale = size;

        if (GameManager.Instance != null)
            GameManager.Instance.Save.SetFlag(UnlockFlag);
        _unlocking = false;
    }
}
