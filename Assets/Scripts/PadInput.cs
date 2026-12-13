using UnityEngine;
using UnityEngine.InputSystem;

// Oyun kolu (gamepad) desteği. Nasıl oynanacağını oyuncu seçer (ControlPicker; PLAY'e basınca sorulur, ESC menüsünden değişir).
// Klavye her seçimde çalışmaya devam eder.
//  İki kol (TwoPads): 1. kol Kırmızı, 2. kol Mavi.
//      Hareket: sol çubuk ya da yön tuşları   Zıplama: A (alt tuş)   Mıknatıs: X, B, RB ya da RT (basılı tut)
//  Tek kol (OnePad): iki oyuncu aynı kolu paylaşır:
//      Kırmızı: sol çubuk / yön tuşları, zıplama LB, mıknatıs LT
//      Mavi:    sağ çubuk, zıplama RB (ya da A), mıknatıs RT
//  Menü: Start = duraklat, yön tuşları = seçim, A = onay
public static class PadInput
{
    // Unity'nin kendi "Rendering Debugger" penceresi kolda iki çubuğa birden basınca (L3 + R3) açılıyor;
    // tek kolla oynarken iki çubuk da kullanıldığı için oyunun ortasında çıkıyordu. Oyunda kapalı.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void NoRenderDebugUI()
    {
        var dm = UnityEngine.Rendering.DebugManager.instance;
        dm.enableRuntimeUI = false;
        dm.displayRuntimeUI = false;
    }

    const float Dead = 0.35f;

    public enum Mode { Keyboard, OnePad, TwoPads }
    // Oyuncu seçtiyse o; seçmediyse (ör. bir bölüm editörden doğrudan açıldıysa) takılı kol sayısına göre kendiliğinden
    public static Mode Current => Chosen ? chosen : (Gamepad.all.Count >= 2 ? Mode.TwoPads : Gamepad.all.Count == 1 ? Mode.OnePad : Mode.Keyboard);
    static Mode chosen;
    // Bu oturumda oyuncuya soruldu mu
    public static bool Chosen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Load()
    {
        chosen = Mode.Keyboard;
        Chosen = false;
        RumbleOn = PlayerPrefs.GetInt("bond.rumble", 1) == 1;
        sent.Clear(); zeroAgain.Clear();
        for (int i = 0; i < 2; i++) { pulseUntil[i] = 0f; humUntil[i] = 0f; }
    }

    public static void Set(Mode m)
    {
        chosen = m; Chosen = true;
        PlayerPrefs.SetInt("bond.controls", (int)m);
    }

    static Gamepad Own(bool p1)
    {
        if (Current != Mode.TwoPads) return null;
        var all = Gamepad.all;
        if (all.Count >= 2) return p1 ? all[0] : all[1];
        return p1 && all.Count == 1 ? all[0] : null;
    }

    static Gamepad Shared => Current == Mode.OnePad && Gamepad.all.Count >= 1 ? Gamepad.all[0] : null;

    public static float MoveX(bool p1)
    {
        float x = 0f;
        var g = Own(p1);
        if (g != null)
        {
            x = g.leftStick.x.ReadValue();
            if (g.dpad.left.isPressed) x = -1f;
            if (g.dpad.right.isPressed) x = 1f;
        }
        else
        {
            var s = Shared;
            if (s == null) return 0f;
            if (p1)
            {
                x = s.leftStick.x.ReadValue();
                if (s.dpad.left.isPressed) x = -1f;
                if (s.dpad.right.isPressed) x = 1f;
            }
            else x = s.rightStick.x.ReadValue();
        }
        return Mathf.Abs(x) < Dead ? 0f : Mathf.Sign(x);
    }

    public static bool JumpDown(bool p1)
    {
        var g = Own(p1);
        if (g != null) return g.buttonSouth.wasPressedThisFrame;
        var s = Shared;
        if (s == null) return false;
        return p1 ? s.leftShoulder.wasPressedThisFrame
                  : s.rightShoulder.wasPressedThisFrame || s.buttonSouth.wasPressedThisFrame;
    }

    // Mıknatıs tuşu basılı mı
    public static bool Power(bool p1)
    {
        var g = Own(p1);
        if (g != null) return g.buttonWest.isPressed || g.buttonEast.isPressed || g.rightShoulder.isPressed || g.rightTrigger.isPressed;
        var s = Shared;
        if (s == null) return false;
        return p1 ? s.leftTrigger.isPressed : s.rightTrigger.isPressed;
    }

    // Mıknatıs tuşuna bu karede mi basıldı
    public static bool PowerDown(bool p1)
    {
        var g = Own(p1);
        if (g != null) return g.buttonWest.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame;
        var s = Shared;
        if (s == null) return false;
        return p1 ? s.leftTrigger.wasPressedThisFrame : s.rightTrigger.wasPressedThisFrame;
    }

    // Klavye tuşuyla tanımlı güç tuşları için: Space = Kırmızı, Sağ Shift = Mavi
    public static bool Power(Key key) => key == Key.Space ? Power(true) : key == Key.RightShift && Power(false);
    public static bool PowerDown(Key key) => key == Key.Space ? PowerDown(true) : key == Key.RightShift && PowerDown(false);

    // ---- menü ----
    public static bool PauseDown { get { foreach (var g in Gamepad.all) if (g.startButton.wasPressedThisFrame) return true; return false; } }
    public static bool SubmitDown { get { foreach (var g in Gamepad.all) if (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame) return true; return false; } }
    public static bool UpDown { get { foreach (var g in Gamepad.all) if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) return true; return false; } }
    public static bool DownDown { get { foreach (var g in Gamepad.all) if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) return true; return false; } }
    public static bool AnyDown
    {
        get
        {
            foreach (var g in Gamepad.all)
                if (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                    g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame) return true;
            return false;
        }
    }

    // ---- titreşim ----
    // Kısa darbe (Rumble) ve her kare yenilenen sürekli titreşim (Hum). low = ağır motor, high = ince motor (0..1).
    // Tek kol paylaşılıyorsa iki oyuncunun titreşimi aynı kolda birleşir. Klavye seçiliyken titreşim olmaz.
    // Şiddetleri tek yerden kısmak için RumbleScale.
    public static float RumbleScale = 1f;
    // ESC menüsünden kapatılabilir; hatırlanır
    public static bool RumbleOn { get; private set; } = true;
    public static void SetRumbleOn(bool on) { RumbleOn = on; PlayerPrefs.SetInt("bond.rumble", on ? 1 : 0); if (!on) ClearRumble(); }
    // Kola en son yazılan değerler: komut yalnızca değer değişince gönderilir (her karede yazmak bazı kollarda
    // "dur" komutunun kaybolmasına ve kolun susmamasına yol açıyordu)
    static readonly System.Collections.Generic.Dictionary<int, Vector2> sent = new System.Collections.Generic.Dictionary<int, Vector2>();
    static readonly System.Collections.Generic.Dictionary<int, float> zeroAgain = new System.Collections.Generic.Dictionary<int, float>();
    static readonly float[] pulseUntil = new float[2], pulseLow = new float[2], pulseHigh = new float[2];
    static readonly float[] humLow = new float[2], humHigh = new float[2], humUntil = new float[2];

    public static void Rumble(bool p1, float low, float high, float seconds)
    {
        int i = p1 ? 0 : 1;
        float now = Time.unscaledTime;
        if (now < pulseUntil[i] && low + high < pulseLow[i] + pulseHigh[i]) return; // süren daha güçlü darbeyi ezme
        pulseLow[i] = low; pulseHigh[i] = high; pulseUntil[i] = now + seconds;
        PadRumble.Ensure();
    }

    public static void RumbleBoth(float low, float high, float seconds) { Rumble(true, low, high, seconds); Rumble(false, low, high, seconds); }

    // Her kare çağrılır; çağrılmayınca 0.1 sn içinde söner
    public static void Hum(bool p1, float low, float high)
    {
        int i = p1 ? 0 : 1;
        humLow[i] = low; humHigh[i] = high; humUntil[i] = Time.unscaledTime + 0.1f;
        PadRumble.Ensure();
    }

    static void Level(int i, out float low, out float high)
    {
        float now = Time.unscaledTime;
        low = 0f; high = 0f;
        if (now < pulseUntil[i]) { low = pulseLow[i]; high = pulseHigh[i]; }
        if (now < humUntil[i]) { low = Mathf.Max(low, humLow[i]); high = Mathf.Max(high, humHigh[i]); }
    }

    // PadRumble her kare çağırır: istenen şiddeti kollara yazar
    internal static void Apply(bool silence)
    {
        var all = Gamepad.all;
        for (int g = 0; g < all.Count; g++)
        {
            float low = 0f, high = 0f;
            if (!silence && RumbleOn && Current != Mode.Keyboard)
            {
                if (Current == Mode.OnePad)
                {
                    if (g == 0) { Level(0, out float l1, out float h1); Level(1, out float l2, out float h2); low = Mathf.Max(l1, l2); high = Mathf.Max(h1, h2); }
                }
                else if (g < 2 && (all.Count >= 2 || g == 0)) Level(g, out low, out high);
            }
            // kaba basamaklara yuvarla: küçük oynamalar için tekrar tekrar komut gitmesin
            low = Mathf.Round(Mathf.Clamp01(low * RumbleScale) * 10f) / 10f;
            high = Mathf.Round(Mathf.Clamp01(high * RumbleScale) * 10f) / 10f;
            int id = all[g].deviceId;
            var want = new Vector2(low, high);
            float now = Time.unscaledTime;
            bool had = sent.TryGetValue(id, out var last);
            if (!had || last != want)
            {
                sent[id] = want;
                if (want == Vector2.zero) { all[g].ResetHaptics(); zeroAgain[id] = now + 0.3f; } // durdur; az sonra bir kez daha (ilk komut kaybolduysa)
                else { all[g].SetMotorSpeeds(low, high); zeroAgain.Remove(id); }
            }
            else if (want == Vector2.zero && zeroAgain.TryGetValue(id, out float again) && now >= again)
            {
                all[g].ResetHaptics();
                zeroAgain.Remove(id);
            }
        }
    }

    internal static void ClearRumble()
    {
        for (int i = 0; i < 2; i++) { pulseUntil[i] = 0f; humUntil[i] = 0f; }
        sent.Clear(); zeroAgain.Clear();
        foreach (var g in Gamepad.all) g.ResetHaptics();
    }
}

// Titreşimi kollara uygulayan gizli obje (sahneler arası yaşar). Duraklatınca ve çıkarken motorlar durur.
public class PadRumble : MonoBehaviour
{
    static PadRumble inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    public static void Ensure()
    {
        if (inst != null || !Application.isPlaying) return;
        var go = new GameObject("PadRumble");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<PadRumble>();
    }

    void Update() { PadInput.Apply(Time.timeScale == 0f); }
    void OnDisable() { PadInput.ClearRumble(); }
    void OnApplicationQuit() { PadInput.ClearRumble(); }
}
