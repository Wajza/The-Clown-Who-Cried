using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The look and sound of Pip using Blue Sight (the screen colour itself is BlueSightVolume).
///
/// TURNING ON
///   - Two blue rings ripple out from Pip, with a burst of blue sparkles at her head.
///   - The screen edges flash bright blue, then settle into a soft blue glow.
///   - Hidden things that Blue Sight reveals (BlueSightOnly) shimmer as they appear.
/// WHILE ON
///   - Blue sparkles drift up around Pip and a soft glow pulses at her head (her hat star).
///   - A low hum plays (amb_bluesight_hum), fading in and out.
///   - When the meter is nearly empty the edges and the hum flicker, as a warning.
/// TURNING OFF
///   - A small ring and the edge glow fade away. (The on/off sounds are PlayerSounds.)
///
/// Setup: none. PlayerBlueSight adds this to Pip if the prefab doesn't have it.
/// </summary>
[RequireComponent(typeof(PlayerBlueSight))]
public class BlueSightFx : MonoBehaviour
{
    [Header("Colours")]
    [SerializeField] private Color blue = new Color(0.45f, 0.72f, 1f);
    [SerializeField] private Color deepBlue = new Color(0.2f, 0.45f, 1f);

    [Header("Ripple")]
    [SerializeField, Min(0.5f), Tooltip("How far the ripple rings reach (world units).")]
    private float rippleRadius = 7f;
    [SerializeField, Min(0.5f), Tooltip("Hidden Blue Sight things within this distance shimmer when revealed.")]
    private float revealRadius = 14f;

    [Header("Screen edges")]
    [SerializeField, Range(0f, 1f)] private float flashStrength = 0.85f;
    [SerializeField, Range(0f, 1f)] private float glowStrength = 0.35f;
    [SerializeField, Range(0f, 1f), Tooltip("Below this meter fill, the edges and hum flicker as a warning.")]
    private float lowMeter = 0.25f;

    [Header("Hum")]
    [SerializeField, Min(0.01f)] private float humFadeSeconds = 0.3f;

    /// <summary>Current strength of the blue screen edges (0..1). For tests.</summary>
    public float EdgeStrength { get; private set; }

    private const int SortingOrder = 60; // In front of the level, Pip and enemies (like Tear Burst).

    private PlayerBlueSight _blueSight;
    private SpriteRenderer _pipSprite;
    private ParticleSystem _motes;
    private SpriteRenderer _headGlow;
    private Image _edges;
    private AudioSource _hum;
    private float _humVolume;
    private float _flash;      // Extra edge brightness right after turning on (fades fast).
    private float _glow;       // The steady edge glow (fades with Blue Sight).
    private Texture2D _edgeTexture;
    private Sprite _edgeSprite;

    // ------------------------------------------------------------------ Unity

    private void Awake()
    {
        _blueSight = GetComponent<PlayerBlueSight>();
        Transform body = transform.Find("Sprite"); // Pip's body sprite (not the mallet swing).
        _pipSprite = body != null ? body.GetComponent<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        Build();
    }

    private void OnEnable() => _blueSight.ActiveChanged += OnActiveChanged;

    private void OnDisable()
    {
        _blueSight.ActiveChanged -= OnActiveChanged;
        if (_motes != null)
            _motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void OnDestroy()
    {
        // The edge overlay is a child of Pip, so it's destroyed with her; only free the texture made in code.
        if (_edgeSprite != null)
            Destroy(_edgeSprite);
        if (_edgeTexture != null)
            Destroy(_edgeTexture);
    }

    private void LateUpdate()
    {
        bool on = _blueSight.IsActive;
        bool paused = GameManager.Instance != null && GameManager.Instance.State == GameState.Paused;
        float dt = Time.unscaledDeltaTime;

        // Warning flicker when the meter is almost empty.
        bool low = on && _blueSight.Charge < lowMeter;
        float flicker = low ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f)) : 1f;

        // Screen edges: a fast flash on top of a gentle, breathing glow.
        _flash = Mathf.MoveTowards(_flash, 0f, dt * 2.2f);
        _glow = Mathf.MoveTowards(_glow, on ? 1f : 0f, dt / 0.25f);
        float breathe = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
        EdgeStrength = paused ? 0f : Mathf.Clamp01(_flash * flashStrength + _glow * glowStrength * breathe * flicker);
        _edges.color = new Color(blue.r, blue.g, blue.b, EdgeStrength);
        _edges.enabled = EdgeStrength > 0.001f;

        // Hat-star glow at Pip's head.
        if (_headGlow != null)
        {
            _headGlow.transform.position = HeadPosition();
            float size = (0.9f + 0.15f * Mathf.Sin(Time.time * 5f)) * _glow;
            _headGlow.transform.localScale = new Vector3(size, size, 1f);
            _headGlow.color = new Color(blue.r, blue.g, blue.b, 0.55f * _glow * flicker);
        }

        // The hum: fades with Blue Sight, silent while paused, wobbles when the meter is low.
        if (_hum != null)
        {
            float target = on && !paused ? 1f : 0f;
            _humVolume = Mathf.MoveTowards(_humVolume, target, dt / humFadeSeconds);
            SoundLibrary.Entry entry = HumEntry();
            _hum.volume = (entry != null ? entry.volume : 0.35f) * VolumeSettings.Sfx * _humVolume * (low ? flicker : 1f);
            _hum.pitch = low ? 0.94f + 0.04f * Mathf.Sin(Time.unscaledTime * 9f) : 1f;
            if (_humVolume > 0f && !_hum.isPlaying)
                _hum.Play();
            else if (_humVolume <= 0f && _hum.isPlaying)
                _hum.Stop();
        }
    }

    // ------------------------------------------------------------------ On / off

    private void OnActiveChanged(bool on)
    {
        Vector2 centre = transform.position;
        if (on)
        {
            Ring(rippleRadius, 0.45f, blue);
            Ring(rippleRadius * 1.4f, 0.7f, deepBlue);
            Fx.Sparkle(HeadPosition(), blue, 14);
            _flash = 1f;
            if (_motes != null)
                _motes.Play();
            ShimmerRevealed(centre);
            if (_hum != null && _hum.clip == null)
                _hum.clip = SoundLibrary.PickClip(HumEntry());
        }
        else
        {
            Ring(1.6f, 0.25f, blue);
            if (_motes != null)
                _motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// <summary>Hidden Blue Sight things near Pip sparkle as they appear.</summary>
    private void ShimmerRevealed(Vector2 centre)
    {
        foreach (BlueSightOnly hidden in FindObjectsByType<BlueSightOnly>(FindObjectsSortMode.None))
        {
            Bounds bounds = BoundsOf(hidden.gameObject);
            if (((Vector2)bounds.center - centre).sqrMagnitude > revealRadius * revealRadius)
                continue;
            Fx.Shimmer(bounds.center);
        }
    }

    private void Ring(float radius, float seconds, Color colour)
    {
        var go = new GameObject("BlueSightRing");
        go.transform.position = transform.position;
        go.AddComponent<LineRenderer>();
        go.AddComponent<ShockwaveRing>().Init(radius, seconds, Fx.SharedMaterial(Fx.Look.Square), colour, SortingOrder);
    }

    // ------------------------------------------------------------------ Helpers

    private Vector2 HeadPosition()
    {
        if (_pipSprite != null)
        {
            Bounds b = _pipSprite.bounds;
            return new Vector2(b.center.x, b.center.y + b.extents.y * 0.55f);
        }
        return (Vector2)transform.position + Vector2.up;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private static SoundLibrary.Entry HumEntry()
    {
        AudioManager audio = AudioManager.Instance;
        return audio != null && audio.Library != null ? audio.Library.Find(SoundIds.BlueSightHum) : null;
    }

    // ------------------------------------------------------------------ Building

    private void Build()
    {
        // Drifting sparkles around Pip.
        _motes = Fx.Motes(transform, blue, radius: 1.1f, perSecond: 16f, sortingOrder: SortingOrder);
        _motes.transform.localPosition = new Vector3(0f, 0.8f, 0f);

        // Soft glow at her head (the hat star).
        Sprite soft = Resources.Load<Sprite>("FX/FX_SoftCircle");
        if (soft != null)
        {
            var glowGo = new GameObject("BlueSightHeadGlow");
            glowGo.transform.SetParent(transform, false);
            _headGlow = glowGo.AddComponent<SpriteRenderer>();
            _headGlow.sprite = soft;
            _headGlow.sortingOrder = SortingOrder - 1;
            _headGlow.color = Color.clear;
            _headGlow.transform.localScale = Vector3.zero;
        }

        // The hum, on its own source so other sounds never cut it off.
        _hum = gameObject.AddComponent<AudioSource>();
        _hum.playOnAwake = false;
        _hum.loop = true;
        _hum.spatialBlend = 0f;
        _hum.volume = 0f;

        // Blue screen edges: a full-screen overlay, see-through in the middle.
        var canvasGo = new GameObject("BlueSightEdges", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 35; // Over the world, under the HUD (40).
        var imageGo = new GameObject("Edges", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)imageGo.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        _edges = imageGo.GetComponent<Image>();
        _edges.raycastTarget = false;
        _edgeTexture = MakeEdgeTexture();
        _edgeSprite = Sprite.Create(_edgeTexture, new Rect(0, 0, _edgeTexture.width, _edgeTexture.height), new Vector2(0.5f, 0.5f));
        _edges.sprite = _edgeSprite;
        _edges.color = Color.clear;
        _edges.enabled = false;
    }

    /// <summary>White at the screen edges, fading to clear towards the middle (an oval).</summary>
    private static Texture2D MakeEdgeTexture()
    {
        const int W = 128, H = 72;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / H * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.9f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, d));
                pixels[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }
}
