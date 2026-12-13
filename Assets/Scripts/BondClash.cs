
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Bağ çarpışması: iki oyuncu aynı hizada, birbirine dönük ve aralarında engel yokken
// ikisi de güç tuşuna basınca sertçe hızlanıp birbirine çarpar, sonra geri savrulur.
// Çarpışma anında On Clash çalışır (çarpışma noktası verilir).
public class BondClash : MonoBehaviour
{
    public Player playerOne;
    public Player playerTwo;
    public Key playerOnePowerKey = Key.Space;
    public Key playerTwoPowerKey = Key.RightShift;

    [Header("Yüz ifadeleri")]
    [Tooltip("Hızlanırken (sağa bakan, sola giderken aynalanır)")]
    public Sprite playerOneCharge;
    public Sprite playerTwoCharge;
    [Tooltip("Çarpınca")]
    public Sprite playerOneHit;
    public Sprite playerTwoHit;

    [Header("Koşullar")]
    [Tooltip("Bu mesafeden uzaktaysalar çalışmaz")]
    public float maxDistance = 12f;
    [Tooltip("Aynı hizada sayılmaları için en fazla yükseklik farkı")]
    public float sameLevelTolerance = 0.6f;
    public float cooldown = 0.8f;

    [Header("Hareket")]
    public float acceleration = 70f;
    public float maxSpeed = 24f;
    public float knockbackSpeed = 7f;
    public float knockbackUp = 6f;
    public float camShakeValue = 0.4f;
    [Tooltip("Çarpıştıktan sonra kontrolün geri gelmesine kadar geçen süre")]
    public float stunTime = 0.6f;

    public UnityEvent<Vector2> onClash;

    [Header("Süper çarpışma (iki oyuncu da şarjlıyken)")]
    [Tooltip("Mesafe sınırı kalkar; hız ve geri savrulma bu kadar katlanır")]
    public float superSpeedMultiplier = 1.8f;
    public UnityEvent<Vector2> onSuperClash;

    public bool IsClashing { get; private set; }
    public bool IsSuper { get; private set; }

    float nextAllowed;

    void Update()
    {
        if (playerOne == null) playerOne = Player.FindInScene(true);
        if (playerTwo == null) playerTwo = Player.FindInScene(false);

        if (IsClashing || Time.time < nextAllowed ||
            playerOne == null || playerTwo == null)
            return;

        if (!playerOne.enabled || !playerTwo.enabled)
            return;

        var kb = Keyboard.current;

        bool p1 =
            ((kb != null && kb[playerOnePowerKey].isPressed) ||
             PadInput.Power(true)) &&
            MagnetEnergy.CanUse(true);

        bool p2 =
            ((kb != null && kb[playerTwoPowerKey].isPressed) ||
             PadInput.Power(false)) &&
            MagnetEnergy.CanUse(false);

        if (!p1 || !p2)
            return;

        bool fresh =
            (kb != null &&
             (kb[playerOnePowerKey].wasPressedThisFrame ||
              kb[playerTwoPowerKey].wasPressedThisFrame)) ||
            PadInput.PowerDown(true) ||
            PadInput.PowerDown(false);

        if (!fresh)
            return;

        if (CanClash())
            StartCoroutine(Clash());
    }

    bool CanClash()
    {
        var r1 = playerOne.GetComponent<Rigidbody2D>();
        var r2 = playerTwo.GetComponent<Rigidbody2D>();

        Vector2 a = r1.position;
        Vector2 b = r2.position;

        if (Mathf.Abs(a.y - b.y) > sameLevelTolerance)
            return false;

        if (Mathf.Abs(r1.linearVelocity.y) > 0.5f ||
            Mathf.Abs(r2.linearVelocity.y) > 0.5f)
            return false;

        if (!MagnetCharge.BothCharged &&
            Vector2.Distance(a, b) > maxDistance)
            return false;

        var an1 = playerOne.GetComponent<PlayerCuteAnim>();
        var an2 = playerTwo.GetComponent<PlayerCuteAnim>();

        int toward1 = b.x > a.x ? 1 : -1;

        if (an1 == null || an2 == null ||
            an1.Facing != toward1 ||
            an2.Facing != -toward1)
            return false;

        // Aralarında engel var mı?
        foreach (var h in Physics2D.LinecastAll(a, b))
        {
            if (h.collider.isTrigger)
                continue;

            var rb = h.collider.attachedRigidbody;

            if (rb == r1 || rb == r2)
                continue;

            // BreakableCrate artık engel olarak değerlendirilir.
            // if (h.collider.GetComponentInParent<BreakableCrate>() != null) continue;

            return false;
        }

        return true;
    }

    class Actor
    {
        public Player p;
        public Rigidbody2D rb;
        public SpriteRenderer sr;
        public Collider2D col;
        public PlayerCuteAnim anim;
        public Sprite charge, hit;
        public int dir;
    }

    Actor Take(Player p, Sprite charge, Sprite hit)
    {
        var a = new Actor
        {
            p = p,
            rb = p.GetComponent<Rigidbody2D>(),
            sr = p.GetComponent<SpriteRenderer>(),
            col = p.GetComponent<Collider2D>(),
            anim = p.GetComponent<PlayerCuteAnim>(),
            charge = charge,
            hit = hit
        };

        p.enabled = false;

        if (a.anim != null)
            a.anim.enabled = false;

        return a;
    }

    void Release(Actor a)
    {
        a.sr.flipX = false;

        if (a.anim != null)
            a.anim.enabled = true;

        var energy = a.p.GetComponent<MagnetEnergy>();
        a.p.enabled = energy == null || !energy.Down;
    }

    IEnumerator Clash()
    {
        IsClashing = true;
        IsSuper = MagnetCharge.BothCharged;

        float boost = IsSuper
            ? Mathf.Max(1f, superSpeedMultiplier)
            : 1f;

        playerOne.clashing = true;
        playerTwo.clashing = true;

        var A = Take(playerOne, playerOneCharge, playerOneHit);
        var B = Take(playerTwo, playerTwoCharge, playerTwoHit);

        A.dir = B.rb.position.x > A.rb.position.x ? 1 : -1;
        B.dir = -A.dir;

        foreach (var x in new[] { A, B })
        {
            if (x.charge != null)
                x.sr.sprite = x.charge;

            x.sr.flipX = x.dir < 0;
        }

        // 1) Birbirine doğru sertçe hızlan
        float t0 = Time.time;
        bool hit = false;

        // BreakableCrate arama ve kırma kodu devre dışı.
        // var crates = FindObjectsByType<BreakableCrate>(FindObjectsSortMode.None);

        while (Time.time - t0 < (IsSuper ? 4f : 2f))
        {
            foreach (var x in new[] { A, B })
            {
                var v = x.rb.linearVelocity;

                v.x = Mathf.MoveTowards(
                    v.x,
                    x.dir * maxSpeed * boost,
                    acceleration * boost * Time.fixedDeltaTime
                );

                if (IsSuper && Random.value < 0.5f)
                {
                    PixelArt.Sparks(
                        x.sr.bounds.center,
                        x.sr,
                        MagnetCharge.ColorOf(x.p.isPlayerOne),
                        1,
                        2f,
                        0.4f,
                        0.3f
                    );
                }

                x.rb.linearVelocity = v;
            }

            yield return new WaitForFixedUpdate();

            /*
            // BREAKABLE CRATE INTERACTION DISABLED

            foreach (var crate in crates)
            {
                if (crate == null) continue;

                var cc = crate.GetComponent<Collider2D>();
                if (cc == null || !cc.enabled) continue;

                float cx = cc.bounds.center.x;

                if ((cx - A.rb.position.x) * (cx - B.rb.position.x) > 0f)
                    continue;

                foreach (var x in new[] { A, B })
                {
                    if (x.col != null &&
                        cc.bounds.max.y > x.col.bounds.min.y + 0.2f &&
                        Physics2D.Distance(x.col, cc).distance <= 0.1f)
                    {
                        crate.Break();
                        PadInput.Rumble(x.p.isPlayerOne, 0.7f, 0.5f, 0.2f);
                        break;
                    }
                }
            }
            */

            float gap =
                (A.col != null && B.col != null)
                ? Physics2D.Distance(A.col, B.col).distance
                : Mathf.Abs(A.rb.position.x - B.rb.position.x) - 1.2f;

            bool passed =
                (B.rb.position.x - A.rb.position.x) * A.dir <= 0f;

            if (gap <= 0.05f || passed)
            {
                hit = true;
                break;
            }
        }

        if (hit)
        {
            // 2) ÇARP!
            Vector2 point = (A.rb.position + B.rb.position) * 0.5f;

            foreach (var x in new[] { A, B })
            {
                if (x.hit != null)
                    x.sr.sprite = x.hit;

                x.sr.flipX = false;

                x.rb.linearVelocity = new Vector2(
                    -x.dir * knockbackSpeed,
                    knockbackUp * (IsSuper ? 1.3f : 1f)
                );
            }

            StartCoroutine(Burst(point + Vector2.up * 0.3f));

            PadInput.RumbleBoth(
                1f,
                IsSuper ? 1f : 0.7f,
                IsSuper ? 0.5f : 0.3f
            );

            StartCoroutine(Shake(
                camShakeValue * (IsSuper ? 1.8f : 1f),
                camShakeValue * (IsSuper ? 1.6f : 0.8f)
            ));

            if (IsSuper)
            {
                StartCoroutine(Burst(point + new Vector2(-0.9f, 1.1f)));
                StartCoroutine(Burst(point + new Vector2(0.9f, 1.1f)));

                PixelArt.Sparks(
                    point,
                    A.sr,
                    new Color32(255, 250, 200, 255),
                    24,
                    9f,
                    0.2f,
                    0.6f
                );

                MagnetCharge.ConsumeAll();
                onSuperClash?.Invoke(point);
            }

            onClash?.Invoke(point);

            // 3) Geri savrul, sersemle
            yield return new WaitForSeconds(stunTime);

            float t1 = Time.time;

            while (Time.time - t1 < 1f &&
                   (Mathf.Abs(A.rb.linearVelocity.y) > 0.1f ||
                    Mathf.Abs(B.rb.linearVelocity.y) > 0.1f))
            {
                yield return null;
            }
        }

        Release(A);
        Release(B);

        nextAllowed = Time.time + cooldown;

        IsClashing = false;
        IsSuper = false;

        playerOne.clashing = false;
        playerTwo.clashing = false;
    }

    // ---- Efektler ----

    static readonly string[] StarArt =
    {
        "....y....",
        "...yWy...",
        "...yWy...",
        "yyyWWWyyy",
        ".yWWWWWy.",
        "..yWWWy..",
        ".yWWyWWy.",
        ".yWy.yWy.",
        "yy.....yy"
    };

    Sprite starSprite, sparkSprite;

    static Sprite Art(string[] rows, float ppu)
    {
        int h = rows.Length;
        int w = rows[0].Length;

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                char ch = rows[h - 1 - y][x];

                Color c =
                    ch == 'y'
                    ? new Color32(255, 214, 40, 255)
                    : ch == 'W'
                    ? new Color32(255, 255, 220, 255)
                    : Color.clear;

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();

        return Sprite.Create(
            tex,
            new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f),
            ppu
        );
    }

    SpriteRenderer Spawn(Sprite s, Vector2 p)
    {
        var go = new GameObject("ClashFX");
        go.transform.position = p;

        var r = go.AddComponent<SpriteRenderer>();

        UnlitFX.Apply(r);
        r.sprite = s;

        var refSr = playerOne.GetComponent<SpriteRenderer>();

        r.sortingLayerID = refSr.sortingLayerID;
        r.sortingOrder = refSr.sortingOrder + 10;

        return r;
    }

    IEnumerator Burst(Vector2 p)
    {
        if (starSprite == null)
            starSprite = Art(StarArt, 8f);

        if (sparkSprite == null)
            sparkSprite = Art(new[] { "yy", "yy" }, 10f);

        var star = Spawn(starSprite, p);

        var sparks = new List<(SpriteRenderer r, Vector2 v)>();

        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.PI / 4f;

            sparks.Add((
                Spawn(sparkSprite, p),
                new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 4f
            ));
        }

        float dur = 0.5f;

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;

            star.transform.localScale = Vector3.one *
                (k < 0.25f
                    ? Mathf.Lerp(0f, 1.5f, k / 0.25f)
                    : Mathf.Lerp(1.5f, 1f, (k - 0.25f) / 0.75f));

            star.color = new Color(
                1f, 1f, 1f,
                k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f
            );

            foreach (var s in sparks)
            {
                s.r.transform.position = p + s.v * t;
                s.r.color = new Color(1f, 1f, 1f, 1f - k);
            }

            yield return null;
        }

        Destroy(star.gameObject);

        foreach (var s in sparks)
            Destroy(s.r.gameObject);
    }

    IEnumerator Shake(float dur, float amount)
    {
        var cam = Camera.main;

        if (cam == null)
            yield break;

        var follow = cam.GetComponent<CameraFollow2P>();

        if (follow != null)
        {
            follow.Shake(dur, amount);
            yield break;
        }

        Vector3 basePos = cam.transform.position;

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            cam.transform.position =
                basePos + (Vector3)(Random.insideUnitCircle * amount * (1f - t / dur));

            yield return null;
        }

        cam.transform.position = basePos;
    }
}
