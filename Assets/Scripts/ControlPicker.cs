using UnityEngine;
using UnityEngine.InputSystem;

// "Nasıl oynayacaksınız?" ekranı: PLAY'e basınca bir kez sorulur (klavye / tek kol paylaşımlı / iki kol).
// Seçim PadInput.Current'a yazılır ve hatırlanır; duraklatma menüsünden de değiştirilebilir.
// Yukarı/aşağı ile seç, Enter / Space / A ile onayla; fareyle de tıklanır.
public class ControlPicker : MonoBehaviour
{
    static readonly string[] Titles = { "KEYBOARD", "ONE GAMEPAD (SHARED)", "TWO GAMEPADS" };
    static readonly string[] Red = {
        "<color=#ff7a6e>RED</color>  A / D move   W jump   SPACE magnet",
        "<color=#ff7a6e>RED</color>  LEFT STICK move   LB jump   LT magnet",
        "<color=#ff7a6e>RED</color>  PAD 1:  STICK move   A jump   X / RT magnet" };
    static readonly string[] Blue = {
        "<color=#6eb4ff>BLUE</color>  LEFT / RIGHT move   UP jump   RIGHT SHIFT magnet",
        "<color=#6eb4ff>BLUE</color>  RIGHT STICK move   RB jump   RT magnet",
        "<color=#6eb4ff>BLUE</color>  PAD 2:  STICK move   A jump   X / RT magnet" };

    public static string RedHint(PadInput.Mode m) => Red[(int)m];
    public static string BlueHint(PadInput.Mode m) => Blue[(int)m];
    public static string Title(PadInput.Mode m) => Titles[(int)m];

    System.Action done;
    int sel;
    float t;
    GUIStyle title, item, itemSel, small;

    public static bool Open => FindFirstObjectByType<ControlPicker>() != null;

    public static void Show(System.Action onDone)
    {
        if (Open) return;
        var p = new GameObject("ControlPicker").AddComponent<ControlPicker>();
        p.done = onDone;
        // takılı kol sayısına göre akla yatkın seçenek önde gelsin
        int pads = Gamepad.all.Count;
        p.sel = pads >= 2 ? 2 : pads == 1 ? 1 : 0;
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        if (t < 0.25f) return; // menüyü açan tuş basışı seçimi de onaylamasın
        var kb = Keyboard.current;
        if (PadInput.UpDown || (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame))) sel = (sel + 2) % 3;
        if (PadInput.DownDown || (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame))) sel = (sel + 1) % 3;
        bool ok = PadInput.SubmitDown || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
        if (ok) Confirm(sel);
    }

    void Confirm(int i)
    {
        PadInput.Set((PadInput.Mode)i);
        var d = done; done = null;
        Destroy(gameObject);
        d?.Invoke();
    }

    void OnGUI()
    {
        PixelUI.Begin();
        PixelUI.Dim(0.82f);
        PixelUI.Frame(new Rect(300, 100, 1320, 860));
        PixelUI.Text(new Rect(300, 146, 1320, 70), "HOW WILL YOU PLAY?", 8f, PixelUI.Gold);
        int pads = Gamepad.all.Count;
        PixelUI.Text(new Rect(300, 236, 1320, 28), "Gamepads connected: " + pads + (pads == 0 ? "   (press a button on the pad if it is plugged in)" : ""), 2.4f, PixelUI.Muted);
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(520, 300 + i * 104, 880, 80);
            bool missing = (i == 1 && pads < 1) || (i == 2 && pads < 2);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { if (sel == i && t > 0.25f) Confirm(i); else sel = i; }
            PixelUI.StoneButton(r, Titles[i], i == sel, 4.5f);
            if (missing && i == sel) PixelUI.Text(new Rect(300, 624, 1320, 28), "<color=#ffb060>Not enough gamepads connected for this option; the keyboard still works.</color>", 2.2f, PixelUI.Cream);
        }
        PixelUI.Text(new Rect(300, 686, 1320, 30), Red[sel], 2.4f, PixelUI.Cream);
        PixelUI.Text(new Rect(300, 730, 1320, 30), Blue[sel], 2.4f, PixelUI.Cream);
        PixelUI.Text(new Rect(300, 880, 1320, 26), "UP / DOWN: select     ENTER or A: confirm     (can be changed later in the ESC menu)", 2.1f, PixelUI.Muted);
        PixelUI.End();
    }
}
