using System.Collections;
using UnityEngine;

/// <summary>
/// A box of punchlines for W1 "Punchline Delivery". Press Interact (F) next to it to pick it up;
/// Pip carries it above her head until she walks into a DeliveryStall.
///
/// WHILE CARRYING
///   - Pip can't swing or throw coins (PlayerAbilities.Block); she can walk, jump and dash.
///   - Dashing makes her DROP the box: it falls to the ground where she was and can be picked
///     up again from there.
///   - Only one box at a time (Carried is the box in Pip's hands, or null).
///
/// THE BOX GOES BACK TO ITS STARTING SPOT when:
///   - the task fails (time ran out) or starts again,
///   - Pip respawns after falling/dying while carrying it,
///   - the scene changes while carrying it.
///
/// Setup: a GameObject with a box sprite child and a trigger Collider2D as the pick-up range
/// (about 2 x 2 tiles), this script, and the W1 task in "Only While Task Active".
/// </summary>
public class CarryableBox : Interactable
{
    [SerializeField, Tooltip("The box can only be picked up while this task runs.")]
    private TaskData onlyWhileTaskActive;

    [SerializeField, Tooltip("Where the box sits relative to Pip's feet while carried.")]
    private Vector2 carryOffset = new Vector2(0f, 1.6f);

    // ------------------------------------------------------------------ Public API

    /// <summary>The box Pip is carrying right now, or null.</summary>
    public static CarryableBox Carried { get; private set; }

    public bool IsCarried => Carried == this;

    public override bool CanInteract =>
        Carried == null && gameObject.activeInHierarchy &&
        (onlyWhileTaskActive == null || (TaskManager.Instance != null && TaskManager.Instance.IsActive(onlyWhileTaskActive)));

    /// <summary>Pick up.</summary>
    public override void Interact()
    {
        PlayerController pip = PlayerController.Current;
        if (pip == null || !CanInteract)
            return;

        StopFalling();
        Carried = this;
        _range.enabled = false; // Not "in range" of itself while carried.
        transform.SetParent(pip.transform, worldPositionStays: false);
        transform.localPosition = carryOffset;
        PlayerAbilities.Block(this, Ability.Mallet, Ability.Coins);
        _carrier = pip;
        _carrier.DashingChanged += OnCarrierDashing;
        AudioManager.Play(SoundIds.BoxPick);
    }

    /// <summary>Pip lets go of the box: it falls straight down to the ground and waits there.</summary>
    public void Drop()
    {
        if (!IsCarried)
            return;
        LayerMask ground = _carrier != null ? _carrier.GroundLayer : (LayerMask)Physics2D.DefaultRaycastLayers;
        LetGo();
        transform.SetParent(_homeParent, worldPositionStays: true);
        _range.enabled = true;
        _fall = StartCoroutine(FallToGround(ground));
    }

    /// <summary>Called by a DeliveryStall: the box is handed over and disappears.</summary>
    public void Deliver()
    {
        Release();
        gameObject.SetActive(false);
        SavedState.Set(DeliveredKey); // Stays delivered if Pip leaves W1 and comes back (teammate's change).
    }

    // Wiped by SavedState when the task fails or starts again (the box comes back then).
    private string DeliveredKey => SavedState.TaskKey(onlyWhileTaskActive, "delivered_" + SavedState.ObjectId(this));

    /// <summary>Back to where it started (and visible again).</summary>
    public void ReturnHome()
    {
        StopFalling();
        Release();
        gameObject.SetActive(true);
        _range.enabled = true;
    }

    // ------------------------------------------------------------------ Private state

    private Transform _homeParent;
    private Vector3 _homePosition;
    private Collider2D _range;
    private PlayerController _carrier;
    private Coroutine _fall;

    private const float FallGravity = 30f;     // Tiles per second squared.
    private const float MaxFallDistance = 40f; // Nothing below within this? Then it goes home.

    // ------------------------------------------------------------------ Unity lifecycle

    protected override void Awake()
    {
        base.Awake();
        _range = GetComponent<Collider2D>();
        _homeParent = transform.parent;
        _homePosition = transform.position;

        // These events must work even while the box is switched off (delivered), so they're
        // subscribed here for the box's whole life instead of in OnEnable.
        GameEvents.TaskStarted += OnTaskReset;
        GameEvents.TaskFailed += OnTaskReset;
        GameEvents.PlayerRespawned += OnPlayerRespawned;
        GameEvents.SceneLoadStarted += OnSceneLoadStarted;
    }

    // Delivered during this attempt before Pip left the level? Then it's still gone.
    private void Start()
    {
        if (SavedState.Get(DeliveredKey))
            gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        GameEvents.TaskStarted -= OnTaskReset;
        GameEvents.TaskFailed -= OnTaskReset;
        GameEvents.PlayerRespawned -= OnPlayerRespawned;
        GameEvents.SceneLoadStarted -= OnSceneLoadStarted;
        if (IsCarried)
            Release();
    }

    // ------------------------------------------------------------------ Event handlers

    private void OnTaskReset(TaskData task)
    {
        if (task == onlyWhileTaskActive)
            ReturnHome();
    }

    private void OnPlayerRespawned()
    {
        if (IsCarried)
            ReturnHome();
    }

    // Leaving the level with a box: drop the block, the box stays behind (scene unloads).
    private void OnSceneLoadStarted(string sceneName)
    {
        if (IsCarried)
            Release();
    }

    private void OnCarrierDashing(bool dashing)
    {
        if (dashing && IsCarried)
            Drop();
    }

    // Stop carrying (no more blocks, no more dash listening). The box stays where it is.
    private void LetGo()
    {
        if (_carrier != null)
            _carrier.DashingChanged -= OnCarrierDashing;
        _carrier = null;
        if (IsCarried)
        {
            Carried = null;
            PlayerAbilities.Unblock(this);
        }
    }

    private IEnumerator FallToGround(LayerMask ground)
    {
        // The box's pivot is its bottom, so it lands when its pivot reaches the floor.
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, MaxFallDistance, ground);
        if (hit.collider == null)
        {
            _fall = null;
            ReturnHome(); // Dropped over a pit: back to the pile.
            yield break;
        }

        float speed = 0f;
        Vector3 p = transform.position;
        while (p.y > hit.point.y)
        {
            speed += FallGravity * Time.deltaTime;
            p.y = Mathf.Max(hit.point.y, p.y - speed * Time.deltaTime);
            transform.position = p;
            yield return null;
        }
        _fall = null;
        AudioManager.Play(SoundIds.Land);
    }

    private void StopFalling()
    {
        if (_fall != null)
            StopCoroutine(_fall);
        _fall = null;
    }

    private void Release()
    {
        LetGo();
        if (transform.parent != _homeParent)
            transform.SetParent(_homeParent, worldPositionStays: true);
        transform.position = _homePosition;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Carried = null;
}
