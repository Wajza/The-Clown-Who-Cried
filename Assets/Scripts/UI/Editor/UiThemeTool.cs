using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// EDITOR-ONLY. Tools > Clown Who Cried > Apply UI Theme.
///
/// Puts the "velvet circus" look on every piece of UI in the game:
///   * Fonts: makes Sniglet SDF font assets (Assets/Art/UI/Fonts) and uses them for every text
///     that has no font yet. Also sets them as TextMeshPro's default font.
///   * GameSystems prefab: dialogue box (paper + name plate + portrait frame), task tracker,
///     "New task" ribbon, level name ribbon, HUD (star / tear / eye / coin / fragment icons and
///     framed bars), boss bar, pause menu, Journal (an open book), Settings and Controls.
///   * Title, TrainMap and EndOfDemo scenes: backdrop art, Pip, balloons, themed logo and buttons.
///   * Every other scene and prefab: just the font swap.
///
/// Safe to run again: it finds what it made last time instead of making it twice.
/// The art it uses lives in Assets/Art/UI/Theme (sprites at 400 PPU = 4 px per UI unit).
/// </summary>
public static class UiThemeTool
{
    // ------------------------------------------------------------------ Paths

    private const string ThemeFolder = "Assets/Art/UI/Theme/";
    private const string FontFolder = "Assets/Art/UI/Fonts/";
    private const string GameSystemsPath = "Assets/Resources/GameSystems.prefab";
    // ------------------------------------------------------------------ Palette (from the Star Coin art)

    private static readonly Color Cream = new Color(0.99f, 0.89f, 0.68f);
    private static readonly Color Ink = new Color(0.31f, 0.10f, 0.21f);
    private static readonly Color Gold = new Color(0.97f, 0.79f, 0.49f);
    private static readonly Color Soft = new Color(0.91f, 0.79f, 0.85f);
    private static readonly Color DeepRed = new Color(0.72f, 0.16f, 0.30f);
    private static readonly Color Dim = new Color(0.16f, 0.05f, 0.11f, 0.62f);
    private static readonly Color EmptyIcon = new Color(0.30f, 0.18f, 0.28f, 0.85f);
    private static readonly Color TearBlue = new Color(0.62f, 0.79f, 0.94f);
    private static readonly Color SightBlue = new Color(0.45f, 0.70f, 1.00f);

    // ------------------------------------------------------------------ Loaded per run

    private static TMP_FontAsset _body, _bold;
    private static Material _boldOutline, _bodyOutline;

    [MenuItem("Tools/Clown Who Cried/Apply UI Theme")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string[] openScenes = Enumerable.Range(0, SceneManager.sceneCount)
            .Select(i => SceneManager.GetSceneAt(i).path)
            .Where(p => !string.IsNullOrEmpty(p)).ToArray();

        try
        {
            EditorUtility.DisplayProgressBar("UI Theme", "Fonts", 0.05f);
            if (!PrepareFonts())
                return;

            EditorUtility.DisplayProgressBar("UI Theme", "GameSystems prefab", 0.15f);
            ThemeGameSystems();

            EditorUtility.DisplayProgressBar("UI Theme", "Other prefabs", 0.3f);
            SwapFontsInPrefabs();

            string[] scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            for (int i = 0; i < scenes.Length; i++)
            {
                EditorUtility.DisplayProgressBar("UI Theme", Path.GetFileNameWithoutExtension(scenes[i]),
                    0.4f + 0.55f * i / Mathf.Max(1, scenes.Length));
                ThemeScene(scenes[i]);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            if (openScenes.Length > 0)
            {
                EditorSceneManager.OpenScene(openScenes[0], OpenSceneMode.Single);
                for (int i = 1; i < openScenes.Length; i++)
                    EditorSceneManager.OpenScene(openScenes[i], OpenSceneMode.Additive);
            }
        }
    }

    // ================================================================== Fonts

    private static bool PrepareFonts()
    {
        _body = EnsureFontAsset("Sniglet-Regular");
        _bold = EnsureFontAsset("Sniglet-ExtraBold");
        if (_body == null || _bold == null)
        {
            Debug.LogError("UiThemeTool: Sniglet fonts not found in " + FontFolder);
            return false;
        }

        _boldOutline = EnsurePreset(_bold, "Sniglet-ExtraBold SDF Outline", 0.22f, true);
        _bodyOutline = EnsurePreset(_body, "Sniglet-Regular SDF Outline", 0.18f, false);

        TMP_Settings settings = TMP_Settings.instance;
        if (settings != null)
        {
            TMP_Settings.defaultFontAsset = _body;
            EditorUtility.SetDirty(settings);
        }
        return true;
    }

    private static TMP_FontAsset EnsureFontAsset(string name)
    {
        string assetPath = FontFolder + name + " SDF.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
            return existing;

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + name + ".ttf");
        if (font == null)
            return null;

        TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        if (fa == null)
            return null;
        fa.name = name + " SDF";
        AssetDatabase.CreateAsset(fa, assetPath);
        if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
        {
            fa.atlasTextures[0].name = name + " SDF Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        }
        if (fa.material != null)
        {
            fa.material.name = name + " SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }
        // Common characters up front so the first frames don't have to add them.
        fa.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~", out _);
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(assetPath);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
    }

    /// <summary>A material preset of a font with a plum outline (and a soft drop shadow for titles).</summary>
    private static Material EnsurePreset(TMP_FontAsset font, string name, float outline, bool underlay)
    {
        string path = FontFolder + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            mat = new Material(font.material) { name = name };
            Shader full = Shader.Find("TextMeshPro/Distance Field");
            if (full != null)
                mat.shader = full;
        }
        if (font.atlasTextures != null && font.atlasTextures.Length > 0)
            mat.SetTexture("_MainTex", font.atlasTextures[0]);
        mat.SetFloat("_OutlineWidth", outline);
        mat.SetColor("_OutlineColor", Ink);
        mat.SetColor("_FaceColor", Color.white);
        mat.SetFloat("_FaceDilate", outline * 0.5f);
        if (underlay)
        {
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            mat.SetFloat("_UnderlayOffsetX", 0f);
            mat.SetFloat("_UnderlayOffsetY", -0.9f);
            mat.SetFloat("_UnderlayDilate", outline);
            mat.SetFloat("_UnderlaySoftness", 0.1f);
        }
        else
        {
            mat.DisableKeyword("UNDERLAY_ON");
        }
        if (isNew)
            AssetDatabase.CreateAsset(mat, path);
        else
            EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Missing font -> Sniglet (a little bigger, because Sniglet's letters are smaller per point).</summary>
    private static bool SwapFonts(GameObject root)
    {
        bool changed = false;
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.font != null)
                continue;
            t.font = _body;
            t.fontSharedMaterial = _body.material;
            t.fontSize = Mathf.Round(t.fontSize * 1.2f * 2f) / 2f;
            if (t.enableAutoSizing)
            {
                t.fontSizeMax = Mathf.Round(t.fontSizeMax * 1.2f);
                t.fontSizeMin = Mathf.Max(1f, Mathf.Round(t.fontSizeMin * 1.2f));
            }
            EditorUtility.SetDirty(t);
            changed = true;
        }
        return changed;
    }

    private static void SwapFontsInPrefabs()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == GameSystemsPath || !path.EndsWith(".prefab"))
                continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
                continue;
            bool needs = asset.GetComponentsInChildren<TMP_Text>(true)
                .Any(t => t.font == null);
            if (!needs || PrefabUtility.IsPartOfImmutablePrefab(asset))
                continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (SwapFonts(root))
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    // ================================================================== GameSystems prefab

    private static void ThemeGameSystems()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(GameSystemsPath) == null)
        {
            Debug.LogWarning("UiThemeTool: no " + GameSystemsPath);
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(GameSystemsPath);
        try
        {
            SwapFonts(root);
            ThemeDialogue(root.transform.Find("DialogueCanvas"));
            ThemeTasks(root.transform.Find("TaskCanvas"));
            ThemeHud(root.transform.Find("HudCanvas/Root"));
            Transform menus = root.transform.Find("MenuCanvas");
            if (menus != null)
            {
                ThemePause(menus.Find("PausePanel"));
                ThemeJournal(menus.Find("JournalPanel"));
                ThemeSettings(menus.Find("SettingsPanel"));
                ThemeControls(menus.Find("ControlsPanel"));
                foreach (Button b in menus.GetComponentsInChildren<Button>(true))
                    StyleButtonLook(b);
            }
            PrefabUtility.SaveAsPrefabAsset(root, GameSystemsPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------------------------------ Dialogue

    private static void ThemeDialogue(Transform canvas)
    {
        if (canvas == null)
            return;
        Transform panel = canvas.Find("Panel");
        if (panel != null)
        {
            Rect(panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-24, 74));
            Panel(panel.GetComponent<Image>(), "UI_Panel_Paper", Color.white);

            Transform portrait = panel.Find("Portrait");
            if (portrait != null)
            {
                Rect(portrait, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(54, 54));
                var img = portrait.GetComponent<Image>();
                if (img != null)
                    img.preserveAspect = true;
                RectTransform frame = Child(portrait, "Frame", false);
                Stretch(frame, -3, -3, 3, 3);
                Panel(Img(frame), "UI_Portrait_Frame", Color.white).raycastTarget = false;
            }

            // Name plate: a little plum tag sitting on the box's top edge.
            RectTransform plate = Child(panel, "NamePlate", false);
            Rect(plate, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(90, 17));
            Panel(Img(plate), "UI_Plate", Color.white).raycastTarget = false;
            var hlg = Get<HorizontalLayoutGroup>(plate.gameObject);
            hlg.padding = new RectOffset(9, 9, 1, 1);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            var fit = Get<ContentSizeFitter>(plate.gameObject);
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            Transform name = panel.Find("Name") ?? plate.Find("Name");
            if (name != null)
            {
                name.SetParent(plate, false);
                var le = Get<LayoutElement>(name.gameObject);
                le.minWidth = 44;
                Text(name, _bold, _boldOutline, 9, Cream, TextAlignmentOptions.Center);
            }

            Transform body = panel.Find("Body");
            if (body != null)
            {
                Stretch(body, 12, 8, -16, -13);
                Text(body, _body, _body.material, 10, Ink, TextAlignmentOptions.TopLeft);
            }

            Transform arrow = panel.Find("ContinueArrow");
            if (arrow != null)
            {
                Rect(arrow, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-8, 6), new Vector2(11, 11));
                var t = arrow.GetComponent<TMP_Text>();
                if (t != null)
                    t.text = "";
                RectTransform star = Child(arrow, "Star", false);
                Stretch(star, 0, 0, 0, 0);
                var si = Img(star);
                si.sprite = UiSprite("UI_Icon_SmileStar");
                si.preserveAspect = true;
                si.raycastTarget = false;
            }

            var ui = canvas.GetComponent<DialogueUI>();
            if (ui != null)
            {
                var so = new SerializedObject(ui);
                SetRef(so, "namePlate", plate.gameObject);
                SetBool(so, "indentName", false);
                SetFloat(so, "portraitIndent", 62f);
                SetColor(so, "choiceColor", Soft);
                SetColor(so, "selectedChoiceColor", Gold);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        Transform choices = canvas.Find("Choices");
        if (choices != null)
        {
            Rect(choices, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 86), new Vector2(170, 58));
            Panel(choices.GetComponent<Image>(), "UI_Panel_Velvet", Color.white);
            var vlg = choices.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.padding = new RectOffset(12, 12, 9, 9);
                vlg.spacing = 1;
                vlg.childControlWidth = vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = true;
            }
            foreach (TMP_Text t in choices.GetComponentsInChildren<TMP_Text>(true))
                Text(t.transform, _body, _body.material, 9, Soft, TextAlignmentOptions.Left);
        }
    }

    // ------------------------------------------------------------------ Tasks

    private static void ThemeTasks(Transform canvas)
    {
        if (canvas == null)
            return;
        Transform tracker = canvas.Find("Tracker");
        if (tracker != null)
        {
            Rect(tracker, Vector2.one, Vector2.one, Vector2.one, new Vector2(-8, -8), new Vector2(170, 20));
            Panel(tracker.GetComponent<Image>(), "UI_Panel_Paper", Color.white);
            var vlg = tracker.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
                vlg.padding = new RectOffset(9, 9, 7, 7);
            foreach (TMP_Text t in tracker.GetComponentsInChildren<TMP_Text>(true))
                Text(t.transform, _body, _body.material, 8, Ink, TextAlignmentOptions.TopLeft);
        }

        Transform banner = canvas.Find("Banner");
        if (banner != null)
        {
            Rect(banner, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -64), new Vector2(280, 26));
            Panel(banner.GetComponent<Image>(), "UI_Ribbon", Color.white);
            Transform text = banner.Find("Text");
            if (text != null)
            {
                Stretch(text, 22, 3, -22, -1);
                Text(text, _bold, _boldOutline, 10, Cream, TextAlignmentOptions.Center);
            }
        }

        Transform card = canvas.Find("LevelNameCard");
        if (card != null)
        {
            Rect(card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(320, 34));
            RectTransform ribbon = Child(card, "Ribbon", true);
            Stretch(ribbon, 0, 0, 0, 0);
            Panel(Img(ribbon), "UI_Ribbon", Color.white).raycastTarget = false;
            Transform name = card.Find("Name");
            if (name != null)
            {
                name.SetAsLastSibling();
                Stretch(name, 26, 4, -26, -1);
                Text(name, _bold, _boldOutline, 14, Cream, TextAlignmentOptions.Center);
            }
        }

        var ui = canvas.GetComponent<TaskTrackerUI>();
        if (ui != null)
        {
            var so = new SerializedObject(ui);
            SetColor(so, "titleColor", DeepRed);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ------------------------------------------------------------------ HUD

    private static void ThemeHud(Transform root)
    {
        if (root == null)
            return;

        // Rows down the top-left corner, each led by an icon.
        Transform stars = root.Find("HudStars");
        if (stars != null)
        {
            TopLeft(stars, new Vector2(8, -8), new Vector2(160, 16));
            var row = stars.Find("Content")?.GetComponent<HorizontalLayoutGroup>();
            if (row != null)
            {
                row.spacing = 2;
                row.childControlWidth = row.childControlHeight = false;
                row.childForceExpandWidth = row.childForceExpandHeight = false;
                row.childAlignment = TextAnchor.UpperLeft;
            }
            Icon(stars.Find("Content/StarTemplate"), UiSprite("UI_Icon_SmileStar"), 14);
            // Shield = the same balloon Pip pops in Balloon Betty's wall (it's her thank-you gift).
            Icon(stars.Find("Content/ShieldIcon"), FirstSprite("Assets/Art/Deceorations/Balloons/01_Star_Pink.png"), 16);
            var hs = stars.GetComponent<HudStars>();
            if (hs != null)
            {
                var so = new SerializedObject(hs);
                SetColor(so, "fullColor", Color.white);
                SetColor(so, "emptyColor", EmptyIcon);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        GaugeRow(root.Find("HudTearGauge"), -26, "UI_Icon_Tear", TearBlue, Gold);
        GaugeRow(root.Find("HudBlueSight"), -42, "UI_Icon_Eye", SightBlue, Color.white);

        Transform coins = root.Find("HudCoins");
        if (coins != null)
        {
            TopLeft(coins, new Vector2(8, -58), new Vector2(160, 12));
            var row = coins.Find("Content")?.GetComponent<HorizontalLayoutGroup>();
            if (row != null)
            {
                row.spacing = 2;
                row.childControlWidth = row.childControlHeight = false;
                row.childForceExpandWidth = row.childForceExpandHeight = false;
                row.childAlignment = TextAnchor.UpperLeft;
            }
            // The very same picture as the Star Coin Pip throws.
            var coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/StarCoin.prefab");
            SpriteRenderer coinRenderer = coinPrefab != null ? coinPrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
            Sprite coin = coinRenderer != null && coinRenderer.sprite != null
                ? coinRenderer.sprite
                : AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Pip Animation/Star Coin.png").OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
            Icon(coins.Find("Content/CoinTemplate"), coin, 12);
            var hc = coins.GetComponent<HudCoins>();
            if (hc != null)
            {
                var so = new SerializedObject(hc);
                SetColor(so, "readyColor", Color.white);
                SetColor(so, "usedColor", new Color(1f, 1f, 1f, 0.35f)); // Same coin, faded while it is out.
                SetColor(so, "boostColor", new Color(1f, 0.6f, 0.85f));
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        Transform fragments = root.Find("HudFragments");
        if (fragments != null)
        {
            TopLeft(fragments, new Vector2(8, -74), new Vector2(120, 12));
            Icon(fragments.Find("Content/FragmentIcon"), UiSprite("UI_Icon_Fragment"), 12);
            Transform count = fragments.Find("Content/Count");
            if (count != null)
            {
                TopLeft(count, new Vector2(15, 1), new Vector2(60, 13));
                Text(count, _bold, _boldOutline, 10, Cream, TextAlignmentOptions.MidlineLeft);
            }
        }

        // Stack the rows with no gaps; locked ones (hidden) take no space. Order = order you earn them.
        var column = Get<HudColumn>(root.gameObject);
        var cso = new SerializedObject(column);
        SerializedProperty rows = cso.FindProperty("rows");
        string[] order = { "HudStars", "HudCoins", "HudTearGauge", "HudBlueSight", "HudFragments" };
        rows.arraySize = order.Length;
        for (int i = 0; i < order.Length; i++)
            rows.GetArrayElementAtIndex(i).objectReferenceValue = root.Find(order[i]);
        cso.FindProperty("topLeft").vector2Value = new Vector2(8, -8);
        cso.FindProperty("spacing").floatValue = 4;
        cso.ApplyModifiedPropertiesWithoutUndo();

        Transform boss = root.Find("BossHealthBar");
        if (boss != null)
        {
            Rect(boss, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(260, 26));
            Transform name = boss.Find("Content/BossName");
            if (name != null)
            {
                Rect(name, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(2, 0), new Vector2(180, 13));
                Text(name, _bold, _boldOutline, 10, Cream, TextAlignmentOptions.BottomLeft);
            }
            Transform phase = boss.Find("Content/Phase");
            if (phase != null)
            {
                Rect(phase, Vector2.one, Vector2.one, Vector2.one, new Vector2(-2, 0), new Vector2(80, 13));
                Text(phase, _body, _bodyOutline, 8, Soft, TextAlignmentOptions.BottomRight);
            }
            Transform bar = boss.Find("Content/BossBar");
            if (bar != null)
            {
                Rect(bar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(260, 11));
                FramedBar(bar, new Color(0.88f, 0.28f, 0.38f), Gold);
            }
        }
    }

    private static void GaugeRow(Transform row, float y, string icon, Color normal, Color highlight)
    {
        if (row == null)
            return;
        TopLeft(row, new Vector2(8, y), new Vector2(120, 12));
        Transform content = row.Find("Content");
        if (content == null)
            return;
        Transform label = content.Find("Label");
        if (label != null)
            label.gameObject.SetActive(false); // The icon says it now.

        RectTransform ic = Child(content, "Icon", true);
        TopLeft(ic, Vector2.zero, new Vector2(12, 12));
        var img = Img(ic);
        img.sprite = UiSprite(icon);
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.color = Color.white;

        Transform bar = content.Find("Bar");
        if (bar != null)
        {
            TopLeft(bar, new Vector2(15, -2), new Vector2(70, 8));
            FramedBar(bar, normal, highlight);
        }
    }

    /// <summary>Bar image = gold frame; its Fill child = rounded fill, inset inside the frame.</summary>
    private static void FramedBar(Transform bar, Color normal, Color highlight)
    {
        Panel(bar.GetComponent<Image>(), "UI_Bar_Frame", Color.white);
        Transform fill = bar.Find("Fill");
        if (fill != null)
        {
            Stretch(fill, 2, 2, -2, -2);
            var fi = fill.GetComponent<Image>();
            if (fi != null)
            {
                fi.sprite = UiSprite("UI_Bar_Fill");
                fi.type = Image.Type.Filled;
                fi.fillMethod = Image.FillMethod.Horizontal;
                fi.fillOrigin = (int)Image.OriginHorizontal.Left;
                fi.color = normal;
                EditorUtility.SetDirty(fi);
            }
        }
        var hb = bar.GetComponent<HudBar>();
        if (hb != null)
        {
            var so = new SerializedObject(hb);
            SetColor(so, "normalColor", normal);
            SetColor(so, "highlightColor", highlight);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void Icon(Transform t, Sprite sprite, float size)
    {
        if (t == null)
            return;
        var rt = (RectTransform)t;
        rt.sizeDelta = new Vector2(size, size);
        var img = t.GetComponent<Image>();
        if (img == null)
            return;
        if (sprite != null)
            img.sprite = sprite;
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.color = Color.white;
        var le = t.GetComponent<LayoutElement>();
        if (le != null)
        {
            le.preferredWidth = size;
            le.preferredHeight = size;
        }
        EditorUtility.SetDirty(img);
    }

    // ------------------------------------------------------------------ Pause

    private static void ThemePause(Transform pause)
    {
        if (pause == null)
            return;
        Overlay(pause.GetComponent<Image>());
        Transform box = pause.Find("Box");
        if (box == null)
            return;
        Rect(box, Center, Center, Center, Vector2.zero, new Vector2(172, 166));
        Panel(box.GetComponent<Image>(), "UI_Panel_Velvet", Color.white);
        TitleRibbon(box, box.Find("Title") ?? box.Find("TitleRibbon/Title"), "Paused", 130);

        Transform buttons = box.Find("Buttons");
        if (buttons != null)
        {
            Rect(buttons, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(132, 116));
            ButtonColumn(buttons, 130, 18, 5);
        }
    }

    // ------------------------------------------------------------------ Journal: an open book

    private static void ThemeJournal(Transform panel)
    {
        if (panel == null)
            return;
        Overlay(panel.GetComponent<Image>());
        RectTransform book = Child(panel, "Book", true);
        Rect(book, Center, Center, Center, new Vector2(0, -6), new Vector2(440, 244));
        Panel(Img(book), "UI_Panel_Paper", Color.white);

        Transform title = Find(panel, "PageTitle");
        if (title != null)
        {
            TitleRibbon(book, title, null, 260);
            var t = title.GetComponent<TMP_Text>();
            t.enableAutoSizing = true;
            t.fontSizeMin = 7;
            t.fontSizeMax = 11;
        }

        Transform fragments = Find(panel, "Fragments");
        if (fragments != null)
        {
            fragments.SetParent(book, false);
            Rect(fragments, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -19), new Vector2(-40, 12));
            Text(fragments, _bold, _bold.material, 8, DeepRed, TextAlignmentOptions.Center);
        }

        RectTransform divider = Child(book, "Divider", false);
        Rect(divider, new Vector2(0.45f, 0), new Vector2(0.45f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -5), new Vector2(1.5f, -66));
        var di = Img(divider);
        di.sprite = null;
        di.color = new Color(Ink.r, Ink.g, Ink.b, 0.25f);
        di.raycastTarget = false;

        Transform list = Find(panel, "List");
        if (list != null)
        {
            list.SetParent(book, false);
            Rect(list, new Vector2(0, 0), new Vector2(0.45f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(list, 20, 26, -8, -36);
            ((RectTransform)list).anchorMax = new Vector2(0.45f, 1f); // Left page (after Stretch, which resets anchors).
            Text(list, _body, _body.material, 9, Ink, TextAlignmentOptions.TopLeft);
        }

        Transform detail = Find(panel, "Detail");
        if (detail != null)
        {
            detail.SetParent(book, false);
            Rect(detail, new Vector2(0.45f, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(detail, 10, 26, -20, -36);
            ((RectTransform)detail).anchorMin = new Vector2(0.45f, 0f); // Right page.
            Text(detail, _body, _body.material, 9, Ink, TextAlignmentOptions.TopLeft);
        }

        Transform hint = Find(panel, "Hint");
        if (hint != null)
        {
            hint.SetParent(book, false);
            Rect(hint, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(-40, 12));
            Text(hint, _body, _body.material, 7, new Color(Ink.r, Ink.g, Ink.b, 0.7f), TextAlignmentOptions.Center);
            hint.GetComponent<TMP_Text>().text = "A / D or LB / RB: turn page      W / S: choose      Tab / Esc or B: close";
        }

        var ui = panel.GetComponent<JournalUI>();
        if (ui != null)
        {
            var so = new SerializedObject(ui);
            SetColor(so, "selectedColor", DeepRed);
            SetColor(so, "doneColor", new Color(0.25f, 0.5f, 0.3f));
            SetColor(so, "dimColor", new Color(0.55f, 0.45f, 0.45f));
            SetColor(so, "inkColor", Ink);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ------------------------------------------------------------------ Settings

    private static void ThemeSettings(Transform panel)
    {
        if (panel == null)
            return;
        Rect(panel, Center, Center, Center, Vector2.zero, new Vector2(300, 178));
        Panel(panel.GetComponent<Image>(), "UI_Panel_Velvet", Color.white);
        TitleRibbon(panel, Find(panel, "Title"), "Settings", 150);

        string[] rows = { "Music", "Sound", "Screenshake", "Shakeamount", "Hitpause" };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = -36 - 22 * i;
            Transform label = panel.Find(rows[i] + "Label");
            if (label != null)
            {
                TopLeft(label, new Vector2(22, y + 7), new Vector2(108, 14));
                Text(label, _body, _body.material, 9, Cream, TextAlignmentOptions.MidlineLeft);
            }
            Transform slider = panel.Find(rows[i] + "Slider");
            if (slider != null)
            {
                TopLeft(slider, new Vector2(132, y + 5), new Vector2(110, 10));
                StyleSlider(slider.GetComponent<Slider>());
            }
            Transform toggle = panel.Find(rows[i] + "Toggle");
            if (toggle != null)
            {
                TopLeft(toggle, new Vector2(132, y + 7), new Vector2(14, 14));
                StyleToggle(toggle.GetComponent<Toggle>());
            }
            Transform value = panel.Find(rows[i] + "Value");
            if (value != null)
            {
                TopLeft(value, new Vector2(250, y + 7), new Vector2(40, 14));
                Text(value, _body, _body.material, 9, Soft, TextAlignmentOptions.MidlineLeft);
            }
        }

        Transform back = panel.Find("BackButton");
        if (back != null)
            Rect(back, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(47, 12), new Vector2(86, 18));
        Transform controls = panel.Find("ControlsButton");
        if (controls != null)
            Rect(controls, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-47, 12), new Vector2(86, 18));
    }

    private static void StyleSlider(Slider s)
    {
        if (s == null)
            return;
        Panel(s.GetComponent<Image>(), "UI_Bar_Frame", Color.white);
        Transform area = s.transform.Find("Fill Area");
        if (area != null)
            Stretch(area, 2, 2, -2, -2);
        if (s.fillRect != null)
        {
            var fi = s.fillRect.GetComponent<Image>();
            if (fi != null)
            {
                fi.sprite = UiSprite("UI_Bar_Fill");
                fi.type = Image.Type.Sliced;
                fi.color = Gold;
            }
        }
        Transform handleArea = s.transform.Find("Handle Slide Area");
        if (handleArea != null)
            Stretch(handleArea, 7, 0, -7, 0);
        if (s.handleRect != null)
        {
            s.handleRect.sizeDelta = new Vector2(16, 6); // 16 x 16 star (height = bar 10 + 6).
            var hi = s.handleRect.GetComponent<Image>();
            if (hi != null)
            {
                hi.sprite = UiSprite("UI_Slider_Handle");
                hi.type = Image.Type.Simple;
                hi.preserveAspect = true;
                hi.color = Color.white;
            }
        }
        SelectTint(s);
        EditorUtility.SetDirty(s);
    }

    private static void StyleToggle(Toggle t)
    {
        if (t == null)
            return;
        // Off = the star at 50% opacity; on = the same star at 100% drawn exactly on top of it.
        var back = t.GetComponent<Image>();
        if (back != null)
        {
            back.sprite = UiSprite("UI_Toggle_Check");
            back.type = Image.Type.Simple;
            back.preserveAspect = true;
            back.color = new Color(1f, 1f, 1f, 0.5f);
            EditorUtility.SetDirty(back);
        }
        if (t.graphic != null)
        {
            Stretch(t.graphic.transform, 0, 0, 0, 0);
            if (t.graphic is Image ci)
            {
                ci.sprite = UiSprite("UI_Toggle_Check");
                ci.type = Image.Type.Simple;
                ci.preserveAspect = true;
                ci.color = Color.white;
            }
        }
        SelectTint(t);
        EditorUtility.SetDirty(t);
    }

    /// <summary>Sliders/toggles: glow pink-gold while selected so keyboard/gamepad users can see where they are.</summary>
    private static void SelectTint(Selectable s)
    {
        s.transition = Selectable.Transition.ColorTint;
        ColorBlock c = s.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(1f, 0.82f, 0.9f);
        c.selectedColor = new Color(1f, 0.7f, 0.82f);
        c.pressedColor = new Color(0.85f, 0.65f, 0.75f);
        c.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        c.colorMultiplier = 1f;
        c.fadeDuration = 0.08f;
        s.colors = c;
    }

    // ------------------------------------------------------------------ Controls

    private static void ThemeControls(Transform panel)
    {
        if (panel == null)
            return;
        Overlay(panel.GetComponent<Image>());
        RectTransform card = Child(panel, "Card", true);
        Rect(card, Center, Center, Center, new Vector2(0, -4), new Vector2(444, 248));
        Panel(Img(card), "UI_Panel_Velvet", Color.white);

        TitleRibbon(card, Find(panel, "Title"), "Controls", 160);

        Transform list = Find(panel, "List");
        if (list != null)
        {
            list.SetParent(card, false);
            Rect(list, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(list, 22, 34, -22, -22);
            Text(list, _body, _body.material, 8, Cream, TextAlignmentOptions.TopLeft);
        }
        Transform back = Find(panel, "BackButton");
        if (back != null)
        {
            back.SetParent(card, false);
            Rect(back, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 11), new Vector2(86, 18));
        }
    }

    // ================================================================== Scenes

    private static void ThemeScene(string path)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        bool changed = false;
        foreach (GameObject go in scene.GetRootGameObjects())
            changed |= SwapFonts(go);

        string sceneName = Path.GetFileNameWithoutExtension(path);
        if (sceneName == "Title")
        {
            ThemeTitle(scene);
            changed = true;
        }
        else if (sceneName == "TrainMap" || sceneName == "EndOfDemo")
        {
            ThemeSimpleScreen(scene);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static void ThemeTitle(Scene scene)
    {
        Canvas canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)).FirstOrDefault();
        if (canvas == null)
            return;
        Transform c = canvas.transform;
        Camera cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.23f, 0.09f, 0.19f);
        }

        // Backdrop: the town, softly tinted so the menu reads on top.
        Sprite hub = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Background/Hub.png").OfType<Sprite>()
            .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
        RectTransform backdrop = Child(c, "Backdrop", false);
        backdrop.SetSiblingIndex(0);
        Rect(backdrop, Center, Center, Center, new Vector2(0, 85), new Vector2(600, 608));
        var bi = Img(backdrop);
        bi.sprite = hub;
        bi.preserveAspect = true;
        bi.raycastTarget = false;
        bi.color = Color.white;

        RectTransform tint = Child(c, "Tint", false);
        tint.SetSiblingIndex(1);
        Stretch(tint, 0, 0, 0, 0);
        var ti = Img(tint);
        ti.sprite = null;
        ti.color = new Color(0.23f, 0.09f, 0.19f, 0.35f);
        ti.raycastTarget = false;

        // Pip, idling on the left, with two balloons.
        Sprite[] pipFrames = Enumerable.Range(0, 17)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Pip Animation/Idle/Pip Idle_{i:0000}.png"))
            .Where(s => s != null).ToArray();
        RectTransform pip = Child(c, "Pip", false);
        pip.SetSiblingIndex(2);
        Rect(pip, Center, Center, new Vector2(0.5f, 0), new Vector2(-150, -132), new Vector2(130, 130));
        var pi = Img(pip);
        pi.sprite = pipFrames.Length > 0 ? pipFrames[0] : null;
        pi.preserveAspect = true;
        pi.raycastTarget = false;
        Flipbook(pip.gameObject, pipFrames, 12f, 0f);

        Balloon(c, "TitleBalloon_Pink", "Assets/Art/Deceorations/Balloons/01_Star_Pink.png", new Vector2(-205, 40), 3);
        Balloon(c, "TitleBalloon_Blue", "Assets/Art/Deceorations/Balloons/07_Starburst_Blue.png", new Vector2(-92, 70), 4);

        // Logo.
        Transform logo = c.Find("Logo");
        if (logo != null)
        {
            Rect(logo, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(62, -10), new Vector2(300, 80));
            var t = Text(logo, _bold, _boldOutline, 30, Color.white, TextAlignmentOptions.Center);
            t.text = "The Clown\nWho Cried";
            t.lineSpacing = -18;
            t.enableVertexGradient = true;
            t.colorGradient = new VertexGradient(Cream, Cream, Gold, Gold);
            t.enableAutoSizing = false;
        }
        Transform chapter = c.Find("CHAPTER 1 DEMO");
        if (chapter != null)
        {
            RectTransform ribbon = Child(c, "ChapterRibbon", false);
            ribbon.SetSiblingIndex(chapter.GetSiblingIndex());
            Rect(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(62, -90), new Vector2(150, 22));
            Panel(Img(ribbon), "UI_Ribbon", Color.white).raycastTarget = false;
            chapter.SetParent(ribbon, false);
            Stretch(chapter, 18, 3, -18, -1);
            Text(chapter, _bold, _boldOutline, 8, Cream, TextAlignmentOptions.Center);
        }

        // Menu card behind the buttons.
        Transform buttons = c.Find("Buttons") ?? c.Find("MenuCard/Buttons");
        if (buttons != null)
        {
            RectTransform card = Child(c, "MenuCard", false);
            card.SetSiblingIndex(buttons.parent == c ? buttons.GetSiblingIndex() : card.GetSiblingIndex());
            Rect(card, Center, Center, Center, new Vector2(62, -72), new Vector2(156, 116));
            Panel(Img(card), "UI_Panel_Velvet", Color.white);
            buttons.SetParent(card, false);
            Stretch(buttons, 13, 12, -13, -12);
            ButtonColumn(buttons, 130, 18, 6);
        }

        Transform confirm = c.Find("ConfirmNewGamePanel");
        if (confirm != null)
        {
            confirm.SetAsLastSibling();
            Rect(confirm, Center, Center, Center, new Vector2(0, -10), new Vector2(240, 104));
            Panel(Get<Image>(confirm.gameObject), "UI_Panel_Velvet", Color.white);
            Transform q = confirm.Find("Question");
            if (q != null)
            {
                Stretch(q, 16, 38, -16, -10); // The space ABOVE the Yes/No buttons.
                Text(q, _body, _body.material, 10, Cream, TextAlignmentOptions.Center);
            }
            Transform yes = confirm.Find("YesButton");
            if (yes != null)
                Rect(yes, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-46, 12), new Vector2(80, 18));
            Transform no = confirm.Find("NoButton");
            if (no != null)
                Rect(no, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(46, 12), new Vector2(80, 18));
        }

        foreach (Button b in c.GetComponentsInChildren<Button>(true))
            StyleButtonLook(b);
    }

    /// <summary>TrainMap / EndOfDemo: themed fonts, buttons and a velvet backdrop.</summary>
    private static void ThemeSimpleScreen(Scene scene)
    {
        Camera cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.23f, 0.09f, 0.19f);
        }
        foreach (Canvas canvas in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)))
        {
            if (!canvas.isRootCanvas)
                continue;
            foreach (TMP_Text t in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.GetComponentInParent<Button>(true) != null)
                    continue;
                string n = t.gameObject.name;
                bool heading = n == "Title" || n == "ToBeContinued";
                if (heading)
                {
                    t.font = _bold;
                    t.fontSharedMaterial = _boldOutline;
                    t.color = Cream;
                    t.enableVertexGradient = true;
                    t.colorGradient = new VertexGradient(Cream, Cream, Gold, Gold);
                }
                else
                {
                    t.font = _body;
                    t.fontSharedMaterial = _body.material;
                    t.color = Soft;
                }
                EditorUtility.SetDirty(t);
            }
            foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
            {
                var rt = (RectTransform)b.transform;
                if (rt.sizeDelta.y < 18 && rt.anchorMin == rt.anchorMax)
                    rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 110), 18);
                StyleButtonLook(b);
            }
        }
    }

    private static void Balloon(Transform parent, string name, string spritePath, Vector2 pos, float bob)
    {
        Sprite s = FirstSprite(spritePath);
        if (s == null)
            return;
        RectTransform rt = Child(parent, name, false);
        Rect(rt, Center, Center, new Vector2(0.5f, 0.5f), pos, new Vector2(42, 42));
        var img = Img(rt);
        img.sprite = s;
        img.preserveAspect = true;
        img.raycastTarget = false;
        Flipbook(rt.gameObject, new[] { s }, 1f, bob);
    }

    private static void Flipbook(GameObject go, Sprite[] frames, float fps, float bob)
    {
        var fb = Get<UiFlipbook>(go);
        var so = new SerializedObject(fb);
        SerializedProperty arr = so.FindProperty("frames");
        if (arr != null)
        {
            arr.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        }
        SetFloat(so, "framesPerSecond", fps);
        SetFloat(so, "bob", bob);
        SetFloat(so, "bobSeconds", 2.5f + bob * 0.2f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ================================================================== Shared pieces

    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

    /// <summary>Plum ribbon on the top edge of a panel, holding its title text.</summary>
    private static void TitleRibbon(Transform panel, Transform title, string text, float width)
    {
        RectTransform ribbon = Child(panel, "TitleRibbon", false);
        Rect(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(width, 28));
        Panel(Img(ribbon), "UI_Ribbon", Color.white).raycastTarget = false;
        if (title == null)
            return;
        title.SetParent(ribbon, false);
        Stretch(title, 22, 4, -22, -1);
        var t = Text(title, _bold, _boldOutline, 11, Cream, TextAlignmentOptions.Center);
        if (text != null)
            t.text = text;
    }

    /// <summary>A vertical column of fixed-size buttons.</summary>
    private static void ButtonColumn(Transform buttons, float w, float h, float spacing)
    {
        var vlg = Get<VerticalLayoutGroup>(buttons.gameObject);
        vlg.spacing = spacing;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = vlg.childForceExpandHeight = false;
        vlg.padding = new RectOffset(0, 0, 0, 0);
        foreach (Transform child in buttons)
        {
            if (child.GetComponent<Button>() == null)
                continue;
            var le = Get<LayoutElement>(child.gameObject);
            le.preferredWidth = w;
            le.preferredHeight = h;
            le.minHeight = h;
        }
    }

    /// <summary>Plum pill button: sprite swap for selected/pressed, cream outlined label.</summary>
    private static void StyleButtonLook(Button b)
    {
        var img = b.GetComponent<Image>();
        if (img != null)
        {
            Panel(img, "UI_Button", Color.white);
            b.targetGraphic = img;
        }
        b.transition = Selectable.Transition.SpriteSwap;
        SpriteState st = b.spriteState;
        st.highlightedSprite = UiSprite("UI_Button_Selected");
        st.selectedSprite = UiSprite("UI_Button_Selected");
        st.pressedSprite = UiSprite("UI_Button_Pressed");
        st.disabledSprite = null;
        b.spriteState = st;

        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            Stretch(label.transform, 6, 2, -6, 0);
            Text(label.transform, _bold, _boldOutline, 9, Cream, TextAlignmentOptions.Center);
            label.enableAutoSizing = true;
            label.fontSizeMin = 6;
            label.fontSizeMax = 9;
        }
        Get<ThemedButton>(b.gameObject);
        EditorUtility.SetDirty(b);
    }

    private static void Overlay(Image img)
    {
        if (img == null)
            return;
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.color = Dim;
        EditorUtility.SetDirty(img);
    }

    private static Image Panel(Image img, string sprite, Color color)
    {
        if (img == null)
            return null;
        img.sprite = UiSprite(sprite);
        img.type = Image.Type.Sliced;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = color;
        EditorUtility.SetDirty(img);
        return img;
    }

    private static TMP_Text Text(Transform t, TMP_FontAsset font, Material mat, float size, Color color, TextAlignmentOptions align)
    {
        var text = t.GetComponent<TMP_Text>();
        if (text == null)
            return null;
        text.font = font;
        text.fontSharedMaterial = mat != null ? mat : font.material;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.color = color;
        text.alignment = align;
        text.enableVertexGradient = false;
        text.raycastTarget = false;
        EditorUtility.SetDirty(text);
        return text;
    }

    // ------------------------------------------------------------------ Small helpers

    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

    private static Sprite UiSprite(string name)
    {
        if (SpriteCache.TryGetValue(name, out Sprite s) && s != null)
            return s;
        s = AssetDatabase.LoadAssetAtPath<Sprite>(ThemeFolder + name + ".png");
        if (s == null)
            Debug.LogWarning("UiThemeTool: missing sprite " + ThemeFolder + name + ".png");
        SpriteCache[name] = s;
        return s;
    }

    private static Sprite FirstSprite(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();

    /// <summary>Finds a direct child, or a grandchild one level down (after a previous run moved it).</summary>
    private static Transform Find(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null)
            return t;
        foreach (Transform child in parent)
        {
            Transform deep = child.Find(name);
            if (deep != null)
                return deep;
            foreach (Transform grand in child)
            {
                Transform deeper = grand.Find(name);
                if (deeper != null)
                    return deeper;
            }
        }
        return null;
    }

    private static RectTransform Child(Transform parent, string name, bool first)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            t = go.transform;
        }
        if (first)
            t.SetAsFirstSibling();
        return (RectTransform)t;
    }

    private static T Get<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static Image Img(RectTransform rt)
    {
        var img = Get<Image>(rt.gameObject);
        img.raycastTarget = false;
        return img;
    }

    private static void Rect(Transform t, Vector2 amin, Vector2 amax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)t;
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static void TopLeft(Transform t, Vector2 pos, Vector2 size) =>
        Rect(t, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), pos, size);

    /// <summary>Fill the parent, inset by the given edges (left, bottom, right, top; right/top negative = inset).</summary>
    private static void Stretch(Transform t, float left, float bottom, float right, float top)
    {
        var rt = (RectTransform)t;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(right, top);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static void SetColor(SerializedObject so, string field, Color c)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
            p.colorValue = c;
    }

    private static void SetFloat(SerializedObject so, string field, float v)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
            p.floatValue = v;
    }

    private static void SetBool(SerializedObject so, string field, bool v)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
            p.boolValue = v;
    }

    private static void SetRef(SerializedObject so, string field, Object v)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
            p.objectReferenceValue = v;
    }
}
