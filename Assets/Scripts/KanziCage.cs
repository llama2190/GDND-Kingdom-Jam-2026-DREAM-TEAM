using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Kanzi'nin kafesi (boss dövüşü). LavaBoss kendisi kurar; sahneye elle eklemek gerekmez.
//  - Dövüş boyunca kafes zincirle havada asılı durur; Kanzi içinde başı önde, üzgün bekler (gözyaşı damlar,
//    boss yere vurdukça irkilir)
//  - Boss yenilince kafes zincirle yere iner ama kilitlidir
//  - Kurtarma: iki oyuncu da kafesin yanına gelip mıknatıs tuşunu birlikte basılı tutar; Kırmızı çeker, Mavi iter,
//    parmaklıklar titreyip kopar. Kanzi dışarı zıplar ve sevinir
public class KanziCage : MonoBehaviour
{
    const float PPU = 8f;           // kafes çizimi: 1 piksel = 1/8 birim
    const int W = 26, H = 24;       // piksel
    public float openSeconds = 1.5f;
    public float reach = 4f;        // oyuncuların kafese en fazla uzaklığı

    SpriteRenderer kanzi, frameSr, barsSr, backSr, chainSr;
    Transform body;                 // sallanan kısım (kafes + Kanzi)
    Vector3 kanziLocal, kanziScale;
    float groundY, progress, tearAt, flinch;
    bool lowered, opened;

    public bool Freed { get; private set; }

    public static KanziCage Create(Vector3 hangPos, float groundY, SpriteRenderer kanzi, SpriteRenderer reference, int order)
    {
        var go = new GameObject("Kanzi Cage");
        go.transform.position = hangPos;
        var c = go.AddComponent<KanziCage>();
        c.groundY = groundY;
        c.Build(kanzi, reference, order);
        return c;
    }

    static Sprite Make(System.Func<int, int, Color32> px, Vector2 pivot)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) tex.SetPixel(x, y, px(x, y));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, W, H), pivot, PPU);
    }

    static readonly Color32 Clear = new Color32(0, 0, 0, 0), Dark = new Color32(34, 30, 40, 255),
        Iron = new Color32(96, 100, 116, 255), Light = new Color32(160, 166, 184, 255);

    SpriteRenderer Layer(string n, Sprite s, int order, SpriteRenderer reference)
    {
        var g = new GameObject(n);
        g.transform.SetParent(body, false);
        var r = g.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(r);
        r.sprite = s;
        if (reference != null) r.sortingLayerID = reference.sortingLayerID;
        r.sortingOrder = order;
        return r;
    }

    void Build(SpriteRenderer k, SpriteRenderer reference, int order)
    {
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        var pivot = new Vector2(0.5f, 0f);

        // arka: koyu iç (derinlik)
        backSr = Layer("Back", Make((x, y) => (x >= 1 && x < W - 1 && y >= 2 && y < H - 4) ? new Color32(20, 16, 24, 150) : Clear, pivot), order, reference);
        // çerçeve: taban, tavan, askı halkası
        frameSr = Layer("Frame", Make((x, y) =>
        {
            if (y < 2) return y == 1 ? Iron : Dark;                                   // taban
            if (y >= H - 6 && y < H - 3) return y == H - 4 ? Light : (y == H - 5 ? Iron : Dark);   // tavan
            if (y >= H - 3 && Mathf.Abs(x - W / 2) <= 2 && !(y == H - 2 && Mathf.Abs(x - W / 2) <= 1)) return Dark; // halka
            if ((x == 0 || x == W - 1) && y < H - 3) return Dark;                    // köşe direkleri
            return Clear;
        }, pivot), order + 2, reference);
        // parmaklıklar (kurtarınca kopar)
        barsSr = Layer("Bars", Make((x, y) =>
        {
            if (y < 2 || y >= H - 6 || x == 0 || x == W - 1) return Clear;
            int m = x % 5;
            return m == 2 ? Iron : (m == 3 ? Dark : Clear);
        }, pivot), order + 3, reference);

        // zincir: tavandan yukarı
        var ct = new Texture2D(2, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        ct.SetPixels32(new[] { Dark, Dark, Iron, Dark, Dark, Dark, Dark, Iron });
        ct.Apply();
        var cg = new GameObject("Chain");
        cg.transform.SetParent(transform, false);
        chainSr = cg.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(chainSr);
        chainSr.sprite = Sprite.Create(ct, new Rect(0, 0, 2, 4), new Vector2(0.5f, 0f), PPU, 0, SpriteMeshType.FullRect);
        chainSr.drawMode = SpriteDrawMode.Tiled;
        chainSr.size = new Vector2(2f / PPU, 40f);
        if (reference != null) chainSr.sortingLayerID = reference.sortingLayerID;
        chainSr.sortingOrder = order;
        cg.transform.localPosition = new Vector3(0f, H / PPU - 0.15f, 0f);

        kanzi = k;
        if (kanzi != null)
        {
            kanzi.transform.SetParent(body, true);
            kanziScale = kanzi.transform.localScale;
            kanzi.sortingOrder = order + 1;
            if (reference != null) kanzi.sortingLayerID = reference.sortingLayerID;
            // ayakları tabana otursun
            float feet = kanzi.bounds.min.y - kanzi.transform.position.y;
            kanzi.transform.position = new Vector3(transform.position.x, transform.position.y + 2f / PPU - feet, 0f);
            kanziLocal = kanzi.transform.localPosition;
        }
    }

    // Boss yere vurduğunda çağrılır: Kanzi irkilir, kafes sallanır
    public void Flinch() { flinch = 1f; }

    void Update()
    {
        // asılıyken hafif salınım
        float swing = lowered ? 0f : Mathf.Sin(Time.time * 1.3f) * 2.5f + Mathf.Sin(Time.time * 23f) * flinch * 2f;
        float rattle = (lowered && !opened) ? Mathf.Sin(Time.time * 60f) * progress * 0.06f : 0f;
        body.localRotation = Quaternion.Euler(0f, 0f, swing);
        body.localPosition = new Vector3(rattle, 0f, 0f);
        flinch = Mathf.MoveTowards(flinch, 0f, Time.deltaTime * 1.5f);

        if (kanzi == null || opened) return;
        // üzgün: başı öne eğik, ağır ağır iç çeker; irkilince büzülür
        float sigh = Mathf.Sin(Time.time * 1.1f) * 0.02f;
        kanzi.transform.localRotation = Quaternion.Euler(0f, 0f, -7f + Mathf.Sin(Time.time * 0.7f) * 2f);
        kanzi.transform.localPosition = kanziLocal + new Vector3(Mathf.Sin(Time.time * 40f) * flinch * 0.04f, -0.06f + sigh, 0f);
        kanzi.transform.localScale = new Vector3(kanziScale.x, kanziScale.y * (0.93f - flinch * 0.08f), kanziScale.z);
        if (Time.time >= tearAt)
        {
            tearAt = Time.time + Random.Range(0.9f, 1.8f);
            var b = kanzi.bounds;
            PixelArt.Sparks(new Vector3(b.center.x + Random.Range(-0.3f, 0.3f), b.max.y - b.size.y * 0.3f), kanzi, new Color32(120, 200, 255, 255), 1, 0.4f, -2.2f, 0.7f);
        }
    }

    // Boss yenildi: kafesi indir, oyuncular açana kadar bekle
    public IEnumerator Release()
    {
        Vector3 p = transform.position;
        float v = 0f;
        yield return new WaitForSeconds(0.8f);
        while (p.y > groundY)
        {
            v = Mathf.Min(v + 14f * Time.deltaTime, 5f);
            p.y = Mathf.Max(groundY, p.y - v * Time.deltaTime);
            transform.position = p;
            yield return null;
        }
        lowered = true;
        Sfx.Play("platform_dunk", 0.7f);
        Shake(0.2f, 0.2f);
        PixelArt.Burst(new Vector3(p.x, groundY + 0.1f), frameSr, new Color32(170, 160, 140, 255), 8);

        var kb = Keyboard.current;
        while (progress < 1f)
        {
            bool both = true;
            for (int i = 0; i < 2; i++)
            {
                bool isP1 = i == 0;
                var pl = Player.FindInScene(isP1);
                var en = MagnetEnergy.Of(isP1);
                Key key = en != null ? en.PowerKey : (isP1 ? Key.Space : Key.RightShift);
                bool hold = pl != null && ((kb != null && kb[key].isPressed) || PadInput.Power(isP1)) && MagnetEnergy.CanUse(isP1)
                    && Mathf.Abs(pl.transform.position.x - p.x) <= reach;
                if (hold && Random.value < 0.35f)
                {
                    var b = barsSr.bounds;
                    PixelArt.Sparks(new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y)), barsSr, MagnetCharge.ColorOf(isP1), 1, 2.5f, 0.3f, 0.3f);
                }
                both &= hold;
            }
            progress = both ? progress + Time.deltaTime / Mathf.Max(0.1f, openSeconds) : Mathf.MoveTowards(progress, 0f, Time.deltaTime * 0.8f);
            yield return null;
        }

        // parmaklıklar kopar
        opened = true;
        barsSr.enabled = false;
        var bb = frameSr.bounds;
        PixelArt.Burst(bb.center, frameSr, Light, 16);
        PixelArt.Burst(bb.center, frameSr, Iron, 12);
        PixelArt.Sparks(bb.center, frameSr, new Color32(255, 250, 200, 255), 16, 6f);
        Sfx.Play("object_tink", 0.8f, 0.7f);
        Shake(0.3f, 0.3f);

        if (kanzi != null)
        {
            // dışarı zıpla: oyuncuların arasına doğru
            kanzi.transform.SetParent(null, true);
            kanzi.transform.rotation = Quaternion.identity;
            kanzi.transform.localScale = kanziScale;
            kanzi.sortingOrder += 4;
            var a = Player.FindInScene(true); var b2 = Player.FindInScene(false);
            float targetX = p.x - 2.4f;
            if (a != null && b2 != null) targetX = Mathf.Clamp((a.transform.position.x + b2.transform.position.x) * 0.5f, p.x - 4f, p.x + 4f);
            if (a != null && b2 != null && Mathf.Min(Mathf.Abs(a.transform.position.x - targetX), Mathf.Abs(b2.transform.position.x - targetX)) < 1.2f) targetX = p.x; // oyuncunun üstüne inme
            Vector3 from = kanzi.transform.position;
            float feet = kanzi.bounds.min.y - from.y;
            Vector3 to = new Vector3(targetX, groundY - feet, from.z);
            Sfx.Play("jump_boing", 0.6f, 1.2f);
            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                float k = t / 0.55f;
                kanzi.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.2f;
                yield return null;
            }
            kanzi.transform.position = to;
            Sfx.Play("hearts_tiriring", 0.8f);
            Freed = true;
            StartCoroutine(Celebrate(to));
        }
        Freed = true;
    }

    // Kurtulunca sevinçten zıplar
    IEnumerator Celebrate(Vector3 home)
    {
        while (kanzi != null)
        {
            Sfx.PlayRandom("joy_pop_", 6, 0.4f);
            PixelArt.Sparks(kanzi.bounds.center + Vector3.up * 0.8f, kanzi, new Color32(255, 120, 170, 255), 3, 2f, 1.2f, 0.6f);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                if (kanzi == null) yield break;
                kanzi.transform.position = home + Vector3.up * Mathf.Sin(t / 0.4f * Mathf.PI) * 0.7f;
                yield return null;
            }
            kanzi.transform.position = home;
            yield return new WaitForSeconds(0.15f);
        }
    }

    void Shake(float d, float a)
    {
        var f = Camera.main ? Camera.main.GetComponent<CameraFollow2P>() : null;
        if (f) f.Shake(d, a);
    }

    // Kafes inince: ne yapılacağını söyleyen ipucu ve dolum çubuğu
    void OnGUI()
    {
        if (!lowered || opened) return;
        PixelUI.Begin();
        PixelUI.Frame(new Rect(400, 850, 1120, 170));
        PixelUI.Text(new Rect(400, 880, 1120, 40), "FREE KANZI!", 5f, PixelUI.Gold);
        PixelUI.Text(new Rect(400, 932, 1120, 28), "Stand by the cage and hold <color=#ff6a5a>BOTH</color> <color=#6eb4ff>MAGNETS</color> together", 2.4f, PixelUI.Cream);
        var bar = new Rect(710, 974, 500, 16);
        PixelUI.Fill(new Rect(bar.x - 4, bar.y - 4, bar.width + 8, bar.height + 8), PixelUI.Ink);
        PixelUI.Fill(bar, new Color(0.25f, 0.22f, 0.3f));
        PixelUI.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(progress), bar.height), PixelUI.Gold);
        PixelUI.End();
    }
}
