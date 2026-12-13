using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Oyunun sonu: son bölüm bitince (sıradaki sahne yoksa) kısa bir kapanış ekranı gösterir, sonra ana menüye döner.
public class EndScreen : MonoBehaviour
{
    float t;
    GUIStyle big, small;

    public static void Show()
    {
        if (FindFirstObjectByType<EndScreen>() != null) return;
        new GameObject("EndScreen").AddComponent<EndScreen>();
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        var kb = Keyboard.current;
        bool key = kb != null && t > 2f && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
        if (t > 2f && PadInput.AnyDown) key = true;
        if (key || t > 25f) { Time.timeScale = 1f; SceneManager.LoadScene(0); }
    }

    void OnGUI()
    {
        float a = Mathf.Clamp01(t / 1.2f);
        PixelUI.Begin();
        PixelUI.ModalFrame = Time.frameCount;
        GUI.color = new Color(1f, 1f, 1f, a);
        PixelUI.Fill(new Rect(-4000, -4000, 9920, 9080), Color.black);
        PixelUI.Frame(new Rect(380, 230, 1160, 600));
        PixelUI.Text(new Rect(380, 300, 1160, 110), "THE BOND", 15f, PixelUI.Gold);
        PixelUI.Text(new Rect(380, 470, 1160, 34), "<color=#ff7a6e>Red</color> and <color=#6eb4ff>Blue</color> saved Kanzi, together.", 3.6f, PixelUI.Cream);
        PixelUI.Text(new Rect(380, 548, 1160, 34), "Thanks for playing!", 3.6f, PixelUI.Cream);
        if (t > 2f) PixelUI.StoneButton(new Rect(660, 680, 600, 76), "ENTER: MAIN MENU", Mathf.Repeat(t, 1.2f) < 0.8f, 4f);
        PixelUI.End();
    }
}
