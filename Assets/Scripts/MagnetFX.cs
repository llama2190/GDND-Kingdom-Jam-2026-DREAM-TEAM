using UnityEngine;

// Mıknatıs etkileşim efektleri (her MagneticObject'e eklenebilir):
//  - Hangi oyuncu etkileşime geçerse obje onun rengine döner
//    (ikisi birden geçerse en son başlayanın rengi).
//    Renkli sprite atanmışsa o kullanılır, atanmamışsa obje oyuncunun rengine boyanır.
//  - Oyuncu ile obje arasında, oyuncunun renginde akan piksel ok başları:
//    kırmızı çeker -> oklar objeden kırmızıya akar
//    mavi iter     -> oklar maviden objeye akar
//    obje oyuncuyu itiyorsa (ör. Gray Magnet maviyi) oklar iki taraftan gelip ortada birbirini iter
// Piksel görünüm: oklar 1/16'lık ızgaraya oturur, döndürülmez (8 yön için ayrı çizim, 90°'lik çevirme),
// ölçeklenmez (uçlarda küçük ok çizimi), saydamlık sert basamaklarla değişir ve arkalarında piksel izi kalır.
// Oyuncudan uzaklaştıkça oklar saydamlaşır; iki oyuncu da şarjlıyken akış hızlanır ve parlar.
[RequireComponent(typeof(MagneticObject), typeof(SpriteRenderer))]
public class MagnetFX : MonoBehaviour
{
    [Header("Renk değişimi")]
    [Tooltip("Boşsa obje Player One rengine boyanır")]
    public Sprite playerOneSprite;
    [Tooltip("Boşsa obje Player Two rengine boyanır")]
    public Sprite playerTwoSprite;
    [Range(0f, 1f)]
    [Tooltip("Sprite atanmadığında boyama oranı")]
    public float tintStrength = 0.6f;

    [Header("Çekim akışı")]
    public Color playerOneColor = new Color32(255, 25, 25, 255);
    public Color playerTwoColor = new Color32(25, 164, 255, 255);
    [Tooltip("Açık: oklar objeden oyuncuya akar (çekme). Kapalı: oyuncudan objeye (itme).)")]
    public bool playerOneStreamTowardPlayer = true;
    public bool playerTwoStreamTowardPlayer = false;
    public int dotsPerStream = 7;
    [Tooltip("Ok boyutu (0.15 = 1 piksel ölçek; tam sayı katlarına yuvarlanır)")]
    public float dotSize = 0.15f;
    [Tooltip("Saniyede kaç tur akar")]
    public float flowSpeed = 1.2f;
    [Tooltip("Dalga genliği (birim)")]
    public float waveAmount = 0.15f;

    [Header("Piksel görünüm")]
    [Tooltip("Oyuncudan bu kadar uzaktaki oklar en saydam haline iner (birim)")]
    public float fadeDistance = 6f;
    [Range(0f, 1f)]
    [Tooltip("En uzaktaki okların saydamlığı")]
    public float farAlpha = 0.25f;
    [Tooltip("Her okun arkasında kalan iz pikseli sayısı")]
    [Range(0, 4)]
    public int trailLength = 2;

    const float PPU = 16f;
    const int AlphaSteps = 4;

    class Stream
    {
        public SpriteRenderer[] arrows, trails;
        public void HideFrom(int start, int trailLen)
        {
            for (int i = start; i < arrows.Length; i++)
            {
                arrows[i].enabled = false;
                for (int k = 0; k < trailLen; k++) trails[i * trailLen + k].enabled = false;
            }
        }
    }

    MagneticObject mo;
    SpriteRenderer sr;
    Sprite normalSprite;
    Color normalColor;
    Stream s1, s2;
    GameObject holder;
    bool prev1, prev2;
    float start1, start2;
    int trailLen;

    static Sprite bigStraight, bigDiag, smallStraight, smallDiag, trailPx;

    void Awake()
    {
        mo = GetComponent<MagneticObject>();
        // Etkileşim anında süper mıknatıstaki kıvılcım ve dönen pikseller (sürekli açık süper mıknatıslarda zaten var)
        bool strong = false;
        try { strong = CompareTag("StrongMagnet"); } catch (UnityException) { }
        if (!strong && GetComponent<StrongMagnetFX>() == null)
        {
            var fx = gameObject.AddComponent<StrongMagnetFX>();
            fx.onlyWhileActive = true;
            fx.sparkRate = 18f;
        }
        sr = GetComponent<SpriteRenderer>();
        normalSprite = sr.sprite;
        normalColor = sr.color;
        trailLen = trailLength;
        BuildSprites();

        holder = new GameObject(name + "_FX");
        s1 = MakeStream();
        s2 = MakeStream();
    }

    // Ok çizimleri sağa (düz) ve sağ-yukarıya (çapraz) bakar; diğer yönler 90°'lik dönüşle elde edilir
    static void BuildSprites()
    {
        if (bigStraight != null) return;
        bigStraight = Art(new[] {
            "##...",
            ".##..",
            "..##.",
            "...##",
            "..##.",
            ".##..",
            "##..." });
        bigDiag = Art(new[] {
            "#####",
            "#####",
            "...##",
            "...##",
            "...##" });
        smallStraight = Art(new[] {
            "#..",
            ".#.",
            "..#",
            ".#.",
            "#.." });
        smallDiag = Art(new[] {
            "###",
            "..#",
            "..#" });
        trailPx = Art(new[] { "##", "##" });
    }

    static Sprite Art(string[] rows)
    {
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, rows[h - 1 - y][x] == '#' ? Color.white : Color.clear);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PPU);
    }

    Stream MakeStream()
    {
        int n = Mathf.Max(1, dotsPerStream) * 2; // ikinci yarı: karşılıklı itişme için
        var s = new Stream { arrows = new SpriteRenderer[n], trails = new SpriteRenderer[n * trailLen] };
        for (int i = 0; i < n; i++) s.arrows[i] = MakeRenderer("Arrow", 2);
        for (int i = 0; i < s.trails.Length; i++) { s.trails[i] = MakeRenderer("Trail", 1); s.trails[i].sprite = trailPx; }
        return s;
    }

    SpriteRenderer MakeRenderer(string n, int orderOffset)
    {
        var go = new GameObject(n);
        go.transform.SetParent(holder.transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(r);
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + orderOffset;
        r.enabled = false;
        return r;
    }

    void OnDestroy()
    {
        if (holder != null) Destroy(holder);
    }

    void LateUpdate()
    {
        bool a1 = mo.PlayerOneActive;
        bool a2 = mo.PlayerTwoActive;
        if (a1 && !prev1) start1 = Time.time;
        if (a2 && !prev2) start2 = Time.time;
        prev1 = a1; prev2 = a2;

        // Renk: 0 = normal, 1 = oyuncu bir, 2 = oyuncu iki
        int who = 0;
        if (a1 && a2) who = start1 >= start2 ? 1 : 2;
        else if (a1) who = 1;
        else if (a2) who = 2;

        Sprite sp = normalSprite;
        Color c = normalColor;
        if (who != 0)
        {
            Sprite colored = who == 1 ? playerOneSprite : playerTwoSprite;
            if (colored != null) sp = colored;
            else c = normalColor * Color.Lerp(Color.white, who == 1 ? playerOneColor : playerTwoColor, tintStrength);
        }
        sr.sprite = sp;
        sr.color = c;

        UpdateStream(s1, a1, mo.playerOne, playerOneStreamTowardPlayer, playerOneColor, mo.pushesPlayerOne);
        UpdateStream(s2, a2, mo.playerTwo, playerTwoStreamTowardPlayer, playerTwoColor, mo.pushesPlayerTwo);
    }

    void UpdateStream(Stream s, bool active, Rigidbody2D player, bool towardPlayer, Color color, bool mutualRepel)
    {
        if (!active || player == null) { s.HideFrom(0, trailLen); return; }

        bool super = MagnetCharge.BothCharged;
        if (super) color = Color.Lerp(color, Color.white, 0.3f);
        float speed = flowSpeed * (super ? 1.7f : 1f);

        Vector2 obj = sr.bounds.center;
        Vector2 pl = player.position;
        Vector2 perp = Vector2.Perpendicular((obj - pl).normalized);
        float time = Time.time;
        int n = s.arrows.Length / 2;
        int used = 0;

        if (mutualRepel)
        {
            // İki taraftan ortaya doğru: ortada yavaşlayıp küçülür, birbirini iter
            Vector2 mid = Vector2.Lerp(pl, obj, 0.5f);
            for (int side = 0; side < 2; side++)
            {
                Vector2 start = side == 0 ? pl : obj;
                Vector2 flow = mid - start;
                Color col = side == 0 ? color : Color.Lerp(color, Color.white, 0.35f);
                for (int i = 0; i < n; i++)
                {
                    float raw = Mathf.Repeat(time * speed * 1.3f + i / (float)n + side * 0.5f / n, 1f);
                    float u = 1f - (1f - raw) * (1f - raw); // ortaya yaklaştıkça yavaşlar
                    float edge = Mathf.Sin(raw * Mathf.PI);
                    Vector2 p = Vector2.Lerp(start, mid, u) + perp * Mathf.Sin(raw * Mathf.PI * 2f - time * 8f) * waveAmount * 0.5f * edge;
                    float a = Mathf.Clamp01(raw * 4f) * (1f - Mathf.SmoothStep(0f, 1f, (raw - 0.85f) / 0.15f));
                    Place(s, used++, p, flow, raw > 0.7f, col, a * DistFade(p, pl));
                }
            }
        }
        else
        {
            Vector2 dir = towardPlayer ? pl - obj : obj - pl;
            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Repeat(time * speed + i / (float)n, 1f);
                Vector2 p = towardPlayer ? Vector2.Lerp(obj, pl, u) : Vector2.Lerp(pl, obj, u);
                float edge = Mathf.Sin(u * Mathf.PI); // uçlarda küçülüp sönsün
                p += perp * Mathf.Sin(u * Mathf.PI * 3f - time * 8f) * waveAmount * edge;
                Place(s, used++, p, dir, edge < 0.45f, color, Mathf.Clamp01(edge * 1.5f) * DistFade(p, pl));
            }
        }
        s.HideFrom(used, trailLen);
    }

    // Oyuncudan uzaklaştıkça saydamlaşma
    float DistFade(Vector2 p, Vector2 player)
    {
        float k = Mathf.Clamp01(Vector2.Distance(p, player) / Mathf.Max(0.01f, fadeDistance));
        return Mathf.Lerp(1f, farAlpha, k);
    }

    void Place(Stream s, int i, Vector2 p, Vector2 dir, bool small, Color col, float alpha)
    {
        var arrow = s.arrows[i];
        alpha = PixelArt.StepAlpha(alpha * col.a, AlphaSteps);
        if (alpha <= 0f)
        {
            arrow.enabled = false;
            for (int k = 0; k < trailLen; k++) s.trails[i * trailLen + k].enabled = false;
            return;
        }

        // 8 yöne yuvarla: çift = düz ok, tek = çapraz ok; ikisi de yalnızca 90°'lik katlarla döner
        int oct = Mathf.RoundToInt(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg / 45f);
        oct = ((oct % 8) + 8) % 8;
        bool diag = (oct & 1) == 1;
        arrow.sprite = small ? (diag ? smallDiag : smallStraight) : (diag ? bigDiag : bigStraight);
        arrow.transform.rotation = Quaternion.Euler(0f, 0f, (diag ? oct - 1 : oct) * 45f);
        int scale = Mathf.Max(1, Mathf.RoundToInt(dotSize / 0.15f));
        arrow.transform.localScale = new Vector3(scale, scale, 1f);
        arrow.transform.position = PixelArt.Snap(p);
        col.a = alpha;
        arrow.color = col;
        arrow.enabled = true;

        // iz: okun arkasında, ızgaraya oturan ve gittikçe sönen pikseller
        Vector2 step = OctStep(oct) * (-3f * scale / PPU);
        for (int k = 0; k < trailLen; k++)
        {
            var t = s.trails[i * trailLen + k];
            float ta = PixelArt.StepAlpha(alpha * Mathf.Pow(0.5f, k + 1), AlphaSteps);
            t.enabled = ta > 0f;
            if (!t.enabled) continue;
            t.transform.position = PixelArt.Snap(p + step * (k + 1.3f));
            t.transform.localScale = new Vector3(scale, scale, 1f);
            Color tc = col; tc.a = ta;
            t.color = tc;
        }
    }

    static Vector2 OctStep(int oct)
    {
        switch (oct)
        {
            case 0: return new Vector2(1, 0);
            case 1: return new Vector2(1, 1);
            case 2: return new Vector2(0, 1);
            case 3: return new Vector2(-1, 1);
            case 4: return new Vector2(-1, 0);
            case 5: return new Vector2(-1, -1);
            case 6: return new Vector2(0, -1);
            default: return new Vector2(1, -1);
        }
    }
}
