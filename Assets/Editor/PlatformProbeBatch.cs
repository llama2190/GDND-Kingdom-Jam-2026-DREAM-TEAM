using UnityEditor;
using UnityEditor.SceneManagement;

public static class PlatformProbeBatch
{
    const string Key = "Probe.Pending";
    public static void Batch()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/" + (System.Environment.GetEnvironmentVariable("BOND_PROBE_SCENE") ?? "Game") + ".unity");
        EditorApplication.update += Wait;
    }
    [InitializeOnLoadMethod] static void Resume() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Wait; }
    static int idle;
    static void Wait()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idle = 0; return; }
        if (++idle < 200) return;
        EditorApplication.update -= Wait;
        SessionState.SetBool(Key, false);
        EditorApplication.LockReloadAssemblies();
        EditorApplication.EnterPlaymode();
    }
}
