using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The text box on screen. It only DISPLAYS things; DialogueRunner decides what to show and when.
///
/// Parts (all assigned in the Inspector, inside the GameSystems prefab):
///   - Panel:          the whole box (switched on/off).
///   - Portrait:       speaker's face (hidden when the speaker has none).
///   - Name / Body:    TextMeshPro texts.
///   - Continue Arrow: little marker shown when the line is fully typed.
///   - Choice Texts:   up to 3 answer slots; the selected one gets "> " and a highlight colour.
///
/// TYPEWRITER TRICK
/// The whole line is put into the text at once, but TextMeshPro's maxVisibleCharacters hides the
/// letters that aren't "typed" yet. Raising it one by one types the line. This keeps word-wrap
/// stable (words don't jump to the next line half-typed) and works with rich text tags.
/// </summary>
public class DialogueUI : MonoBehaviour
{
    // ------------------------------------------------------------------ Inspector fields

    [SerializeField] private GameObject panel;
    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField, Tooltip("Shown when the line is fully typed and waiting for the player.")]
    private GameObject continueArrow;
    [SerializeField, Min(0f), Tooltip("How far (UI pixels) the name and text move right when a portrait is shown.")]
    private float portraitIndent = 62f;
    [SerializeField, Tooltip("Optional tag behind the speaker's name; hidden when there is no name.")]
    private GameObject namePlate;
    [SerializeField, Tooltip("Move the NAME right with the portrait too (off when the name sits on its own Name Plate).")]
    private bool indentName = true;

    [Header("Choices")]
    [SerializeField, Tooltip("Box around the answers (switched on/off).")]
    private GameObject choicesPanel;
    [SerializeField, Tooltip("One text per answer slot. Conversations can have up to this many choices.")]
    private TMP_Text[] choiceTexts;
    [SerializeField] private Color choiceColor = new Color(0.8f, 0.8f, 0.8f);
    [SerializeField] private Color selectedChoiceColor = new Color(1f, 0.85f, 0.3f);

    [Header("Story pictures (see DialogueData.storyPicture)")]
    [SerializeField, Tooltip("Colour around the picture.")]
    private Color storyBackdrop = new Color(0.17f, 0.08f, 0.15f, 1f);
    [SerializeField, Tooltip("Picture size in UI pixels (the screen is 480 x 270). It sits under the text box.")]
    private Vector2 storyPictureSize = new Vector2(318f, 176f);
    [SerializeField, Min(0f)] private float storyFadeSeconds = 0.45f;

    // ------------------------------------------------------------------ Public API

    public bool IsVisible => panel != null && panel.activeSelf;
    public bool ChoicesVisible => choicesPanel != null && choicesPanel.activeSelf;

    /// <summary>Index of the highlighted answer, or -1 if no choices are shown.</summary>
    public int SelectedChoice { get; private set; } = -1;

    public string SpeakerName => nameText != null ? nameText.text : "";

    /// <summary>The story picture on screen, or null.</summary>
    public Sprite StoryPicture => _storyShown && _storyImage != null ? _storyImage.sprite : null;

    /// <summary>Number of letters in the current line (not counting rich text tags).</summary>
    public int CharacterCount => bodyText.textInfo.characterCount;

    /// <summary>The letter at 'index' in the current line (rich text tags not counted).</summary>
    public char CharacterAt(int index) =>
        index >= 0 && index < bodyText.textInfo.characterCount ? bodyText.textInfo.characterInfo[index].character : ' ';

    /// <summary>How many letters are typed so far.</summary>
    public int VisibleCharacters
    {
        get => bodyText.maxVisibleCharacters;
        set => bodyText.maxVisibleCharacters = value;
    }

    public int MaxChoices => choiceTexts != null ? choiceTexts.Length : 0;

    // ------------------------------------------------------------------ Private state

    private readonly List<string> _answers = new List<string>(); // The answers currently shown.

    // Story picture (made in code the first time it's needed).
    private RectTransform _storyCard;
    private CanvasGroup _storyGroup;
    private Image _storyImage;
    private bool _storyShown;
    private Coroutine _storyFade;
    private bool _panelSaved;
    private Vector2 _panelAnchorMin, _panelAnchorMax, _panelPivot, _panelPosition;

    // ------------------------------------------------------------------ Unity lifecycle

    private void Awake() => Hide();

    // ------------------------------------------------------------------ Showing and hiding

    public void Show() => panel.SetActive(true);

    public void Hide()
    {
        panel.SetActive(false);
        HideChoices();
        SetStoryPicture(null);
    }

    // ------------------------------------------------------------------ Story pictures

    /// <summary>
    /// Shows a storybook picture full screen with the text box moved ABOVE it, or (null) puts the
    /// box back at the bottom. Fades in the first time; changing picture swaps it straight away.
    /// </summary>
    public void SetStoryPicture(Sprite picture)
    {
        var box = (RectTransform)panel.transform;
        if (picture == null)
        {
            if (!_storyShown)
                return;
            _storyShown = false;
            if (_storyFade != null)
                StopCoroutine(_storyFade);
            _storyFade = null;
            _storyCard.gameObject.SetActive(false);
            if (_panelSaved)
            {
                box.anchorMin = _panelAnchorMin;
                box.anchorMax = _panelAnchorMax;
                box.pivot = _panelPivot;
                box.anchoredPosition = _panelPosition;
            }
            return;
        }

        EnsureStoryCard();
        _storyImage.sprite = picture;
        if (_storyShown)
            return;
        _storyShown = true;

        // Text box to the top edge.
        if (!_panelSaved)
        {
            _panelAnchorMin = box.anchorMin;
            _panelAnchorMax = box.anchorMax;
            _panelPivot = box.pivot;
            _panelPosition = box.anchoredPosition;
            _panelSaved = true;
        }
        box.anchorMin = new Vector2(_panelAnchorMin.x, 1f);
        box.anchorMax = new Vector2(_panelAnchorMax.x, 1f);
        box.pivot = new Vector2(_panelPivot.x, 1f);
        box.anchoredPosition = new Vector2(_panelPosition.x, -Mathf.Max(6f, _panelPosition.y));

        _storyCard.gameObject.SetActive(true);
        _storyGroup.alpha = 0f;
        if (_storyFade != null)
            StopCoroutine(_storyFade);
        _storyFade = isActiveAndEnabled ? StartCoroutine(FadeStoryIn()) : null;
        if (_storyFade == null)
            _storyGroup.alpha = 1f;
    }

    private IEnumerator FadeStoryIn()
    {
        for (float t = 0f; t < storyFadeSeconds; t += Time.unscaledDeltaTime)
        {
            _storyGroup.alpha = t / storyFadeSeconds;
            yield return null;
        }
        _storyGroup.alpha = 1f;
        _storyFade = null;
    }

    private void EnsureStoryCard()
    {
        if (_storyCard != null)
            return;

        // Full-screen backdrop, behind the text box and choices.
        var card = new GameObject("StoryCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        card.layer = gameObject.layer;
        _storyCard = (RectTransform)card.transform;
        _storyCard.SetParent(transform, false);
        _storyCard.SetAsFirstSibling();
        _storyCard.anchorMin = Vector2.zero;
        _storyCard.anchorMax = Vector2.one;
        _storyCard.offsetMin = _storyCard.offsetMax = Vector2.zero;
        var backdrop = card.GetComponent<Image>();
        backdrop.color = storyBackdrop;
        backdrop.raycastTarget = false;
        _storyGroup = card.GetComponent<CanvasGroup>();
        _storyGroup.blocksRaycasts = false;
        _storyGroup.interactable = false;

        // The picture, under the text box.
        var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image));
        pic.layer = gameObject.layer;
        var rt = (RectTransform)pic.transform;
        rt.SetParent(_storyCard, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 8f);
        rt.sizeDelta = storyPictureSize;
        _storyImage = pic.GetComponent<Image>();
        _storyImage.preserveAspect = true;
        _storyImage.raycastTarget = false;
        card.SetActive(false);
    }

    /// <summary>Puts a new line in the box with 0 letters visible. DialogueRunner then types it.</summary>
    public void ShowLine(DialogueSpeaker speaker, string text)
    {
        // Name and portrait. No speaker = narration: no name, no face.
        nameText.text = speaker != null ? speaker.displayName : "";
        nameText.color = speaker != null ? speaker.nameColor : Color.white;

        bool hasPortrait = speaker != null && speaker.portrait != null;
        portrait.gameObject.SetActive(hasPortrait);
        if (hasPortrait)
            portrait.sprite = speaker.portrait;

        // Text starts after the portrait, or at the left edge when there's none.
        var indent = new Vector4(hasPortrait ? portraitIndent : 0f, 0f, 0f, 0f); // (left, top, right, bottom)
        nameText.margin = indentName ? indent : Vector4.zero;
        bodyText.margin = indent;
        if (namePlate != null)
            namePlate.SetActive(!string.IsNullOrEmpty(nameText.text));

        bodyText.text = text;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate(); // Work out the letters now, so CharacterCount is right straight away.

        SetContinueArrow(false);
    }

    public void SetContinueArrow(bool visible)
    {
        if (continueArrow != null)
            continueArrow.SetActive(visible);
    }

    // ------------------------------------------------------------------ Choices

    /// <summary>Shows the answers (up to MaxChoices) with the first one selected.</summary>
    public void ShowChoices(IReadOnlyList<string> answers)
    {
        _answers.Clear();
        _answers.AddRange(answers);

        choicesPanel.SetActive(true);
        for (int i = 0; i < choiceTexts.Length; i++)
            choiceTexts[i].gameObject.SetActive(i < _answers.Count);

        SetSelectedChoice(0);
    }

    /// <summary>Highlights one answer: "> " in front and the highlight colour.</summary>
    public void SetSelectedChoice(int index)
    {
        SelectedChoice = index;
        for (int i = 0; i < _answers.Count && i < choiceTexts.Length; i++)
        {
            bool selected = i == index;
            choiceTexts[i].text = selected ? "> " + _answers[i] : _answers[i];
            choiceTexts[i].color = selected ? selectedChoiceColor : choiceColor;
        }
    }

    public void HideChoices()
    {
        if (choicesPanel != null)
            choicesPanel.SetActive(false);
        SelectedChoice = -1;
    }
}
