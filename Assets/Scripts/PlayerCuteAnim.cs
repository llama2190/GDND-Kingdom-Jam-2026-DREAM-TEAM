using UnityEngine;

// Karakter animasyonu (kare kare):
//  - Yerde yürürken koşma kareleri
//  - Yükselirken zıplama karesi (eller havada)
//  - Düşerken korkmuş surat
//  - Dururken arada bir göz kırpma
//  - Bir süre hiç kıpırdamazsa düşünmeye başlar (eli çenede, kafasının üstünde düşünce balonu)
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
public class PlayerCuteAnim : MonoBehaviour
{
    [Header("Koşma")]
    [Tooltip("Sırayla oynatılan kareler")]
    public Sprite[] runFrames;
    [Tooltip("Yana dönük koşma kareleri (sağa bakan). Doluysa koşarken bunlar kullanılır, sola giderken aynalanır.")]
    public Sprite[] runFramesSide;
    [Tooltip("Saniyedeki kare sayısı")]
    public float runFps = 10f;
    [Tooltip("Bu hızın üstünde yürüyor sayılır")]
    public float walkThreshold = 0.2f;

    [Header("Havada")]
    public Sprite jumpSprite;
    public Sprite fallSprite;
    [Tooltip("Yerden bu kadar süre ayrı kalınca havada sayılır (küçük tümseklerde titremesin)")]
    public float airDelay = 0.06f;

    [Header("Düşünme")]
    [Tooltip("Sırayla gösterilen düşünme kareleri")]
    public Sprite[] thinkFrames;
    [Tooltip("Bu kadar saniye kıpırdamazsa düşünmeye başlar")]
    public float thinkDelay = 4f;
    public float thinkFrameTime = 1.1f;
    [Tooltip("Düşünce balonunun kafaya göre yeri")]
    public Vector2 bubbleOffset = new Vector2(0.75f, 1.75f);

    [Header("Göz kırpma")]
    public Sprite blinkSprite;
    public float minBlinkInterval = 2f;
    public float maxBlinkInterval = 5f;
    public float blinkDuration = 0.12f;
    [Range(0f, 1f)] public float doubleBlinkChance = 0.25f;

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    MagnetEnergy energy;
    Sprite normalSprite;
    float runTime, airTime, idleTime;

    // Son yürüdüğü yön: 1 sağ, -1 sol, 0 henüz yürümedi
    public int Facing { get; private set; }
    SpriteRenderer bubble;
    Sprite[] bubbleFrames;
    float nextBlink, blinkEnd, secondBlinkAt = -1f;
    readonly ContactPoint2D[] contacts = new ContactPoint2D[16];
    ContactFilter2D filter;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        normalSprite = sr.sprite;
        filter = new ContactFilter2D();
        filter.useTriggers = false;
        ScheduleBlink();
        LoadExtraFrames();
    }

    // ---- Ara kareler ----
    // Resources/Anim altındaki "çökme" kareleri (gövde 1 piksel aşağıda) koşu döngüsünü 3 kareden 6 kareye çıkarır,
    // yere inişte kısa bir ezilme ve dururken hafif bir nefes alma verir. Kareler yoksa eski davranış sürer.
    [Header("Ara kareler")]
    [Tooltip("6 karelik koşu döngüsünün hızı (kare/sn)")]
    public float smoothRunFps = 16f;
    public float landSquashTime = 0.1f;
    public float breathPeriod = 1.7f;
    Sprite[] runSeq, sideSeq;
    Sprite idleDown;
    bool wasInAir;
    float landUntil;

    void LoadExtraFrames()
    {
        var pl = GetComponent<Player>();
        if (pl == null) return;
        string c = pl.isPlayerOne ? "red" : "blue";
        idleDown = Resources.Load<Sprite>("Anim/" + c + "_idle_d");
        runSeq = BuildSeq(runFrames, c + "_run_");
        sideSeq = BuildSeq(runFramesSide, c + "_side_");
    }

    static Sprite[] BuildSeq(Sprite[] f, string prefix)
    {
        if (f == null || f.Length != 3) return null;
        var d0 = Resources.Load<Sprite>("Anim/" + prefix + "0_d");
        var d2 = Resources.Load<Sprite>("Anim/" + prefix + "2_d");
        if (d0 == null || d2 == null) return null;
        return new[] { f[0], d0, f[1], f[2], d2, f[1] }; // adım - basış - geçiş - adım - basış - geçiş
    }

    bool TouchingGround()
    {
        int n = rb.GetContacts(filter, contacts);
        float midY = col != null ? col.bounds.center.y : rb.position.y;
        for (int i = 0; i < n; i++)
            if (Mathf.Abs(contacts[i].normal.y) > 0.6f && contacts[i].point.y < midY) return true;
        return false;
    }

    void LateUpdate()
    {
        // baygınken düşünmez, kareyi MagnetEnergy seçer (baygın surat)
        if (energy == null) energy = GetComponent<MagnetEnergy>();
        if (energy != null && energy.Down) { idleTime = 0f; UpdateBubble(false); return; }

        Vector2 v = rb.linearVelocity;
        sr.flipX = false;
        if (Mathf.Abs(v.x) > walkThreshold) Facing = v.x > 0f ? 1 : -1;
        airTime = TouchingGround() ? 0f : airTime + Time.deltaTime;
        bool inAir = airTime > airDelay;

        bool moving = inAir || Mathf.Abs(v.x) > walkThreshold;
        idleTime = moving ? 0f : idleTime + Time.deltaTime;
        bool thinking = !moving && idleTime > thinkDelay && thinkFrames != null && thinkFrames.Length > 0;
        UpdateBubble(thinking);
        if (thinking)
        {
            float tt = idleTime - thinkDelay;
            sr.sprite = thinkFrames[(int)(tt / thinkFrameTime) % thinkFrames.Length];
            return;
        }

        if (wasInAir && !inAir) landUntil = Time.time + landSquashTime; // yere indi: kısa ezilme
        wasInAir = inAir;

        if (inAir)
        {
            runTime = 0f;
            Sprite s = v.y > 0.1f ? jumpSprite : fallSprite;
            sr.sprite = s != null ? s : normalSprite;
            return;
        }

        bool side = runFramesSide != null && runFramesSide.Length > 0;
        Sprite[] rf = side ? runFramesSide : runFrames;
        Sprite[] seq = side ? sideSeq : runSeq;
        bool smooth = seq != null;
        if (smooth) rf = seq;
        if (Mathf.Abs(v.x) > walkThreshold && rf != null && rf.Length > 0)
        {
            runTime += Time.deltaTime;
            sr.sprite = rf[(int)(runTime * (smooth ? smoothRunFps : runFps)) % rf.Length];
            sr.flipX = side && v.x < 0f;
            return;
        }

        runTime = 0f;
        if (IsBlinking()) { sr.sprite = blinkSprite; return; }
        bool down = idleDown != null && (Time.time < landUntil || Mathf.Repeat(Time.time + (rb.position.x * 0.37f), breathPeriod) < breathPeriod * 0.22f);
        sr.sprite = down ? idleDown : normalSprite;
    }

    // ---- Düşünce balonu ----
    static readonly string[] BubbleArt = {
        "..KKKKKKKK..",
        ".KWWWWWWWWK.",
        "KWWWWWWWWWWK",
        "KWW1WW2WW3WK",
        "KWWWWWWWWWWK",
        ".KWWWWWWWWK.",
        "..KKKKKKKK..",
        "...KKK......",
        "...KWK......",
        "...KKK......",
        "..KK........",
        "..KK........" };

    Sprite MakeBubble(int dots)
    {
        int h = BubbleArt.Length, w = BubbleArt[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = BubbleArt[h - 1 - y][x];
                Color c = Color.clear;
                if (ch == 'K') c = Color.black;
                else if (ch == 'W') c = Color.white;
                else if (ch >= '1' && ch <= '3') c = (ch - '0') <= dots ? Color.black : Color.white;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0f), 10f);
    }

    void UpdateBubble(bool show)
    {
        if (!show)
        {
            if (bubble != null) bubble.enabled = false;
            return;
        }
        if (bubble == null)
        {
            bubbleFrames = new[]{ MakeBubble(0), MakeBubble(1), MakeBubble(2), MakeBubble(3) };
            var go = new GameObject(name + "_ThoughtBubble");
            bubble = go.AddComponent<SpriteRenderer>();
            UnlitFX.Apply(bubble);
            bubble.sortingLayerID = sr.sortingLayerID;
            bubble.sortingOrder = sr.sortingOrder + 5;
        }
        bubble.enabled = true;
        float tt = idleTime - thinkDelay;
        bubble.sprite = bubbleFrames[(int)(tt / 0.4f) % bubbleFrames.Length];
        Vector3 p = transform.position;
        bubble.transform.position = new Vector3(p.x + bubbleOffset.x, p.y + bubbleOffset.y, p.z);
    }

    void OnDisable()
    {
        idleTime = 0f;
        if (bubble != null) bubble.enabled = false;
    }

    void OnDestroy()
    {
        if (bubble != null) Destroy(bubble.gameObject);
    }

    bool IsBlinking()
    {
        if (blinkSprite == null) return false;
        float t = Time.time;
        if (t >= nextBlink && blinkEnd < t)
        {
            blinkEnd = t + blinkDuration;
            secondBlinkAt = Random.value < doubleBlinkChance ? blinkEnd + 0.1f : -1f;
            ScheduleBlink();
        }
        if (secondBlinkAt > 0f && t >= secondBlinkAt)
        {
            blinkEnd = t + blinkDuration;
            secondBlinkAt = -1f;
        }
        return t < blinkEnd;
    }

    void ScheduleBlink()
    {
        nextBlink = Time.time + Random.Range(minBlinkInterval, maxBlinkInterval);
    }
}
