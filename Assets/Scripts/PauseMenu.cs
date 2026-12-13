using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Duraklatma menüsü ve kontrol ipuçları. Sahneye eklemek gerekmez: oyun açılınca kendini kurar.
//  - ESC: duraklat / devam
//  - Menüde: yukarı/aşağı (W/S ya da oklar) ile seç, Enter/Space ile onayla; fare ile de tıklanır
//  - Devam, bölümü yeniden başlat, müzik aç/kapa, bütün sesler aç/kapa, ana menü
//  - Oyuncuların olduğu bölüm açılınca ekranın altında kısa süre kontroller görünür
public class PauseMenu : MonoBehaviour
{
    static PauseMenu inst;
    public static bool Paused => inst != null && inst.paused;

    bool paused;
    int sel;
    float prevScale = 1f;
    bool musicOff, soundOff;
    float musicLevel = 1f, sfxLevel = 1f;   // 0..1, %25 adımlarla
    readonly System.Collections.Generic.Dictionary<AudioSource, float> musicBase = new System.Collections.Generic.Dictionary<AudioSource, float>();
    readonly System.Collections.Generic.Dictionary<AudioSource, float> musicSet = new System.Collections.Generic.Dictionary<AudioSource, float>();
    float hintUntil, hintStart;
    bool hintScene;
    AudioSource[] loops = new AudioSource[0];
    float nextScan;
    GUIStyle title, item, itemSel, small, hint;
    Texture2D white;

    static readonly string[] Items = { "RESUME", "RESTART LEVEL", "MUSIC", "SOUND FX", "CONTROLS", "VIBRATION", "MAIN MENU" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("PauseMenu");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<PauseMenu>();
        inst.Init();
    }

    void Awake()
    {
        // Sahnede elle eklenmiş eski (boş) kopya varsa çalışmasın; asıl menü Boot ile kurulur
        if (inst != null && inst != this) enabled = false;
    }

    void Init()
    {
        musicLevel = Mathf.Clamp01(PlayerPrefs.GetFloat("bond.musicLevel", PlayerPrefs.GetInt("bond.musicOff", 0) == 1 ? 0f : 1f));
        sfxLevel = Mathf.Clamp01(PlayerPrefs.GetFloat("bond.sfxLevel", PlayerPrefs.GetInt("bond.soundOff", 0) == 1 ? 0f : 1f));
        musicOff = musicLevel <= 0.01f; soundOff = sfxLevel <= 0.01f;
        Sfx.Level = sfxLevel;
        AudioListener.volume = 1f;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnDestroy()
    {
        if (inst == this) { SceneManager.sceneLoaded -= OnLoaded; inst = null; }
    }

    void OnLoaded(Scene s, LoadSceneMode m)
    {
        nextScan = 0f;
        // Kontrol ipucu: oyuncuların olduğu ilk bölümlerde (sinematik hariç) birkaç saniye görünür
        hintScene = s.name == "Game" || s.name == "Level1"; // Tutorial sahnesinde yönergeleri TutorialGuide gösterir
        hintStart = Time.unscaledTime;
        hintUntil = hintScene ? Time.unscaledTime + 14f : 0f;
    }

    void Update()
    {
        if (inst != this) return;
        var kb = Keyboard.current;

        // Müzik = döngüde çalan kaynaklar. Sahne değiştikçe yeniden taranır.
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 1f;
            loops = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        foreach (var a in loops) if (a != null && a.loop && a.mute != musicOff && !Sfx.Owns(a) && !IsTyping(a)) a.mute = musicOff;

        if ((kb != null && kb.escapeKey.wasPressedThisFrame) || PadInput.PauseDown) { if (paused) Resume(); else if (!ScreenFader.Busy) Pause(); return; }
        if (!paused) return;

        if (PadInput.UpDown || (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame))) sel = (sel + Items.Length - 1) % Items.Length;
        if (PadInput.DownDown || (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame))) sel = (sel + 1) % Items.Length;
        bool padOk = false; foreach (var g in Gamepad.all) if (g.buttonSouth.wasPressedThisFrame) padOk = true;
        if (padOk || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))) Choose(sel);
        if (sel == 2 || sel == 3)
        {
            int d = 0;
            if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) d = -1;
            if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) d = 1;
            foreach (var g in Gamepad.all) { if (g.dpad.left.wasPressedThisFrame) d = -1; if (g.dpad.right.wasPressedThisFrame) d = 1; }
            if (d != 0) SetLevel(sel == 2, Mathf.Clamp01((sel == 2 ? musicLevel : sfxLevel) + d * 0.25f));
        }
        if (kb != null && kb.rKey.wasPressedThisFrame) Choose(1);
        if (kb != null && kb.mKey.wasPressedThisFrame) Choose(2);
    }

    // Yazı akarken çalan diyalog sesi döngüdür ama müzik değildir: SOUND FX seviyesini izler
    static bool IsTyping(AudioSource a)
    {
        var ci = a.GetComponent<CinematicIntro>();
        return ci != null && ci.typingAudio != null && a.clip == ci.typingAudio;
    }

    void SetLevel(bool music, float v)
    {
        v = Mathf.Round(v * 4f) / 4f;
        if (music) { musicLevel = v; musicOff = v <= 0.01f; PlayerPrefs.SetFloat("bond.musicLevel", v); }
        else { sfxLevel = v; soundOff = v <= 0.01f; Sfx.Level = v; PlayerPrefs.SetFloat("bond.sfxLevel", v); }
    }

    // Müzik seviyesi: döngüde çalan (Sfx'e ait olmayan) kaynakların sesini çarpar. Kaynağın sahibi sesi
    // her değiştirdiğinde (geçiş, kısma) yeni değer taban sayılır ve seviye onun üstüne uygulanır.
    void LateUpdate()
    {
        if (inst != this) return;
        foreach (var a in loops)
        {
            if (a == null || !a.loop || Sfx.Owns(a)) continue;
            float level = IsTyping(a) ? sfxLevel : musicLevel;
            if (!musicSet.TryGetValue(a, out float set) || !Mathf.Approximately(a.volume, set)) musicBase[a] = a.volume;
            float v = musicBase[a] * level;
            a.volume = v; musicSet[a] = v;
        }
    }

    void Pause()
    {
        paused = true;
        sel = 0;
        prevScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
    }

    void Resume()
    {
        paused = false;
        Time.timeScale = prevScale;
    }

    void Choose(int i)
    {
        switch (i)
        {
            case 0: Resume(); break;
            case 1:
                paused = false; Time.timeScale = 1f;
                Reload(SceneManager.GetActiveScene());
                break;
            case 2:
                SetLevel(true, musicLevel <= 0.01f ? 1f : musicLevel - 0.25f); // 100 -> 75 -> 50 -> 25 -> 0 -> 100
                break;
            case 3:
                SetLevel(false, sfxLevel <= 0.01f ? 1f : sfxLevel - 0.25f);
                break;
            case 4:
                PadInput.Set((PadInput.Mode)(((int)PadInput.Current + 1) % 3)); // klavye -> tek kol -> iki kol
                break;
            case 5:
                PadInput.SetRumbleOn(!PadInput.RumbleOn);
                break;
            case 6:
                paused = false; Time.timeScale = 1f;
                SceneManager.LoadScene(0);
                break;
        }
    }

    static void Reload(Scene scene)
    {
        if (scene.buildIndex >= 0) { SceneManager.LoadScene(scene.buildIndex); return; }
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.name);
#endif
    }

    // ---------------------------------------------------------------- çizim
    void Styles()
    {
        if (title != null) return;
        white = Texture2D.whiteTexture;
        title = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = Color.white;
        item = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        item.normal.textColor = new Color(0.78f, 0.8f, 0.86f);
        item.hover.textColor = Color.white;
        itemSel = new GUIStyle(item);
        itemSel.normal.textColor = new Color(1f, 0.85f, 0.3f);
        itemSel.hover.textColor = new Color(1f, 0.85f, 0.3f);
        small = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, richText = true };
        small.normal.textColor = new Color(0.85f, 0.87f, 0.92f);
        hint = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
        hint.normal.textColor = Color.white;
    }

    void Box(Rect r, Color c)
    {
        var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
    }

    const string RedKeys = "<color=#ff7a6e>RED</color>  A / D move   W jump   SPACE magnet";
    const string BlueKeys = "<color=#6eb4ff>BLUE</color>  LEFT / RIGHT move   UP jump   RIGHT SHIFT magnet";

    void OnGUI()
    {
        if (inst != this) return;
        bool showHint = !paused && hintScene && Time.unscaledTime < hintUntil && !ScreenFader.Busy;
        if (!paused && !showHint) return;
        PixelUI.Begin();

        if (showHint)
        {
            float a = Mathf.Clamp01((Time.unscaledTime - hintStart - 1.2f) / 0.6f) * Mathf.Clamp01((hintUntil - Time.unscaledTime) / 1.0f);
            GUI.color = new Color(1f, 1f, 1f, a);
            PixelUI.Frame(new Rect(330, 868, 1260, 176));
            PixelUI.Text(new Rect(330, 900, 1260, 30), ControlPicker.RedHint(PadInput.Current), 3f, PixelUI.Cream);
            PixelUI.Text(new Rect(330, 942, 1260, 30), ControlPicker.BlueHint(PadInput.Current), 3f, PixelUI.Cream);
            PixelUI.Text(new Rect(330, 986, 1260, 26), "Hold your magnet near your partner or metal.   ESC: menu", 2.4f, PixelUI.Muted);
            GUI.color = Color.white;
        }

        if (paused)
        {
            PixelUI.Dim(0.72f);
            PixelUI.Frame(new Rect(460, 96, 1000, 890));
            PixelUI.Text(new Rect(460, 140, 1000, 70), "PAUSED", 9f, PixelUI.Gold);
            for (int i = 0; i < Items.Length; i++)
            {
                string label = Items[i];
                if (i == 2) label += musicOff ? ": OFF" : ":  < " + Mathf.RoundToInt(musicLevel * 100f) + "% >";
                if (i == 3) label += soundOff ? ": OFF" : ":  < " + Mathf.RoundToInt(sfxLevel * 100f) + "% >";
                if (i == 4) label += ": " + ControlPicker.Title(PadInput.Current);
                if (i == 5) label += PadInput.RumbleOn ? ": ON" : ": OFF";
                var r = new Rect(590, 244 + i * 74, 740, 58);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sel = i; Choose(i); }
                PixelUI.StoneButton(r, label, i == sel, 3.4f);
            }
            PixelUI.Text(new Rect(460, 782, 1000, 26), ControlPicker.RedHint(PadInput.Current), 2.2f, PixelUI.Cream);
            PixelUI.Text(new Rect(460, 818, 1000, 26), ControlPicker.BlueHint(PadInput.Current), 2.2f, PixelUI.Cream);
            PixelUI.Text(new Rect(460, 854, 1000, 26), "<color=#ffd65a>Charge pack:</color>  RED S   BLUE DOWN   gamepad Y", 2.2f, PixelUI.Cream);
            PixelUI.Text(new Rect(460, 910, 1000, 24), "W/S: select   A/D: volume   ENTER: confirm   ESC: resume   R: restart   M: music", 1.9f, PixelUI.Muted);
        }
        PixelUI.End();
    }
}
