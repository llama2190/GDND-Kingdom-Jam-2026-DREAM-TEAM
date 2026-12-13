using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Boss dövüşünde "nasıl saldırılır" ipuçları.
// İpuçları baştan dayatılmaz; oyuncular çözemedikçe gelir:
//  - Bir fırsat kaçırıldıysa (topuz saplandı ama çekilmedi, lav topları geri itilmedi, golem sersemledi ama vurulmadı)
//    aynı fırsat bir sonraki gelişinde oyun kısa süre durur ve ne yapılacağı tek kartla gösterilir.
//  - Uzun süre hiç hasar verilemediyse yalnızca genel bir dürtme çıkar ("parlayan şeyler çekilir ya da itilir").
//  - Güçlü hamleler (Kırmızı'nın yapışması, kafa sıkıştırma, süper çarpışma) hiçbir kartta anlatılmaz: keşfedilecek sırlardır.
// Kart: basılacak tuş + küçük bir canlandırma. Bir tuşa basınca (ya da birkaç saniye sonra) oyun sürer.
// Fırsat değerlendirilince o ipucu susar; yine kaçırılırsa yeniden gelir. İki ipucu arasında en az bir süre beklenir.
public class BossHints : MonoBehaviour
{
    public enum Kind { Start, Mace, Ball, Dizzy }

    const float MinGap = 14f;        // iki ipucu arası en az süre (sn)
    const float FirstIdle = 28f;     // bu kadar süre hasar yoksa genel ipucu
    const float RepeatIdle = 45f;    // sonra bu aralıkla yinelenir

    static readonly int[] missed = new int[4];
    static float lastHint, lastProgress, lastDamage, nextIdle;
    static BossHints inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; ResetFight(); }

    // dövüş (yeniden) başlarken
    public static void ResetFight()
    {
        for (int i = 0; i < missed.Length; i++) missed[i] = 0;
        lastHint = -100f; lastProgress = Time.time; lastDamage = 0f; nextIdle = FirstIdle;
    }

    // fırsat başladı: daha önce kaçırıldıysa ipucu göster
    public static void Offer(Kind k, LavaBoss boss) { if (missed[(int)k] > 0) Show(k, boss); }
    public static void Missed(Kind k) { missed[(int)k]++; }
    public static void Solved(Kind k) { missed[(int)k] = 0; }

    // her kare: hasar ilerliyor mu? ilerlemiyorsa ara sıra genel ipucu
    public static void Tick(LavaBoss boss, float damage01)
    {
        if (damage01 > lastDamage + 0.001f) { lastDamage = damage01; lastProgress = Time.time; nextIdle = RepeatIdle; }
        if (Time.time - lastProgress < nextIdle) return;
        lastProgress = Time.time; nextIdle = RepeatIdle;
        Show(Kind.Start, boss);
    }

    readonly Queue<Kind> queue = new Queue<Kind>();
    LavaBoss boss;
    Sprite red, blue, golem, hammer;
    bool active; Kind cur; float since, oldScale = 1f;

    static void Show(Kind k, LavaBoss boss)
    {
        if (boss == null || Time.time - lastHint < MinGap) return;
        lastHint = Time.time;
        if (inst == null)
        {
            inst = new GameObject("BossHints").AddComponent<BossHints>();
            inst.boss = boss;
            var p1 = Player.FindInScene(true); var p2 = Player.FindInScene(false);
            inst.red = Face(p1); inst.blue = Face(p2);
            inst.golem = boss.frames != null && boss.frames.Length > 0 ? boss.frames[0] : null;
            inst.hammer = boss.hammerSprite;
        }
        if (!inst.queue.Contains(k)) inst.queue.Enqueue(k);
    }

    static Sprite Face(Player p)
    {
        if (p == null) return null;
        var an = p.GetComponent<PlayerCuteAnim>();
        return an && an.runFrames != null && an.runFrames.Length > 0 ? an.runFrames[0] : p.GetComponent<SpriteRenderer>().sprite;
    }

    void OnDestroy() { if (active) Time.timeScale = oldScale; if (inst == this) inst = null; }

    void Update()
    {
        if (!active)
        {
            if (queue.Count == 0 || Time.timeScale == 0f || ScreenFader.Busy) return; // duraklatma menüsü açıkken bekle
            cur = queue.Dequeue(); active = true; since = 0f;
            oldScale = Time.timeScale; Time.timeScale = 0f;
            return;
        }
        since += Time.unscaledDeltaTime;
        bool press = PadInput.AnyDown || (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);
        if ((since > 0.7f && press) || since > 8f) { active = false; Time.timeScale = oldScale; }
    }

    static string PowerKey(bool p1)
    {
        switch (PadInput.Current)
        {
            case PadInput.Mode.OnePad: return p1 ? "LT" : "RT";
            case PadInput.Mode.TwoPads: return "X";
            default: return p1 ? "SPACE" : "R SHIFT";
        }
    }

    // ------------------------------------------------------------------ çizim (1920x1080 tasarım alanı)
    float a;
    void Box(float x, float y, float w, float h, Color c) { GUI.color = new Color(1f, 1f, 1f, a); PixelUI.Fill(new Rect(x, y, w, h), c); }
    void Txt(float x, float y, float w, float h, string s, float px, Color c, int anchor = 0) { GUI.color = new Color(1f, 1f, 1f, a); PixelUI.Text(new Rect(x, y, w, h), s, px, c, anchor); }

    void Spr(float x, float y, float size, Sprite s, bool flip = false, float alpha = 1f)
    {
        if (s == null) return;
        var tex = s.texture; var tr = s.textureRect;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        if (flip) { uv.x += uv.width; uv.width = -uv.width; }
        float asp = tr.width / tr.height;
        float w = asp >= 1f ? size : size * asp, h = asp >= 1f ? size / asp : size;
        GUI.color = new Color(1f, 1f, 1f, a * alpha);
        GUI.DrawTextureWithTexCoords(new Rect(x + (size - w) * 0.5f, y + (size - h), w, h), tex, uv);
    }

    float Key(float x, float y, string label, bool pressed, Color tint)
    {
        float w = Mathf.Max(60f, PixelUI.Width(label, 4f) + 30f), h = 54f, d = pressed ? 6f : 0f;
        Box(x - 4, y - 4 + d, w + 8, h + 16 - d, PixelUI.Ink);
        Box(x, y + d + 8, w, h, Color.Lerp(tint, PixelUI.Ink, 0.45f));
        if (!pressed) Box(x, y, w, h, Color.Lerp(tint, PixelUI.Ink, 0.45f));
        Box(x, y + d, w, h - 5, pressed ? Color.Lerp(PixelUI.Cream, tint, 0.45f) : PixelUI.Cream);
        GUI.color = new Color(1f, 1f, 1f, a);
        PixelUI.Text(new Rect(x, y + d - 3, w, h), label, 4f, PixelUI.Ink, 0, false);
        return w;
    }

    void Stars(float cx, float cy, float t)
    {
        for (int i = 0; i < 4; i++)
        {
            float ang = t * 3.2f + i * Mathf.PI * 0.5f;
            float x = cx + Mathf.Cos(ang) * 60f, y = cy + Mathf.Sin(ang) * 14f;
            Color c = i % 2 == 0 ? PixelUI.Gold : Color.white;
            Box(x - 9, y - 3, 18, 6, c); Box(x - 3, y - 9, 6, 18, c);
        }
    }

    void OnGUI()
    {
        if (!active || Event.current.type != EventType.Repaint) return;
        a = Mathf.Clamp01(since / 0.2f);
        float t = since;
        PixelUI.Begin();
        GUI.color = new Color(1f, 1f, 1f, a);
        PixelUI.Dim(0.5f);
        float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(since / 0.25f), 3f);
        float W = 1040f, H = cur == Kind.Start ? 290f : 400f;
        float X = 960f - W * 0.5f, Y = 540f - H * 0.5f - (1f - pop) * 40f;
        GUI.color = new Color(1f, 1f, 1f, a);
        PixelUI.Frame(new Rect(X, Y, W, H), 5f, 0.95f);
        float u = (t % 2.4f) / 2.4f;
        bool hold = u > 0.25f && u < 0.85f;

        switch (cur)
        {
            case Kind.Mace:
            {
                Txt(X, Y + 40, W, 40, "BLOCK THE MACE!", 6f, PixelUI.Gold);
                float kw = Key(X + 90, Y + 150, PowerKey(false), hold, PixelUI.Blue);
                Txt(X + 90 + kw + 16, Y + 150, 300, 54, "HOLD", 4f, PixelUI.Cream, -1);
                Spr(X + 430, Y + 130, 130, blue);
                float pull = hold ? Mathf.Sin((u - 0.25f) / 0.6f * Mathf.PI * 6f) * 8f : 0f;
                Spr(X + 700 + pull, Y + 110, 190, hammer);
                if (hold) for (int i = 0; i < 4; i++) { float f = (t * 1.8f + i * 0.25f) % 1f; Box(Mathf.Lerp(X + 570, X + 720, f), Y + 196, 18, 8, new Color(PixelUI.Blue.r, PixelUI.Blue.g, PixelUI.Blue.b, Mathf.Sin(f * Mathf.PI))); }
                Txt(X, Y + 300, W, 30, "BLUE: STAY ON THE GROUND AND HOLD AS IT HITS. THE GOLEM GETS DIZZY.", 3f, PixelUI.Cream);
                break;
            }
            case Kind.Ball:
            {
                Txt(X, Y + 40, W, 40, "LAVA BALLS!", 6f, PixelUI.Gold);
                float kw = Key(X + 90, Y + 150, PowerKey(false), hold, PixelUI.Blue);
                Txt(X + 90 + kw + 16, Y + 150, 300, 54, "HOLD", 4f, PixelUI.Cream, -1);
                Spr(X + 470, Y + 130, 130, blue);
                float bx = u < 0.3f ? Mathf.Lerp(900f, 660f, u / 0.3f) : u < 0.5f ? Mathf.Lerp(660f, 630f, (u - 0.3f) / 0.2f) : Mathf.Lerp(630f, 940f, Mathf.Pow((u - 0.5f) / 0.4f, 2f));
                if (u < 0.9f)
                {
                    Color c = u >= 0.4f ? PixelUI.Blue : (Color)new Color32(255, 140, 40, 255);
                    Box(X + bx - 5, Y + 205, 50, 50, PixelUI.Ink); Box(X + bx, Y + 210, 40, 40, c); Box(X + bx + 8, Y + 218, 12, 12, Color.white);
                }
                Txt(X, Y + 300, W, 30, "BLUE: PUSH THEM BACK. TWO HITS MAKE THE GOLEM DIZZY.", 3f, PixelUI.Cream);
                break;
            }
            case Kind.Dizzy:
            {
                Txt(X, Y + 40, W, 40, "IT'S DIZZY! HIT IT NOW!", 6f, PixelUI.Gold);
                float k1 = Mathf.Max(60f, PixelUI.Width(PowerKey(true), 4f) + 30f), k2 = Mathf.Max(60f, PixelUI.Width(PowerKey(false), 4f) + 30f);
                float kx = X + W * 0.5f - (k1 + k2 + 60f) * 0.5f;
                Key(kx, Y + 112, PowerKey(true), hold, PixelUI.Red);
                Txt(kx + k1 + 10, Y + 112, 40, 54, "+", 4f, PixelUI.Muted);
                Key(kx + k1 + 60, Y + 112, PowerKey(false), hold, PixelUI.Blue);
                float go = Mathf.Clamp01((u - 0.3f) / 0.3f); go *= go;
                Spr(X + W * 0.5f - 80, Y + 170, 160, golem);
                Stars(X + W * 0.5f, Y + 190, t);
                Spr(X + Mathf.Lerp(120f, 330f, go), Y + 226, 110, red);
                Spr(X + Mathf.Lerp(810f, 600f, go), Y + 226, 110, blue, true);
                if (u >= 0.6f && u < 0.85f)
                {
                    float f = (u - 0.6f) / 0.25f, r = 20f + f * 70f;
                    Color g = new Color(PixelUI.Gold.r, PixelUI.Gold.g, PixelUI.Gold.b, 1f - f);
                    for (int i = 0; i < 8; i++) { float ang = i * Mathf.PI / 4f; Box(X + W * 0.5f + Mathf.Cos(ang) * r - 7, Y + 270 + Mathf.Sin(ang) * r - 7, 14, 14, g); }
                }
                Txt(X, Y + 346, W, 26, "HEADBUTT WITH THE GOLEM BETWEEN YOU", 3f, PixelUI.Cream);
                break;
            }
            default: // genel dürtme: güçlü hamleler (yapışma, kafa sıkıştırma, süper çarpışma) bilerek anlatılmaz; oyuncu keşfeder
            {
                Txt(X, Y + 40, W, 40, "STUCK?", 6f, PixelUI.Gold);
                Spr(X + 140, Y + 96, 120, hammer);
                float sw = (t % 1.4f) / 0.5f;
                if (sw < 1f) for (int i = 0; i < 8; i++) { float bx = X + 150 + sw * 110f - i * 4f; if (bx > X + 140 && bx < X + 256) Box(bx, Y + 100 + i * 14, 12, 14, new Color(0.9f, 0.97f, 1f, Mathf.Sin(sw * Mathf.PI) * 0.8f)); }
                Txt(X + 300, Y + 118, 680, 26, "WATCH ITS ATTACKS.", 3.5f, PixelUI.Cream, -1);
                Txt(X + 300, Y + 162, 680, 26, "ANYTHING THAT SHINES", 3.5f, PixelUI.Cream, -1);
                Txt(X + 300, Y + 200, 680, 26, "CAN BE PULLED OR PUSHED.", 3.5f, PixelUI.Cream, -1);
                break;
            }
        }
        if (since > 0.7f && Mathf.PingPong(since * 1.6f, 1f) > 0.3f)
            Txt(X, Y + H + 26, W, 24, "PRESS ANY KEY", 3f, PixelUI.Cream);
        PixelUI.End();
    }
}
