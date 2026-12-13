using UnityEngine;
using UnityEngine.InputSystem;

// Öğretici sahnesinin yönerge kartları.
//  - Her istasyonun üstünde küçük bir kart: basılacak tuş (seçili kontrol düzenine göre) ve
//    ne olacağını gösteren kısa, dönen bir canlandırma. Yazı çok az, etkileşim gösterilir.
//  - Oyuncu etkileşimi gerçekten yapınca kart altın tik ile kapanır.
//  - Kartlar yalnızca oyuncular yaklaşınca belirir.
// Sahneye tek bir obje olarak konur; istasyon yerleri Inspector'dan taşınabilir.
public class TutorialGuide : MonoBehaviour
{
    public enum Kind { Move, Magnet, Headbutt, Enemy, AlwaysOn, Turret, Shine }

    [System.Serializable]
    public class Station
    {
        public Kind kind;
        [Tooltip("Kartın alt orta noktası (dünya konumu)")]
        public Vector2 pos;
        [System.NonSerialized] public bool done, a, b;
        [System.NonSerialized] public float doneAt, seenAt = -1f, ta, tb, clear = 1f;
    }

    public Station[] stations;
    [Tooltip("Oyuncular bu kadar yaklaşınca kart görünür")]
    public float showDistance = 10f;
    public float fadeDistance = 4f;
    [Tooltip("Sahnedeki eski düz yazılar: oyun başlayınca gizlenir")]
    public GameObject oldTexts;

    Player red, blue;
    Sprite redSprite, blueSprite, magnetSprite, redMagnetSprite, blueMagnetSprite, enemySprite;
    LavaBastard enemy; MagnetTurret turret; MagneticObject alwaysOn;
    bool hadEnemy, hadTurret;
    Camera cam;
    float allDoneAt = -1f;

    // çizim durumu
    float ox, oy, sc, alpha;

    void Reset()
    {
        stations = new[] {
            new Station { kind = Kind.Move,     pos = new Vector2(-76.7f, 0.6f) },
            new Station { kind = Kind.Magnet,   pos = new Vector2(-52.5f, -1.2f) },
            new Station { kind = Kind.Headbutt, pos = new Vector2(-30.4f, 4.6f) },
            new Station { kind = Kind.Enemy,    pos = new Vector2(-12.9f, 5.2f) },
            new Station { kind = Kind.AlwaysOn, pos = new Vector2(-3.8f, -0.2f) },
            new Station { kind = Kind.Turret,   pos = new Vector2(5.2f, 4.6f) },
            new Station { kind = Kind.Shine,    pos = new Vector2(-63f, 0.4f) },
        };
        oldTexts = GameObject.Find("Canvas");
    }

    void Start()
    {
        if (oldTexts) oldTexts.SetActive(false);
        cam = Camera.main;
        red = Player.FindInScene(true); blue = Player.FindInScene(false);
        if (red) redSprite = red.GetComponent<SpriteRenderer>().sprite;
        if (blue) blueSprite = blue.GetComponent<SpriteRenderer>().sprite;

        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) bc.onClash.AddListener(OnClash);

        Vector2 ePos = PosOf(Kind.Enemy), tPos = PosOf(Kind.Turret), mPos = PosOf(Kind.AlwaysOn);
        float best = 1e9f;
        foreach (var e in FindObjectsByType<LavaBastard>(FindObjectsSortMode.None))
        { float d = Vector2.Distance(e.transform.position, ePos); if (d < best) { best = d; enemy = e; } }
        best = 1e9f;
        foreach (var t in FindObjectsByType<MagnetTurret>(FindObjectsSortMode.None))
        { float d = Vector2.Distance(t.transform.position, tPos); if (d < best) { best = d; turret = t; } }
        best = 1e9f;
        foreach (var m in FindObjectsByType<MagneticObject>(FindObjectsSortMode.None))
        {
            var ms = m.GetComponent<SpriteRenderer>().sprite;
            if (ms != null)
            {
                string n = ms.name.ToLowerInvariant();
                if (redMagnetSprite == null && n.Contains("red")) redMagnetSprite = ms;
                if (blueMagnetSprite == null && n.Contains("blue")) blueMagnetSprite = ms;
                if (magnetSprite == null) magnetSprite = ms;
            }
            if (m.requiresSpace) continue;
            float d = Vector2.Distance(m.transform.position, mPos); if (d < best) { best = d; alwaysOn = m; }
        }
        if (redMagnetSprite == null) redMagnetSprite = magnetSprite;
        if (blueMagnetSprite == null) blueMagnetSprite = magnetSprite;
        if (alwaysOn) magnetSprite = alwaysOn.GetComponent<SpriteRenderer>().sprite;
        hadEnemy = enemy != null; hadTurret = turret != null;
        if (enemy) enemySprite = enemy.GetComponent<SpriteRenderer>().sprite;
    }

    void OnDestroy()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) if (bc != null) bc.onClash.RemoveListener(OnClash);
    }

    Vector2 PosOf(Kind k)
    {
        if (stations != null) foreach (var s in stations) if (s.kind == k) return s.pos;
        return Vector2.zero;
    }

    void OnClash(Vector2 point)
    {
        if (stations == null) return;
        foreach (var s in stations) if (s.kind == Kind.Headbutt && !s.done && Near(s) > 0f) Finish(s);
    }

    void Finish(Station s) { if (s.done) return; s.done = true; s.doneAt = Time.time; }

    static bool Pow(bool p1)
    {
        var kb = Keyboard.current;
        bool key = kb != null && (p1 ? kb.spaceKey.isPressed : kb.rightShiftKey.isPressed);
        return (key || PadInput.Power(p1)) && MagnetEnergy.CanUse(p1);
    }

    // 0: uzak, 1: tam görünür
    float Near(Station s)
    {
        float d = 1e9f;
        if (red) d = Mathf.Min(d, Mathf.Abs(red.transform.position.x - s.pos.x));
        if (blue) d = Mathf.Min(d, Mathf.Abs(blue.transform.position.x - s.pos.x));
        return Mathf.Clamp01((showDistance + fadeDistance - d) / Mathf.Max(0.01f, fadeDistance));
    }

    void Update()
    {
        if (stations == null || red == null || blue == null) return;
        bool all = true;
        foreach (var s in stations)
        {
            if (!s.done && Near(s) > 0f)
            {
                switch (s.kind)
                {
                    case Kind.Move:
                        Walked(red, ref s.ta, ref s.a); Walked(blue, ref s.tb, ref s.b);
                        if (s.a && s.b) Finish(s);
                        break;
                    case Kind.Magnet:
                        if (Pow(true) && NearMagnet(red.transform.position)) s.ta += Time.deltaTime;
                        if (Pow(false) && NearMagnet(blue.transform.position)) s.tb += Time.deltaTime;
                        s.a = s.ta > 0.35f; s.b = s.tb > 0.35f;
                        if (s.a && s.b) Finish(s);
                        break;
                    case Kind.Shine:
                        if (Pow(true) && NearMagnet(red.transform.position)) s.a = true;
                        if (Pow(false) && NearMagnet(blue.transform.position)) s.b = true;
                        if (s.a && s.b) Finish(s);
                        break;
                    case Kind.Enemy:
                        if (hadEnemy && (enemy == null || !enemy.GetComponent<Collider2D>().enabled)) Finish(s);
                        break;
                    case Kind.AlwaysOn:
                        if (alwaysOn && Vector2.Distance(red.transform.position, alwaysOn.transform.position) < 2.6f) Finish(s);
                        break;
                    case Kind.Turret:
                        if (hadTurret && turret == null) Finish(s);
                        break;
                }
            }
            if (!s.done) all = false;
        }
        if (all && allDoneAt < 0f) allDoneAt = Time.time;
    }

    static void Walked(Player p, ref float t, ref bool ok)
    {
        if (ok) return;
        var rb = p.GetComponent<Rigidbody2D>();
        if (rb == null) return;
        if (Mathf.Abs(rb.linearVelocity.x) > 1.5f) t += Time.deltaTime;
        if (t > 0.4f && !p.IsGrounded && rb.linearVelocity.y > 1f) ok = true;
    }

    bool NearMagnet(Vector2 p)
    {
        foreach (var m in FindObjectsByType<MagneticObject>(FindObjectsSortMode.None))
            if (m.requiresSpace && Vector2.Distance(p, m.transform.position) < 9f) return true;
        return false;
    }

    // ------------------------------------------------------------------ çizim
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || stations == null || cam == null) return;
        if (PixelUI.ModalOpen || ScreenFader.Busy) return;
        PixelUI.Begin();
        float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        float zoom = Mathf.Clamp(8.4f / Mathf.Max(0.1f, cam.orthographicSize), 0.62f, 1f);
        foreach (var s in stations)
        {
            float near = Near(s);
            if (near <= 0f) { s.seenAt = -1f; continue; }
            if (s.seenAt < 0f) s.seenAt = Time.time;
            Vector3 sp = cam.WorldToScreenPoint(s.pos);
            float ax = (sp.x - (Screen.width - 1920f * k) * 0.5f) / k;
            float ay = ((Screen.height - sp.y) - (Screen.height - 1080f * k) * 0.5f) / k;
            float pop = Back(Mathf.Clamp01((Time.time - s.seenAt) / 0.35f));
            float since = s.done ? Time.time - s.doneAt : 0f;
            // Biten kart kapanmaz: diğer oyuncu da okuyup deneyebilsin. Yalnızca köşesine tik gelir.
            sc = zoom * pop;
            alpha = near;
            float w = s.kind == Kind.AlwaysOn ? 380f : s.kind == Kind.Shine ? 470f : 520f;
            float h = s.kind == Kind.AlwaysOn || s.kind == Kind.Shine ? 110f : s.kind == Kind.Move ? 200f : s.kind == Kind.Magnet ? 262f : 214f;
            float bob = Mathf.Sin(Time.time * 2.2f + s.pos.x) * 4f;
            ox = ax - w * 0.5f * sc; oy = ay - (h + bob) * sc;
            // Kart oyuncuların üstünü kapatmasın: biri kartın arkasına girince kart saydamlaşır
            var area = new Rect(ox - 30f, oy - 30f, w * sc + 60f, h * sc + 60f);
            bool covers = Covers(area, red, k) || Covers(area, blue, k);
            s.clear = Mathf.MoveTowards(s.clear, covers ? 0.18f : 1f, Time.unscaledDeltaTime * 5f);
            alpha *= s.clear;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            PixelUI.Frame(new Rect(ox, oy, w * sc, h * sc), 3f * sc, 0.9f);
            float t = Time.time - s.seenAt;
            switch (s.kind)
            {
                case Kind.Move: DrawMove(s, t); break;
                case Kind.Magnet: DrawMagnet(s, t); break;
                case Kind.Headbutt: DrawRush(t, "HEADBUTT!", "FACE EACH OTHER - BOTH HOLD", null); break;
                case Kind.Enemy: DrawRush(t, "SMASH IT TOGETHER", "HEADBUTT WITH IT BETWEEN YOU", enemySprite); break;
                case Kind.AlwaysOn: DrawAlwaysOn(t); break;
                case Kind.Turret: DrawTurret(t); break;
                case Kind.Shine: DrawShine(t); break;
            }
            if (s.done)
            {
                float p2 = Back(Mathf.Clamp01(since / 0.25f));
                float ts = 5f * p2;
                Box(w - 13f * ts - 10f, 8f, 13f * ts, 11f * ts, new Color(0.04f, 0.03f, 0.08f, 0.6f));
                Tick(w - 11.5f * ts - 10f, 8f + 2f * ts, ts);
            }
        }
        GUI.color = Color.white;

        if (allDoneAt >= 0f && Time.time - allDoneAt < 6f)
        {
            float t = Time.time - allDoneAt;
            sc = Back(Mathf.Clamp01(t / 0.35f)); alpha = Mathf.Clamp01((6f - t) / 0.6f);
            ox = 960f - 330f * sc; oy = 150f;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            PixelUI.Frame(new Rect(ox, oy, 660f * sc, 120f * sc), 4f * sc, 0.94f);
            Txt(0, 0, 660, 120, "YOU ARE READY!", 6f, PixelUI.Gold);
            GUI.color = Color.white;
        }
        PixelUI.End();
    }

    bool Covers(Rect area, Player p, float k)
    {
        if (p == null) return false;
        Vector3 sp = cam.WorldToScreenPoint(p.transform.position + Vector3.up * 0.6f);
        float x = (sp.x - (Screen.width - 1920f * k) * 0.5f) / k;
        float y = ((Screen.height - sp.y) - (Screen.height - 1080f * k) * 0.5f) / k;
        return area.Contains(new Vector2(x, y));
    }

    static float Back(float x) { float c = 1.70158f; x -= 1f; return 1f + (c + 1f) * x * x * x + c * x * x; }

    Rect R(float x, float y, float w, float h) => new Rect(ox + x * sc, oy + y * sc, w * sc, h * sc);

    void Box(float x, float y, float w, float h, Color c)
    {
        GUI.color = new Color(1f, 1f, 1f, alpha);
        PixelUI.Fill(R(x, y, w, h), c);
    }

    void Txt(float x, float y, float w, float h, string s, float px, Color c, int anchor = 0)
    {
        GUI.color = new Color(1f, 1f, 1f, alpha);
        PixelUI.Text(R(x, y, w, h), s, px * sc, c, anchor);
    }

    void Spr(float x, float y, float size, Sprite s, bool flip = false, float a = 1f, float squashY = 1f, bool flipY = false)
    {
        if (s == null) return;
        var tex = s.texture; var tr = s.textureRect;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        if (flip) { uv.x += uv.width; uv.width = -uv.width; }
        if (flipY) { uv.y += uv.height; uv.height = -uv.height; }
        float asp = tr.width / tr.height;
        float w = asp >= 1f ? size : size * asp, h = (asp >= 1f ? size / asp : size) * squashY;
        GUI.color = new Color(1f, 1f, 1f, alpha * a);
        GUI.DrawTextureWithTexCoords(R(x + (size - w) * 0.5f, y + (size - h), w, h), tex, uv);
    }

    // tuş başlığı; genişliği döner
    float Key(float x, float y, string label, bool pressed, Color tint)
    {
        float w = Mathf.Max(44f, PixelUI.Width(label, 3f) + 22f), h = 40f;
        float d = pressed ? 5f : 0f;
        Box(x - 3, y - 3 + d, w + 6, h + 12 - d, PixelUI.Ink);
        Box(x, y + d + 6, w, h, Color.Lerp(tint, PixelUI.Ink, 0.45f));                 // yan yüz
        if (!pressed) Box(x, y, w, h, Color.Lerp(tint, PixelUI.Ink, 0.45f));
        Box(x, y + d, w, h - 4, pressed ? Color.Lerp(PixelUI.Cream, tint, 0.45f) : PixelUI.Cream);
        Box(x, y + d, w, 3, Color.white);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        PixelUI.Text(R(x, y + d - 2, w, h), label, 3f * sc, PixelUI.Ink, 0, false);
        return w;
    }

    // altın tik: u = bir karenin boyu
    void Tick(float x, float y, float u)
    {
        int[,] pts = { { 0, 3 }, { 1, 4 }, { 2, 5 }, { 3, 4 }, { 4, 3 }, { 5, 2 }, { 6, 1 }, { 7, 0 } };
        for (int i = 0; i < 8; i++) Box(x + pts[i, 0] * u - u * 0.35f, y + pts[i, 1] * u - u * 0.35f, u * 2.2f, u * 2.2f, PixelUI.Ink);
        for (int i = 0; i < 8; i++) Box(x + pts[i, 0] * u, y + pts[i, 1] * u, u * 1.5f, u * 1.5f, PixelUI.Gold);
    }

    static string[] MoveKeys(bool p1)
    {
        switch (PadInput.Current)
        {
            case PadInput.Mode.OnePad: return new[] { p1 ? "L STICK" : "R STICK" };
            case PadInput.Mode.TwoPads: return new[] { "STICK" };
            default: return p1 ? new[] { "A", "D" } : new[] { "<", ">" };
        }
    }
    static string JumpKey(bool p1)
    {
        switch (PadInput.Current)
        {
            case PadInput.Mode.OnePad: return p1 ? "LB" : "RB";
            case PadInput.Mode.TwoPads: return "A";
            default: return p1 ? "W" : "^";
        }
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

    // ---- kartlar (kart içi koordinat: 520 x 214, sol üst köşe 0,0) ----
    void DrawMove(Station s, float t)
    {
        Txt(0, 18, 520, 24, "MOVE + JUMP", 3f, PixelUI.Gold);
        int phase = (int)(t * 2.2f) % 4;
        for (int row = 0; row < 2; row++)
        {
            bool p1 = row == 0;
            float y = 60f + row * 66f;
            float hop = phase == 2 ? -12f : 0f;
            Spr(18, y - 14 + hop, 64, p1 ? redSprite : blueSprite, phase == 0);
            var keys = MoveKeys(p1);
            float x = 96f;
            Color tint = p1 ? PixelUI.Red : PixelUI.Blue;
            for (int i = 0; i < keys.Length; i++)
                x += Key(x, y, keys[i], keys.Length == 1 ? phase < 2 : phase == i, tint) + 12f;
            Txt(x, y, 24, 40, "+", 3f, PixelUI.Muted);
            x += 36f;
            Key(x, y, JumpKey(p1), phase == 2, tint);
            if (p1 ? s.a : s.b) Tick(452, y + 4, 4.5f);
        }
    }

    // Sahnedeki düzenin aynısı: kırmızı mıknatıs yukarıda asılı (kutupları aşağı bakar), Kırmızı ona doğru çekilir;
    // mavi mıknatıs yerde (kutupları yukarı bakar), Mavi üstündeyken ondan uzağa itilir.
    // Akan noktalar oyundaki efektle aynı yönde: çekmede mıknatıstan oyuncuya, itmede oyuncudan mıknatısa.
    void DrawMagnet(Station s, float t)
    {
        Txt(0, 18, 520, 24, "HOLD TO USE YOUR MAGNET", 3f, PixelUI.Gold);
        float u = (t % 2.8f) / 2.8f;
        bool pressed = u > 0.2f && u < 0.8f;
        float go = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.2f) / 0.4f)) * (u < 0.8f ? 1f : 1f - (u - 0.8f) / 0.2f);
        Box(258, 54, 4, 164, new Color(1f, 1f, 1f, 0.12f));

        // kırmızı: kırmızı mıknatısa çekilir
        float kw = Key(30, 62, PowerKey(true), pressed, PixelUI.Red);
        if (s.a) Tick(30 + kw + 14, 68, 4.5f);
        Txt(22, 128, 150, 18, "RED MAGNET", 2f, PixelUI.Red, -1);
        Txt(22, 152, 150, 18, "PULLS RED", 2f, PixelUI.Cream, -1);
        Spr(172, 50, 56, redMagnetSprite, false, pressed ? 1f : 0.6f);
        float ry = Mathf.Lerp(150f, 98f, go);
        if (pressed) Dots(200, 108, ry + 14, 1, PixelUI.Red, t);
        Spr(167, ry, 66, redSprite);

        // mavi: mavi mıknatıstan itilir
        kw = Key(282, 62, PowerKey(false), pressed, PixelUI.Blue);
        if (s.b) Tick(282 + kw + 14, 68, 4.5f);
        Txt(274, 128, 150, 18, "BLUE MAGNET", 2f, PixelUI.Blue, -1);
        Txt(274, 152, 150, 18, "PUSHES BLUE", 2f, PixelUI.Cream, -1);
        Spr(430, 172, 56, blueMagnetSprite, false, pressed ? 1f : 0.6f, 1f, true);
        float by = Mathf.Lerp(108f, 46f, go);
        if (pressed) Dots(458, by + 62, 176, 1, PixelUI.Blue, t);
        Spr(425, by, 66, blueSprite);

        Txt(0, 232, 520, 18, "NO BUTTON, NO MAGNET", 2f, PixelUI.Muted);
    }

    // dikey akan noktalar (y0 -> y1)
    void Dots(float x, float y0, float y1, int dir, Color c, float t)
    {
        if (Mathf.Abs(y1 - y0) < 10f) return;
        for (int i = 0; i < 3; i++)
        {
            float f = (t * 1.8f + i / 3f) % 1f;
            float y = dir > 0 ? Mathf.Lerp(y0, y1, f) : Mathf.Lerp(y1, y0, f);
            Box(x - 3, y, 6, 8, new Color(c.r, c.g, c.b, Mathf.Sin(f * Mathf.PI)));
        }
    }

    // küçük akan oklar (x0..x1 arasında, dir yönünde)
    void Arrows(float x0, float x1, float y, int dir, Color c, float t)
    {
        for (int i = 0; i < 3; i++)
        {
            float f = (t * 1.6f + i / 3f) % 1f;
            float x = dir > 0 ? Mathf.Lerp(x0, x1, f) : Mathf.Lerp(x1, x0, f);
            float a = Mathf.Sin(f * Mathf.PI);
            Box(x, y, 8, 4, new Color(c.r, c.g, c.b, a));
        }
    }

    void DrawRush(float t, string title, string sub, Sprite between)
    {
        Txt(0, 18, 520, 24, title, 3f, PixelUI.Gold);
        float u = (t % 2.4f) / 2.4f;
        bool pressed = u > 0.25f && u < 0.85f;
        float kw1 = Mathf.Max(44f, PixelUI.Width(PowerKey(true), 3f) + 22f), kw2 = Mathf.Max(44f, PixelUI.Width(PowerKey(false), 3f) + 22f);
        float kx = 260f - (kw1 + kw2 + 44f) * 0.5f;
        Key(kx, 54, PowerKey(true), pressed, PixelUI.Red);
        Txt(kx + kw1 + 8, 54, 28, 40, "+", 3f, PixelUI.Muted);
        Key(kx + kw1 + 44, 54, PowerKey(false), pressed, PixelUI.Blue);
        float go = Mathf.Clamp01((u - 0.3f) / 0.3f); go *= go;
        bool hit = u >= 0.6f && u < 0.85f;
        float back = hit ? Mathf.Sin((u - 0.6f) / 0.25f * Mathf.PI) * 26f : 0f;
        float gap = between != null ? 30f : 4f;
        float rx = Mathf.Lerp(40f, 236f - gap - 24f, go) - back, bx = Mathf.Lerp(432f, 236f + gap + 24f, go) + back;
        Spr(rx - 9, 98, 66, redSprite); Spr(bx - 9, 98, 66, blueSprite, true);
        if (between != null)
        {
            if (!hit) Spr(233, 108, 54, between);
            else Spr(238, 116, 44, between, false, 1f - (u - 0.6f) / 0.2f, 0.4f);
        }
        if (hit)
        {
            float f = (u - 0.6f) / 0.25f, r = 10f + f * 34f, a = 1f - f;
            Color g = new Color(PixelUI.Gold.r, PixelUI.Gold.g, PixelUI.Gold.b, a);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                Box(260 + Mathf.Cos(ang) * r - 4, 134 + Mathf.Sin(ang) * r - 4, 8, 8, g);
            }
            Box(252, 126, 16, 16, new Color(1f, 1f, 1f, a));
        }
        Txt(0, 176, 520, 20, sub, 2f, PixelUI.Cream);
    }

    void DrawAlwaysOn(float t)
    {
        for (int i = 0; i < 2; i++)
        {
            float f = (t * 0.8f + i * 0.5f) % 1f, r = 24f + f * 22f;
            Color c = new Color(PixelUI.Gold.r, PixelUI.Gold.g, PixelUI.Gold.b, (1f - f) * 0.7f);
            Box(60 - r, 55 - r, r * 2, 3, c); Box(60 - r, 55 + r - 3, r * 2, 3, c);
            Box(60 - r, 55 - r, 3, r * 2, c); Box(60 + r - 3, 55 - r, 3, r * 2, c);
        }
        Spr(36, 31, 48, magnetSprite);
        Txt(118, 26, 240, 26, "ALWAYS ON!", 3f, PixelUI.Gold, -1);
        Txt(118, 64, 240, 20, "NO BUTTON NEEDED", 2f, PixelUI.Cream, -1);
    }

    // "Parlayan her şey mıknatıslıdır": oyundaki ışık şeridinin aynısı minik mıknatısın üstünden geçer
    void DrawShine(float t)
    {
        Spr(30, 24, 62, redMagnetSprite != null ? redMagnetSprite : magnetSprite);
        float u = (t % 1.5f) / 0.55f;
        if (u < 1f)
        {
            float a = Mathf.Sin(u * Mathf.PI) * 0.85f;
            float bx = Mathf.Lerp(22f, 92f, u);
            for (int i = 0; i < 9; i++)
            {
                float x = bx - i * 3f + 12f, y = 28f + i * 6f;
                if (x < 30f || x > 84f) continue;
                Box(x, y, 8, 6, new Color(0.9f, 0.97f, 1f, a));
            }
        }
        for (int i = 0; i < 2; i++)
        {
            float f = (t * 0.9f + i * 0.5f) % 1f, a = Mathf.Sin(f * Mathf.PI);
            float x = i == 0 ? 24f : 90f, y = i == 0 ? 30f : 70f;
            Color c = new Color(1f, 1f, 1f, a);
            Box(x - 6, y - 1, 14, 3, c); Box(x - 1, y - 6, 3, 14, c);
        }
        Txt(124, 26, 330, 26, "SEE IT SHINE?", 3f, PixelUI.Gold, -1);
        Txt(124, 64, 330, 20, "YOUR MAGNET WORKS ON IT", 2f, PixelUI.Cream, -1);
    }

    void DrawTurret(float t)
    {
        Txt(0, 18, 520, 24, "MAGNET VS BULLETS", 3f, PixelUI.Gold);
        float u = (t % 3f) / 3f;
        Color shot = new Color32(255, 150, 60, 255);
        Box(258, 54, 4, 142, new Color(1f, 1f, 1f, 0.12f));
        // kırmızı: yakala, bırakınca fırlat
        bool hold = u > 0.2f && u < 0.7f;
        Key(30, 56, PowerKey(true), hold, PixelUI.Red);
        Spr(22, 98, 66, redSprite);
        float bx, by = 132f;
        if (u < 0.3f) bx = Mathf.Lerp(236f, 96f, u / 0.3f);
        else if (u < 0.7f) { float ang = (u - 0.3f) * 30f; bx = 54f + Mathf.Cos(ang) * 40f - 6f; by = 134f + Mathf.Sin(ang) * 22f; }
        else bx = Mathf.Lerp(96f, 250f, (u - 0.7f) / 0.2f);
        if (u < 0.9f) Bullet(bx, by, u >= 0.3f ? PixelUI.Red : shot);
        Txt(22, 172, 232, 20, "CATCH + THROW", 2f, PixelUI.Cream);
        // mavi: yavaşlat, geri it
        bool push = u > 0.25f && u < 0.85f;
        Key(282, 56, PowerKey(false), push, PixelUI.Blue);
        Spr(274, 98, 66, blueSprite);
        float v = u < 0.25f ? Mathf.Lerp(486f, 400f, u / 0.25f)
                : u < 0.5f ? Mathf.Lerp(400f, 356f, Mathf.Sin((u - 0.25f) / 0.25f * Mathf.PI * 0.5f))
                : Mathf.Lerp(356f, 492f, Mathf.Pow((u - 0.5f) / 0.35f, 2f));
        if (u < 0.85f) Bullet(v, 132f, u >= 0.4f ? PixelUI.Blue : shot);
        if (push) Arrows(336, 420, 152, 1, PixelUI.Blue, t);
        Txt(266, 172, 232, 20, "PUSH THEM BACK", 2f, PixelUI.Cream);
    }

    void Bullet(float x, float y, Color c)
    {
        Box(x - 3, y - 3, 22, 22, PixelUI.Ink); Box(x, y, 16, 16, c); Box(x + 3, y + 3, 5, 5, Color.white);
    }

    void OnDrawGizmos()
    {
        if (stations == null) return;
        Gizmos.color = new Color(1f, 0.84f, 0.35f, 0.9f);
        foreach (var s in stations)
        {
            Gizmos.DrawWireCube(s.pos + Vector2.up * 1.4f, new Vector3(4.2f, 2.8f, 0f));
            Gizmos.DrawLine(s.pos, s.pos + Vector2.up * 0.4f);
        }
    }
}
