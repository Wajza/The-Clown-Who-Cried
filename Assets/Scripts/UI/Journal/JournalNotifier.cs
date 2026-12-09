using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tells the player when Pip gets a new torn page, so they know to look in the Journal.
///
///   1. A card slides down from the top: "NEW JOURNAL PAGE!", the page's title and "[Tab] to read",
///      with its own chime (ui_journal_new) and a paper rustle.
///   2. Until the page is read, a small "Journal" badge with a red "!" pulses in the bottom-right
///      corner. Opening the Journal jumps straight to the new page, which clears it.
///
/// Pages found during a cutscene or conversation (e.g. Chortle's page, the doctor's page 1) wait,
/// and the card shows as soon as Pip is back in normal play.
///
/// Setup: on the GameSystems prefab (it builds its own little canvas in code).
/// </summary>
public class JournalNotifier : MonoBehaviour
{
    [Header("Look")]
    [SerializeField] private Sprite paperSprite;
    [SerializeField] private Sprite plateSprite;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private TMP_FontAsset bodyFont;

    [Header("Behaviour")]
    [SerializeField, Min(1f), Tooltip("How long the card stays on screen.")]
    private float cardSeconds = 4.5f;
    [SerializeField, Tooltip("Key name shown on the keycap (the Journal button).")]
    private string journalKey = "Tab";

    /// <summary>True while the "new page" card is on screen.</summary>
    public bool CardShowing { get; private set; }

    /// <summary>True while the corner badge is on screen.</summary>
    public bool BadgeShowing => _badge != null && _badge.gameObject.activeSelf;

    private static readonly Color Ink = new Color(0.31f, 0.10f, 0.21f);
    private static readonly Color DeepRed = new Color(0.72f, 0.16f, 0.30f);
    private static readonly Color Gold = new Color(0.97f, 0.79f, 0.49f);

    private readonly Queue<JournalPageData> _queue = new Queue<JournalPageData>();
    private RectTransform _card;
    private TextMeshProUGUI _cardTitle;
    private TextMeshProUGUI _cardPage;
    private RectTransform _cardStar;
    private RectTransform _badge;
    private RectTransform _badgeDot;

    private const float CardHiddenY = 60f;
    private const float CardShownY = -10f;

    // ------------------------------------------------------------------ Unity

    private void Awake() => BuildUi();

    private void OnEnable() => GameEvents.JournalPageFound += OnPageFound;

    private void OnDisable() => GameEvents.JournalPageFound -= OnPageFound;

    private void OnPageFound(JournalPageData page)
    {
        if (page != null && !_queue.Contains(page))
            _queue.Enqueue(page);
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.State == GameState.Title)
        {
            _queue.Clear(); // Back on the title screen: forget anything still waiting.
            _badge.gameObject.SetActive(false);
            return;
        }

        bool inPlay = InNormalPlay();
        if (inPlay && !CardShowing && _queue.Count > 0)
            StartCoroutine(ShowCard(_queue.Dequeue()));

        bool badge = inPlay && !CardShowing && JournalPages.HasUnread;
        if (_badge.gameObject.activeSelf != badge)
            _badge.gameObject.SetActive(badge);
        if (badge)
        {
            float t = Time.unscaledTime;
            float pulse = 1f + 0.06f * Mathf.Sin(t * 4f);
            _badge.localScale = new Vector3(pulse, pulse, 1f);
            _badgeDot.anchoredPosition = new Vector2(-2f, -2f + Mathf.Abs(Mathf.Sin(t * 5f)) * 3f);
        }
    }

    /// <summary>Pip is on screen and free to move: no cutscene, conversation, menu or loading.</summary>
    private static bool InNormalPlay()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || PlayerController.Current == null)
            return false;
        if (CutscenePlayer.Instance != null && CutscenePlayer.Instance.IsPlaying)
            return false;
        if (DialogueRunner.Instance != null && DialogueRunner.Instance.IsRunning)
            return false;
        if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)
            return false;
        return true;
    }

    // ------------------------------------------------------------------ The card

    private IEnumerator ShowCard(JournalPageData page)
    {
        CardShowing = true;
        _cardTitle.text = "NEW JOURNAL PAGE!";
        _cardPage.text = $"Page {page.order}: {page.title}";
        _card.gameObject.SetActive(true);

        AudioManager.Play(SoundIds.JournalNew);
        AudioManager.Play(SoundIds.PageTurn, 0.6f, 1.1f);

        // Slide down with a little bounce.
        for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.45f;
            float ease = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f); // Ease-out-back.
            SetCardY(Mathf.LerpUnclamped(CardHiddenY, CardShownY, ease));
            SpinStar(t);
            yield return null;
        }
        SetCardY(CardShownY);

        // Stay a while (or go early if the player opens the Journal).
        for (float t = 0f; t < cardSeconds; t += Time.unscaledDeltaTime)
        {
            if (!JournalPages.IsUnread(page) && t > 0.5f)
                break;
            SpinStar(t);
            yield return null;
        }

        // Slide back up.
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            SetCardY(Mathf.Lerp(CardShownY, CardHiddenY, t / 0.3f));
            yield return null;
        }
        _card.gameObject.SetActive(false);
        CardShowing = false;
    }

    private void SetCardY(float y) => _card.anchoredPosition = new Vector2(0f, y);

    private void SpinStar(float t)
    {
        _cardStar.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 3f) * 15f);
        float s = 1f + 0.12f * Mathf.Sin(t * 6f);
        _cardStar.localScale = new Vector3(s, s, 1f);
    }

    // ------------------------------------------------------------------ Building the UI

    private void BuildUi()
    {
        var canvasGo = new GameObject("JournalNotifierCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45; // Above the HUD (40), under the task tracker's pop-ups (50) and dialogue (100).
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 270f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
        var root = (RectTransform)canvasGo.transform;

        // --- The card (top centre)
        Image card = MakeImage("NewPageCard", root, paperSprite, Color.white);
        card.type = Image.Type.Sliced;
        _card = card.rectTransform;
        _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 1f);
        _card.pivot = new Vector2(0.5f, 1f);
        _card.sizeDelta = new Vector2(196f, 50f);
        SetCardY(CardHiddenY);

        Image star = MakeImage("Star", _card, starSprite, Gold);
        _cardStar = star.rectTransform;
        _cardStar.anchorMin = _cardStar.anchorMax = new Vector2(0f, 0.5f);
        _cardStar.sizeDelta = new Vector2(24f, 24f);
        _cardStar.anchoredPosition = new Vector2(22f, 0f);

        _cardTitle = MakeText("Title", _card, titleFont, 11f, DeepRed, "");
        Place(_cardTitle.rectTransform, new Vector2(18f, 11f), new Vector2(150f, 14f));
        _cardPage = MakeText("Page", _card, bodyFont, 8f, Ink, "");
        Place(_cardPage.rectTransform, new Vector2(18f, -1f), new Vector2(150f, 12f));

        // "[Tab] to read"
        Image key = MakeKeycap(_card, new Vector2(4f, -13f));
        TextMeshProUGUI toRead = MakeText("ToRead", _card, bodyFont, 7f, new Color(Ink.r, Ink.g, Ink.b, 0.7f), "to read");
        toRead.alignment = TextAlignmentOptions.Left;
        toRead.rectTransform.pivot = new Vector2(0f, 0.5f);
        Place(toRead.rectTransform, new Vector2(key.rectTransform.sizeDelta.x * 0.5f + 8f, -13f), new Vector2(60f, 10f));
        _card.gameObject.SetActive(false);

        // --- The badge (bottom right)
        Image badge = MakeImage("JournalBadge", root, plateSprite, new Color(1f, 0.95f, 0.85f));
        badge.type = Image.Type.Sliced;
        _badge = badge.rectTransform;
        _badge.anchorMin = _badge.anchorMax = new Vector2(1f, 0f);
        _badge.pivot = new Vector2(1f, 0f);
        _badge.sizeDelta = new Vector2(70f, 20f);
        _badge.anchoredPosition = new Vector2(-8f, 8f);

        Image badgeKey = MakeKeycap(_badge, Vector2.zero);
        badgeKey.rectTransform.anchorMin = badgeKey.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        badgeKey.rectTransform.anchoredPosition = new Vector2(15f, 0f);
        TextMeshProUGUI journal = MakeText("Label", _badge, bodyFont, 8f, Ink, "Journal");
        journal.alignment = TextAlignmentOptions.Left;
        journal.rectTransform.anchorMin = journal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        journal.rectTransform.pivot = new Vector2(0f, 0.5f);
        journal.rectTransform.sizeDelta = new Vector2(40f, 12f);
        journal.rectTransform.anchoredPosition = new Vector2(30f, 0f);

        // The red "!" dot on the badge's corner.
        Image dot = MakeImage("Dot", _badge, plateSprite, DeepRed);
        dot.type = Image.Type.Sliced;
        _badgeDot = dot.rectTransform;
        _badgeDot.anchorMin = _badgeDot.anchorMax = new Vector2(1f, 1f);
        _badgeDot.sizeDelta = new Vector2(11f, 11f);
        TextMeshProUGUI mark = MakeText("Mark", _badgeDot, titleFont, 8f, Color.white, "!");
        mark.rectTransform.sizeDelta = new Vector2(11f, 11f);
        _badge.gameObject.SetActive(false);
    }

    private Image MakeKeycap(RectTransform parent, Vector2 at)
    {
        Image cap = MakeImage("Key", parent, keycapSprite, Color.white);
        cap.type = Image.Type.Sliced;
        cap.rectTransform.sizeDelta = new Vector2(Mathf.Max(16f, 6f + journalKey.Length * 5f), 12f);
        cap.rectTransform.anchoredPosition = at;
        TextMeshProUGUI label = MakeText("KeyName", cap.rectTransform, bodyFont, 7f, Ink, journalKey);
        label.rectTransform.sizeDelta = cap.rectTransform.sizeDelta;
        return cap;
    }

    private static void Place(RectTransform rt, Vector2 at, Vector2 size)
    {
        rt.anchoredPosition = at;
        rt.sizeDelta = size;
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
