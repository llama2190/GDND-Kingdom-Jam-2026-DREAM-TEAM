using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Şarj pili: kırılan kutudan düşer, üstünden geçen oyuncu toplar (ChargeStock'ta saklanır, bölümler arası taşınır).
// Oyuncu pili kendi tuşuyla kullanınca ekstra şarjlı olur (MagnetCharge): Kırmızı S, Mavi aşağı ok, kolda Y / üçgen.
// İkisi de şarjlıyken süper çarpışma açılır (boss dövüşü). Şarj istasyonlarının yerini alır.
public class ChargePack : MonoBehaviour
{
    static readonly string[] Art = {
        "...kkkk...",
        "..kwwwwk..",
        ".kkkkkkkk.",
        ".kggggggk.",
        ".kgggyggk.",
        ".kggyyggk.",
        ".kgyyyygk.",
        ".kggyyggk.",
        ".kggygggk.",
        ".kggggggk.",
        ".kkkkkkkk." };
    static Sprite sprite;
    static Texture2D icon;

    public static Texture2D Icon { get { Sprite(); return icon; } }

    public static Sprite Sprite()
    {
        if (sprite != null) return sprite;
        int h = Art.Length, w = Art[0].Length;
        icon = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = Art[h - 1 - y][x];
                icon.SetPixel(x, y, c == 'k' ? new Color32(30, 26, 36, 255) : c == 'w' ? new Color32(230, 230, 220, 255) :
                    c == 'g' ? new Color32(70, 190, 110, 255) : c == 'y' ? new Color32(255, 230, 70, 255) : new Color32(0, 0, 0, 0));
            }
        icon.Apply();
        sprite = UnityEngine.Sprite.Create(icon, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
        return sprite;
    }

    public static void Spawn(Vector3 pos, float groundY, SpriteRenderer reference)
    {
        var g = new GameObject("ChargePack");
        g.transform.position = pos;
        g.transform.localScale = Vector3.one * 1.4f;
        var r = g.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(r);
        r.sprite = Sprite();
        if (reference != null) { r.sortingLayerID = reference.sortingLayerID; r.sortingOrder = reference.sortingOrder + 2; }
        var p = g.AddComponent<ChargePack>();
        p.groundY = groundY;
        p.vel = new Vector2(Random.Range(-1.5f, 1.5f), 6f);
        p.sr = r;
    }

    float groundY, age, sparkAt;
    Vector2 vel;
    bool landed;
    SpriteRenderer sr;

    void Update()
    {
        age += Time.deltaTime;
        var pos = transform.position;
        if (!landed)
        {
            vel.y -= 20f * Time.deltaTime;
            pos += (Vector3)(vel * Time.deltaTime);
            if (vel.y < 0f && pos.y <= groundY) { pos.y = groundY; landed = true; }
            transform.position = pos;
        }
        else transform.position = new Vector3(pos.x, groundY + Mathf.Round((Mathf.Sin(age * 4f) * 0.5f + 0.5f) * 2f) / 16f, pos.z); // 2 piksel süzülme

        if (Time.time >= sparkAt && sr != null)
        {
            sparkAt = Time.time + 0.5f;
            PixelArt.Sparks(sr.bounds.center, sr, new Color32(255, 240, 120, 255), 1, 1.2f, 0.8f, 0.4f);
        }

        if (age < 0.35f) return; // kutuyu kıran hemen kapmasın, önce görünsün
        for (int i = 0; i < 2; i++)
        {
            var p = Player.FindInScene(i == 0);
            if (p == null) continue;
            var col = p.GetComponent<Collider2D>();
            var b = col != null ? col.bounds : new Bounds(p.transform.position, Vector3.one * 2f);
            b.Expand(0.5f);
            if (!b.Contains(new Vector3(sr.bounds.center.x, sr.bounds.center.y, b.center.z))) continue;
            ChargeStock.Add(p.isPlayerOne);
            Sfx.PlayRandom("joy_pop_", 6, 0.6f);
            PixelArt.Sparks(sr.bounds.center, sr, MagnetCharge.ColorOf(p.isPlayerOne), 10, 4f);
            Destroy(gameObject);
            return;
        }
    }
}

// Oyuncuların topladığı piller. Bölümler arası taşınır; ana menüye dönünce sıfırlanır.
// Bölüm yeniden başlarsa (ölüm) bölüme girişteki sayıya döner. Boss bölümüne her oyuncu en az bir pille girer.
public static class ChargeStock
{
    public const float ChargeSeconds = 12f;
    // true: sahnelerdeki şarj istasyonları (MagnetCharger) kapatılır, yerlerini piller alır
    public static bool ReplaceStations = true;

    static readonly int[] count = new int[2], atEntry = new int[2];
    static string lastScene;
    static GameObject host;

    public static int Count(bool p1) => count[p1 ? 0 : 1];
    public const float ToastSeconds = 7f;
    public static float ToastUntil { get; private set; }
    public static bool ToastP1 { get; private set; }
    public static void Add(bool p1) { count[p1 ? 0 : 1]++; ToastP1 = p1; ToastUntil = Time.unscaledTime + ToastSeconds; Ensure(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        count[0] = count[1] = atEntry[0] = atEntry[1] = 0; lastScene = null; host = null; ToastUntil = 0f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (m != LoadSceneMode.Single) return;
        if (s.buildIndex == 0) { count[0] = count[1] = 0; }
        else if (s.name == lastScene) { count[0] = atEntry[0]; count[1] = atEntry[1]; } // yeniden başlama
        if (s.name.Contains("BOSS")) for (int i = 0; i < 2; i++) count[i] = Mathf.Max(count[i], 1);
        if (s.name != lastScene) { atEntry[0] = count[0]; atEntry[1] = count[1]; lastScene = s.name; }
        if (count[0] + count[1] > 0) Ensure();
    }

    static void Ensure()
    {
        if (host != null || !Application.isPlaying) return;
        host = new GameObject("ChargeStock");
        Object.DontDestroyOnLoad(host);
        host.AddComponent<ChargeStockRunner>();
    }

    internal static void TryUse(bool p1)
    {
        int i = p1 ? 0 : 1;
        if (count[i] <= 0 || Time.timeScale == 0f) return;
        var p = Player.FindInScene(p1);
        if (p == null || !MagnetEnergy.CanUse(p1) || MagnetCharge.IsCharged(p1)) return;
        count[i]--;
        MagnetCharge.For(p).Grant(ChargeSeconds);
        Sfx.Play(p1 ? "pull_on_vuuup" : "push_on_fuus", 0.7f, 1.3f);
    }
}

public class ChargeStockRunner : MonoBehaviour
{
    void Update()
    {
        var kb = Keyboard.current;
        bool red = kb != null && kb.sKey.wasPressedThisFrame, blue = kb != null && kb.downArrowKey.wasPressedThisFrame;
        var pads = Gamepad.all;
        if (PadInput.Current == PadInput.Mode.TwoPads)
        {
            if (pads.Count >= 1 && pads[0].buttonNorth.wasPressedThisFrame) red = true;
            if (pads.Count >= 2 && pads[1].buttonNorth.wasPressedThisFrame) blue = true;
        }
        else if (PadInput.Current == PadInput.Mode.OnePad && pads.Count >= 1)
        {
            // paylaşılan kol: Kırmızı yön tuşu yukarı, Mavi Y / üçgen
            if (pads[0].dpad.up.wasPressedThisFrame) red = true;
            if (pads[0].buttonNorth.wasPressedThisFrame) blue = true;
        }
        if (red) ChargeStock.TryUse(true);
        if (blue) ChargeStock.TryUse(false);
    }

    // Güç barlarının altında: pil simgesi, adet ve kullanma tuşu. Pil toplanınca ne işe yaradığını anlatan kısa bildirim.
    void OnGUI()
    {
        int r = ChargeStock.Count(true), b = ChargeStock.Count(false);
        bool toast = Time.unscaledTime < ChargeStock.ToastUntil;
        if ((r == 0 && b == 0 && !toast) || ScreenFader.Busy || PixelUI.ModalOpen) return;
        PixelUI.Begin();
        bool pad = PadInput.Current != PadInput.Mode.Keyboard;
        string redKey = pad ? (PadInput.Current == PadInput.Mode.OnePad ? "D-PAD UP" : "Y") : "S";
        string blueKey = pad ? "Y" : "DOWN";
        if (r > 0)
        {
            GUI.DrawTexture(new Rect(40, 96, 40, 44), ChargePack.Icon, ScaleMode.ScaleToFit);
            PixelUI.Text(new Rect(90, 96, 400, 44), "<color=#ff6a5a>x" + r + "</color>  [" + redKey + "]", 3f, PixelUI.Cream, -1);
        }
        if (b > 0)
        {
            GUI.DrawTexture(new Rect(1840, 96, 40, 44), ChargePack.Icon, ScaleMode.ScaleToFit);
            PixelUI.Text(new Rect(1430, 96, 400, 44), "[" + blueKey + "]  <color=#6eb4ff>x" + b + "</color>", 3f, PixelUI.Cream, 1);
        }
        if (toast)
        {
            float left = ChargeStock.ToastUntil - Time.unscaledTime;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / 0.6f) * Mathf.Clamp01((ChargeStock.ToastSeconds - left) / 0.3f));
            PixelUI.Frame(new Rect(400, 170, 1120, 220));
            GUI.DrawTexture(new Rect(450, 220, 100, 110), ChargePack.Icon, ScaleMode.ScaleToFit);
            string who = ChargeStock.ToastP1 ? "<color=#ff6a5a>RED</color>" : "<color=#6eb4ff>BLUE</color>";
            PixelUI.Text(new Rect(580, 206, 900, 40), who + " found a CHARGE PACK!", 4f, PixelUI.Gold, -1);
            PixelUI.Text(new Rect(580, 260, 900, 28), "Press [" + (ChargeStock.ToastP1 ? redKey : blueKey) + "] to supercharge your magnet for 12 seconds.", 2.3f, PixelUI.Cream, -1);
            PixelUI.Text(new Rect(580, 296, 900, 28), "Both charged: SUPER CLASH from any distance.", 2.3f, PixelUI.Cream, -1);
            PixelUI.Text(new Rect(580, 332, 900, 28), "A super clash hits the boss twice. Save it!", 2.3f, PixelUI.Muted, -1);
        }
        PixelUI.End();
    }
}
