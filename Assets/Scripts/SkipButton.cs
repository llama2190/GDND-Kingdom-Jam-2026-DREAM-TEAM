using UnityEngine;
using UnityEngine.SceneManagement;

// Test kolaylığı: bölüm sahnelerinde Shift+T ile açılıp kapanan düğme, doğrudan boss dövüşüne atlar.
public class SkipButton : MonoBehaviour
{
    const string Target = "Level6BOSS";
    static SkipButton inst;
    bool show, open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("Skip Button");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<SkipButton>();
        inst.Check(SceneManager.GetActiveScene());
        SceneManager.sceneLoaded += inst.OnLoaded;
    }

    void OnDestroy() { SceneManager.sceneLoaded -= OnLoaded; }
    void OnLoaded(Scene s, LoadSceneMode m) { Check(s); }

    void Check(Scene s)
    {
        string n = s.name;
        bool level = n == "Tutorial" || n == "Game" || n == "PlatformLevel1" || n.StartsWith("Level");
        show = level && n != Target && Application.CanStreamedLevelBeLoaded(Target);
        open = false;
    }

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (show && kb != null && kb.tKey.wasPressedThisFrame && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) open = !open;
    }

    void OnGUI()
    {
        if (!show || !open || PixelUI.ModalOpen || ScreenFader.Busy) return;
        PixelUI.Begin();
        var r = new Rect(1920 - 330, 1080 - 70, 314, 54);
        bool click = GUI.Button(r, GUIContent.none, GUIStyle.none);
        PixelUI.StoneButton(r, "SKIP TO BOSS", r.Contains(Event.current.mousePosition), 2.2f);
        PixelUI.End();
        if (click)
        {
            show = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(Target);
        }
    }
}
