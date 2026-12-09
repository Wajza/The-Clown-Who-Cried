using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The storybook that plays after New Game, before Pip wakes up: how the Carnival Kingdom lost
/// its colour (the Star Circus lantern, the Weeping, the Vow of Joy, the torn pages).
///
/// It builds its own UI in code: a velvet backdrop, a paper page with a framed picture, the text
/// typed underneath, and a page-turn between pages. Each page can play one effect (sparkles, the
/// lantern lighting or going out, falling tears, torn pages, the colour draining away...).
///
///   Advance (Space / Enter / F / A)   finish the typing, then turn the page
///   Pause   (Esc / Start)              press twice to skip the whole story
///
/// When it ends it loads the first level (GameManager.StartFirstLevel). The scene's LevelInfo has
/// "Save On Enter" off, so Continue never starts here.
///
/// TO EDIT: select "Story Intro" in the StoryIntro scene. Every page's picture, text, effect and
/// music can be changed in the Inspector. Music: empty = keep playing, "none" = fade out.
/// </summary>
public class StoryIntro : MonoBehaviour
{
    public enum Effect { None, Sparkles, LanternGlow, LanternOut, Weeping, ThreeGuilds, TornPages, LoseColour, PipTear }

    [Serializable]
    public class Page
    {
        public Sprite picture;
        [TextArea(2, 5)] public string text;
        public Effect effect;
        [Tooltip("Music for this page. Empty = keep the current music, 'none' = fade it out.")]
        public string music;
        [Tooltip("Where the effect is centred inside the picture (0..1), e.g. the lantern or Pip's tear.")]
        public Vector2 focus = new Vector2(0.5f, 0.6f);
    }

    [Header("Cover")]
    [SerializeField] private string coverTitle = "The Clown Who Cried";
    [SerializeField] private string coverSubtitle = "~ how the colour went away ~";

    [Header("Pages")]
    [SerializeField] private List<Page> pages = new List<Page>();

    [Header("Ending")]
    [SerializeField, Tooltip("The last words, shown alone after the final page.")]
    private string finalWords = "...a tear.";

    [Header("Look")]
    [SerializeField] private Sprite paperSprite;
    [SerializeField] private Sprite velvetSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Sprite tearSprite;
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField, Tooltip("UI shader with a _Saturation property, used to drain the colour from pictures.")]
    private Shader pictureShader;

    [Header("Timing")]
    [SerializeField, Min(5f)] private float lettersPerSecond = 38f;
    [SerializeField, Min(0.05f)] private float pageTurnSeconds = 0.22f;

    public bool Finished { get; private set; }
    public int PageIndex { get; private set; } = -1; // -1 = the cover.

    // ------------------------------------------------------------------ Colours (the UI theme's palette)

    private static readonly Color Ink = new Color(0.31f, 0.10f, 0.21f);
    private static readonly Color DeepRed = new Color(0.72f, 0.16f, 0.30f);
    private static readonly Color Gold = new Color(0.97f, 0.79f, 0.49f);
    private static readonly Color Cream = new Color(0.99f, 0.89f, 0.68f);
    private static readonly Color TearBlue = new Color(0.45f, 0.72f, 1f);
    private static readonly Color Backdrop = new Color(0.13f, 0.04f, 0.10f);

    // Picture frame size in UI pixels (the canvas is 480 x 270).
    private static readonly Vector2 FrameSize = new Vector2(372f, 160f);

    // ------------------------------------------------------------------ Built UI

    private RectTransform _page;       // The paper page (turns over between pages).
    private CanvasGroup _pageGroup;
    private GameObject _coverRoot;
    private GameObject _storyRoot;
    private RectTransform _picture;
    private Image _pictureImage;
    private Material _pictureMaterial;
    private RectTransform _fx;         // Effects layer, on top of the picture (moves with it).
    private TextMeshProUGUI _text;
    private TextMeshProUGUI _pageNumber;
    private TextMeshProUGUI _skipHint;
    private RectTransform _continueStar;
    private CanvasGroup _endCard;
    private TextMeshProUGUI _endText;
    private RectTransform _endTear;
    private Sprite _glowSprite;
    private AudioSource _rain;

    private float _skipArmedUntil = -1f;
    private Coroutine _effect;
    private float _panTime;
    private Vector2 _panFrom, _panTo;

    // ------------------------------------------------------------------ Particles

    private class Particle
    {
        public RectTransform rect;
        public Image image;
        public Vector2 velocity;
        public float gravity, spin, age, life, maxAlpha, grow;
        public bool twinkle;
    }

    private readonly List<Particle> _particles = new List<Particle>();
    private readonly Stack<Particle> _pool = new Stack<Particle>();
    private const string StillFxName = "Fx";

    // ------------------------------------------------------------------ Unity

    private void Start()
    {
        PlayerInputLock.Lock(this); // No pause menu or journal over the book.
        _glowSprite = MakeGlowSprite();
        BuildUi();
        StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        PlayerInputLock.Unlock(this);
        if (_pictureMaterial != null)
            Destroy(_pictureMaterial);
        if (_glowSprite != null)
        {
            Destroy(_glowSprite.texture);
            Destroy(_glowSprite);
        }
    }

    private void Update()
    {
        UpdateParticles(Time.deltaTime);
        UpdatePan(Time.deltaTime);

        if (_continueStar != null && _continueStar.gameObject.activeSelf)
        {
            float t = Time.time;
            _continueStar.anchoredPosition = new Vector2(-14f, 12f + Mathf.Sin(t * 5f) * 1.5f);
            _continueStar.localEulerAngles = new Vector3(0f, 0f, t * 60f);
        }

        if (Finished)
            return;

        if (SystemInput.WasPressed(SystemInput.Pause))
        {
            if (Time.time < _skipArmedUntil)
                Skip();
            else
            {
                _skipArmedUntil = Time.time + 2.5f;
                AudioManager.Play(SoundIds.UiDialogue, 0.6f, 0.8f);
            }
        }
        if (_skipHint != null)
            _skipHint.text = Time.time < _skipArmedUntil ? "Press Esc / Start again to skip" : "Esc / Start: skip";
    }

    // ------------------------------------------------------------------ The story

    private IEnumerator Run()
    {
        // The cover.
        _coverRoot.SetActive(true);
        _storyRoot.SetActive(false);
        yield return FadeGroup(_pageGroup, 0f, 1f, 0.8f);
        _effect = StartCoroutine(CoverSparkles());
        yield return WaitForPress();

        for (int i = 0; i < pages.Count; i++)
        {
            yield return TurnPage(() => ShowPage(i));
            yield return TypeText(pages[i].text);
            yield return WaitForPress();
        }

        yield return EndCard();
        Finish();
    }

    private void ShowPage(int index)
    {
        StopEffect();
        PageIndex = index;
        Page page = pages[index];

        _coverRoot.SetActive(false);
        _storyRoot.SetActive(true);
        _text.text = "";
        _pageNumber.text = "- " + (index + 1) + " -";

        // Picture, sized to cover the frame, with a slow drift (a "Ken Burns" pan).
        _pictureImage.sprite = page.picture;
        _pictureImage.color = Color.white;
        SetSaturation(1f);
        Vector2 size = CoverSize(page.picture);
        _picture.sizeDelta = size;
        Vector2 slack = (size - FrameSize) * 0.5f;
        bool flip = index % 2 == 1;
        _panFrom = new Vector2(flip ? slack.x : -slack.x, -slack.y * 0.5f) * 0.8f;
        _panTo = new Vector2(flip ? -slack.x : slack.x, slack.y * 0.5f) * 0.8f;
        _panTime = 0f;
        UpdatePan(0f);

        AudioManager audio = AudioManager.Instance;
        if (audio != null && page.music == "none")
            audio.StopMusic();
        else if (audio != null && !string.IsNullOrEmpty(page.music))
            audio.PlayMusic(page.music);

        _effect = StartCoroutine(PlayEffect(page));
    }

    private IEnumerator TypeText(string text)
    {
        _text.text = text;
        _text.maxVisibleCharacters = 0;
        _text.ForceMeshUpdate();
        int total = _text.textInfo.characterCount;
        float shown = 0f;
        int lastBlip = 0;
        yield return null; // Don't let the press that turned the page also skip the typing.

        while (shown < total)
        {
            if (SystemInput.WasPressed(SystemInput.Advance))
                break;
            shown += lettersPerSecond * Time.deltaTime;
            int visible = Mathf.Min(total, Mathf.FloorToInt(shown));
            _text.maxVisibleCharacters = visible;
            if (visible - lastBlip >= 3)
            {
                lastBlip = visible;
                AudioManager.Play(SoundIds.UiDialogue, 0.25f, 1.15f);
            }
            yield return null;
        }
        _text.maxVisibleCharacters = int.MaxValue;
    }

    private IEnumerator WaitForPress()
    {
        yield return null;
        _continueStar.gameObject.SetActive(true);
        while (!SystemInput.WasPressed(SystemInput.Advance))
            yield return null;
        _continueStar.gameObject.SetActive(false);
    }

    private IEnumerator TurnPage(Action swap)
    {
        AudioManager.Play(SoundIds.PageTurn);
        float half = pageTurnSeconds;
        for (float t = 0f; t < half; t += Time.deltaTime)
        {
            float k = t / half;
            _page.localScale = new Vector3(Mathf.Cos(k * Mathf.PI * 0.5f), 1f + 0.03f * Mathf.Sin(k * Mathf.PI), 1f);
            yield return null;
        }
        _page.localScale = new Vector3(0f, 1f, 1f);
        swap();
        for (float t = 0f; t < half; t += Time.deltaTime)
        {
            float k = t / half;
            _page.localScale = new Vector3(Mathf.Sin(k * Mathf.PI * 0.5f), 1f + 0.03f * Mathf.Sin(k * Mathf.PI), 1f);
            yield return null;
        }
        _page.localScale = Vector3.one;
    }

    private IEnumerator EndCard()
    {
        StopEffect();
        yield return FadeGroup(_pageGroup, 1f, 0f, 1f);
        if (AudioManager.Instance != null)
            AudioManager.Instance.StopMusic();

        _endCard.gameObject.SetActive(true);
        _endCard.alpha = 1f;
        _endText.text = finalWords;
        _endText.alpha = 0f;

        // A single tear falls through the dark, then the words appear under it.
        AudioManager.Play(SoundIds.LanternGlow, 0.7f, 1.25f);
        Image glow = Spawn(_endCard.transform as RectTransform, _glowSprite, TearBlue, new Vector2(0f, 40f), 50f, 0.7f);
        glow.transform.SetAsFirstSibling(); // Behind the tear.
        Image tear = _endTear.GetComponent<Image>();
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.6f);
            _endTear.anchoredPosition = new Vector2(0f, Mathf.Lerp(80f, 22f, k));
            SetAlpha(tear, Mathf.Clamp01(t * 2f));
            glow.rectTransform.anchoredPosition = _endTear.anchoredPosition;
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            _endText.alpha = t;
            yield return null;
        }
        _endText.alpha = 1f;
        yield return Wait(2.2f);

        // Everything fades into the dark; the screen stays black for the next scene.
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            float a = 1f - t / 1.2f;
            _endText.alpha = a;
            SetAlpha(tear, a);
            SetAlpha(glow, 0.7f * a);
            yield return null;
        }
        _endText.alpha = 0f;
        SetAlpha(tear, 0f);
        SetAlpha(glow, 0f);
    }

    /// <summary>Skips the rest of the story and starts the game.</summary>
    public void Skip()
    {
        if (Finished)
            return;
        StopAllCoroutines();
        StopEffect();
        Finish();
    }

    private void Finish()
    {
        if (Finished)
            return;
        Finished = true;
        StopRain();
        PlayerInputLock.Unlock(this);

        if (GameManager.Instance != null && SceneLoader.Instance != null)
            GameManager.Instance.StartFirstLevel();
        else
            SceneManager.LoadScene("Tumbleton_PipHouse"); // Playing this scene on its own in the Editor.
    }

    // ------------------------------------------------------------------ Effects

    private IEnumerator PlayEffect(Page page)
    {
        Vector2 focus = FocusPoint(page.focus);
        switch (page.effect)
        {
            case Effect.Sparkles:
                yield return SparkleLoop(Gold, 0.14f, 0.9f);
                break;

            case Effect.LanternGlow:
            {
                _pictureImage.color = new Color(0.8f, 0.78f, 0.85f);
                Image glow = Spawn(_fx, _glowSprite, new Color(1f, 0.86f, 0.5f), focus, 10f, 0.9f);
                Image star = Spawn(_fx, starSprite, new Color(1f, 0.93f, 0.65f), focus, 4f, 1f);
                AudioManager.Play(SoundIds.LanternGlow);
                for (float t = 0f; ; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / 1.5f);
                    float pulse = 1f + 0.08f * Mathf.Sin(t * 3f);
                    glow.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(10f, 150f, k) * pulse;
                    star.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(4f, 22f, k);
                    _pictureImage.color = Color.Lerp(new Color(0.8f, 0.78f, 0.85f), Color.white, k);
                    if (UnityEngine.Random.value < Time.deltaTime * 10f)
                        SpawnSparkle(focus + UnityEngine.Random.insideUnitCircle * 60f, Gold, 1.1f);
                    yield return null;
                }
            }

            case Effect.LanternOut:
            {
                Image glow = Spawn(_fx, _glowSprite, new Color(1f, 0.86f, 0.5f), focus, 150f, 0.9f);
                Image star = Spawn(_fx, starSprite, new Color(1f, 0.93f, 0.65f), focus, 22f, 1f);
                yield return Wait(0.9f);
                // It flickers...
                float[] flicker = { 0.25f, 0.9f, 0.15f, 0.7f, 0.05f, 0.5f };
                foreach (float a in flicker)
                {
                    SetAlpha(glow, a * 0.9f);
                    SetAlpha(star, Mathf.Max(0.2f, a));
                    yield return Wait(0.09f);
                }
                // ...and goes out.
                AudioManager.Play(SoundIds.LanternOut);
                Color dark = new Color(0.32f, 0.3f, 0.42f);
                for (float t = 0f; t < 1.6f; t += Time.deltaTime)
                {
                    float k = t / 1.6f;
                    SetAlpha(glow, Mathf.Lerp(0.45f, 0f, k));
                    star.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(22f, 0f, k);
                    _pictureImage.color = Color.Lerp(Color.white, dark, k);
                    SetSaturation(Mathf.Lerp(1f, 0.45f, k));
                    yield return null;
                }
                SetAlpha(glow, 0f);
                // A few last embers drift down.
                for (int i = 0; i < 8; i++)
                {
                    Particle p = SpawnParticle(_fx, starSprite, new Color(1f, 0.8f, 0.45f),
                        focus + new Vector2(UnityEngine.Random.Range(-20f, 20f), 0f), UnityEngine.Random.Range(2f, 4f), 2.5f, 0.8f, false);
                    p.velocity = new Vector2(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(-25f, -12f));
                    yield return Wait(0.15f);
                }
                break;
            }

            case Effect.Weeping:
            {
                StartRain();
                Color blueGrey = new Color(0.62f, 0.7f, 0.92f);
                for (float t = 0f; ; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / 1.5f);
                    SetSaturation(Mathf.Lerp(1f, 0.15f, k));
                    _pictureImage.color = Color.Lerp(Color.white, blueGrey, k);
                    int drops = Mathf.RoundToInt(Time.deltaTime * Mathf.Lerp(8f, 26f, k) + UnityEngine.Random.value * 0.5f);
                    for (int i = 0; i < drops; i++)
                    {
                        Vector2 from = new Vector2(UnityEngine.Random.Range(-FrameSize.x * 0.55f, FrameSize.x * 0.55f), FrameSize.y * 0.6f);
                        Particle p = SpawnParticle(_fx, tearSprite, new Color(TearBlue.r, TearBlue.g, TearBlue.b, 1f),
                            from, UnityEngine.Random.Range(4f, 8f), 2.2f, UnityEngine.Random.Range(0.55f, 0.9f), false);
                        p.velocity = new Vector2(-6f, -UnityEngine.Random.Range(70f, 115f));
                    }
                    yield return null;
                }
            }

            case Effect.ThreeGuilds:
            {
                // One burst per guild: jesters (red & yellow), wizards (violet & teal), bards (gold & navy).
                Color[][] colours =
                {
                    new[] { new Color(0.95f, 0.3f, 0.3f), new Color(1f, 0.85f, 0.3f) },
                    new[] { new Color(0.7f, 0.45f, 1f), new Color(0.35f, 0.85f, 0.8f) },
                    new[] { new Color(1f, 0.8f, 0.35f), new Color(0.35f, 0.45f, 0.85f) },
                };
                float[] xs = { -0.3f, 0f, 0.3f };
                for (int g = 0; g < 3; g++)
                {
                    Vector2 at = new Vector2(xs[g] * FrameSize.x, 10f);
                    AudioManager.Play(SoundIds.Fragment, 0.55f, 0.9f + 0.15f * g);
                    for (int i = 0; i < 18; i++)
                    {
                        Particle p = SpawnParticle(_fx, starSprite, colours[g][i % 2], at, UnityEngine.Random.Range(3f, 6f), 1.6f, 1f, true);
                        p.velocity = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(30f, 70f);
                        p.gravity = -40f;
                        p.spin = UnityEngine.Random.Range(-200f, 200f);
                    }
                    yield return Wait(1.3f);
                }
                yield return SparkleLoop(Gold, 0.25f, 0.6f);
                break;
            }

            case Effect.TornPages:
            {
                _pictureImage.color = new Color(0.85f, 0.82f, 0.85f);
                for (int burst = 0; burst < 3; burst++)
                {
                    AudioManager.Play(SoundIds.PageRip, 1f, 0.9f + 0.1f * burst);
                    Vector2 at = new Vector2((burst - 1) * 0.3f * FrameSize.x, -5f);
                    for (int i = 0; i < 9; i++)
                    {
                        Particle p = SpawnParticle(_fx, paperSprite, Cream, at, UnityEngine.Random.Range(9f, 16f), 3f, 1f, false);
                        p.rect.sizeDelta = new Vector2(p.rect.sizeDelta.x, p.rect.sizeDelta.x * UnityEngine.Random.Range(1.1f, 1.5f));
                        p.velocity = new Vector2(UnityEngine.Random.Range(-60f, 60f), UnityEngine.Random.Range(40f, 95f));
                        p.gravity = -70f;
                        p.spin = UnityEngine.Random.Range(-260f, 260f);
                    }
                    yield return Wait(1.1f);
                }
                break;
            }

            case Effect.LoseColour:
            {
                Color washed = new Color(0.74f, 0.77f, 0.86f);
                for (float t = 0f; ; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / 5f);
                    SetSaturation(Mathf.Lerp(1f, 0.08f, k));
                    _pictureImage.color = Color.Lerp(Color.white, washed, k);
                    if (UnityEngine.Random.value < Time.deltaTime * 5f)
                    {
                        Vector2 at = new Vector2(UnityEngine.Random.Range(-FrameSize.x, FrameSize.x) * 0.5f, UnityEngine.Random.Range(-FrameSize.y, FrameSize.y) * 0.5f);
                        Particle p = SpawnParticle(_fx, _glowSprite, new Color(0.9f, 0.9f, 0.95f), at, UnityEngine.Random.Range(3f, 6f), 3f, 0.45f, false);
                        p.velocity = new Vector2(UnityEngine.Random.Range(-6f, 6f), UnityEngine.Random.Range(-10f, -3f));
                    }
                    yield return null;
                }
            }

            case Effect.PipTear:
            {
                // Everyone else's world has gone grey; only Pip's tear is truly blue.
                SetSaturation(0.3f);
                _pictureImage.color = new Color(0.82f, 0.84f, 0.92f);
                yield return Wait(0.6f);
                AudioManager.Play(SoundIds.LanternGlow, 0.8f, 1.3f);
                Image glow = Spawn(_fx, _glowSprite, TearBlue, focus, 6f, 0.85f);
                for (float t = 0f; ; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / 1.2f);
                    glow.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(6f, 34f, k) * (1f + 0.15f * Mathf.Sin(t * 4f));
                    if (UnityEngine.Random.value < Time.deltaTime * 6f)
                        SpawnSparkle(focus + UnityEngine.Random.insideUnitCircle * 16f, TearBlue, 0.9f);
                    yield return null;
                }
            }
        }
    }

    private IEnumerator CoverSparkles()
    {
        while (true)
        {
            Vector2 at = new Vector2(UnityEngine.Random.Range(-170f, 170f), UnityEngine.Random.Range(-90f, 95f));
            Particle p = SpawnParticle(_page, starSprite, Gold, at, UnityEngine.Random.Range(3f, 7f), 1.4f, 0.9f, true);
            p.velocity = new Vector2(0f, 6f);
            yield return Wait(0.18f);
        }
    }

    private IEnumerator SparkleLoop(Color colour, float every, float alpha)
    {
        while (true)
        {
            Vector2 at = new Vector2(UnityEngine.Random.Range(-FrameSize.x, FrameSize.x) * 0.48f, UnityEngine.Random.Range(-FrameSize.y, FrameSize.y) * 0.48f);
            SpawnSparkle(at, colour, alpha);
            yield return Wait(every);
        }
    }

    private void SpawnSparkle(Vector2 at, Color colour, float alpha)
    {
        Particle p = SpawnParticle(_fx, starSprite, colour, at, UnityEngine.Random.Range(3f, 8f), UnityEngine.Random.Range(0.9f, 1.6f), alpha, true);
        p.velocity = new Vector2(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(4f, 12f));
        p.spin = UnityEngine.Random.Range(-90f, 90f);
    }

    private void StopEffect()
    {
        if (_effect != null)
            StopCoroutine(_effect);
        _effect = null;
        StopRain();
        for (int i = _particles.Count - 1; i >= 0; i--)
            Recycle(i);
        if (_fx != null)
            for (int i = _fx.childCount - 1; i >= 0; i--)
                if (_fx.GetChild(i).name == StillFxName)
                    Destroy(_fx.GetChild(i).gameObject); // Glows and lantern stars made by Spawn().
        if (_pictureImage != null)
            _pictureImage.color = Color.white;
        SetSaturation(1f);
    }

    // ------------------------------------------------------------------ Rain (its own source, so other sounds can't cut it)

    private void StartRain()
    {
        AudioManager audio = AudioManager.Instance;
        SoundLibrary.Entry entry = audio != null && audio.Library != null ? audio.Library.Find(SoundIds.WeepingRain) : null;
        AudioClip clip = SoundLibrary.PickClip(entry);
        if (clip == null)
            return;
        if (_rain == null)
        {
            _rain = gameObject.AddComponent<AudioSource>();
            _rain.playOnAwake = false;
            _rain.loop = true;
        }
        _rain.clip = clip;
        _rain.volume = entry.volume * VolumeSettings.Sfx;
        _rain.Play();
    }

    private void StopRain()
    {
        if (_rain != null)
            _rain.Stop();
    }

    // ------------------------------------------------------------------ Particle helpers

    /// <summary>A still image (a glow or a star) that stays until the page changes.</summary>
    private static Image Spawn(RectTransform parent, Sprite sprite, Color colour, Vector2 at, float size, float alpha)
    {
        var go = new GameObject(StillFxName, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = at;
        rt.sizeDelta = Vector2.one * size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.color = new Color(colour.r, colour.g, colour.b, alpha);
        return img;
    }

    private Particle SpawnParticle(RectTransform parent, Sprite sprite, Color colour, Vector2 at, float size, float life, float alpha, bool twinkle)
    {
        Particle p;
        if (_pool.Count > 0)
            p = _pool.Pop();
        else
        {
            var go = new GameObject("Particle", typeof(RectTransform), typeof(Image));
            p = new Particle { rect = (RectTransform)go.transform, image = go.GetComponent<Image>() };
            p.image.raycastTarget = false;
        }
        p.rect.SetParent(parent, false);
        p.rect.gameObject.SetActive(true);
        p.rect.anchoredPosition = at;
        p.rect.sizeDelta = Vector2.one * size;
        p.rect.localEulerAngles = new Vector3(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        p.image.sprite = sprite;
        p.image.color = new Color(colour.r, colour.g, colour.b, 0f);
        p.velocity = Vector2.zero;
        p.gravity = 0f;
        p.spin = 0f;
        p.age = 0f;
        p.life = life;
        p.maxAlpha = alpha;
        p.grow = 0f;
        p.twinkle = twinkle;
        _particles.Add(p);
        return p;
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            Particle p = _particles[i];
            p.age += dt;
            if (p.age >= p.life || p.rect == null)
            {
                Recycle(i);
                continue;
            }
            p.velocity.y += p.gravity * dt;
            p.rect.anchoredPosition += p.velocity * dt;
            p.rect.localEulerAngles += new Vector3(0f, 0f, p.spin * dt);

            float k = p.age / p.life;
            float a = p.twinkle ? Mathf.Sin(k * Mathf.PI) : Mathf.Min(1f, p.age * 6f) * (1f - Mathf.Pow(k, 3f));
            Color c = p.image.color;
            c.a = a * p.maxAlpha;
            p.image.color = c;
        }
    }

    private void Recycle(int index)
    {
        Particle p = _particles[index];
        _particles.RemoveAt(index);
        if (p.rect == null)
            return;
        p.rect.gameObject.SetActive(false);
        _pool.Push(p);
    }

    // ------------------------------------------------------------------ Small helpers

    private void UpdatePan(float dt)
    {
        if (_picture == null)
            return;
        _panTime += dt;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_panTime / 14f));
        _picture.anchoredPosition = Vector2.Lerp(_panFrom, _panTo, k);
        float zoom = 1f + 0.04f * k;
        _picture.localScale = new Vector3(zoom, zoom, 1f);
    }

    private static Vector2 CoverSize(Sprite sprite)
    {
        if (sprite == null)
            return FrameSize;
        float aspect = sprite.rect.width / sprite.rect.height;
        float frameAspect = FrameSize.x / FrameSize.y;
        const float Margin = 1.08f; // Room to pan.
        return aspect > frameAspect
            ? new Vector2(FrameSize.y * Margin * aspect, FrameSize.y * Margin)
            : new Vector2(FrameSize.x * Margin, FrameSize.x * Margin / aspect);
    }

    /// <summary>A 0..1 point on the picture, in the effects layer's space.</summary>
    private Vector2 FocusPoint(Vector2 focus) => Vector2.Scale(focus - new Vector2(0.5f, 0.5f), _picture.sizeDelta);

    private void SetSaturation(float value)
    {
        if (_pictureMaterial != null)
            _pictureMaterial.SetFloat("_Saturation", value);
    }

    private static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
            yield return null;
    }

    private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        group.alpha = to;
    }

    /// <summary>A soft white dot, for glows (made once in code).</summary>
    private static Sprite MakeGlowSprite()
    {
        const int Size = 64;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }

    // ------------------------------------------------------------------ Building the UI

    private void BuildUi()
    {
        var canvasGo = new GameObject("StoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // Under the scene fader (1000).
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 270f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
        var root = (RectTransform)canvasGo.transform;

        // Backdrop: dark velvet, with the velvet panel as a frame round the edge.
        Image backdrop = MakeImage("Backdrop", root, null, Backdrop);
        Stretch(backdrop.rectTransform, 0f);
        if (velvetSprite != null)
        {
            Image velvet = MakeImage("Velvet", root, velvetSprite, new Color(1f, 1f, 1f, 0.9f));
            velvet.type = Image.Type.Sliced;
            Stretch(velvet.rectTransform, 2f);
        }
        Image vignette = MakeImage("Glow", root, _glowSprite, new Color(0.55f, 0.2f, 0.35f, 0.35f));
        vignette.rectTransform.sizeDelta = new Vector2(520f, 320f);

        // The paper page.
        Image paper = MakeImage("Page", root, paperSprite, Color.white);
        paper.type = Image.Type.Sliced;
        _page = paper.rectTransform;
        _page.sizeDelta = new Vector2(404f, 244f);
        _page.anchoredPosition = new Vector2(0f, 2f);
        _pageGroup = paper.gameObject.AddComponent<CanvasGroup>();
        _pageGroup.alpha = 0f;

        // --- Cover
        _coverRoot = new GameObject("Cover", typeof(RectTransform));
        var cover = (RectTransform)_coverRoot.transform;
        cover.SetParent(_page, false);
        Stretch(cover, 0f);
        Image bigStar = MakeImage("Star", cover, starSprite, Gold);
        bigStar.rectTransform.sizeDelta = new Vector2(34f, 34f);
        bigStar.rectTransform.anchoredPosition = new Vector2(0f, 62f);
        TextMeshProUGUI title = MakeText("Title", cover, titleFont, 28f, DeepRed, coverTitle);
        title.rectTransform.sizeDelta = new Vector2(370f, 50f);
        title.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        TextMeshProUGUI subtitle = MakeText("Subtitle", cover, bodyFont, 11f, Ink, coverSubtitle);
        subtitle.rectTransform.sizeDelta = new Vector2(370f, 20f);
        subtitle.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        Image coverTear = MakeImage("Tear", cover, tearSprite, TearBlue);
        coverTear.rectTransform.sizeDelta = new Vector2(10f, 10f);
        coverTear.rectTransform.anchoredPosition = new Vector2(0f, -50f);
        TextMeshProUGUI begin = MakeText("Begin", cover, bodyFont, 8f, new Color(Ink.r, Ink.g, Ink.b, 0.6f), "Press Space / Enter / A to begin");
        begin.rectTransform.sizeDelta = new Vector2(300f, 14f);
        begin.rectTransform.anchoredPosition = new Vector2(0f, -92f);

        // --- Story pages
        _storyRoot = new GameObject("Story", typeof(RectTransform));
        var story = (RectTransform)_storyRoot.transform;
        story.SetParent(_page, false);
        Stretch(story, 0f);

        Image border = MakeImage("FrameBorder", story, null, Ink);
        border.rectTransform.sizeDelta = FrameSize + new Vector2(6f, 6f);
        border.rectTransform.anchoredPosition = new Vector2(0f, 26f);
        Image frame = MakeImage("Frame", border.rectTransform, null, Backdrop);
        frame.rectTransform.sizeDelta = FrameSize;
        frame.gameObject.AddComponent<RectMask2D>();

        _pictureImage = MakeImage("Picture", frame.rectTransform, null, Color.white);
        _picture = _pictureImage.rectTransform;
        if (pictureShader != null && pictureShader.isSupported)
        {
            _pictureMaterial = new Material(pictureShader);
            _pictureImage.material = _pictureMaterial;
        }
        _fx = new GameObject("Effects", typeof(RectTransform)).transform as RectTransform;
        _fx.SetParent(_picture, false);
        Stretch(_fx, 0f);

        _text = MakeText("Text", story, bodyFont, 11f, Ink, "");
        _text.rectTransform.sizeDelta = new Vector2(360f, 52f);
        _text.rectTransform.anchoredPosition = new Vector2(0f, -86f);
        _text.enableAutoSizing = true; // Long pages shrink a little to fit.
        _text.fontSizeMin = 8f;
        _text.fontSizeMax = 11f;

        _pageNumber = MakeText("PageNumber", story, bodyFont, 7f, new Color(Ink.r, Ink.g, Ink.b, 0.55f), "");
        _pageNumber.rectTransform.sizeDelta = new Vector2(60f, 10f);
        _pageNumber.rectTransform.anchoredPosition = new Vector2(0f, -114f);

        // "Press to continue" star, bottom right of the page.
        Image cont = MakeImage("Continue", _page, starSprite, DeepRed);
        _continueStar = cont.rectTransform;
        _continueStar.anchorMin = _continueStar.anchorMax = new Vector2(1f, 0f);
        _continueStar.sizeDelta = new Vector2(9f, 9f);
        cont.gameObject.SetActive(false);

        // Skip hint, top right of the screen.
        _skipHint = MakeText("SkipHint", root, bodyFont, 7f, new Color(Cream.r, Cream.g, Cream.b, 0.6f), "");
        _skipHint.alignment = TextAlignmentOptions.Right;
        _skipHint.rectTransform.anchorMin = _skipHint.rectTransform.anchorMax = new Vector2(1f, 1f);
        _skipHint.rectTransform.pivot = new Vector2(1f, 1f);
        _skipHint.rectTransform.sizeDelta = new Vector2(200f, 10f);
        _skipHint.rectTransform.anchoredPosition = new Vector2(-8f, -4f);

        // The end card: black, one falling tear and the last words.
        var endGo = new GameObject("EndCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        var endRect = (RectTransform)endGo.transform;
        endRect.SetParent(root, false);
        Stretch(endRect, 0f);
        endGo.GetComponent<Image>().color = Color.black;
        _endCard = endGo.GetComponent<CanvasGroup>();
        Image endTear = MakeImage("Tear", endRect, tearSprite, TearBlue);
        _endTear = endTear.rectTransform;
        _endTear.sizeDelta = new Vector2(14f, 14f);
        _endText = MakeText("Words", endRect, titleFont, 18f, TearBlue, "");
        _endText.rectTransform.sizeDelta = new Vector2(300f, 30f);
        _endText.rectTransform.anchoredPosition = new Vector2(0f, -10f);
        endGo.SetActive(false);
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
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        tmp.text = text;
        return tmp;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
