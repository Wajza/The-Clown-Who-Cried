using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small helper for the themed (sprite-swap) buttons: fades the button and its label while it can't
/// be pressed (e.g. Continue on the title screen when there is no save), and nudges the label down
/// a little while it is pressed, so the button feels pushed in.
/// </summary>
[RequireComponent(typeof(Button))]
public class ThemedButton : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.45f;

    private Button _button;
    private TMP_Text _label;
    private CanvasRenderer[] _renderers;
    private bool _lastInteractable = true;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _label = GetComponentInChildren<TMP_Text>(true);
        _renderers = GetComponentsInChildren<CanvasRenderer>(true);
        Apply(true);
    }

    private void OnEnable() => Apply(true);

    private void LateUpdate() => Apply(false);

    private void Apply(bool force)
    {
        if (_button == null)
            return;
        bool interactable = _button.IsInteractable();
        if (!force && interactable == _lastInteractable)
            return;
        _lastInteractable = interactable;

        float alpha = interactable ? 1f : disabledAlpha;
        if (_renderers != null)
            foreach (CanvasRenderer r in _renderers)
                if (r != null)
                    r.SetAlpha(alpha);
        if (_label != null)
            _label.alpha = 1f; // The CanvasRenderer alpha above already fades it.
    }
}
