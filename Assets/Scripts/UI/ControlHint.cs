using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A little "how to" card that floats beside a character (or object) in the world, showing the
/// keyboard key and the controller button for something Pip has just learned, with the keys
/// being "pressed" in turn:
///
///        DASH
///   [Shift]  or  (B)
///   Zip past danger!
///
/// WHEN IT SHOWS
///   - Ability: once Pip has earned it (PlayerAbilities), i.e. after talking to the person who
///     teaches it. Untick "Needs Ability" for hints that don't depend on one (the mirror).
///   - Hide When Flag: hidden for good once this save flag is set (e.g. "p1_looked_in_mirror").
///   - Hide When Task Done: hidden for good once that task is finished. For abilities given AS the
///     task finishes (Tear Burst, Juggle Shot), tick "Stay Until Leaving": the card stays for the
///     rest of that visit and is gone the next time Pip comes back.
///   - Only while Pip is within Show Distance, and never during a conversation or cutscene.
///
/// The key names come from the real input bindings (the same as the Controls screen), so they
/// stay right if the controls change.
///
/// Setup: put it on the character. Pick the Action (map + name) and the Ability, write a Title.
/// </summary>
public class ControlHint : MonoBehaviour
{
    [Header("What to show")]
    [SerializeField, Tooltip("Big word on the card, e.g. \"DASH\".")]
    private string title = "DASH";
    [SerializeField, Tooltip("Optional small line under the keys.")]
    private string tip = "";
    [SerializeField, Tooltip("Input map: Player (Pip's moves) or Systems (Interact, Journal...).")]
    private string actionMap = "Player";
    [SerializeField, Tooltip("Action name, e.g. Dash, Throw, Swing, BlueSight, TearBurst, Interact.")]
    private string actionName = "Dash";

    [Header("When to show")]
    [SerializeField] private bool needsAbility = true;
    [SerializeField] private Ability ability = Ability.Dash;
    [SerializeField, Tooltip("Hide for good once this save flag is set. Empty = never.")]
    private string hideWhenFlag = "";
    [SerializeField, Tooltip("Hide for good once this task is finished. Empty = never.")]
    private TaskData hideWhenTaskDone;
    [SerializeField, Tooltip("If the task finishes during this visit, keep the card until Pip leaves the area " +
                             "(for abilities given as the task ends, e.g. Tear Burst, Juggle Shot).")]
    private bool stayUntilLeaving;
    [SerializeField, Min(0.5f), Tooltip("Shown while Pip is this close (world units).")]
    private float showDistance = 6f;

    [Header("Placement")]
    [SerializeField, Tooltip("+1 = to the right of the character, -1 = to the left.")]
    private int side = 1;
    [SerializeField, Tooltip("Extra nudge (world units).")]
    private Vector2 offset;
    [SerializeField, Min(0.001f), Tooltip("World units per card pixel.")]
    private float worldScale = 0.022f;

    [Header("Look")]
    [SerializeField] private Sprite panelSprite;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private TMP_FontAsset bodyFont;

    /// <summary>True while the card is (fading) on screen. For tests.</summary>
    public bool Showing => _group != null && _group.alpha > 0.01f;
    public string KeyboardKey { get; private set; } = "";
    public string GamepadButton { get; private set; } = "";

    private static readonly Color Ink = new Color(0.31f, 0.10f, 0.21f);
    private static readonly Color DeepRed = new Color(0.72f, 0.16f, 0.30f);
    private static readonly Color PadInk = new Color(0.22f, 0.18f, 0.32f);

    private GameObject _root;
    private Canvas _canvas;
    private CanvasGroup _group;
    private RectTransform _card;
    private RectTransform _keyCap, _padCap;
    private Image _keyImage, _padImage;
    private TextMeshProUGUI _keyText, _padText;
    private Vector2 _keyBase, _padBase;
    private Bounds _bounds;
    private bool _taskDoneBeforeArriving;

    // ------------------------------------------------------------------ Unity

    private void Start()
    {
        _bounds = BoundsOf(gameObject);
        _taskDoneBeforeArriving = hideWhenTaskDone != null && TaskManager.IsCompleted(hideWhenTaskDone);
        Build();
        RefreshKeyNames();
    }

    private void OnDestroy()
    {
        if (_root != null)
            Destroy(_root);
    }

    private void LateUpdate()
    {
        if (_root == null)
            return;

        bool show = ShouldShow();
        float target = show ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime * 4f);
        bool visible = _group.alpha > 0.001f;
        if (_canvas.enabled != visible)
        {
            _canvas.enabled = visible;
            if (visible)
                RefreshKeyNames();
        }
        if (!visible)
            return;

        // Follow the character, with a gentle bob and a little pop as it appears.
        float bob = Mathf.Sin(Time.time * 2.5f) * 0.06f;
        _root.transform.position = Anchor() + new Vector3(0f, bob, 0f);
        float pop = Mathf.Lerp(0.85f, 1f, Mathf.SmoothStep(0f, 1f, _group.alpha));
        _root.transform.localScale = Vector3.one * worldScale * pop;

        AnimatePresses();
    }

    // ------------------------------------------------------------------ Rules

    private bool ShouldShow()
    {
        if (needsAbility && !PlayerAbilities.IsUnlocked(ability))
            return false;
        SaveData save = GameManager.Instance != null ? GameManager.Instance.Save : null;
        if (!string.IsNullOrEmpty(hideWhenFlag) && save != null && save.HasFlag(hideWhenFlag))
            return false;
        if (hideWhenTaskDone != null && TaskManager.IsCompleted(hideWhenTaskDone) &&
            (!stayUntilLeaving || _taskDoneBeforeArriving))
            return false; // Done with that task: the card goes away.
        if (DialogueRunner.Instance != null && DialogueRunner.Instance.IsRunning)
            return false;
        if (CutscenePlayer.Instance != null && CutscenePlayer.Instance.IsPlaying)
            return false;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            return false;
        PlayerController pip = PlayerController.Current;
        if (pip == null)
            return false;
        return ((Vector2)pip.transform.position - (Vector2)_bounds.center).sqrMagnitude <= showDistance * showDistance;
    }

    /// <summary>Beside the character: past its side, a bit above its middle.</summary>
    private Vector3 Anchor()
    {
        // _bounds is measured once in Start, before any "talk" bubble appears above the character.
        float halfCard = _card.sizeDelta.x * 0.5f * worldScale;
        float x = side >= 0 ? _bounds.max.x + 0.3f + halfCard : _bounds.min.x - 0.3f - halfCard;
        float y = _bounds.center.y + _bounds.extents.y * 0.35f;
        return new Vector3(x + offset.x, y + offset.y, 0f);
    }

    // ------------------------------------------------------------------ Key names and the "pressing" animation

    private void RefreshKeyNames()
    {
        InputAction action = FindAction();
        KeyboardKey = action != null ? First(ControlsScreen.Describe(action, gamepad: false)) : "?";
        GamepadButton = action != null ? First(ControlsScreen.Describe(action, gamepad: true)) : "?";
        _keyText.text = KeyboardKey;
        _padText.text = GamepadButton;
        _keyCap.sizeDelta = new Vector2(Mathf.Max(18f, 8f + KeyboardKey.Length * 6.5f), 18f);
        _padCap.sizeDelta = new Vector2(Mathf.Max(18f, 8f + GamepadButton.Length * 6.5f), 18f);
        LayoutKeys();
    }

    private InputAction FindAction()
    {
        if (actionMap == "Systems")
        {
            switch (actionName)
            {
                case "Interact": return SystemInput.Interact;
                case "Advance": return SystemInput.Advance;
                case "Journal": return SystemInput.Journal;
                case "Pause": return SystemInput.Pause;
            }
            return null;
        }
        PlayerController pip = PlayerController.Current;
        InputActionAsset asset = pip != null ? pip.InputActions : null;
        return asset != null ? asset.FindAction($"{actionMap}/{actionName}", throwIfNotFound: false) : null;
    }

    /// <summary>"K / Right click" -> "K" (the first key is enough on a small card).</summary>
    private static string First(string names)
    {
        if (string.IsNullOrEmpty(names) || names == "-")
            return "?";
        int slash = names.IndexOf(" / ", System.StringComparison.Ordinal);
        return slash > 0 ? names.Substring(0, slash) : names;
    }

    /// <summary>The keyboard key and the controller button take turns being pressed.</summary>
    private void AnimatePresses()
    {
        const float Cycle = 1.6f;
        float t = Time.unscaledTime % Cycle;
        Press(_keyCap, _keyImage, _keyBase, t, 0.15f);
        Press(_padCap, _padImage, _padBase, t, 0.95f);
    }

    private static void Press(RectTransform cap, Image image, Vector2 basePos, float t, float at)
    {
        float k = Mathf.Clamp01(1f - Mathf.Abs(t - at) / 0.14f); // 0 = up, 1 = fully pressed.
        cap.anchoredPosition = basePos + new Vector2(0f, -2.5f * k);
        cap.localScale = new Vector3(1f + 0.05f * k, 1f - 0.12f * k, 1f);
        image.color = Color.Lerp(Color.white, new Color(0.78f, 0.72f, 0.75f), k);
    }

    // ------------------------------------------------------------------ Building

    private void Build()
    {
        // A root object of its own (not a child), so the character's scale or flip never squashes it.
        _root = new GameObject("ControlHint_" + name, typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        _canvas = _root.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 50; // In front of the level and characters.
        _canvas.enabled = false;
        _group = _root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;
        var rootRect = (RectTransform)_root.transform;
        rootRect.sizeDelta = new Vector2(140f, 64f);
        _root.transform.localScale = Vector3.one * worldScale;

        bool hasTip = !string.IsNullOrEmpty(tip);
        Image panel = MakeImage("Card", rootRect, panelSprite, new Color(1f, 0.97f, 0.9f, 0.96f));
        panel.type = Image.Type.Sliced;
        _card = panel.rectTransform;
        _card.sizeDelta = new Vector2(124f, hasTip ? 62f : 50f);

        TextMeshProUGUI head = MakeText("Title", _card, titleFont, 12f, DeepRed, title.ToUpperInvariant());
        head.rectTransform.sizeDelta = new Vector2(116f, 14f);
        head.rectTransform.anchoredPosition = new Vector2(0f, hasTip ? 18f : 12f);

        // Keyboard key (light keycap) and controller button (dark keycap).
        Image key = MakeImage("Keyboard", _card, keycapSprite, Color.white);
        key.type = Image.Type.Sliced;
        _keyCap = key.rectTransform;
        _keyImage = key;
        _keyText = MakeText("Key", _keyCap, bodyFont, 9f, Ink, "");

        TextMeshProUGUI or = MakeText("Or", _card, bodyFont, 8f, new Color(Ink.r, Ink.g, Ink.b, 0.6f), "or");
        or.rectTransform.sizeDelta = new Vector2(16f, 12f);
        or.rectTransform.anchoredPosition = new Vector2(0f, hasTip ? -1f : -6f);

        Image pad = MakeImage("Controller", _card, keycapSprite, Color.white);
        pad.type = Image.Type.Sliced;
        _padCap = pad.rectTransform;
        _padImage = pad;
        pad.color = Color.white;
        // A dark backing makes the controller button read differently from the keyboard key.
        Image padFace = MakeImage("Face", _padCap, keycapSprite, PadInk);
        padFace.type = Image.Type.Sliced;
        padFace.rectTransform.anchorMin = Vector2.zero;
        padFace.rectTransform.anchorMax = Vector2.one;
        padFace.rectTransform.offsetMin = new Vector2(1.5f, 1.5f);
        padFace.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
        _padText = MakeText("Button", _padCap, bodyFont, 9f, Color.white, "");

        // Little device labels under each key.
        TextMeshProUGUI keyLabel = MakeText("KeyboardLabel", _keyCap, bodyFont, 5.5f, new Color(Ink.r, Ink.g, Ink.b, 0.55f), "keyboard");
        keyLabel.rectTransform.anchoredPosition = new Vector2(0f, -13f);
        keyLabel.rectTransform.sizeDelta = new Vector2(40f, 8f);
        TextMeshProUGUI padLabel = MakeText("ControllerLabel", _padCap, bodyFont, 5.5f, new Color(Ink.r, Ink.g, Ink.b, 0.55f), "controller");
        padLabel.rectTransform.anchoredPosition = new Vector2(0f, -13f);
        padLabel.rectTransform.sizeDelta = new Vector2(40f, 8f);

        if (hasTip)
        {
            TextMeshProUGUI tipText = MakeText("Tip", _card, bodyFont, 7f, Ink, tip);
            tipText.rectTransform.sizeDelta = new Vector2(116f, 10f);
            tipText.rectTransform.anchoredPosition = new Vector2(0f, -24f);
        }
    }

    private void LayoutKeys()
    {
        bool hasTip = !string.IsNullOrEmpty(tip);
        float y = hasTip ? -1f : -6f;
        _keyBase = new Vector2(-12f - _keyCap.sizeDelta.x * 0.5f, y + 2f);
        _padBase = new Vector2(12f + _padCap.sizeDelta.x * 0.5f, y + 2f);
        _keyCap.anchoredPosition = _keyBase;
        _padCap.anchoredPosition = _padBase;
        foreach (TextMeshProUGUI text in new[] { _keyText, _padText })
            text.rectTransform.sizeDelta = ((RectTransform)text.transform.parent).sizeDelta;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = new Bounds(go.transform.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in renderers)
        {
            if (!r.enabled || r is ParticleSystemRenderer)
                continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        if (first)
        {
            var col = go.GetComponent<Collider2D>();
            if (col != null)
                b = col.bounds;
        }
        return b;
    }

    private static Image MakeImage(string name, RectTransform parent, Sprite sprite, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = colour;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI MakeText(string name, RectTransform parent, TMP_FontAsset font, float size, Color colour, string text)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.fontSize = size;
        tmp.color = colour;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.text = text;
        return tmp;
    }
}
