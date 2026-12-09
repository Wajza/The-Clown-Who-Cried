using UnityEngine;

/// <summary>
/// A stall that takes one box of punchlines in W1 "Punchline Delivery". When Pip walks into it
/// while carrying a CarryableBox, the box is delivered (it disappears), the stall shows it's
/// served, and the task signal "w1_delivered" is sent (the task counts 5 of them).
///
/// Each stall takes ONE box per attempt. If the task fails (time ran out) or starts again, every
/// stall is ready again. A served stall is REMEMBERED for the current attempt (SavedState), so
/// leaving W1 and coming back doesn't empty the stalls (teammate's change).
///
/// WAITING BUBBLE: while the task runs, a "!" bubble bobs above every stall that still needs a
/// box (the Waiting Bubble sprite). It disappears once the stall is served.
///
/// Setup: a GameObject with a stall sprite, a trigger BoxCollider2D (the counter Pip walks
/// into), this script, the W1 task, the "!" bubble sprite, and optionally a "Served Marker" child.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class DeliveryStall : MonoBehaviour
{
    [SerializeField] private TaskData task;
    [SerializeField] private string signalKey = "w1_delivered";
    [SerializeField, Tooltip("Optional: shown once this stall got its box.")]
    private GameObject servedMarker;

    [Header("Waiting bubble")]
    [SerializeField, Tooltip("The \"!\" shown above the stall while it still needs a box (Art/UI/Prompt_Bubble).")]
    private Sprite waitingBubble;

    [SerializeField, Tooltip("Gap between the top of the stall's art and the bubble.")]
    private float bubbleGap = 0.4f;

    [SerializeField, Min(0.1f)] private float bubbleScale = 0.8f;

    public bool Served { get; private set; }

    /// <summary>Is the "!" showing right now?</summary>
    public bool WaitingBubbleVisible => _bubble != null && _bubble.activeSelf;

    private GameObject _bubble;
    private Vector3 _bubbleBase;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        SetServed(SavedState.Get(ServedKey)); // Still served if this attempt already delivered here.
        GameEvents.TaskStarted += OnTaskReset;
        GameEvents.TaskFailed += OnTaskReset;
    }

    private void Start() => MakeBubble();

    private void Update()
    {
        if (_bubble == null)
            return;
        bool waiting = !Served && TaskManager.Instance != null && TaskManager.Instance.IsActive(task);
        if (_bubble.activeSelf != waiting)
            _bubble.SetActive(waiting);
        if (waiting)
            _bubble.transform.localPosition = _bubbleBase + Vector3.up * (Mathf.Sin(Time.time * 4f) * 0.08f);
    }

    private void MakeBubble()
    {
        if (waitingBubble == null)
            return;

        // Above the stall's art (all its sprites), or above the trigger if it has none.
        Bounds bounds = GetComponent<Collider2D>().bounds;
        int order = 0, layer = 0;
        bool first = true;
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (first) { bounds = sr.bounds; first = false; }
            else bounds.Encapsulate(sr.bounds);
            order = Mathf.Max(order, sr.sortingOrder);
            layer = sr.sortingLayerID;
        }

        _bubble = new GameObject("WaitingBubble");
        _bubble.transform.SetParent(transform, false);
        _bubble.transform.localScale = Vector3.one * bubbleScale;
        float half = waitingBubble.bounds.extents.y * bubbleScale;
        _bubbleBase = transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.max.y + bubbleGap + half, 0f));
        _bubble.transform.localPosition = _bubbleBase;

        var renderer = _bubble.AddComponent<SpriteRenderer>();
        renderer.sprite = waitingBubble;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order + 5;
        _bubble.SetActive(false);
    }

    private void OnDestroy()
    {
        GameEvents.TaskStarted -= OnTaskReset;
        GameEvents.TaskFailed -= OnTaskReset;
    }

    private void OnTaskReset(TaskData resetTask)
    {
        if (resetTask == task)
            SetServed(false);
    }

    // Stay (not just Enter): Pip may already stand here when she gets back with a box.
    private void OnTriggerStay2D(Collider2D other)
    {
        CarryableBox box = CarryableBox.Carried;
        if (box == null || Served || other.GetComponentInParent<PlayerController>() == null)
            return;
        if (TaskManager.Instance == null || !TaskManager.Instance.IsActive(task))
            return;

        box.Deliver();
        AudioManager.Play(SoundIds.BoxDeliver);
        Fx.Confetti((Vector2)GetComponent<Collider2D>().bounds.center + Vector2.up * 0.5f);
        SetServed(true);
        SavedState.Set(ServedKey);
        GameEvents.RaiseTaskSignal(signalKey);
    }

    // Wiped by SavedState when the task fails or starts again.
    private string ServedKey => SavedState.TaskKey(task, "served_" + SavedState.ObjectId(this));

    private void SetServed(bool served)
    {
        Served = served;
        if (servedMarker != null)
            servedMarker.SetActive(served);
    }
}
