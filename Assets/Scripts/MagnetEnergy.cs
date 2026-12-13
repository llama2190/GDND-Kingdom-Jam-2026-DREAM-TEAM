
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Magnet energy and player death/revival system.
[RequireComponent(typeof(Player))]
[DefaultExecutionOrder(100)]
public class MagnetEnergy : MonoBehaviour
{
    [Header("Energy")]
    [Tooltip("How many seconds the magnet can stay active at full energy")]
    public float maxSeconds = 5f;

    [Tooltip("Delay before energy starts regenerating")]
    public float regenDelay = 0.6f;

    [Tooltip("Time required to fully regenerate energy")]
    public float regenSeconds = 3f;

    [Header("Fainting")]
    public float reviveRadius = 2.5f;
    public float reviveSeconds = 1.2f;
    public float selfWakeSeconds = 6f;
    public Color grayTone = new Color(0.62f, 0.62f, 0.62f);
    public Sprite faintSprite;

    [Header("Death")]
    [Tooltip("If false, death immediately ends the game. If true, teammate revival is enabled.")]
    public bool canRevive = false;

    [Tooltip("Seconds before an unrevived player causes game over")]
    public float bleedOutSeconds = 12f;

    [Tooltip("Seconds required for teammate to revive a dead player")]
    public float deadReviveSeconds = 2f;

    public float Energy { get; private set; }

    public float Normalized =>
        maxSeconds > 0f ? Energy / maxSeconds : 1f;

    public bool Fainted { get; private set; }
    public bool Channeling { get; private set; }
    public bool Dead { get; private set; }

    public bool Down => Fainted || Dead;

    public float BleedNormalized =>
        bleedOutSeconds > 0f ? Mathf.Clamp01(bleed / bleedOutSeconds) : 1f;

    public float ReviveProgress => reviveProgress;

    static readonly Dictionary<bool, MagnetEnergy> byPlayer =
        new Dictionary<bool, MagnetEnergy>();

    const int Steps = 8;
    const float TopplTime = 0.28f;
    const int StarCount = 3;
    const int BleedDots = 12;

    Player player;
    Rigidbody2D rb;
    SpriteRenderer sr;
    MagnetEnergy partner;

    float sinceRelease;

    readonly Dictionary<Sprite, Sprite[]> tinted =
        new Dictionary<Sprite, Sprite[]>();

    readonly Dictionary<Sprite, Sprite> original =
        new Dictionary<Sprite, Sprite>();

    SpriteRenderer[] stars;

    float faintTime;
    float fallSide = 1f;

    bool landed;

    static Sprite starSprite;
    static Sprite ghostSprite;

    float bleed;
    float reviveProgress;
    float reviveTouched;

    SpriteRenderer ghost;
    SpriteRenderer[] bleedDots;

    bool sfxUsing;
    bool sfxFellOut;

    public Key PowerKey =>
        player != null && player.isPlayerOne
            ? Key.Space
            : Key.RightShift;

    static float FaintAngle(float t)
    {
        if (t < TopplTime)
        {
            float k = t / TopplTime;
            return 90f * k * k;
        }

        float u = t - TopplTime;

        return 90f
            - Mathf.Abs(Mathf.Sin(u * 14f)) * 14f * Mathf.Exp(-u * 7f)
            + Mathf.Sin(u * 2.2f) * 1.5f;
    }

    public static bool CanUse(bool isPlayerOne)
    {
        if (!byPlayer.TryGetValue(isPlayerOne, out var e) || e == null)
            return true;

        return !e.Down && !e.Channeling;
    }

    public static bool CanGlow(bool isPlayerOne)
    {
        return !byPlayer.TryGetValue(isPlayerOne, out var e)
            || e == null
            || !e.Down;
    }

    public static MagnetEnergy Of(bool isPlayerOne)
    {
        byPlayer.TryGetValue(isPlayerOne, out var e);
        return e;
    }

    void Awake()
    {
        player = GetComponent<Player>();
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();

        Energy = maxSeconds;

        byPlayer[player.isPlayerOne] = this;
    }

    void Start()
    {
        EnergyHUD.Ensure();
    }

    void OnDestroy()
    {
        if (byPlayer.TryGetValue(player.isPlayerOne, out var e) && e == this)
            byPlayer.Remove(player.isPlayerOne);

        if (stars != null)
            foreach (var st in stars)
                if (st != null)
                    Destroy(st.gameObject);

        if (ghost != null)
            Destroy(ghost.gameObject);

        if (bleedDots != null)
            foreach (var d in bleedDots)
                if (d != null)
                    Destroy(d.gameObject);
    }

    bool Holding()
    {
        var kb = Keyboard.current;

        return (kb != null && kb[PowerKey].isPressed)
            || PadInput.Power(player.isPlayerOne);
    }

    // Kill height detection.
    static float killY;
    static int killSceneHandle = -1;

    static float KillY()
    {
        var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

        if (sc.handle == killSceneHandle)
            return killY;

        killSceneHandle = sc.handle;

        float min = float.MaxValue;

        foreach (var c in FindObjectsByType<Collider2D>(
            FindObjectsSortMode.None))
        {
            if (!c.isTrigger &&
                c.GetComponentInParent<Player>() == null)
            {
                min = Mathf.Min(min, c.bounds.min.y);
            }
        }

        killY = min == float.MaxValue ? -100f : min - 15f;

        return killY;
    }

    void Update()
    {
        if (partner == null)
            partner = Of(!player.isPlayerOne);

        float dt = Time.deltaTime;

        // Falling out of the world.
        if (!Dead && transform.position.y < KillY())
        {
            if (!sfxFellOut)
            {
                sfxFellOut = true;
                Sfx.Play("fall_scared_iiih", 0.6f);
            }

            var gm = GameManager.FindInScene();

            if (gm != null)
                gm.Die(player);
            else
                ScreenFader.RestartLevel();

            // Only reposition the body if revival is possible.
            if (canRevive && Dead && partner != null && !partner.Dead)
            {
                Vector2 at = partner.rb.position + Vector2.up * 1.5f;

                rb.position = at;
                transform.position = at;
                rb.linearVelocity = Vector2.zero;
            }

            return;
        }

        bool holding = Holding();

        // Magnet sound.
        bool usingMagnet = holding && !Down && Time.timeScale > 0f;

        if (usingMagnet && !sfxUsing)
        {
            Sfx.Play(
                player.isPlayerOne ? "pull_on_vuuup" : "push_on_fuus",
                0.5f
            );
        }

        sfxUsing = usingMagnet;

        if (usingMagnet)
        {
            if (player.isPlayerOne)
                Sfx.Loop("magnet_p1", "pull_hum_loop", true, 0.25f);
            else
                Sfx.Loop("magnet_p2", "push_hum_loop", true, 0.25f);
        }

        // Teammate revival.
        // Dead players can only be revived if their own canRevive is true.
        Channeling =
            !Down &&
            holding &&
            partner != null &&
            partner.Down &&
            (!partner.Dead || partner.canRevive) &&
            Vector2.Distance(
                partner.transform.position,
                transform.position
            ) <= reviveRadius;

        if (Channeling)
        {
            if (partner.Dead)
            {
                partner.ReceiveRevive(
                    dt / Mathf.Max(0.05f, partner.deadReviveSeconds)
                );
            }
            else
            {
                partner.Receive(
                    dt * partner.maxSeconds /
                    Mathf.Max(0.05f, reviveSeconds)
                );
            }
        }

        // Dead player logic.
        if (Dead)
        {
            faintTime += dt;

            if (faintTime > 0.35f)
            {
                rb.SetRotation(
                    FaintAngle(faintTime - 0.35f) * -fallSide
                );
            }

            if (Time.time - reviveTouched > 0.1f)
            {
                bleed -= dt;

                reviveProgress = Mathf.Max(
                    0f,
                    reviveProgress - dt * 0.5f
                );

                if (bleed <= 0f)
                {
                    var gm = GameManager.FindInScene();

                    if (gm != null)
                        gm.GameOver();
                    else
                        ScreenFader.RestartLevel();
                }
            }

            return;
        }

        // Fainted player logic.
        if (Fainted)
        {
            faintTime += dt;

            rb.SetRotation(FaintAngle(faintTime) * -fallSide);

            if (!landed && faintTime >= TopplTime)
            {
                landed = true;

                if (sr != null)
                {
                    PixelArt.Burst(
                        new Vector3(
                            sr.bounds.center.x,
                            sr.bounds.min.y + 0.1f
                        ),
                        sr,
                        new Color32(170, 160, 140, 255),
                        6
                    );
                }

                var cam = Camera.main
                    ? Camera.main.GetComponent<CameraFollow2P>()
                    : null;

                if (cam)
                    cam.Shake(0.12f, 0.08f);
            }

            // Automatic recovery.
            if (selfWakeSeconds > 0f)
            {
                Energy = Mathf.Min(
                    maxSeconds,
                    Energy + dt * maxSeconds / selfWakeSeconds
                );

                if (Energy >= maxSeconds)
                    WakeUp();
            }

            return;
        }

        // Normal magnet energy consumption.
        if (holding)
        {
            sinceRelease = 0f;

            Energy = Mathf.Max(0f, Energy - dt);

            PadInput.Hum(player.isPlayerOne, 0.2f, 0.1f);

            if (Normalized < 0.35f)
            {
                float low = 1f - Normalized / 0.35f;

                bool beat = Mathf.Repeat(
                    Time.time,
                    Mathf.Lerp(0.6f, 0.22f, low)
                ) < 0.11f;
            }

            if (Energy <= 0f)
                Faint();
        }
        else
        {
            sinceRelease += dt;

            if (sinceRelease >= regenDelay)
            {
                Energy = Mathf.Min(
                    maxSeconds,
                    Energy + dt * maxSeconds /
                    Mathf.Max(0.05f, regenSeconds)
                );
            }
        }
    }

    // Receive teammate revival energy.
    void ReceiveRevive(float amount)
    {
        if (!Dead || !canRevive)
            return;

        reviveTouched = Time.time;

        reviveProgress += amount;

        if (Random.value < 0.4f && sr != null)
        {
            PixelArt.Sparks(
                sr.bounds.center,
                sr,
                new Color32(140, 255, 160, 255),
                1,
                2f
            );
        }

        if (reviveProgress >= 1f)
            Revive();
    }

    // Capacity reduction.
    public float CapacityLost { get; private set; }

    float fullSeconds = -1f;

    public void ReduceCapacity(float factor, float minSeconds)
    {
        if (fullSeconds < 0f)
            fullSeconds = maxSeconds;

        maxSeconds = Mathf.Max(
            Mathf.Min(minSeconds, maxSeconds),
            maxSeconds * factor
        );

        Energy = Mathf.Min(Energy, maxSeconds);

        CapacityLost = fullSeconds > 0f
            ? 1f - maxSeconds / fullSeconds
            : 0f;
    }

    // Death.
    public void Kill()
    {
        if (Dead)
            return;

        // INSTANT DEATH: revival disabled.
        if (!canRevive)
        {
            Dead = true;
            Fainted = false;
            Channeling = false;

            StopAllCoroutines();

            ShowStars(false);
            ShowGhost(false);

            player.enabled = false;

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }

            var gm = GameManager.FindInScene();

            if (gm != null)
                gm.GameOver();
            else
                ScreenFader.RestartLevel();

            return;
        }

        // EXISTING DEATH: revival enabled.
        Dead = true;

        if (!sfxFellOut)
            Sfx.Play("ouch_auv", 0.65f);

        PadInput.Rumble(
            player.isPlayerOne,
            1f,
            1f,
            0.5f
        );

        Fainted = false;
        Channeling = false;

        ShowStars(false);

        bleed = bleedOutSeconds;
        reviveProgress = 0f;
        faintTime = 0f;

        var anim = GetComponent<PlayerCuteAnim>();

        fallSide = anim != null && anim.Facing < 0
            ? -1f
            : 1f;

        player.enabled = false;

        rb.linearVelocity = new Vector2(
            -fallSide * 2.5f,
            10f
        );

        if (sr != null)
        {
            PixelArt.Burst(
                sr.bounds.center,
                sr,
                new Color32(255, 255, 255, 255),
                10
            );

            PixelArt.Burst(
                sr.bounds.center,
                sr,
                player.isPlayerOne
                    ? new Color32(255, 80, 70, 255)
                    : new Color32(80, 160, 255, 255),
                14
            );
        }

        var cam = Camera.main
            ? Camera.main.GetComponent<CameraFollow2P>()
            : null;

        if (cam)
            cam.Shake(0.35f, 0.35f);
    }

    // Death hit-stop.
    System.Collections.IEnumerator HitStop()
    {
        if (!ScreenFader.Busy)
            Time.timeScale = 0.05f;

        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            if (sr != null)
            {
                sr.color = Mathf.Repeat(t, 0.08f) < 0.04f
                    ? new Color(1f, 0.35f, 0.35f)
                    : Color.white;
            }

            yield return null;
        }

        if (sr != null)
            sr.color = Color.white;

        if (!ScreenFader.Busy)
            Time.timeScale = 1f;
    }

    // Revive a dead player.
    void Revive()
    {
        if (!canRevive)
            return;

        Dead = false;
        sfxFellOut = false;

        reviveProgress = 0f;

        Energy = maxSeconds * 0.5f;
        sinceRelease = 0f;

        rb.SetRotation(0f);
        rb.linearVelocity = new Vector2(0f, 8f);

        ShowGhost(false);

        player.enabled = true;

        if (sr != null)
        {
            PixelArt.Burst(
                sr.bounds.center,
                sr,
                new Color32(140, 255, 160, 255),
                12
            );

            PixelArt.Sparks(
                sr.bounds.center,
                sr,
                new Color32(255, 255, 255, 255),
                10,
                5f
            );
        }
    }

    // Recover a fainted player.
    void Receive(float amount)
    {
        if (!Fainted)
            return;

        Energy = Mathf.Min(maxSeconds, Energy + amount);

        if (Energy >= maxSeconds)
            WakeUp();
    }

    // Fainting.
    void Faint()
    {
        Fainted = true;

        Sfx.Play("ouch_wobble", 0.6f);

        Channeling = false;

        faintTime = 0f;
        landed = false;

        var anim = GetComponent<PlayerCuteAnim>();

        fallSide = anim != null && anim.Facing < 0
            ? -1f
            : 1f;

        player.enabled = false;

        rb.linearVelocity = new Vector2(
            0f,
            Mathf.Min(0f, rb.linearVelocity.y)
        );

        if (sr != null)
        {
            PixelArt.Burst(
                sr.bounds.max,
                sr,
                new Color32(255, 230, 90, 255),
                5
            );
        }
    }

    // Wake up after fainting.
    void WakeUp()
    {
        Fainted = false;

        sinceRelease = 0f;

        rb.SetRotation(0f);
        rb.linearVelocity = new Vector2(0f, 6f);

        ShowStars(false);

        player.enabled = true;

        if (sr != null)
        {
            PixelArt.Burst(
                sr.bounds.center,
                sr,
                player.isPlayerOne
                    ? new Color32(255, 120, 100, 255)
                    : new Color32(110, 180, 255, 255),
                10
            );
        }
    }

    void LateUpdate()
    {
        if (sr == null || sr.sprite == null)
            return;

        Sprite cur = sr.sprite;

        if (original.TryGetValue(cur, out var orig))
            cur = orig;

        if (Down && faintSprite != null)
        {
            cur = faintSprite;
            sr.flipX = false;
        }

        ShowStars(Fainted);
        ShowGhost(Dead);

        int level = Down
            ? Steps
            : Mathf.Clamp(
                Mathf.RoundToInt((1f - Normalized) * Steps),
                0,
                Steps
            );

        sr.sprite = level == 0
            ? cur
            : Tinted(cur, level);
    }

    // Create grayscale player sprites.
    Sprite Tinted(Sprite s, int level)
    {
        if (!tinted.TryGetValue(s, out var arr))
        {
            arr = new Sprite[Steps + 1];
            tinted[s] = arr;
        }

        if (arr[level] != null)
            return arr[level];

        var src = s.texture;

        var rt = RenderTexture.GetTemporary(
            src.width,
            src.height,
            0,
            RenderTextureFormat.ARGB32
        );

        Graphics.Blit(src, rt);

        var prev = RenderTexture.active;
        RenderTexture.active = rt;

        Rect r = s.textureRect;

        int x0 = Mathf.Clamp(
            Mathf.FloorToInt(r.x),
            0,
            src.width - 1
        );

        int y0 = Mathf.Clamp(
            Mathf.FloorToInt(r.y),
            0,
            src.height - 1
        );

        int w = Mathf.Clamp(
            Mathf.FloorToInt(r.width),
            1,
            src.width - x0
        );

        int h = Mathf.Clamp(
            Mathf.FloorToInt(r.height),
            1,
            src.height - y0
        );

        var tex = new Texture2D(
            w,
            h,
            TextureFormat.RGBA32,
            false
        )
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        tex.ReadPixels(
            new Rect(x0, src.height - y0 - h, w, h),
            0,
            0
        );

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        float k = (float)level / Steps;

        var px = tex.GetPixels();

        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];

            float l =
                c.r * 0.3f +
                c.g * 0.59f +
                c.b * 0.11f;

            var g = new Color(
                l * grayTone.r * 1.3f,
                l * grayTone.g * 1.3f,
                l * grayTone.b * 1.3f,
                c.a
            );

            px[i] = Color.Lerp(c, g, k);
        }

        tex.SetPixels(px);
        tex.Apply();

        var pivot = new Vector2(
            s.pivot.x / s.rect.width,
            s.pivot.y / s.rect.height
        );

        Sprite ns;

        try
        {
            ns = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                pivot,
                s.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect
            );
        }
        catch (System.Exception)
        {
            arr[level] = s;
            return s;
        }

        ns.name = s.name + "_gray" + level;

        arr[level] = ns;
        original[ns] = s;

        return ns;
    }

    // Stars above fainted player.
    void ShowStars(bool on)
    {
        if (!on)
        {
            if (stars != null)
            {
                foreach (var st in stars)
                    if (st != null)
                        st.enabled = false;
            }

            return;
        }

        if (stars == null || stars[0] == null)
        {
            if (starSprite == null)
                starSprite = MakeStar();

            stars = new SpriteRenderer[StarCount];

            for (int i = 0; i < StarCount; i++)
            {
                var g = new GameObject(name + "_DizzyStar");

                var r = g.AddComponent<SpriteRenderer>();

                UnlitFX.Apply(r);

                r.sprite = starSprite;
                r.sortingLayerID = sr.sortingLayerID;

                stars[i] = r;
            }
        }

        Vector2 up = transform.up;
        Vector2 right = transform.right;

        float half = sr.sprite != null
            ? sr.sprite.bounds.extents.y * Mathf.Abs(transform.lossyScale.y)
            : 1f;

        Vector2 c = (Vector2)sr.bounds.center + up * (half + 0.2f);

        float rx = 0.55f;
        float ry = 0.16f;

        for (int i = 0; i < StarCount; i++)
        {
            float a = faintTime * 4.5f + i * Mathf.PI * 2f / StarCount;

            float depth = Mathf.Sin(a);

            var st = stars[i];

            st.enabled = true;

            st.transform.position = PixelArt.Snap(
                c +
                right * (Mathf.Cos(a) * rx) +
                up * (depth * ry)
            );

            st.sortingOrder = sr.sortingOrder + (depth > 0f ? 3 : -1);

            st.transform.localScale = Vector3.one * (
                depth > 0f ? 2f : 1.5f
            );

            st.color = depth > 0f
                ? Color.white
                : new Color(0.8f, 0.8f, 0.8f, 0.85f);
        }
    }

    void OnDisable()
    {
        ShowStars(false);
    }

    static Sprite MakeStar()
    {
        string[] rows =
        {
            "...k...",
            "..kyk..",
            "kkkykkk",
            "kyywyyk",
            ".kyyyk.",
            "kyk.kyk",
            "kk...kk"
        };

        int h = rows.Length;
        int w = rows[0].Length;

        var tex = new Texture2D(
            w,
            h,
            TextureFormat.RGBA32,
            false
        )
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                char ch = rows[h - 1 - y][x];

                Color col =
                    ch == 'k' ? new Color32(60, 40, 20, 255) :
                    ch == 'y' ? new Color32(255, 214, 40, 255) :
                    ch == 'w' ? new Color32(255, 255, 230, 255) :
                    Color.clear;

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();

        return Sprite.Create(
            tex,
            new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f),
            16f
        );
    }

    // Floating ghost and bleed-out timer.
    void ShowGhost(bool on)
    {
        if (!on)
        {
            if (ghost != null)
                ghost.enabled = false;

            if (bleedDots != null)
            {
                foreach (var d in bleedDots)
                    d.enabled = false;
            }

            return;
        }

        if (ghost == null)
        {
            if (ghostSprite == null)
                ghostSprite = MakeGhost();

            ghost = new GameObject(name + "_Ghost")
                .AddComponent<SpriteRenderer>();

            UnlitFX.Apply(ghost);

            ghost.sprite = ghostSprite;
            ghost.sortingLayerID = sr.sortingLayerID;
            ghost.sortingOrder = sr.sortingOrder + 4;

            bleedDots = new SpriteRenderer[BleedDots];

            for (int i = 0; i < BleedDots; i++)
            {
                var d = new GameObject(name + "_BleedDot")
                    .AddComponent<SpriteRenderer>();

                UnlitFX.Apply(d);

                d.sprite = PixelArt.Pixel();
                d.sortingLayerID = sr.sortingLayerID;
                d.sortingOrder = sr.sortingOrder + 4;

                bleedDots[i] = d;
            }
        }

        Vector2 c = new Vector2(
            sr.bounds.center.x,
            sr.bounds.max.y + 0.9f +
            Mathf.Sin(Time.time * 2.5f) * 0.12f
        );

        ghost.enabled = true;
        ghost.transform.position = PixelArt.Snap(c);
        ghost.transform.localScale = Vector3.one * 2f;

        bool urgent =
            BleedNormalized < 0.3f &&
            Mathf.Repeat(Time.time, 0.4f) < 0.2f;

        ghost.color = new Color(
            1f,
            1f,
            1f,
            urgent ? 0.35f : 0.8f
        );

        Color own = player.isPlayerOne
            ? new Color32(255, 90, 80, 255)
            : new Color32(90, 175, 255, 255);

        int left = Mathf.CeilToInt(
            BleedNormalized * BleedDots
        );

        int revived = Mathf.FloorToInt(
            reviveProgress * BleedDots
        );

        for (int i = 0; i < BleedDots; i++)
        {
            float a =
                Mathf.PI * 0.5f -
                i * Mathf.PI * 2f / BleedDots;

            var d = bleedDots[i];

            d.transform.position = PixelArt.Snap(
                c + new Vector2(
                    Mathf.Cos(a),
                    Mathf.Sin(a)
                ) * 0.75f
            );

            if (i < revived)
            {
                d.enabled = true;
                d.color = new Color32(140, 255, 160, 255);
            }
            else
            {
                d.enabled = i < left;
                d.color = own;
            }
        }
    }

    static Sprite MakeGhost()
    {
        string[] rows =
        {
            "..kkkkk..",
            ".kwwwwwk.",
            "kwwwwwwwk",
            "kwkwwwkwk",
            "kwkwwwkwk",
            "kwwwwwwwk",
            "kwwwkwwwk",
            "kwwwwwwwk",
            "kwkwkwkwk",
            ".k.k.k.k."
        };

        int h = rows.Length;
        int w = rows[0].Length;

        var tex = new Texture2D(
            w,
            h,
            TextureFormat.RGBA32,
            false
        )
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                char ch = rows[h - 1 - y][x];

                tex.SetPixel(
                    x,
                    y,
                    ch == 'k'
                        ? new Color32(40, 44, 70, 255)
                        : ch == 'w'
                            ? new Color32(235, 245, 255, 255)
                            : (Color32)Color.clear
                );
            }
        }

        tex.Apply();

        return Sprite.Create(
            tex,
            new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f),
            16f
        );
    }
}
