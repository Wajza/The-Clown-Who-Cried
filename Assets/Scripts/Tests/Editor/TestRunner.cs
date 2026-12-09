using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// EDITOR-ONLY. Runs the automatic tests WITHOUT changing anything in the project: it just opens a
/// test scene (Assets/Scenes/Tests) and presses Play. The test driver in the scene does the rest and
/// writes its results to Logs/&lt;Name&gt;Results.txt (failures also show as errors in the Console).
///
/// Menu: Tools > Clown Who Cried > Tests > (test name), and Check Missing Scripts.
/// Command line: -executeMethod TestRunner.RunFromCommandLine -testScene CombatTest
///   (Unity closes itself with exit code 0 = all passed, 1 = something failed).
/// </summary>
public static class TestRunner
{
    private const string TestsFolder = "Assets/Scenes/Tests";
    private const string Menu = "Tools/Clown Who Cried/Tests/";

    [MenuItem(Menu + "Core")] private static void Core() => Run("CoreTest_A");
    [MenuItem(Menu + "Dialogue")] private static void Dialogue() => Run("DialogueTest");
    [MenuItem(Menu + "Tasks")] private static void Tasks() => Run("TaskTest");
    [MenuItem(Menu + "UI")] private static void UI() => Run("UITest");
    [MenuItem(Menu + "Levels")] private static void Levels() => Run("LevelTest");
    [MenuItem(Menu + "Combat")] private static void Combat() => Run("CombatTest");
    [MenuItem(Menu + "Prologue")] private static void Prologue() => Run("PrologueTest");
    [MenuItem(Menu + "Wonderwick")] private static void Wonderwick() => Run("WonderwickTest");
    [MenuItem(Menu + "Cutscenes")] private static void Cutscenes() => Run("CutsceneTest");
    [MenuItem(Menu + "Audio")] private static void Audio() => Run("AudioTest");

    /// <summary>Opens Assets/Scenes/Tests/&lt;scene&gt;.unity and presses Play.</summary>
    public static void Run(string scene)
    {
        string path = $"{TestsFolder}/{scene}.unity";
        if (!File.Exists(path))
        {
            Debug.LogError($"TestRunner: no test scene at {path}.");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        EditorSceneManager.OpenScene(path);
        EnableTestScenes();
        EditorApplication.EnterPlaymode();
    }

    // ------------------------------------------------------------------ Test scenes in Build Settings

    // The test scenes stay switched OFF in Build Settings so they never end up in the real build.
    // But SceneLoader can only load scenes that are switched on, and several tests change scene.
    // So while a test plays, every scene in Assets/Scenes/Tests is switched on; the original list
    // is put back the moment Play mode ends (or the editor quits), so nothing changes on disk.
    private const string SavedScenesKey = "ClownTests.OriginalBuildScenes";

    [InitializeOnLoadMethod]
    private static void HookRestore()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                RestoreBuildScenes();
        };
        EditorApplication.quitting += RestoreBuildScenes;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            RestoreBuildScenes(); // Editor crashed mid-test last time? Put the list back.
    }

    private static void EnableTestScenes()
    {
        EditorBuildSettingsScene[] original = EditorBuildSettings.scenes;
        if (string.IsNullOrEmpty(SessionState.GetString(SavedScenesKey, "")))
            SessionState.SetString(SavedScenesKey, string.Join("|",
                original.Select(s => (s.enabled ? "1" : "0") + s.path)));

        var scenes = original.Select(s => new EditorBuildSettingsScene(s.path, s.enabled || s.path.StartsWith(TestsFolder + "/"))).ToList();
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { TestsFolder }))
        {
            string scenePath = AssetDatabase.GUIDToAssetPath(guid);
            if (!scenes.Any(s => s.path == scenePath))
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void RestoreBuildScenes()
    {
        string saved = SessionState.GetString(SavedScenesKey, "");
        if (string.IsNullOrEmpty(saved))
            return;
        SessionState.EraseString(SavedScenesKey);
        EditorBuildSettings.scenes = saved.Split('|')
            .Where(e => e.Length > 1)
            .Select(e => new EditorBuildSettingsScene(e.Substring(1), e[0] == '1'))
            .ToArray();
        AssetDatabase.SaveAssets();
    }

    /// <summary>Command line: -testScene &lt;name&gt; picks the scene (default CoreTest_A).</summary>
    public static void RunFromCommandLine()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-testScene");
        string scene = i >= 0 && i + 1 < args.Length ? args[i + 1] : "CoreTest_A";
        if (CheckMissingScripts() > 0)
        {
            EditorApplication.Exit(1); // Don't bother testing broken scenes.
            return;
        }
        Run(scene);
    }

    // ------------------------------------------------------------------ Missing scripts

    [MenuItem("Tools/Clown Who Cried/Check Missing Scripts")]
    private static void CheckMissingScriptsMenu()
    {
        int missing = CheckMissingScripts();
        if (missing == 0)
            EditorUtility.DisplayDialog("Missing scripts", "No missing scripts in the prefabs or scenes.", "OK");
    }

    /// <summary>
    /// Counts components whose script is missing, in every prefab and scene under Assets.
    /// Each one found is reported as an error in the Console. Returns the total.
    /// </summary>
    public static int CheckMissingScripts()
    {
        int total = 0;
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                total += Count(path, prefab.GetComponentsInChildren<Transform>(true));
        }

        string[] openScenes = Enumerable.Range(0, EditorSceneManager.sceneCount)
            .Select(i => EditorSceneManager.GetSceneAt(i).path).Where(p => !string.IsNullOrEmpty(p)).ToArray();
        foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                total += Count(path, root.GetComponentsInChildren<Transform>(true));
        }
        if (openScenes.Length > 0)
            EditorSceneManager.OpenScene(openScenes[0], OpenSceneMode.Single);
        return total;
    }

    private static int Count(string assetPath, Transform[] objects)
    {
        int total = 0;
        foreach (Transform t in objects)
        {
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            if (missing > 0)
                Debug.LogError($"[MissingScripts] {assetPath}: '{t.name}' has {missing} missing script(s).");
            total += missing;
        }
        return total;
    }
}
