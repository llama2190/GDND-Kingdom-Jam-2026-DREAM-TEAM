using UnityEngine;

// Yer tutucu piksel çizimler (silah, mermi, Kanzi, konuşma balonu) ve küçük patlama efekti.
// Ekip gerçek çizimi koyarsa SpriteRenderer'a sprite atamak yeterli; bunlar sadece sprite boşsa kullanılır.
public static class PixelArt
{
    const float PPU = 16f;

    static Sprite Make(string[] rows, Vector2 pivot, Vector4 border = default)
    {
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, Col(x < rows[h - 1 - y].Length ? rows[h - 1 - y][x] : '_'));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PPU, 0, SpriteMeshType.FullRect, border);
    }

    static Color Col(char c)
    {
        switch (c)
        {
            case 'k': return new Color32(30, 26, 36, 255);    // kontur
            case 'g': return new Color32(96, 104, 122, 255);  // metal
            case 'G': return new Color32(150, 160, 178, 255); // açık metal
            case 'r': return new Color32(210, 60, 60, 255);   // kırmızı
            case 'R': return new Color32(255, 120, 100, 255);
            case 'w': return new Color32(255, 255, 240, 255);
            case 'y': return new Color32(255, 214, 40, 255);
            case 'b': return new Color32(140, 90, 60, 255);   // Kanzi kürk
            case 'B': return new Color32(190, 135, 90, 255);
            case 'o': return new Color32(240, 200, 160, 255); // yüz
            case 'e': return new Color32(20, 20, 30, 255);
            case 'c': return new Color32(70, 140, 90, 255);   // pelerin
            case 'C': return new Color32(110, 190, 120, 255);
            case 'p': return new Color32(250, 246, 232, 255); // balon
            case 'u': return new Color32(60, 150, 240, 255);  // mavi
            default: return Color.clear;
        }
    }

    static Sprite turret, bullet, kanziA, kanziB, bang, bubble, dot;

    public static Sprite Turret()
    {
        if (turret == null) turret = Make(new[] {
            "_____kkkk_______",
            "____kGGGGk______",
            "___kGgggggk_____",
            "kkkkgggrrggk____",
            "kGGGGggrRggk____",
            "kgggggggggggk___",
            "kkkkgggggggggk__",
            "___kgggggggggk__",
            "__kGGGGGGGGGGGk_",
            "_kgggggggggggggk",
            "_kkkkkkkkkkkkkkk" }, new Vector2(0.5f, 0f));
        return turret;
    }

    public static Sprite Bullet()
    {
        if (bullet == null) bullet = Make(new[] { "_kk_", "kwwk", "kwwk", "_kk_" }, new Vector2(0.5f, 0.5f));
        return bullet;
    }

    public static Sprite Kanzi(bool breathe)
    {
        if (!breathe) { if (kanziA == null) kanziA = Make(KanziRows(false), new Vector2(0.5f, 0f)); return kanziA; }
        if (kanziB == null) kanziB = Make(KanziRows(true), new Vector2(0.5f, 0f));
        return kanziB;
    }

    static string[] KanziRows(bool b)
    {
        var top = new[] {
            "__kk______kk__",
            "_kBbk____kbBk_",
            "_kbbbkkkkbbbk_",
            "kbbbbbbbbbbbbk",
            "kbboooooooobbk",
            "kboeeooooeeobk",
            "kboewooooweobk",
            "kbooooookoooBk",
            "_kbooorrooobk_",
            "__kkoooooookk_" };
        var body = new[] {
            "_kcCCCCCCCCck_",
            "kcCCCyyCCCCCck",
            "kcCCCCCCCCCCck",
            "kcccCCCCCCccck",
            "_kcccccccccck_",
            "_kbbk____kbbk_",
            "_kkkk____kkkk_" };
        var list = new System.Collections.Generic.List<string>();
        if (b) list.Add("______________"); // nefes: baş bir piksel aşağı
        list.AddRange(top);
        for (int i = 0; i < body.Length; i++) if (!(b && i == 0)) list.Add(body[i]);
        return list.ToArray();
    }

    public static Sprite Bang()
    {
        if (bang == null) bang = Make(new[] { "_kk_", "kyyk", "kyyk", "kyyk", "_kk_", "____", "_kk_", "kyyk", "_kk_" }, new Vector2(0.5f, 0f));
        return bang;
    }

    public static Sprite Bubble()
    {
        if (bubble == null) bubble = Make(new[] {
            "_kkkkkkk_",
            "kpppppppk",
            "kpppppppk",
            "kpppppppk",
            "kpppppppk",
            "kpppppppk",
            "_kkkkkkk_" }, new Vector2(0.5f, 0.5f), new Vector4(3, 3, 3, 3));
        return bubble;
    }

    static Sprite Dot()
    {
        if (dot == null) dot = Make(new[] { "ww", "ww" }, new Vector2(0.5f, 0.5f));
        return dot;
    }

    // 2x2 beyaz piksel (1/8 birim), efektlerde renk verilerek kullanılır
    public static Sprite Pixel() => Dot();

    static Sprite px1;
    // 1x1 beyaz piksel (1/16 birim); ölçeklenerek çubuk/şerit çizilir
    public static Sprite Px()
    {
        if (px1 == null) px1 = Make(new[] { "w" }, new Vector2(0f, 0.5f));
        return px1;
    }

    // Dünya konumunu 1/16'lık piksel ızgarasına oturtur
    public static Vector3 Snap(Vector2 p, float z = 0f)
    {
        return new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU, z);
    }

    // Saydamlığı birkaç sert basamağa indirir (yumuşak geçiş yerine piksel oyunu hissi)
    public static float StepAlpha(float a, int steps = 4)
    {
        if (a <= 0.03f) return 0f;
        return Mathf.Min(1f, Mathf.Ceil(a * steps) / steps);
    }

    static Sprite charger;
    // Mıknatıs şarj cihazı: iki bobin, ortada şimşek
    public static Sprite Charger()
    {
        if (charger == null) charger = Make(new[] {
            "___kkkk__________kkkk___",
            "__kyyyyk________kyyyyk__",
            "__kywwyk________kywwyk__",
            "__kyyyyk________kyyyyk__",
            "___kkkk__________kkkk___",
            "____kGk__________kGk____",
            "___kGGGk________kGGGk___",
            "___krrrk________kuuuk___",
            "___kGGGk________kGGGk___",
            "___krrrk________kuuuk___",
            "___kGGGk________kGGGk___",
            "___krrrk________kuuuk___",
            "___kgggk________kgggk___",
            "_kkkkkkkkkkkkkkkkkkkkkk_",
            "kGGGGGGGGGGGGkyykGGGGGGk",
            "kggggggggggkyykggggggggk",
            "kgggggggggkyyyykgggggggk",
            "kkkkkkkkkkkkkkkkkkkkkkkk" }, new Vector2(0.5f, 0f));
        return charger;
    }

    static Sprite chargerRed, chargerBlue;
    // Tek oyunculuk şarj cihazı: o oyuncunun renginde tek bobin
    public static Sprite ChargerSingle(bool red)
    {
        if (red && chargerRed != null) return chargerRed;
        if (!red && chargerBlue != null) return chargerBlue;
        string band = red ? "____krrrrk____" : "____kuuuuk____";
        var s = Make(new[] {
            "_____kkkk_____",
            "____kyyyyk____",
            "____kywwyk____",
            "____kyyyyk____",
            "_____kkkk_____",
            "_____kGGk_____",
            "____kGGGGk____",
            band,
            "____kGGGGk____",
            band,
            "____kGGGGk____",
            band,
            "____kggggk____",
            "_kkkkkkkkkkkk_",
            "kGGGGGkyykGGGk",
            "kggggkyykggggk",
            "kgggkyyyykgggk",
            "kkkkkkkkkkkkkk" }, new Vector2(0.5f, 0f));
        if (red) chargerRed = s; else chargerBlue = s;
        return s;
    }

    // Yerçekimsiz, yukarı süzülüp sönen kıvılcımlar (şarj, manyetik çarpma)
    public static void Sparks(Vector3 pos, SpriteRenderer reference, Color32 color, int count, float speed = 3f, float rise = 0.6f, float life = 0.35f)
    {
        for (int i = 0; i < count; i++)
        {
            var g = new GameObject("PixelSpark");
            g.transform.position = Snap(pos);
            var r = g.AddComponent<SpriteRenderer>();
            UnlitFX.Apply(r);
            r.sprite = Random.value < 0.5f ? Px() : Dot(); r.color = color;
            if (reference != null) { r.sortingLayerID = reference.sortingLayerID; r.sortingOrder = reference.sortingOrder + 5; }
            var rb = g.AddComponent<Rigidbody2D>();
            rb.gravityScale = -rise;
            float a = Random.Range(0f, Mathf.PI * 2f);
            rb.linearVelocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(speed * 0.4f, speed);
            Object.Destroy(g, Random.Range(life * 0.6f, life));
        }
    }

    static readonly System.Collections.Generic.Dictionary<Sprite, Sprite> ironCache = new System.Collections.Generic.Dictionary<Sprite, Sprite>();

    // Bir sprite'ın demir/çelik renklerine çevrilmiş hali (lav golemi -> demir golem).
    // Parlak ve doygun pikseller (lav çatlakları) manyetik mavi parıltıya döner. Sprite başına bir kez üretilir.
    public static Sprite Ironize(Sprite s)
    {
        if (s == null) return null;
        // sahne yeniden yüklenince Unity kullanılmayan dokuları siler: önbellekteki sprite ölmüşse yeniden üret
        if (ironCache.TryGetValue(s, out var done) && done != null) return done;

        Color32[] ramp = {
            new Color32(28, 30, 40, 255), new Color32(58, 64, 80, 255),
            new Color32(98, 108, 128, 255), new Color32(150, 162, 182, 255), new Color32(206, 214, 228, 255) };
        Color32 glow = new Color32(120, 220, 255, 255);

        var src = s.texture;
        Rect r = s.textureRect;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(r.x), 0, src.width - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(r.y), 0, src.height - 1);
        int w = Mathf.Clamp(Mathf.FloorToInt(r.width), 1, src.width - x0);
        int h = Mathf.Clamp(Mathf.FloorToInt(r.height), 1, src.height - y0);

        Color[] px;
        if (src.isReadable) px = src.GetPixels(x0, y0, w, h);
        else
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(x0, y0, w, h), 0, 0);
            tmp.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            px = tmp.GetPixels();
            Object.Destroy(tmp);
        }

        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.a < 0.5f) { px[i] = Color.clear; continue; }
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (mx > 0.7f && mx - mn > 0.45f) { px[i] = glow; continue; }
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            px[i] = ramp[Mathf.Clamp(Mathf.FloorToInt(l * 1.25f * ramp.Length), 0, ramp.Length - 1)];
        }

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply();
        var pivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
        var ns = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        ns.name = s.name + "_iron";
        ironCache[s] = ns;
        return ns;
    }

    // küçük piksel patlaması
    public static void Burst(Vector3 pos, SpriteRenderer reference, Color32 color, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var g = new GameObject("PixelBurst");
            g.transform.position = pos;
            var r = g.AddComponent<SpriteRenderer>();
            UnlitFX.Apply(r);
            r.sprite = Dot(); r.color = color;
            if (reference != null) { r.sortingLayerID = reference.sortingLayerID; r.sortingOrder = reference.sortingOrder + 5; }
            var rb = g.AddComponent<Rigidbody2D>();
            rb.gravityScale = 1.5f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            rb.linearVelocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2f, 6f);
            Object.Destroy(g, Random.Range(0.3f, 0.6f));
        }
    }
}
