using UnityEditor;

/// <summary>
/// EDITOR-ONLY. Applies the UI theme once, automatically, the first time Unity loads it
/// (detected by the Sniglet SDF font asset not existing yet). After that, use
/// Tools > Clown Who Cried > Apply UI Theme to apply it again.
/// </summary>
[InitializeOnLoad]
public static class UiThemeAutoApply
{
    private const string FontAsset = "Assets/Art/UI/Fonts/Sniglet-Regular SDF.asset";
    private const string SessionKey = "UiThemeAutoApply.Tried";

    static UiThemeAutoApply()
    {
        if (SessionState.GetBool(SessionKey, false))
            return;
        EditorApplication.delayCall += TryApply;
    }

    private static void TryApply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryApply; // Try again when Unity is idle.
            return;
        }
        SessionState.SetBool(SessionKey, true);
        if (AssetDatabase.LoadMainAssetAtPath(FontAsset) != null)
            return; // Already applied once.
        UiThemeTool.Apply();
    }
}
