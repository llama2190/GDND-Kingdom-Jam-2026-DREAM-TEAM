using UnityEngine;
using UnityEngine.InputSystem;

// Demir golem: boss'un yanında dolaşan küçük düşman. LavaBoss kendisi doğurur; elle sahneye de konabilir.
//  - Yavaşça en yakın oyuncuya yürür, değeni öldürür. Normal mıknatıs onu kıpırdatamaz (çok ağır)
//  - İKİ oyuncu da şarjlıyken (MagnetCharger) Kırmızı Space'i basılı tutarsa golemi kendine çeker,
//    golem Kırmızı'nın önünde havada asılı kalır (bu sırada zararsız). Space bırakılırsa yere düşer
//  - Golem asılıyken Mavi Sağ Shift'e basarsa golemi BAM diye boss'a fırlatır (şarjlar harcanır).
//    Boss'a çarpan golem boss'u diz çöktürür; boss yoksa uçtuğu yöne gider ve parçalanır
//  - BondClash golemin üstünde patlarsa da parçalanır
// Görünüm: frames boşsa SpriteRenderer'daki sprite kullanılır; ikisi de demir renklerine çevrilir.
public class IronGolem : MonoBehaviour
{
    public Sprite[] frames;
    [Tooltip("Golemin dünya birimi cinsinden boyu")]
    public float height = 2.6f;
    public float walkSpeed = 1.1f;
    public float frameTime = 0.3f;
    [Tooltip("Kırmızı bu mesafeden çekebilir")]
    public float pullRange = 9f;
    public float pullSpeed = 18f;
    [Tooltip("Mavi bu mesafeden fırlatabilir")]
    public float launchRange = 10f;
    public float launchSpeed = 26f;
    [Tooltip("Yürürken bu x aralığından çıkmaz")]
    public float minX = -1000f, maxX = 1000f;
    [Tooltip("Boşsa sahnede aranır")]
    public LavaBoss boss;

    enum State { Walk, Pulled, Held, Dropped, Thrown, Dead }
    State state = State.Walk;

    SpriteRenderer sr;
    Sprite[] iron;
    float groundY, stateTime, holdSide = 1f, fallV;
    Vector2 vel;
    Player red, blue;
    bool hookedClash;

    public bool IsDead => state == State.Dead;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        groundY = transform.position.y;

        if (frames == null || frames.Length == 0) frames = sr.sprite != null ? new[] { sr.sprite } : new Sprite[0];
        iron = new Sprite[frames.Length];
        for (int i = 0; i < frames.Length; i++) iron[i] = PixelArt.Ironize(frames[i]);
        if (iron.Length == 0 || iron[0] == null) iron = new[] { PixelArt.Turret() }; // hiç sprite yoksa yer tutucu
        sr.sprite = iron[0];
        sr.color = Color.white;

        float h = iron[0].bounds.size.y;
        if (h > 0.001f) transform.localScale = Vector3.one * (height / h);

        if (boss == null) boss = FindFirstObjectByType<LavaBoss>();
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) bc.onClash.AddListener(OnClash);
        hookedClash = true;
    }

    void OnDestroy()
    {
        if (!hookedClash) return;
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) if (bc != null) bc.onClash.RemoveListener(OnClash);
    }

    void Update()
    {
        if (state == State.Dead) return;
        if (red == null) red = Player.FindInScene(true);
        if (blue == null) blue = Player.FindInScene(false);
        stateTime += Time.deltaTime;
        float dt = Time.deltaTime;

        switch (state)
        {
            case State.Walk:
                Walk(dt);
                KillTouching();
                TryPull();
                break;

            case State.Pulled:
                if (!RedHolding()) { Drop(); break; }
                transform.position = Vector3.MoveTowards(transform.position, HoldPoint(), pullSpeed * dt);
                if (Random.value < 0.5f) PixelArt.Sparks(sr.bounds.center, sr, MagnetCharge.ColorOf(true), 1, 2f);
                if (Vector2.Distance(transform.position, HoldPoint()) < 0.1f) SetState(State.Held);
                break;

            case State.Held:
                if (!RedHolding()) { Drop(); break; }
                // Kırmızının önünde hafifçe sallanarak asılı durur
                Vector3 hp = HoldPoint() + new Vector3(0f, Mathf.Sin(Time.time * 6f) * 0.08f, 0f);
                transform.position = Vector3.Lerp(transform.position, hp, 1f - Mathf.Exp(-20f * dt));
                sr.flipX = holdSide > 0f; // Kırmızıya bakar
                if (Random.value < 0.25f) PixelArt.Sparks(sr.bounds.center, sr, MagnetCharge.ColorOf(true), 1, 1.5f);
                TryLaunch();
                break;

            case State.Dropped:
                Fall(dt);
                if (stateTime > 1.2f && transform.position.y <= groundY + 0.001f) SetState(State.Walk);
                break;

            case State.Thrown:
                Fly(dt);
                break;
        }
    }

    // ------------------------------------------------ durumlar
    void SetState(State s) { state = s; stateTime = 0f; }

    void Walk(float dt)
    {
        Fall(dt);
        Player target = Nearest();
        if (target == null) return;
        float dx = target.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.2f) return;
        float dir = Mathf.Sign(dx);
        var p = transform.position;
        p.x = Mathf.Clamp(p.x + dir * walkSpeed * dt, minX, maxX);
        transform.position = p;
        sr.flipX = dir > 0f; // sprite sola bakar
        if (iron.Length > 0) sr.sprite = iron[(int)(Time.time / frameTime) % iron.Length];
    }

    void Fall(float dt)
    {
        var p = transform.position;
        if (p.y <= groundY) { fallV = 0f; return; }
        fallV -= 30f * dt;
        p.y = Mathf.Max(groundY, p.y + fallV * dt);
        transform.position = p;
        if (p.y <= groundY) { Shake(0.15f, 0.15f); PixelArt.Burst(new Vector3(p.x, groundY + 0.1f), sr, new Color32(150, 160, 178, 255), 5); }
    }

    void TryPull()
    {
        if (!MagnetCharge.BothCharged || !RedHolding()) return;
        if (Vector2.Distance(red.transform.position, sr.bounds.center) > pullRange) return;
        holdSide = Mathf.Sign(transform.position.x - red.transform.position.x);
        if (holdSide == 0f) holdSide = 1f;
        PixelArt.Sparks(sr.bounds.center, sr, MagnetCharge.ColorOf(true), 10, 4f);
        Shake(0.2f, 0.15f);
        SetState(State.Pulled);
    }

    void TryLaunch()
    {
        var kb = Keyboard.current;
        if (blue == null) return;
        var energy = MagnetEnergy.Of(false);
        Key key = energy != null ? energy.PowerKey : Key.RightShift;
        if (!((kb != null && kb[key].wasPressedThisFrame) || PadInput.PowerDown(false)) || !MagnetEnergy.CanUse(false) || !MagnetCharge.IsCharged(false)) return;
        if (Vector2.Distance(blue.transform.position, sr.bounds.center) > launchRange) return;

        Vector2 from = sr.bounds.center;
        Vector2 dir;
        if (boss != null && !boss.IsDefeated) dir = (boss.CorePosition - from).normalized;
        else dir = new Vector2(Mathf.Sign(from.x - blue.transform.position.x), 0.1f).normalized;
        if (Mathf.Abs(dir.x) < 0.3f) dir = new Vector2(Mathf.Sign(dir.x == 0f ? 1f : dir.x) * 0.3f, dir.y).normalized;
        vel = dir * launchSpeed;
        sr.flipX = vel.x > 0f;

        MagnetCharge.ConsumeAll();
        PixelArt.Sparks(from, sr, MagnetCharge.ColorOf(false), 16, 6f);
        PixelArt.Burst(from, sr, new Color32(255, 255, 255, 255), 6);
        Shake(0.35f, 0.35f);
        SetState(State.Thrown);
    }

    void Fly(float dt)
    {
        vel.y -= 6f * dt; // hafif kavis
        transform.position += (Vector3)(vel * dt);
        transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(vel.x) * stateTime * 540f);
        PixelArt.Sparks(sr.bounds.center, sr, MagnetCharge.ColorOf(false), 2, 1.5f, 0f, 0.25f);

        if (boss != null && boss.GolemHits(sr.bounds))
        {
            boss.OnGolemHit(sr.bounds.center);
            Shatter();
            return;
        }
        // duvar/zemin ya da çok uzun uçuş
        var c = (Vector2)sr.bounds.center;
        foreach (var hit in Physics2D.OverlapPointAll(c))
        {
            if (hit.isTrigger || hit.CompareTag("Player") || hit.transform.IsChildOf(transform)) continue;
            Shatter(); return;
        }
        if (stateTime > 2.5f || transform.position.y < groundY - 1f) Shatter();
    }

    void Drop()
    {
        transform.rotation = Quaternion.identity;
        fallV = 0f;
        SetState(State.Dropped);
    }

    public void Shatter()
    {
        if (state == State.Dead) return;
        SetState(State.Dead);
        Vector3 c = sr != null ? sr.bounds.center : transform.position;
        PixelArt.Burst(c, sr, new Color32(150, 162, 182, 255), 14);
        PixelArt.Burst(c, sr, new Color32(58, 64, 80, 255), 10);
        PixelArt.Sparks(c, sr, new Color32(120, 220, 255, 255), 8, 5f);
        Shake(0.3f, 0.3f);
        Destroy(gameObject);
    }

    // ------------------------------------------------ yardımcılar
    Vector3 HoldPoint()
    {
        // golemin ayakları Kırmızının göbek hizasının biraz altında, önünde
        var rp = red.transform.position;
        return new Vector3(rp.x + holdSide * (0.9f + sr.bounds.extents.x), rp.y - 0.7f, transform.position.z);
    }

    bool RedHolding()
    {
        if (red == null) return false;
        var kb = Keyboard.current;
        var energy = MagnetEnergy.Of(true);
        Key key = energy != null ? energy.PowerKey : Key.Space;
        return ((kb != null && kb[key].isPressed) || PadInput.Power(true)) && MagnetEnergy.CanUse(true);
    }

    Player Nearest()
    {
        Player best = null; float bd = float.MaxValue;
        foreach (var p in new[] { red, blue })
        {
            if (p == null) continue;
            float d = Mathf.Abs(p.transform.position.x - transform.position.x);
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }

    void KillTouching()
    {
        var b = sr.bounds;
        b.Expand(new Vector3(-b.size.x * 0.25f, -b.size.y * 0.1f, 0f)); // sprite kenarındaki boşluğu affet
        foreach (var p in new[] { red, blue })
        {
            if (p == null || p.clashing) continue;
            var c = p.GetComponent<Collider2D>();
            if (c == null) continue;
            var pb = c.bounds;
            if (b.min.x < pb.max.x && b.max.x > pb.min.x && b.min.y < pb.max.y && b.max.y > pb.min.y)
            {
                var gm = GameManager.FindInScene();
                if (gm != null) gm.Die(p);
                return;
            }
        }
    }

    void OnClash(Vector2 point)
    {
        if (state == State.Dead || state == State.Thrown) return;
        if (sr != null && Vector2.Distance(point, sr.bounds.center) <= Mathf.Max(2f, sr.bounds.extents.x + 1f)) Shatter();
    }

    void Shake(float d, float a)
    {
        var f = Camera.main ? Camera.main.GetComponent<CameraFollow2P>() : null;
        if (f) f.Shake(d, a);
    }
}
