using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Bölüm sonu: iki oyuncu da bu alana girince kontroller kapanır ve kutlama başlar.
//  1) Birbirlerine koşarlar
//  2) Havaya zıplayıp çak yaparlar: piksel yıldız patlar, ekran sarsılır
//  3) Çak çok sert! Geri seker, bir an şaşırırlar
//  4) Sonra ^ ^ gözlerle hoplayıp kalp saçarlar
// Kutlama bitince On Finished çalışır (sonraki bölüme geçiş vb. buraya bağlanabilir).
[RequireComponent(typeof(BoxCollider2D))]
public class LevelFinish : MonoBehaviour
{
    public Player playerOne;
    public Player playerTwo;

    [Header("Sevinç kareleri (eller havada, ^ ^ gözler)")]
    public Sprite playerOneCheer;
    public Sprite playerTwoCheer;

    [Header("Ayarlar")]
    public float walkSpeed = 4f;
    [Tooltip("Çak anında iki karakterin merkezleri arası mesafe")]
    public float highFiveDistance = 1.3f;
    public float jumpHeight = 1.3f;
    public int happyHops = 3;

    public UnityEvent onFinished;

    readonly HashSet<Player> inside = new HashSet<Player>();
    bool done;

    void Reset() { GetComponent<BoxCollider2D>().isTrigger = true; }

    void Awake()
    {
        // Sahnede elle bağlanmadıysa oyuncuları kendisi bulsun (yoksa bölüm sonu hiç tetiklenmez)
        if (playerOne == null) playerOne = Player.FindInScene(true);
        if (playerTwo == null) playerTwo = Player.FindInScene(false);
    }

    void OnTriggerEnter2D(Collider2D c)
    {
        var p = c.attachedRigidbody != null ? c.attachedRigidbody.GetComponent<Player>() : null;
        if (p == null) return;
        inside.Add(p);
        if (!done && inside.Contains(playerOne) && inside.Contains(playerTwo))
        {
            done = true;
            StartCoroutine(Celebrate());
        }
    }

    void OnTriggerExit2D(Collider2D c)
    {
        var p = c.attachedRigidbody != null ? c.attachedRigidbody.GetComponent<Player>() : null;
        if (p != null) inside.Remove(p);
    }

    class Actor
    {
        public Player player;
        public Rigidbody2D rb;
        public SpriteRenderer sr;
        public PlayerCuteAnim anim;
        public Sprite cheer, normal, fall, jump;
        public Sprite[] run;
        public Vector2 pos;
        public float groundY;
        public System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
    }

    Actor Make(Player p, Sprite cheer)
    {
        var a = new Actor { player = p, rb = p.GetComponent<Rigidbody2D>(), sr = p.GetComponent<SpriteRenderer>(), anim = p.GetComponent<PlayerCuteAnim>(), cheer = cheer };
        a.normal = a.sr.sprite;
        if (a.anim != null) { a.run = a.anim.runFrames; a.fall = a.anim.fallSprite; a.jump = a.anim.jumpSprite; }
        if (a.cheer == null) a.cheer = a.jump != null ? a.jump : a.normal;
        if (a.fall == null) a.fall = a.normal;
        p.enabled = false;
        foreach (var mb in p.GetComponents<MonoBehaviour>())
            if (mb != p && (mb is PlayerCuteAnim || mb.GetType().Name == "PlayerMagnetFX")) mb.enabled = false;
        foreach (var r in p.GetComponentsInChildren<SpriteRenderer>())
            if (r != a.sr && r.enabled) { r.enabled = false; a.hidden.Add(r); } // mıknatıs halkası açık kaldıysa gizle
        if (a.anim != null) a.sr.sprite = a.normal;
        a.sr.flipX = false;
        return a;
    }

    IEnumerator Celebrate()
    {
        var a1 = Make(playerOne, playerOneCheer);
        var a2 = Make(playerTwo, playerTwoCheer);

        // Havadaysalar yere insinler
        a1.rb.linearVelocity = new Vector2(0f, a1.rb.linearVelocity.y);
        a2.rb.linearVelocity = new Vector2(0f, a2.rb.linearVelocity.y);
        float t0 = Time.time;
        while (Time.time - t0 < 1.5f && (Mathf.Abs(a1.rb.linearVelocity.y) > 0.05f || Mathf.Abs(a2.rb.linearVelocity.y) > 0.05f || Time.time - t0 < 0.15f))
        {
            a1.rb.linearVelocity = new Vector2(0f, a1.rb.linearVelocity.y);
            a2.rb.linearVelocity = new Vector2(0f, a2.rb.linearVelocity.y);
            yield return new WaitForFixedUpdate();
        }
        foreach (var a in new[]{ a1, a2 })
        {
            a.rb.linearVelocity = Vector2.zero;
            a.rb.bodyType = RigidbodyType2D.Kinematic;
            a.pos = a.rb.position;
            a.groundY = a.pos.y;
        }

        Actor left = a1.pos.x <= a2.pos.x ? a1 : a2;
        Actor right = left == a1 ? a2 : a1;
        float mid = (left.pos.x + right.pos.x) * 0.5f;
        var cam = Camera.main;
        if (cam != null)
        {
            // Ortografikte orthographicSize; perspektifte (2.5D) z=0 düzleminde görünen yarı yükseklik
            float halfH = cam.orthographic
                ? cam.orthographicSize
                : Mathf.Abs(cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float half = halfH * cam.aspect;
            float cx = cam.transform.position.x;
            mid = Mathf.Clamp(mid, cx - half + highFiveDistance, cx + half - highFiveDistance);
        }
        float lx = mid - highFiveDistance * 0.5f, rx = mid + highFiveDistance * 0.5f;

        // 1) Birbirlerine koş
        float rt = 0f;
        while (Mathf.Abs(left.pos.x - lx) > 0.01f || Mathf.Abs(right.pos.x - rx) > 0.01f)
        {
            rt += Time.deltaTime;
            Step(left, lx, rt); Step(right, rx, rt);
            yield return null;
        }
        left.sr.sprite = left.normal; right.sr.sprite = right.normal;
        yield return new WaitForSeconds(0.25f);

        // 2) Zıpla ve çak!
        left.sr.sprite = left.cheer; right.sr.sprite = right.cheer;
        float dur = 0.5f; bool slapped = false;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float h = 4f * jumpHeight * k * (1f - k);
            if (!slapped && k >= 0.5f)
            {
                slapped = true;
                Sfx.Play("highfive_shak", 0.7f);
                float handY = Mathf.Max(left.groundY, right.groundY) + h + left.sr.bounds.extents.y * 0.6f;
                StartCoroutine(Burst(new Vector2(mid, handY)));
                StartCoroutine(Shake(0.25f, 0.15f));
            }
            // çaktıktan sonra elleri acıyormuş gibi geri sek
            float recoil = slapped ? Mathf.SmoothStep(0f, 0.5f, (k - 0.5f) * 2f) : 0f;
            Place(left, lx - recoil, left.groundY + h);
            Place(right, rx + recoil, right.groundY + h);
            yield return null;
        }
        Place(left, lx - 0.5f, left.groundY); Place(right, rx + 0.5f, right.groundY);

        // 3) Şaşkın an
        left.sr.sprite = left.fall; right.sr.sprite = right.fall;
        yield return Wiggle(left, right, 0.45f);

        // 4) Sevinçten hopla, kalp saç
        Sfx.Play("hearts_tiriring", 0.5f);
        for (int i = 0; i < happyHops; i++)
        {
            left.sr.sprite = left.cheer; right.sr.sprite = right.cheer;
            Sfx.PlayRandom("joy_pop_", 6, 0.45f);
            StartCoroutine(Heart(new Vector2(left.pos.x, left.groundY + left.sr.bounds.extents.y + 0.3f)));
            StartCoroutine(Heart(new Vector2(right.pos.x, right.groundY + right.sr.bounds.extents.y + 0.3f)));
            float hd = 0.32f;
            for (float t = 0f; t < hd; t += Time.deltaTime)
            {
                float k = t / hd;
                Place(left, left.pos.x, left.groundY + 2f * k * (1f - k));
                float k2 = Mathf.Clamp01((t - 0.06f) / hd); // mavi biraz geç hoplasın
                Place(right, right.pos.x, right.groundY + 2f * k2 * (1f - k2));
                yield return null;
            }
            Place(left, left.pos.x, left.groundY); Place(right, right.pos.x, right.groundY);
            left.sr.sprite = left.normal; right.sr.sprite = right.normal;
            yield return new WaitForSeconds(0.08f);
        }
        left.sr.sprite = left.cheer; right.sr.sprite = right.cheer;
        Debug.Log("Bölüm tamamlandı!");
        Sfx.Play("level_complete_jingle", 0.7f);
        onFinished?.Invoke();

        // Kutlamadan sonra kontrol oyunculara geri dönsün, yola devam edebilsinler
        yield return new WaitForSeconds(0.6f);
        Release(left);
        Release(right);

        // Sıradaki sahne yoksa (son bölüm ya da build listesinde olmayan sahne) oyun bitti: kapanış ekranı
        int next = SceneManager.GetActiveScene().buildIndex + 1;
        if (next <= 0 || next >= SceneManager.sceneCountInBuildSettings) EndScreen.Show();
        else SceneManager.LoadScene(next);
    }

    void Release(Actor a)
    {
        a.rb.bodyType = RigidbodyType2D.Dynamic;
        a.rb.linearVelocity = Vector2.zero;
        a.sr.sprite = a.normal;
        foreach (var r in a.hidden) if (r != null) r.enabled = true;
        foreach (var mb in a.player.GetComponents<MonoBehaviour>())
            if (mb is PlayerCuteAnim || mb.GetType().Name == "PlayerMagnetFX") mb.enabled = true;
        // Kutlama sırasında enerjisi bitip bayıldıysa kontrolü geri verme; MagnetEnergy uyanınca verir
        var energy = a.player.GetComponent<MagnetEnergy>();
        a.player.enabled = energy == null || !energy.Down;
    }

    void Step(Actor a, float targetX, float runTime)
    {
        float x = Mathf.MoveTowards(a.pos.x, targetX, walkSpeed * Time.deltaTime);
        if (a.run != null && a.run.Length > 0 && Mathf.Abs(x - targetX) > 0.001f)
            a.sr.sprite = a.run[(int)(runTime * 10f) % a.run.Length];
        Place(a, x, a.groundY);
    }

    void Place(Actor a, float x, float y)
    {
        a.pos = new Vector2(x, y);
        a.rb.position = a.pos;
        a.player.transform.position = new Vector3(x, y, a.player.transform.position.z);
    }

    IEnumerator Wiggle(Actor l, Actor r, float dur)
    {
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float s = Mathf.Sin(t * 60f) * 0.04f;
            l.player.transform.position = new Vector3(l.pos.x + s, l.pos.y, 0f);
            r.player.transform.position = new Vector3(r.pos.x - s, r.pos.y, 0f);
            yield return null;
        }
        Place(l, l.pos.x, l.pos.y); Place(r, r.pos.x, r.pos.y);
    }

    // ---- Efektler (piksel çizimler kodda üretilir) ----

    static readonly string[] StarArt = {
        "....y....",
        "...yWy...",
        "...yWy...",
        "yyyWWWyyy",
        ".yWWWWWy.",
        "..yWWWy..",
        ".yWWyWWy.",
        ".yWy.yWy.",
        "yy.....yy" };
    static readonly string[] HeartArt = {
        ".pp.pp.",
        "pWppppp",
        "ppppppp",
        ".ppppp.",
        "..ppp..",
        "...p..." };

    static Sprite Art(string[] rows, float ppu)
    {
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = rows[h - 1 - y][x];
                Color c = ch == 'y' ? new Color32(255, 214, 40, 255)
                        : ch == 'W' ? new Color32(255, 255, 220, 255)
                        : ch == 'p' ? new Color32(255, 105, 170, 255)
                        : Color.clear;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
    }

    Sprite starSprite, heartSprite, sparkSprite;

    SpriteRenderer Spawn(Sprite s, Vector2 p)
    {
        var go = new GameObject("FinishFX");
        go.transform.position = p;
        var r = go.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(r);
        r.sprite = s;
        var ref_ = playerOne.GetComponent<SpriteRenderer>();
        r.sortingLayerID = ref_.sortingLayerID;
        r.sortingOrder = ref_.sortingOrder + 10;
        return r;
    }

    IEnumerator Burst(Vector2 p)
    {
        if (starSprite == null) starSprite = Art(StarArt, 8f);
        if (sparkSprite == null) sparkSprite = Art(new[]{ "yy", "yy" }, 10f);
        var star = Spawn(starSprite, p);
        var sparks = new List<(SpriteRenderer r, Vector2 v)>();
        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.PI / 4f;
            sparks.Add((Spawn(sparkSprite, p), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 3.5f));
        }
        float dur = 0.6f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float sc = k < 0.25f ? Mathf.Lerp(0f, 1.4f, k / 0.25f) : Mathf.Lerp(1.4f, 1f, (k - 0.25f) / 0.75f);
            star.transform.localScale = Vector3.one * sc;
            star.transform.rotation = Quaternion.Euler(0f, 0f, k * 25f);
            star.color = new Color(1f, 1f, 1f, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
            foreach (var s in sparks)
            {
                s.r.transform.position = p + s.v * t;
                s.r.color = new Color(1f, 1f, 1f, 1f - k);
            }
            yield return null;
        }
        Destroy(star.gameObject);
        foreach (var s in sparks) Destroy(s.r.gameObject);
    }

    IEnumerator Heart(Vector2 p)
    {
        if (heartSprite == null) heartSprite = Art(HeartArt, 10f);
        var h = Spawn(heartSprite, p);
        float dur = 0.9f, sway = Random.Range(0f, 6f);
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            h.transform.position = p + new Vector2(Mathf.Sin(sway + t * 8f) * 0.15f, k * 1.2f);
            h.color = new Color(1f, 1f, 1f, 1f - k * k);
            yield return null;
        }
        Destroy(h.gameObject);
    }

    IEnumerator Shake(float dur, float amount)
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        var follow = cam.GetComponent<CameraFollow2P>();
        if (follow != null) { follow.Shake(dur, amount); yield break; }
        Vector3 basePos = cam.transform.position;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float a = amount * (1f - t / dur);
            cam.transform.position = basePos + (Vector3)(Random.insideUnitCircle * a);
            yield return null;
        }
        cam.transform.position = basePos;
    }
}
