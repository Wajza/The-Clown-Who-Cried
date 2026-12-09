using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Unity allows only one EventSystem (the thing that lets keyboard, gamepad and mouse press UI
/// buttons). Mine lives in the GameSystems prefab and survives every scene. If a scene has its own
/// EventSystem too (e.g. one made automatically when someone added a Canvas), this switches the
/// scene's copy off while playing, so there are never two. Scene files are not changed.
///
/// It also stops the arrow keys moving between menu buttons (W/A/S/D, d-pad, stick and the
/// mouse still work in menus; in gameplay the mouse does nothing).
///
/// Setup: on the EventSystem object in the GameSystems prefab.
/// </summary>
[RequireComponent(typeof(EventSystem))]
public class SingleEventSystem : MonoBehaviour
{
    private void Awake() => RemoveArrows();

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        DisableOthers();
    }

    private void RemoveArrows()
    {
        var module = GetComponent<InputSystemUIInputModule>();
        InputAction move = module != null && module.move != null ? module.move.action : null;
        if (move == null)
            return;
        for (int i = 0; i < move.bindings.Count; i++)
            if (move.bindings[i].path.Contains("Arrow"))
                move.ApplyBindingOverride(i, new InputBinding { overridePath = "" }); // "" = binding off.
    }

    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => DisableOthers();

    private void DisableOthers()
    {
        EventSystem mine = GetComponent<EventSystem>();
        foreach (EventSystem other in FindObjectsByType<EventSystem>())
        {
            if (other == mine)
                continue;
            other.gameObject.SetActive(false);
        }
        EventSystem.current = mine;
    }
}
