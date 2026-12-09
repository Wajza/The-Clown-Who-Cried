using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Controls screen (Pause > Controls, or Settings > Controls on the title screen).
///
/// The button lists are read from the REAL input assets every time the screen opens, so they
/// always match the game: change a binding in PlayerControls.inputactions and this screen
/// updates by itself. Keyboard + mouse go in one column, gamepad in the other.
///
/// Setup: on the Controls panel inside the MenuCanvas of the GameSystems prefab.
/// MenuController shows and hides it; the Back button calls MenuController.Back().
/// </summary>
public class ControlsScreen : MonoBehaviour
{
    [SerializeField, Tooltip("Pip's actions (Assets/Scripts/Player/PlayerControls).")]
    private InputActionAsset playerControls;
    [SerializeField, Tooltip("Menu/dialogue actions (Assets/Settings/SystemControls).")]
    private InputActionAsset systemControls;
    [SerializeField] private TMP_Text listText;
    [SerializeField] private Button backButton;

    /// <summary>Gets keyboard/gamepad focus when the screen opens.</summary>
    public GameObject FirstSelectable => backButton != null ? backButton.gameObject : null;

    /// <summary>The text shown (used by tests).</summary>
    public string Text => listText != null ? listText.text : "";

    // Which actions to show, in order, with a friendly name. (map, action, label)
    private static readonly (string map, string action, string label)[] Rows =
    {
        ("Player", "Move", "Move / aim"),
        ("Player", "Jump", "Jump (hold = higher)"),
        ("Player", "Dash", "Dash"),
        ("Player", "Swing", "Mallet swing"),
        ("Player", "Throw", "Throw Star Coin"),
        ("Player", "BlueSight", "Blue Sight"),
        ("Player", "TearBurst", "Tear Burst (gauge full)"),
        ("Systems", "Interact", "Talk / use / door"),
        ("Systems", "Advance", "Next line (talking)"),
        ("Systems", "Journal", "Journal"),
        ("Systems", "PageLeft", "Journal page left"),
        ("Systems", "PageRight", "Journal page right"),
        ("Systems", "Pause", "Pause"),
        ("Systems", "Back", "Back (menus)"),
    };

    // Theme colours for the table (cream text on the velvet card).
    private const string Gold = "#F7C97E";
    private const string Soft = "#E9C9D8";

    private const string TipsPage =
        "<color=" + Gold + ">MOVING AROUND</color>\n" +
        "Hold Jump to jump higher. Tap it for a little hop.\n" +
        "To leave a room or area, walk off its left or right edge. Hub doors: Talk / use.\n" +
        "Checkpoints save your progress. Falling or getting hurt sends you back to the last one.\n" +
        "\n" +
        "<color=" + Gold + ">FIGHTING</color>\n" +
        "Hold Up + Swing to hit above you. In the air, hold Down + Swing to pogo bounce.\n" +
        "Hold Up + Throw to throw a Star Coin upward.\n" +
        "Getting hurt fills the Tear Gauge. When it's full, let it out with Tear Burst!\n" +
        "\n" +
        "<color=" + Gold + ">EARNING ABILITIES</color>\n" +
        "Dash: Officer Honk.   Star Coins: Balloon Betty.   Mallet: Old Tumbles.\n" +
        "Tear Burst: Dr. Mellow.   Blue Sight (see hidden things): Madame Mirabel.\n" +
        "\n" +
        "<color=" + Gold + ">MENUS</color>\n" +
        "The Journal shows your tasks. A \"!\" over a door means its task isn't finished yet.\n" +
        "Menus also work with the mouse.";

    /// <summary>True while the tips page is shown instead of the controls list.</summary>
    public bool ShowingTips { get; private set; }

    /// <summary>The Tips button (made from a copy of the Back button the first time the screen opens).</summary>
    public Button TipsButton => _tipsButton;

    private Button _tipsButton;
    private TMP_Text _title;
    private float _listFontSize;
    private Vector2 _centerPos, _backPairPos, _tipsPairPos; // Back alone (tips page) / Tips + Back (list).

    private void OnEnable()
    {
        EnsureTipsButton();
        ShowingTips = false; // Always open on the controls list.
        Refresh();
    }

    /// <summary>The Tips button: opens the tips page (its only button is Back, which returns here).</summary>
    public void ToggleTips()
    {
        ShowingTips = !ShowingTips;
        Refresh();
        Select(ShowingTips ? backButton : _tipsButton);
    }

    /// <summary>MenuController asks this first when Back is pressed: on the tips page, Back returns to the list.</summary>
    public bool HandleBack()
    {
        if (!ShowingTips)
            return false;
        ShowingTips = false;
        Refresh();
        Select(_tipsButton);
        return true;
    }

    private static void Select(Button button)
    {
        if (button != null && UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    private void EnsureTipsButton()
    {
        if (_tipsButton != null || backButton == null)
            return;

        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            if (t.name == "Title")
                _title = t;

        // A copy of the Back button, side by side with it.
        _tipsButton = Instantiate(backButton, backButton.transform.parent);
        _tipsButton.name = "TipsButton";
        _tipsButton.onClick = new Button.ButtonClickedEvent(); // Drop the copied "Back" click.
        _tipsButton.onClick.AddListener(ToggleTips);
        TMP_Text label = _tipsButton.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = "Tips";
        _tipsButton.transform.SetSiblingIndex(backButton.transform.GetSiblingIndex());

        var back = (RectTransform)backButton.transform;
        float gap = back.rect.width / 2f + 5f;
        _centerPos = back.anchoredPosition;
        _tipsPairPos = new Vector2(_centerPos.x - gap, _centerPos.y);
        _backPairPos = new Vector2(_centerPos.x + gap, _centerPos.y);

        // Keep the text above the buttons (it shrinks to fit there on the tips page).
        if (listText != null)
        {
            _listFontSize = listText.fontSize;
            var list = (RectTransform)listText.transform;
            if (list.parent == back.parent && Mathf.Approximately(back.anchorMin.y, 0f) && Mathf.Approximately(list.anchorMin.y, 0f))
            {
                float buttonsTop = back.anchoredPosition.y + back.rect.height * (1f - back.pivot.y);
                list.offsetMin = new Vector2(list.offsetMin.x, Mathf.Max(list.offsetMin.y, buttonsTop + 6f));
            }
        }
    }

    /// <summary>Rebuilds the list from the input assets (or shows the tips page).</summary>
    public void Refresh()
    {
        if (listText == null)
            return;

        if (_title != null)
            _title.text = ShowingTips ? "Tips" : "Controls";

        // List: [Tips] [Back].  Tips page: just [Back] in the middle (it returns to the list).
        if (_tipsButton != null)
        {
            _tipsButton.gameObject.SetActive(!ShowingTips);
            ((RectTransform)_tipsButton.transform).anchoredPosition = _tipsPairPos;
            ((RectTransform)backButton.transform).anchoredPosition = ShowingTips ? _centerPos : _backPairPos;
        }

        if (_listFontSize > 0f)
        {
            listText.enableAutoSizing = ShowingTips;
            listText.fontSizeMax = _listFontSize;
            listText.fontSizeMin = Mathf.Min(5f, _listFontSize);
            listText.fontSize = _listFontSize;
        }
        if (ShowingTips)
        {
            listText.text = TipsPage;
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"<color={Gold}>ACTION<pos=40%>KEYBOARD<pos=70%>GAMEPAD</color>");
        foreach ((string map, string action, string label) in Rows)
        {
            InputAction a = Find(map, action);
            if (a == null)
                continue;
            sb.AppendLine($"{label}<pos=40%><color={Soft}>{Describe(a, gamepad: false)}</color><pos=70%><color={Soft}>{Describe(a, gamepad: true)}</color>");
        }
        listText.text = sb.ToString();
    }

    private InputAction Find(string map, string action)
    {
        InputActionAsset asset = map == "Player" ? playerControls : systemControls;
        return asset != null ? asset.FindAction($"{map}/{action}", throwIfNotFound: false) : null;
    }

    /// <summary>All of an action's buttons for one kind of device, e.g. "K / Right click".</summary>
    public static string Describe(InputAction action, bool gamepad)
    {
        var names = new List<string>();
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding binding = bindings[i];
            if (binding.isPartOfComposite)
                continue;

            if (binding.isComposite)
            {
                // e.g. WASD: collect the parts that follow the composite.
                var parts = new List<string>();
                for (int j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                    if (IsGamepad(bindings[j].effectivePath) == gamepad)
                        parts.Add(Name(bindings[j].effectivePath));
                if (parts.Count > 0)
                    names.Add(CompositeName(parts));
                continue;
            }

            if (IsGamepad(binding.effectivePath) == gamepad)
                names.Add(Name(binding.effectivePath));
        }
        return names.Count > 0 ? string.Join(" / ", names) : "-";
    }

    /// <summary>A short, readable name for a binding path, e.g. "&lt;Gamepad&gt;/buttonWest" -> "X".</summary>
    public static string Name(string path)
    {
        switch (path)
        {
            case "<Gamepad>/buttonSouth": return "A";
            case "<Gamepad>/buttonEast": return "B";
            case "<Gamepad>/buttonWest": return "X";
            case "<Gamepad>/buttonNorth": return "Y";
            case "<Gamepad>/leftShoulder": return "LB";
            case "<Gamepad>/rightShoulder": return "RB";
            case "<Gamepad>/leftTrigger": return "LT";
            case "<Gamepad>/rightTrigger": return "RT";
            case "<Gamepad>/leftStick": return "Left stick";
            case "<Gamepad>/start": return "Start";
            case "<Gamepad>/select": return "Select";
            case "<Mouse>/leftButton": return "Left click";
            case "<Mouse>/rightButton": return "Right click";
            case "<Keyboard>/upArrow": return "Up";
            case "<Keyboard>/downArrow": return "Down";
            case "<Keyboard>/leftArrow": return "Left";
            case "<Keyboard>/rightArrow": return "Right";
            case "<Keyboard>/leftShift": return "Shift";
        }
        if (path.StartsWith("<Gamepad>/dpad/"))
            return "D-pad " + path.Substring("<Gamepad>/dpad/".Length);
        if (path.StartsWith("<Gamepad>/leftStick/"))
            return "Stick " + path.Substring("<Gamepad>/leftStick/".Length);
        return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
    }

    private static bool IsGamepad(string path) => path != null && path.StartsWith("<Gamepad>");

    /// <summary>W,A,S,D -> "WASD"; Up,Left,Down,Right -> "Arrows"; anything else joined with "/".</summary>
    private static string CompositeName(List<string> parts)
    {
        if (parts.TrueForAll(p => p.Length == 1))
            return string.Concat(parts);
        if (parts.Contains("Up") && parts.Contains("Down") && parts.Contains("Left") && parts.Contains("Right"))
            return "Arrows";
        return string.Join("/", parts);
    }
}
