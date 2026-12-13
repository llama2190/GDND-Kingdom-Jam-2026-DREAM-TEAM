using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Lav golemi boss'u (temel mekanikler).
// Döngü: boss saldırır -> oyuncular açık yaratır -> boss diz çöker -> iki oyuncu çekirdeğin altında çarpışır (BondClash) = 1 vuruş.
//  Faz 1: kolunu kaldırıp topuzu önce sağa, sonra sola çakar; soldaki vuruş yerde şok dalgası yollar (zıpla). Topuz saplanır; Kırmızı yakınında Space'i basılı tutarsa boss diz çöker.
//  Faz 2: yerden lav topu yuvarlar; Mavi geri saptırır. 2 isabette diz çöker.
//  Faz 3: ikisi sırayla (topuz, sonra lav topu).
// Demir golemler (varsayılan kapalı, maxIronGolems = 0): açılırsa boss küçük demir golemler doğurur (IronGolem). İki oyuncu şarjlıyken
//  Kırmızı golemi çeker, Mavi boss'a fırlatır; çarpan golem boss'u anında diz çöktürür.
// 3 vuruşta golem parçalanır, Bolt düşer. Boss'un pivotu ayak hizasında olmalı (zemin = transform.y).
public class LavaBoss : MonoBehaviour, IDeflectTarget
{
    [Header("Görünüm")]
    public Sprite[] frames;
    public Sprite hammerSprite;
    public Vector2 hammerHand = new Vector2(1.91f, 2.11f);
    public Vector2 grabHand = new Vector2(-2.36f, 2.08f);
    public float hammerReach = 6.1f;
    public Vector2 coreOffset = new Vector2(0f, 3.6f);
    public SpriteRenderer bolt;

    [Header("Vuruş kareleri (boşsa eski tek pozlu vuruş)")]
    public Sprite raiseFrame;
    public Sprite slamRightFrame;
    public Sprite slamLeftFrame;
    public Vector2 raiseHand = new Vector2(3.27f, 9.48f);
    public Vector2 slamRightHand = new Vector2(2.94f, 1.86f);
    public Vector2 slamLeftHand = new Vector2(-0.39f, 2.44f);

    [Header("Savaş")]
    public int hitsToWin = 3;
    public float bodyWidth = 3.4f;
    public float bodyHeight = 8.5f;
    public float kneelTime = 6f;
    public float arenaLeftX = -20f;
    public float arenaRightX = 12f;

    [Header("Topuz")]
    public float smashTelegraph = 0.8f;
    public float shockwaveSpeed = 11f;
    public float shockwaveHeight = 0.9f;
    public float stuckTime = 5f;
    public float pullRadius = 10f;
    public float pullTime = 0.8f;
    [Tooltip("Mavi yerdeyken gücü açıksa, topuzun indiği yere bu kadar yakınsa vuruşu geri iter")]
    public float blockRadius = 6f;
    [Tooltip("Açıkken eski davranış: topuz yere saplanır, Kırmızı çekerse golem sersemler. Kapalıyken sersemletmenin yolu Mavi'nin vuruşu geri itmesidir")]
    public bool redPullsMace = false;

    [Header("Lav topu")]
    [Tooltip("Kapalıyken golem lav topu yuvarlamaz; her turda topuzla saldırır")]
    public bool lavaBalls = false;
    public float ballSpeed = 7f;
    public float ballSize = 3f;
    public int ballsPerVolley = 3;
    public float ballInterval = 1.2f;
    public int deflectHitsToKneel = 2;
    public Key deflectKey = Key.RightShift;
    public float deflectRadius = 3.2f;

    [Header("Demir golemler")]
    [Tooltip("Aynı anda en fazla kaç demir golem (0 = hiç doğurmaz)")]
    public int maxIronGolems = 0;
    public float firstGolemDelay = 4f;
    public float golemSpawnInterval = 9f;
    public float ironGolemHeight = 2.6f;

    SpriteRenderer sr, hammerSr;
    Transform hammerPivot, core;
    float groundY, hammerAngle;
    int hits, ballHits, phase = 1;
    bool kneeling, kneelHit, stuck, dead;
    bool superHitDone;      // süren süper çarpışma zaten vurdu mu
    float harmlessUntil;    // süper vuruştan sonra gövde kısa süre zararsız (geri savrulan oyuncu ölmesin)
    int kneelBonus;         // diz çökmüşken gelen süper vuruşun ek hasarı
    BondClash[] clashes;
    KanziCage cage;         // Kanzi dövüş boyunca kafeste bekler; boss yenilince oyuncular kurtarır
    float shownHealth = 1f, barAlpha;
    bool lastBlocked;       // son topuz vuruşunu Mavi geri itti
    bool entering;          // giriş: golem henüz inmedi
    string introLine;       // girişte Kanzi'nin seslenişi
    Player p1, p2;
    Sprite poseFrame;   // null = yürüme döngüsü
    Vector2 hand;       // topuzu tutan yumruğun o anki yeri

    const int FaceDir = -1; // sprite sola bakar

    [Header("Hareket")]
    [Tooltip("Boss saldırılar arasında başlangıç yeri ile bu kadar solundaki nokta arasında yürür")]
    public float roamDistance = 9f;
    public float walkSpeed = 3f;
    [Range(0f, 1f)] public float roamChance = 0.45f;

    [Header("Yakalayıp fırlatma")]
    [Tooltip("İki oyuncu da gövdeye bu kadar yakınsa boss onları yakalayabilir")]
    public float grabRange = 3f;
    [Range(0f, 1f)] public float grabChance = 0.3f;

    [Header("Kırmızının yapışması")]
    [Tooltip("Kırmızı havadayken güç açıp çekirdeğe bu kadar yakınsa goleme yapışır")]
    public float latchRadius = 11f;
    public float latchCooldown = 3.5f;
    [Tooltip("Kaç yapışma bir vuruş eder")]
    public int latchesPerHit = 2;
    [Tooltip("Kırmızı'nın fırlattığı merminin gövdeye verdiği hasar (yapışma biriminde; latchesPerHit birim = 1 vuruş)")]
    public float bulletBodyDamage = 0.5f;
    [Tooltip("Aynı merminin kafaya verdiği hasar")]
    public float bulletHeadDamage = 1f;

    [Header("Omuzlar ve kafa")]
    [Tooltip("Omuzların üstüne çıkılabilir (gövde merkezine göre x, yerden y)")]
    public Vector2 shoulder = new Vector2(2.05f, 7.5f);
    [Tooltip("Omuz taşını (çizim + basılan yüz) omuz çizimine oturtmak için aşağı kaydırma")]
    public float shoulderDrop = 0.45f;
    public Vector2 shoulderSize = new Vector2(1.9f, 0.45f);
    [Tooltip("İki oyuncu kafanın iki yanında çarpışırsa kafa hasar alır: çarpışma noktası bu yüksekliğin üstünde olmalı (gövde yüksekliğinin oranı)")]
    [Range(0.4f, 1f)] public float headFrom = 0.6f;
    public float headHalfWidth = 3.4f;

    [Tooltip("Açıkken en alttaki iki kol basamağı da kurulur")]
    public bool lowArmSteps = false;
    [Tooltip("Kollardaki alt basamak (gövde merkezine göre x, yerden y); iki yanda simetrik")]
    public Vector2 armStepLow = new Vector2(3.9f, 2.5f);
    [Tooltip("Kollardaki üst basamak")]
    public Vector2 armStepHigh = new Vector2(3.0f, 5.0f);
    public Vector2 armStepSize = new Vector2(1.8f, 0.4f);

    [Header("Oyuncuya vuruş")]
    [Tooltip("Kapasitesinin bu kadarını kaybetmiş oyuncu bir sonraki vuruşta ölür")]
    [Range(0.1f, 1f)] public float lethalCapacityLost = 0.45f;
    readonly float[] hurtUntil = new float[2];

    SpriteMask mask;
    SpriteRenderer[] cracks;
    InteractableShine hammerShine;
    readonly float[] crackShown = new float[2];

    int face = -1;          // -1 sola, +1 sağa bakıyor (tüm gövde aynalanır)
    float baseScaleX = 1f, homeX;
    float chip;               // yapışmalardan biriken yarım hasar
    Player latched;         // o an goleme yapışık oyuncu (kırmızı)
    float latchT, nextLatch;
    Vector3 latchFrom;

    void Start()
    {
        groundY = transform.position.y;
        homeX = transform.position.x;
        baseScaleX = Mathf.Abs(transform.localScale.x);
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0) sr.sprite = frames[0];
        UnlitFX.Apply(sr);

        var col = gameObject.AddComponent<BoxCollider2D>(); // mermiler için
        col.isTrigger = true; col.size = new Vector2(bodyWidth, bodyHeight); col.offset = new Vector2(0f, bodyHeight * 0.5f);

        hammerPivot = new GameObject("HammerPivot").transform;
        hammerPivot.SetParent(transform, false);
        if (hammerSprite != null)
        {
            var h = new GameObject("Hammer"); h.transform.SetParent(hammerPivot, false);
            hammerSr = h.AddComponent<SpriteRenderer>(); hammerSr.sprite = hammerSprite; UnlitFX.Apply(hammerSr);
            hammerSr.sortingOrder = sr.sortingOrder - 1;
            Bounds b = hammerSprite.bounds;
            float k = (hammerReach + 0.6f) / b.size.y;
            h.transform.localScale = Vector3.one * k;
            h.transform.localRotation = Quaternion.Euler(0, 0, 180f);
            h.transform.localPosition = new Vector3(b.center.x * k, b.max.y * k - 0.35f, 0f);
            hammerShine = InteractableShine.Attach(h); // yalnızca yere saplıyken (Kırmızı çekebilirken) parlar
            if (hammerShine != null) { hammerShine.on = false; hammerShine.interval = 1.1f; hammerShine.strength = 0.8f; }
        }
        // omuzlar: üstüne çıkılabilen iki katı basamak
        for (int i = -1; i <= 1; i += 2)
        {
            var sh = new GameObject(i < 0 ? "ShoulderL" : "ShoulderR");
            sh.transform.SetParent(transform, false);
            sh.transform.localPosition = new Vector3(i * (shoulder.x + 0.35f), shoulder.y - shoulderDrop, 0f);
            Ledge(sh, new Vector2(shoulderSize.x + 0.9f, shoulderSize.y));
            // kollar: omuza çıkmadan önce basılan iki ara basamak (oyuncu bir zıplayışta ~4 birim yükselir; her basamak ~2,5 birim)
            for (int n = lowArmSteps ? 1 : 2; n <= 2; n++)
            {
                var arm = new GameObject((i < 0 ? "ArmStepL" : "ArmStepR") + n);
                arm.transform.SetParent(transform, false);
                Vector2 at = n == 1 ? armStepLow : armStepHigh;
                arm.transform.localPosition = new Vector3(i * at.x, at.y, 0f);
                Ledge(arm, armStepSize);
            }
        }
        BuildStars();
        BuildCracks();
        core = new GameObject("Core").transform;
        core.SetParent(transform, false);
        core.localPosition = coreOffset;

        hand = hammerHand;
        hammerAngle = DragAngle();
        if (bolt != null) cage = KanziCage.Create(new Vector3(transform.position.x - roamDistance - 5.5f, groundY + 8.2f, 0f), groundY, bolt, sr, sr.sortingOrder + 20);
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) bc.onClash.AddListener(OnClash);
        if (driftPlanks)
        {
            int o = sr.sortingOrder - 3;
            DriftPlank.Create(new Vector2(homeX - 10f, groundY + 3.6f), 4f, 3f, 1.4f, 0f, o);
            DriftPlank.Create(new Vector2(homeX - 19f, groundY + 5.6f), 4f, 3.5f, 1.2f, 2f, o);
            DriftPlank.Create(new Vector2(homeX + 9f, groundY + 4.2f), 3.5f, 2.5f, 1.3f, 4f, o);
        }
        StartCoroutine(Entrance());
    }

    // ------------------------------------------------ giriş
    // Arena önce boştur: oyuncular kafesteki Kanzi'yi fark eder, birkaç saniye sonra golem yukarıdan düşer.
    IEnumerator Entrance()
    {
        if (dropIntro)
        {
            entering = true;
            transform.position = new Vector3(homeX, groundY + dropHeight, 0f);
            yield return new WaitForSeconds(introQuiet);
            if (cage != null) cage.Flinch();
            introLine = "RED! BLUE! UP HERE!";
            yield return new WaitForSeconds(kanziBeat * 0.5f);
            if (cage != null) cage.Flinch();
            introLine = "WATCH OUT - IT'S COMING!";
            Shake(kanziBeat * 0.5f, 0.12f); // yaklaşan golemin uğultusu
            yield return new WaitForSeconds(kanziBeat * 0.5f);
            introLine = null;
            float v = 0f, y = groundY + dropHeight;
            while (y > groundY)
            {
                v += 90f * Time.deltaTime;
                y = Mathf.Max(groundY, y - v * Time.deltaTime);
                transform.position = new Vector3(homeX, y, 0f);
                yield return null;
            }
            Shake(0.9f, 0.9f);
            if (cage != null) cage.Flinch();
            Sfx.Play("object_tink", 0.9f, 0.5f);
            for (int i = -3; i <= 3; i++)
            {
                PixelArt.Burst(new Vector3(homeX + i * 1.1f, groundY + 0.2f, 0f), sr, new Color32(255, 140, 40, 255), 8);
                PixelArt.Sparks(new Vector3(homeX + i * 1.1f, groundY + 0.3f, 0f), sr, new Color32(255, 200, 90, 255), 4, 7f);
            }
            // tam altında kalan oyuncu ezilmez, kenara savrulur
            foreach (var p in Players())
            {
                if (Mathf.Abs(p.transform.position.x - homeX) > BW * 0.5f + 1.5f) continue;
                var rb = p.GetComponent<Rigidbody2D>();
                float dir = Mathf.Sign(p.transform.position.x - homeX); if (dir == 0f) dir = -1f;
                if (rb != null) rb.linearVelocity = new Vector2(dir * 12f, 10f);
            }
            harmlessUntil = Time.time + 2f;
            yield return new WaitForSeconds(0.9f);
            entering = false;
        }
        StartCoroutine(Fight());
        StartCoroutine(SpawnGolems(firstGolemDelay));
    }

    // Boyut: golemin Transform ölçeği. Yerel ölçülerin dünya karşılıkları bu çarpanla bulunur.
    float S => Mathf.Abs(transform.localScale.y);
    float BW => bodyWidth * S;
    float BH => bodyHeight * S;
    public bool IsDefeated => dead;
    public Vector2 CorePosition => core != null ? (Vector2)core.position : (Vector2)transform.position + coreOffset;

    // Fırlatılan demir golem boss'un gövdesine değiyor mu
    public bool GolemHits(Bounds b)
    {
        if (dead) return false;
        var body = new Rect(transform.position.x - BW * 0.5f, groundY, BW, BH);
        return body.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y));
    }

    // Fırlatılan golem çarptı: boss sarsılır ve hemen diz çöker (zaten çökmüşse sadece efekt)
    public void OnGolemHit(Vector3 position)
    {
        if (dead) return;
        PixelArt.Burst(position, sr, new Color32(255, 255, 255, 255), 10);
        PixelArt.Burst(position, sr, new Color32(255, 140, 40, 255), 14);
        PixelArt.Sparks(position, sr, new Color32(120, 220, 255, 255), 12, 6f);
        Shake(0.7f, 0.6f);
        if (kneeling) return;
        StopAllCoroutines();        // saldırı yarıda kesilir (şok dalgaları da söner)
        stuck = false;
        SetPose(null, false); hand = hammerHand;
        hammerAngle = DragAngle();
        StartCoroutine(Staggered());
    }

    IEnumerator Staggered()
    {
        StartCoroutine(SpawnGolems(golemSpawnInterval));
        yield return Kneel();
        if (!dead) StartCoroutine(Fight());
    }

    IEnumerator SpawnGolems(float firstDelay)
    {
        if (maxIronGolems <= 0) yield break;
        yield return new WaitForSeconds(firstDelay);
        while (!dead)
        {
            if (!kneeling && AliveGolems() < maxIronGolems) SpawnGolem();
            yield return new WaitForSeconds(golemSpawnInterval);
        }
    }

    int AliveGolems()
    {
        int n = 0;
        foreach (var g in FindObjectsByType<IronGolem>(FindObjectsSortMode.None)) if (!g.IsDead) n++;
        return n;
    }

    void SpawnGolem()
    {
        var go = new GameObject("Iron Golem");
        float x = transform.position.x + FaceDir * (BW * 0.5f + 1.5f);
        go.transform.position = new Vector3(x, groundY, 0f);
        var gsr = go.AddComponent<SpriteRenderer>();
        gsr.sortingLayerID = sr.sortingLayerID;
        gsr.sortingOrder = sr.sortingOrder + 1;
        gsr.sharedMaterial = sr.sharedMaterial;
        var g = go.AddComponent<IronGolem>();
        g.frames = frames;
        g.boss = this;
        g.height = ironGolemHeight;
        g.minX = arenaLeftX + 1f;
        g.maxX = transform.position.x - BW * 0.5f - 1f;
        PixelArt.Burst(new Vector3(x, groundY + 0.3f), sr, new Color32(255, 140, 40, 255), 10);
        Shake(0.2f, 0.2f);
    }

    void OnDestroy()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) if (bc != null) bc.onClash.RemoveListener(OnClash);
    }

    // ------------------------------------------------ döngü
    IEnumerator Fight()
    {
        yield return new WaitForSeconds(1.5f);
        BossHints.ResetFight();
        while (!dead)
        {
            FacePlayers();
            while (TestPassive && !dead) { FacePlayers(); yield return null; } // test: boss bekler
            if (Random.value < roamChance) { yield return Roam(); FacePlayers(); }
            if (BothClose() && Random.value < grabChance) { yield return GrabThrow(); FacePlayers(); }
            if (phase != 2 || !lavaBalls) yield return MaceAttack();
            if (dead) yield break;
            FacePlayers();
            if (lavaBalls && phase != 1) yield return BallVolley();
        }
    }

    // ------------------------------------------------ bakış, yürüyüş, yakalama
    // Oyuncuların çoğu hangi taraftaysa oraya döner (yalnızca saldırılar arasında çağrılır)
    void FacePlayers()
    {
        float sum = 0f; int n = 0;
        foreach (var p in Players()) { sum += p.transform.position.x - transform.position.x; n++; }
        if (n == 0 || Mathf.Abs(sum) < 0.5f) return;
        SetFace(sum < 0f ? -1 : 1);
    }

    void SetFace(int f)
    {
        face = f;
        var s = transform.localScale;
        s.x = baseScaleX * (f < 0 ? 1f : -1f);
        transform.localScale = s;
    }

    // Başlangıç yeri ile arenanın ortası arasında yürür; adımlarında yer sarsılır
    IEnumerator Roam()
    {
        float mid = homeX - roamDistance;
        float target = Mathf.Abs(transform.position.x - homeX) < 0.5f ? mid : homeX;
        if (Random.value < 0.3f) target = Mathf.Lerp(mid, homeX, Random.value);
        float step = 0f;
        while (!dead && Mathf.Abs(transform.position.x - target) > 0.02f)
        {
            var pos = transform.position;
            pos.x = Mathf.MoveTowards(pos.x, target, walkSpeed * Time.deltaTime);
            transform.position = pos;
            step += Time.deltaTime;
            if (step > 0.55f)
            {
                step = 0f; Shake(0.15f, 0.12f);
                PixelArt.Burst(new Vector3(pos.x, groundY + 0.15f), sr, new Color32(255, 140, 40, 255), 4);
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.25f);
    }

    bool Close(Player p)
    {
        if (p == null || p == latched) return false;
        float dx = p.transform.position.x - transform.position.x;
        return Mathf.Abs(dx) <= BW * 0.5f + grabRange * S && p.transform.position.y < groundY + BH;
    }

    bool BothClose()
    {
        var ps = Players();
        return ps.Length == 2 && Close(ps[0]) && Close(ps[1]) && MagnetEnergy.CanUse(true) && MagnetEnergy.CanUse(false);
    }

    // İki oyuncu da dibine girerse: kısa bir uyarıdan sonra yakınındakileri kapar, kaldırır ve uzağa fırlatır (öldürmez)
    IEnumerator GrabThrow()
    {
        if (raiseFrame != null) SetPose(raiseFrame, false);
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            sr.color = Color.Lerp(Color.white, new Color(1f, 0.9f, 0.4f), Mathf.PingPong(t * 8f, 1f));
            yield return null;
        }
        sr.color = Color.white;
        var grabbed = new System.Collections.Generic.List<Player>();
        foreach (var p in Players()) if (Close(p)) grabbed.Add(p);
        if (grabbed.Count == 0) { SetPose(null, false); yield break; } // kaçtılar

        Sfx.Play("platform_dunk", 0.6f, 1.3f);
        Shake(0.3f, 0.25f);
        var from = new Vector3[grabbed.Count];
        for (int i = 0; i < grabbed.Count; i++) from[i] = grabbed[i].transform.position;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            harmlessUntil = Time.time + 0.3f;
            for (int i = 0; i < grabbed.Count; i++)
            {
                if (grabbed[i] == null) continue;
                Vector3 hold = new Vector3(transform.position.x + face * (BW * 0.5f + 0.9f + i * 1.1f), groundY + 4.2f + i * 0.5f, 0f);
                Vector3 pos = Vector3.Lerp(from[i], hold, Mathf.SmoothStep(0f, 1f, t / 0.25f));
                pos += (Vector3)(Random.insideUnitCircle * 0.05f);
                grabbed[i].transform.position = pos;
                var rb = grabbed[i].GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
            yield return null;
        }
        for (int i = 0; i < grabbed.Count; i++)
        {
            if (grabbed[i] == null) continue;
            var rb = grabbed[i].GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = new Vector2(face * (13f + i * 3f), 13f);
            PixelArt.Burst(grabbed[i].transform.position, sr, new Color32(255, 200, 90, 255), 8);
            grabbed[i].StartCoroutine(ThrownImpact(grabbed[i])); // oyuncunun üstünde çalışır: boss sersemlese de sürer
        }
        harmlessUntil = Time.time + 1f;
        Sfx.Play("fall_scared_iiih", 0.5f);
        Shake(0.4f, 0.35f);
        SetPose(null, false);
        yield return new WaitForSeconds(0.6f);
    }

    // Fırlatılan oyuncu yere ya da duvara çarpınca sarsılır: ölmez, dövüşe devam eder ama güç kapasitesi azalır.
    [Header("Fırlatma hasarı")]
    [Tooltip("Her çarpışta güç kapasitesi bu oranla çarpılır")]
    [Range(0.3f, 1f)] public float throwCapacityFactor = 0.85f;
    [Tooltip("Kapasite bu saniyenin altına düşmez")]
    public float throwCapacityFloor = 2f;

    IEnumerator ThrownImpact(Player p)
    {
        var rb = p.GetComponent<Rigidbody2D>();
        yield return new WaitForSeconds(0.2f);
        float t = 0f;
        // yere inene ya da bir duvarda durana kadar bekle
        while (p != null && t < 3f && !p.IsGrounded && !(rb != null && t > 0.15f && Mathf.Abs(rb.linearVelocity.x) < 0.3f && Mathf.Abs(rb.linearVelocity.y) < 0.3f))
        { t += Time.deltaTime; yield return null; }
        if (p == null) yield break;

        var psr = p.GetComponent<SpriteRenderer>();
        Vector3 at = p.transform.position;
        PixelArt.Burst(at + Vector3.down * 0.8f, psr != null ? psr : sr, new Color32(200, 190, 170, 255), 10);
        PixelArt.Sparks(at, psr != null ? psr : sr, MagnetCharge.ColorOf(p.isPlayerOne), 8, 5f);
        Sfx.Play(p.isPlayerOne ? "ouch_auv" : "ouch_wobble", 0.8f);
        Shake(0.3f, 0.3f);
        var en = MagnetEnergy.Of(p.isPlayerOne);
        if (en != null) en.ReduceCapacity(throwCapacityFactor, throwCapacityFloor);

        // kısa sersemleme: yanıp söner
        for (float k = 0f; k < 0.8f && p != null && psr != null; k += Time.deltaTime)
        {
            psr.enabled = Mathf.PingPong(k * 14f, 1f) > 0.35f;
            yield return null;
        }
        if (psr != null) psr.enabled = true;
    }

    // ------------------------------------------------ hasar görünümü
    // Can azaldıkça gövdede içinden lav parlayan çatlaklar belirir (iki kademe) ve gövdeden kıvılcım dökülür.
    void BuildCracks()
    {
        mask = gameObject.AddComponent<SpriteMask>();
        mask.alphaCutoff = 0.1f;
        cracks = new SpriteRenderer[2];
        const int W = 64, H = 88; const float ppu = 10f;
        for (int n = 0; n < 2; n++)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[W * H];
            var rng = new System.Random(4711 + n * 97);
            int lines = n == 0 ? 6 : 9;
            for (int l = 0; l < lines; l++)
            {
                int x = rng.Next(10, W - 10), y = rng.Next(H / 3, H - 8);
                int len = rng.Next(12, 30), dx = rng.Next(2) == 0 ? -1 : 1;
                for (int k = 0; k < len && y > 2; k++)
                {
                    // koyu yarık, içinde parlayan lav: kalın başlar, uca doğru incelir
                    // ince koyu yarık; yalnızca başladığı kalın kısımda içinden lav parlar
                    bool glow = k < len / 2;
                    for (int g = -1; g <= 1; g++)
                    {
                        int gx = x + g; if (gx < 0 || gx >= W) continue;
                        bool coreLine = g == 0;
                        if (!coreLine && !glow) continue;
                        var col = coreLine ? (glow ? new Color32(255, 160, 50, 255) : new Color32(30, 12, 12, 255)) : new Color32(30, 12, 12, 255);
                        var cur = px[y * W + gx];
                        if (coreLine || cur.a == 0) px[y * W + gx] = col;
                    }
                    y--;
                    int r = rng.Next(10);
                    if (r < 4) x += dx; else if (r < 5) x -= dx;
                    if (r == 9) dx = -dx;
                    x = Mathf.Clamp(x, 1, W - 2);
                }
            }
            tex.SetPixels32(px); tex.Apply();
            var go = new GameObject("Cracks" + n);
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<SpriteRenderer>();
            c.sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), ppu);
            UnlitFX.Apply(c);
            c.sortingLayerID = sr.sortingLayerID; c.sortingOrder = sr.sortingOrder + 1;
            c.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            c.color = new Color(1f, 1f, 1f, 0f);
            cracks[n] = c;
        }
    }

    // Alttan ve yandan içinden geçilen, yalnızca üstüne basılan basamak
    void Ledge(GameObject go, Vector2 size)
    {
        var c = go.AddComponent<BoxCollider2D>();
        c.size = size; c.usedByEffector = true;
        var e = go.AddComponent<PlatformEffector2D>();
        e.useOneWay = true; e.surfaceArc = 150f; e.useSideFriction = false; e.useSideBounce = false;

        // Görünür taş çıkıntı: gövdeden dışarı uzanan bir kaya dili gibi çizilir. Gövde tarafı kalın, koyu ve
        // gövdenin içine doğru uzar (yapışık dursun); uca doğru incelir. Üst yüzü düz ve açık renk: basılan yer.
        const float ppu = 8f;
        const float root = 0.4f;                                   // gövdenin içine giren ek uzunluk (dünya birimi)
        int inner = go.transform.localPosition.x >= 0f ? -1 : 1;   // gövde hangi yanda (yerel x)
        int w = Mathf.Max(8, Mathf.RoundToInt((size.x + root) * ppu)), h = 6;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var rng = new System.Random(w * 31 + Mathf.RoundToInt(go.transform.localPosition.y * 10f));
        for (int x = 0; x < w; x++)
        {
            float t = inner < 0 ? 1f - x / (float)(w - 1) : x / (float)(w - 1);   // 0: uç, 1: gövde dibi
            int depth = Mathf.RoundToInt(Mathf.Lerp(3f, h, Mathf.Pow(t, 0.8f))) + (rng.Next(3) == 0 ? 1 : 0);
            depth = Mathf.Clamp(depth, 3, h);
            bool tip = t < 0.5f / (w - 1);
            for (int y = 0; y < h; y++)
            {
                int fromTop = h - 1 - y;
                Color32 col;
                if (fromTop >= depth || (tip && fromTop > 1)) col = new Color32(0, 0, 0, 0);
                else if (fromTop == depth - 1 || tip) col = new Color32(34, 20, 22, 255);                                   // alt kenar / uç: koyu çizgi
                else if (fromTop == 0) col = Color32.Lerp(new Color32(196, 150, 112, 255), new Color32(150, 108, 84, 255), t * t); // üst yüz: açık
                else if (fromTop == 1) col = rng.Next(5) == 0 ? new Color32(150, 104, 78, 255) : new Color32(128, 86, 66, 255);
                else if (t > 0.45f && fromTop >= 2 && rng.Next(9) == 0) col = new Color32(255, 150, 50, 255);                // dibe yakın lav damarı
                else col = Color32.Lerp(new Color32(96, 60, 52, 255), new Color32(58, 36, 36, 255), t);                     // gövdeye doğru koyulaşır
                tex.SetPixel(x, y, col);
            }
        }
        tex.Apply();
        var vis = new GameObject("Rock");
        vis.transform.SetParent(go.transform, false);
        vis.transform.localPosition = new Vector3(inner * root * 0.5f, size.y * 0.5f, 0f); // taşın üstü = basılan yüz; kök gövdeye girer
        var r = vis.AddComponent<SpriteRenderer>();
        r.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), ppu);
        UnlitFX.Apply(r);
        r.sortingLayerID = sr.sortingLayerID; r.sortingOrder = sr.sortingOrder - 2; // gövdenin arkasında: yalnızca dışarı taşan ucu görünür
    }

    // ------------------------------------------------ sersemleme yıldızları
    Transform starRoot;
    SpriteRenderer[] stars;

    void BuildStars()
    {
        string[] art = { "...#...", "...#...", ".#####.", "#######", ".#####.", ".##.##.", "#.....#" };
        var tex = new Texture2D(7, 7, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < 7; y++) for (int x = 0; x < 7; x++) tex.SetPixel(x, 6 - y, art[y][x] == '#' ? Color.white : Color.clear);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, 7, 7), new Vector2(0.5f, 0.5f), 11f);
        starRoot = new GameObject("StunStars").transform;
        stars = new SpriteRenderer[4];
        for (int i = 0; i < stars.Length; i++)
        {
            var go = new GameObject("Star" + i);
            go.transform.SetParent(starRoot, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sp; UnlitFX.Apply(r);
            r.sortingLayerID = sr.sortingLayerID;
            r.color = i % 2 == 0 ? new Color32(255, 225, 90, 255) : new Color32(255, 255, 255, 255);
            stars[i] = r;
        }
        starRoot.gameObject.SetActive(false);
    }

    // Sersemken kafanın üstünde dönen yıldızlar (elips yörünge: arkadakiler gövdenin arkasında kalır)
    void UpdateStars()
    {
        if (starRoot == null) return;
        bool show = kneeling && !dead;
        if (starRoot.gameObject.activeSelf != show) starRoot.gameObject.SetActive(show);
        if (!show) return;
        Vector3 top = transform.TransformPoint(new Vector3(0f, bodyHeight + 0.9f, 0f));
        for (int i = 0; i < stars.Length; i++)
        {
            float a = Time.time * 3.2f + i * Mathf.PI * 2f / stars.Length;
            float depth = Mathf.Sin(a);
            stars[i].transform.position = top + new Vector3(Mathf.Cos(a) * 2.2f, depth * 0.45f + Mathf.Sin(Time.time * 5f + i) * 0.08f, 0f);
            stars[i].transform.localScale = Vector3.one * (1f - depth * 0.25f);
            stars[i].sortingOrder = sr.sortingOrder + (depth < 0f ? 6 : -2);
            stars[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(a * 2f) * 15f);
        }
    }

    float Damage01 => Mathf.Clamp01((hits + chip / (float)Mathf.Max(1, latchesPerHit)) / Mathf.Max(1, hitsToWin));

    void UpdateDamageLook()
    {
        if (cracks == null) return;
        mask.sprite = sr.sprite;
        float d = Damage01, pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 5f);
        // Çatlaklar kalıcıdır: hasar arttıkça belirir, bir daha kaybolmaz (yalnızca lav parıltısı hafifçe nabız atar)
        crackShown[0] = Mathf.Max(crackShown[0], Mathf.InverseLerp(0.1f, 0.33f, d));
        crackShown[1] = Mathf.Max(crackShown[1], Mathf.InverseLerp(0.45f, 0.66f, d));
        for (int n = 0; n < 2; n++)
        {
            float g = 0.82f + 0.18f * pulse;
            cracks[n].color = new Color(g, g, g, crackShown[n]);
        }
        if (d > 0.15f && Random.value < d * 9f * Time.deltaTime)
        {
            Vector3 at = transform.position + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(1.5f, bodyHeight * 0.85f) * transform.localScale.y, 0f);
            PixelArt.Sparks(at, sr, new Color32(255, 150, 40, 255), 1, 1.5f, -0.6f, 0.6f);
        }
    }

    // ------------------------------------------------ oyuncuya vuruş
    // Topuz dalgası ya da gövde oyuncuyu öldürmez: havaya savurur, çarpınca güç kapasitesi azalır.
    // Kapasitesi iyice azalmış oyuncu ise bir sonraki vuruşta ölür.
    void Hurt(Player p, float fromX)
    {
        if (TestHarmless) return;
        if (p == null || p.clashing || p == latched) return;
        int i = p.isPlayerOne ? 0 : 1;
        if (Time.time < hurtUntil[i]) return;
        var en = MagnetEnergy.Of(p.isPlayerOne);
        if (en == null || en.Down || en.CapacityLost >= lethalCapacityLost) { Kill(p); return; }
        hurtUntil[i] = Time.time + 1.5f;
        var rb = p.GetComponent<Rigidbody2D>();
        float dir = Mathf.Sign(p.transform.position.x - fromX); if (dir == 0f) dir = face;
        if (rb != null) rb.linearVelocity = new Vector2(dir * 11f, 12f);
        PixelArt.Burst(p.transform.position, sr, new Color32(255, 200, 90, 255), 8);
        Shake(0.25f, 0.25f);
        p.StartCoroutine(ThrownImpact(p));
    }

    // Kafa vuruşu: iki oyuncu omuzlara çıkıp kafanın iki yanında çarpışırsa bir vuruş sayılır
    void HeadHit(Vector2 point)
    {
        PixelArt.Burst(point, sr, new Color32(255, 255, 255, 255), 16);
        PixelArt.Burst(point, sr, new Color32(255, 140, 40, 255), 18);
        Shake(0.7f, 0.6f);
        harmlessUntil = Time.time + 2f;
        if (kneeling) { kneelHit = true; return; }
        StopAllCoroutines();
        stuck = false;
        SetPose(null, false); hand = hammerHand; hammerAngle = DragAngle();
        StartCoroutine(HeadStagger());
    }

    IEnumerator HeadStagger()
    {
        hits += 1;
        if (hits >= hitsToWin) { yield return Defeat(); yield break; }
        phase = Mathf.Min(3, hits + 1);
        sr.color = new Color(1f, 0.6f, 0.5f);
        yield return new WaitForSeconds(1.2f);
        sr.color = Color.white;
        if (!dead) StartCoroutine(Fight());
    }

    // ------------------------------------------------ kırmızının yapışması
    // Kırmızı havadayken gücünü açıp çekirdeğe yaklaşırsa mıknatıs gibi goleme çekilir, kısa süre yapışır,
    // kıvılcımlar içinde hasar verir ve geri fırlar. latchesPerHit yapışma bir vuruş sayılır; şarjlıysa tek yapışma yeter.
    void UpdateLatch()
    {
        if (latched == null)
        {
            if (Time.time < nextLatch) return;
            if (p1 == null) p1 = Player.FindInScene(true);
            if (p1 == null || p1.IsGrounded || p1.clashing || !MagnetEnergy.CanUse(true)) return;
            var kb = Keyboard.current;
            if (!((kb != null && kb.spaceKey.isPressed) || PadInput.Power(true))) return;
            if (Vector2.Distance(p1.transform.position, core.position) > latchRadius) return;
            // Kafa sıkıştırmasıyla karışmasın: Kırmızı omuz hizasına yakınsa (tırmanıyor ya da omuzdan zıplıyor)
            // ya da Mavi de gücünü basılı tutuyorsa (çarpışmaya hazırlanıyorlar) yapışma tetiklenmez.
            if (p1.transform.position.y > groundY + (shoulder.y - 2f) * S) return;
            if (((kb != null && kb.rightShiftKey.isPressed) || PadInput.Power(false)) && MagnetEnergy.CanUse(false)) return;
            latched = p1; latchT = 0f; latchFrom = p1.transform.position;
            Sfx.Play("pull_on_vuuup", 0.7f, 1.2f);
            return;
        }

        const float stick = 0.75f;
        float fly = Mathf.Clamp(Vector2.Distance(latchFrom, core.position) / 30f, 0.2f, 0.4f); // uzaktan gelince uçuş biraz uzar
        latchT += Time.deltaTime;
        harmlessUntil = Mathf.Max(harmlessUntil, Time.time + 0.2f);
        float side = Mathf.Sign(latchFrom.x - core.position.x); if (side == 0f) side = face;
        Vector3 spot = core.position + new Vector3(side * (BW * 0.5f - 0.5f), -0.2f, 0f);
        var rb = latched.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (latchT < fly)
        {
            float k = latchT / fly;
            latched.transform.position = Vector3.Lerp(latchFrom, spot, k * k);
            PixelArt.Sparks(latched.transform.position, sr, new Color32(255, 90, 80, 255), 1, 2f, 0.2f, 0.25f);
        }
        else if (latchT < fly + stick)
        {
            if (latchT - Time.deltaTime < fly) // tam yapıştığı an
            {
                Shake(0.3f, 0.3f); Sfx.Play("object_tink", 0.8f, 0.8f);
                PixelArt.Burst(spot, sr, new Color32(255, 255, 255, 255), 10);
            }
            latched.transform.position = spot + (Vector3)(Random.insideUnitCircle * 0.06f);
            latched.transform.rotation = Quaternion.Euler(0f, 0f, side * 90f); // kutupları goleme dönük
            sr.color = Mathf.PingPong(latchT * 14f, 1f) > 0.5f ? new Color(1f, 0.55f, 0.5f) : Color.white;
            if (Random.value < 30f * Time.deltaTime)
            {
                PixelArt.Sparks(spot, sr, new Color32(255, 90, 80, 255), 2, 5f, 0.4f, 0.3f);
                PixelArt.Sparks(spot, sr, new Color32(255, 200, 90, 255), 1, 4f, 0.5f, 0.3f);
            }
        }
        else
        {
            var who = latched;
            EndLatch();
            if (rb != null) rb.linearVelocity = new Vector2(side * 9f, 11f);
            harmlessUntil = Time.time + 1.2f;
            PixelArt.Burst(spot, sr, new Color32(255, 255, 255, 255), 14);
            PixelArt.Burst(spot, sr, new Color32(255, 120, 30, 255), 16);
            Shake(0.5f, 0.45f);
            Sfx.Play("magnet_pop_" + Random.Range(1, 7), 0.9f, 0.8f);
            LatchDamage(MagnetCharge.ForceMultiplier(true) > 1.01f ? latchesPerHit : 1);
        }
    }

    void EndLatch()
    {
        if (latched != null) latched.transform.rotation = Quaternion.identity;
        latched = null;
        nextLatch = Time.time + latchCooldown;
        if (!kneeling) sr.color = Color.white;
    }

    void LatchDamage(float amount)
    {
        if (dead) return;
        chip += amount;
        if (chip < Mathf.Max(1, latchesPerHit)) return;
        chip = 0;
        if (kneeling) { kneelHit = true; return; } // Kneel() vuruşu kendi sayar
        hits += 1;
        if (hits >= hitsToWin)
        {
            StopAllCoroutines();
            stuck = false; SetPose(null, false);
            StartCoroutine(Defeat());
            return;
        }
        phase = Mathf.Min(3, hits + 1);
    }

    IEnumerator MaceAttack()
    {
        // önce sağa kısa bir vuruş, ardından oyunculara doğru asıl vuruş
        if (raiseFrame != null && slamRightFrame != null)
        {
            yield return Swing(1);
            yield return new WaitForSeconds(0.35f);
        }
        if (!redPullsMace) BossHints.Offer(BossHints.Kind.Mace, this);
        yield return Swing(-1);
        if (lastBlocked)
        {
            // Mavi topuzu geri itti: golem sersemler (yıldızlar), vurulabilir hale gelir
            BossHints.Solved(BossHints.Kind.Mace);
            SetPose(null, false); hand = hammerHand; hammerAngle = DragAngle();
            yield return Kneel();
            SetPose(null, false);
            yield return Move(hammerHand, DragAngle(), 0.4f);
            yield break;
        }
        float strike = hammerAngle;
        if (!redPullsMace)
        {
            // Kırmızı'nın topuzu çekmesi kapalı: topuz kısa süre yerde kalır, sonra geri alınır
            BossHints.Missed(BossHints.Kind.Mace);
            yield return new WaitForSeconds(0.9f);
            SetPose(null, false);
            yield return Move(hammerHand, DragAngle(), 0.5f);
            yield break;
        }

        // topuz saplı: Kırmızı çekerse diz çöker
        stuck = true;
        BossHints.Offer(BossHints.Kind.Mace, this);
        float t = 0f, pull = 0f;
        while (t < stuckTime && pull < pullTime)
        {
            t += Time.deltaTime;
            if (RedPulling()) { pull += Time.deltaTime * MagnetCharge.ForceMultiplier(true); if (Random.value < 0.3f) PixelArt.Burst(HammerTip(), sr, new Color32(255, 80, 80, 255), 1); }
            hammerPivot.localRotation = Quaternion.Euler(0, 0, strike + Mathf.Sin(Time.time * 40f) * pull * 4f);
            yield return null;
        }
        stuck = false;
        if (pull >= pullTime) BossHints.Solved(BossHints.Kind.Mace); else BossHints.Missed(BossHints.Kind.Mace);
        if (pull >= pullTime)
        {
            SetPose(null, false); hand = hammerHand; hammerAngle = DragAngle();
            yield return Kneel();
        }
        SetPose(null, false);
        yield return Move(hammerHand, DragAngle(), 0.5f);
    }

    // Kolu kaldırır, bekler, dir yönüne (-1 sol, +1 sağ) indirir; yere değdiği anda sarsıntı ve şok dalgası
    IEnumerator Swing(int dir)
    {
        bool posed = raiseFrame != null && (dir < 0 ? slamLeftFrame : slamRightFrame) != null;
        Vector2 top = posed ? raiseHand : hammerHand;
        Vector2 low = posed ? (dir < 0 ? slamLeftHand : slamRightHand) : hammerHand;
        float wind = posed ? (dir < 0 ? -50f : 20f) : FaceDir * 15f;
        if (posed) SetPose(raiseFrame, false);
        yield return Move(top, wind, dir < 0 ? smashTelegraph : smashTelegraph * 0.6f);
        if (posed) SetPose(dir < 0 ? slamLeftFrame : slamRightFrame, true);
        yield return Move(low, GroundAngle(low.y, dir), 0.12f);
        Vector3 tip = HammerTip();
        // Mavi'nin savunması: yerdeyken (zıplamadan) gücü açıksa ve topuzun indiği yere yakınsa topuzu geri iter,
        // şok dalgası çıkmaz.
        lastBlocked = BlueBlocks(tip);
        if (lastBlocked)
        {
            Shake(0.3f, 0.3f);
            Sfx.Play("push_on_fuus", 0.8f, 0.9f); Sfx.Play("object_tink", 0.8f, 0.7f);
            PixelArt.Burst(tip, sr, new Color32(255, 255, 255, 255), 12);
            PixelArt.Sparks(tip, sr, new Color32(90, 175, 255, 255), 16, 8f);
            if (p2 != null) PixelArt.Sparks(p2.transform.position + Vector3.up * 0.8f, sr, new Color32(90, 175, 255, 255), 8, 5f);
            harmlessUntil = Mathf.Max(harmlessUntil, Time.time + 1.2f);
            yield return Move(top, wind, 0.18f); // topuz geri seker
            yield break;
        }
        Shake(0.5f, 0.4f);
        if (cage != null) cage.Flinch();
        PixelArt.Burst(new Vector3(tip.x, groundY + 0.2f), sr, new Color32(255, 140, 40, 255), 12);
        StartCoroutine(Shockwave(tip.x, dir < 0 ? face : -face)); // yerel yön -> dünya yönü
    }

    void SetPose(Sprite frame, bool hammerInFront)
    {
        poseFrame = frame;
        if (hammerSr) hammerSr.sortingOrder = sr.sortingOrder + (hammerInFront ? 3 : -1);
    }

    // Yumruğu ve topuz açısını birlikte hedefe taşır
    IEnumerator Move(Vector2 toHand, float toAngle, float dur)
    {
        Vector2 fromHand = hand; float fromAngle = hammerAngle;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            hand = Vector2.Lerp(fromHand, toHand, k);
            hammerAngle = Mathf.Lerp(fromAngle, toAngle, k);
            yield return null;
        }
        hand = toHand; hammerAngle = toAngle;
    }

    IEnumerator BallVolley()
    {
        ballHits = 0;
        for (int i = 0; i < ballsPerVolley && !dead; i++)
        {
            RollBall();
            yield return new WaitForSeconds(ballInterval);
            if (ballHits >= deflectHitsToKneel) break;
        }
        yield return new WaitForSeconds(1.5f); // dönen toplar yetişsin
        if (ballHits >= deflectHitsToKneel) BossHints.Solved(BossHints.Kind.Ball); else BossHints.Missed(BossHints.Kind.Ball);
        if (ballHits >= deflectHitsToKneel) yield return Kneel();
    }

    IEnumerator Kneel()
    {
        kneeling = true; kneelHit = false; kneelBonus = 0;
        BossHints.Offer(BossHints.Kind.Dizzy, this);
        // Sersemleme: gövde küçülmez; öne eğilir, sendeler ve çekirdeği kızarıp söner (vurulabilir olduğu belli olsun)
        float lean = 0f;
        for (float t = 0f; t < kneelTime && !kneelHit; t += Time.deltaTime)
        {
            lean = Mathf.MoveTowards(lean, 1f, Time.deltaTime * 4f);
            transform.rotation = Quaternion.Euler(0f, 0f, -face * (7f * lean + Mathf.Sin(Time.time * 3f) * 1.5f));
            sr.color = Color.Lerp(new Color(1f, 0.8f, 0.7f), new Color(1f, 0.5f, 0.4f), Mathf.PingPong(Time.time * 3f, 1f));
            yield return null;
        }
        transform.rotation = Quaternion.identity; sr.color = Color.white;
        kneeling = false;
        if (kneelHit) BossHints.Solved(BossHints.Kind.Dizzy); else BossHints.Missed(BossHints.Kind.Dizzy);
        if (!kneelHit) yield break;
        hits += 1 + kneelBonus;
        Shake(0.4f, 0.3f);
        if (hits >= hitsToWin) { yield return Defeat(); yield break; }
        phase = Mathf.Min(3, hits + 1);
    }

    // Süper çarpışma (iki oyuncu da şarjlı, boss aralarında): oyunculardan biri gövdeden geçtiği an 2 vuruş sayılır.
    // Boss diz çökmemiş olsa da işler.
    void CheckSuperClash()
    {
        if (clashes == null) clashes = FindObjectsByType<BondClash>(FindObjectsSortMode.None);
        bool any = false;
        foreach (var bc in clashes)
        {
            if (bc == null || !bc.IsClashing || !bc.IsSuper) continue;
            any = true;
            if (superHitDone) continue;
            var body = new Rect(transform.position.x - BW * 0.5f, groundY, BW, BH);
            foreach (var p in Players())
            {
                var c = p.GetComponent<Collider2D>();
                if (c == null) continue;
                var b = c.bounds;
                if (!body.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y))) continue;
                superHitDone = true;
                // Gizli vuruş: golem sersemken, ikisi de şarjlıyken ve çarpışma kafa hizasındayken (omuzlardan) tek vuruşta biter
                if (kneeling && b.center.y >= groundY + BH * headFrom) { OneShot(b.center); break; }
                SuperHit(b.center);
                break;
            }
        }
        if (!any) superHitDone = false;
    }

    void OneShot(Vector3 position)
    {
        if (dead) return;
        Vector3 mid = new Vector3(transform.position.x, position.y + 1f, 0f);
        for (int i = 0; i < 3; i++)
        {
            PixelArt.Burst(mid + Vector3.up * (i - 1) * 1.5f, sr, new Color32(255, 255, 255, 255), 18);
            PixelArt.Sparks(mid, sr, i == 0 ? new Color32(255, 90, 80, 255) : i == 1 ? new Color32(90, 175, 255, 255) : new Color32(255, 214, 90, 255), 18, 9f);
        }
        Shake(1.2f, 0.9f);
        StopAllCoroutines();
        kneeling = false; stuck = false;
        transform.rotation = Quaternion.identity; sr.color = Color.white;
        SetPose(null, false);
        hits = hitsToWin;
        StartCoroutine(Defeat());
    }

    // Kırmızı'nın yakalayıp fırlattığı taret mermisi: küçük hasar. Kafaya isabet (zor olan) iki katı sayar.
    public void OnBulletHit(Vector3 position)
    {
        if (dead || entering) return;
        bool head = position.y >= groundY + BH * headFrom;
        PixelArt.Burst(position, sr, new Color32(255, 255, 255, 255), head ? 10 : 6);
        PixelArt.Sparks(position, sr, new Color32(255, 150, 90, 255), head ? 8 : 4, 5f);
        Shake(head ? 0.3f : 0.15f, head ? 0.3f : 0.15f);
        Sfx.Play("object_tink", 0.6f, head ? 0.7f : 1f);
        LatchDamage(head ? bulletHeadDamage : bulletBodyDamage);
    }

    void SuperHit(Vector3 position)
    {
        if (dead) return;
        Vector3 mid = new Vector3(transform.position.x, position.y + 1.5f, 0f);
        PixelArt.Burst(mid, sr, new Color32(255, 255, 255, 255), 16);
        PixelArt.Burst(mid, sr, new Color32(255, 140, 40, 255), 20);
        PixelArt.Sparks(mid, sr, new Color32(255, 90, 80, 255), 14, 7f);
        PixelArt.Sparks(mid, sr, new Color32(90, 175, 255, 255), 14, 7f);
        Shake(0.8f, 0.7f);
        harmlessUntil = Time.time + 2.5f;
        if (kneeling) { kneelBonus = 1; kneelHit = true; return; } // Kneel() sayar: 1 + 1 = 2 vuruş
        StopAllCoroutines();        // saldırı yarıda kesilir
        stuck = false;
        SetPose(null, false); hand = hammerHand; hammerAngle = DragAngle();
        StartCoroutine(SuperStagger());
    }

    IEnumerator SuperStagger()
    {
        hits += 2;
        if (hits >= hitsToWin) { yield return Defeat(); yield break; }
        phase = Mathf.Min(3, hits + 1);
        // kısa sersemleme: kızarır, sonra dövüşe döner
        sr.color = new Color(1f, 0.6f, 0.5f);
        yield return new WaitForSeconds(1.2f);
        sr.color = Color.white;
        if (!dead) StartCoroutine(Fight());
    }

    IEnumerator Defeat()
    {
        dead = true;
        if (latched != null) EndLatch();
        if (cracks != null) foreach (var c2 in cracks) c2.enabled = false;
        if (starRoot != null) starRoot.gameObject.SetActive(false);
        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) if (r.name == "Rock") r.enabled = false; // basamak taşları
        foreach (var c3 in GetComponentsInChildren<Collider2D>()) c3.enabled = false;
        for (int i = 0; i < 4; i++) PixelArt.Burst(core.position, sr, new Color32(255, 120, 30, 255), 12);
        Shake(1f, 0.5f);
        sr.enabled = false;
        if (hammerSr) hammerSr.enabled = false;
        foreach (var g in FindObjectsByType<IronGolem>(FindObjectsSortMode.None)) g.Shatter();
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
        // Kafes yere iner; iki oyuncu mıknatıslarıyla parmaklıkları açınca Kanzi kurtulur
        if (cage != null) yield return cage.Release();
        // Oyunun sonu: Kanzi kurtuldu, kısa bir sevinçten sonra kapanış ekranı
        yield return new WaitForSeconds(3.5f);
        EndScreen.Show();
    }

    // ------------------------------------------------ saldırı parçaları
    IEnumerator Shockwave(float x, int dir)
    {
        while (x > arenaLeftX && x < arenaRightX && !dead)
        {
            x += dir * shockwaveSpeed * Time.deltaTime;
            if (Random.value < 0.5f) PixelArt.Burst(new Vector3(x, groundY + 0.2f), sr, new Color32(255, 160, 50, 255), 1);
            foreach (var p in Players())
            {
                var c = p.GetComponent<Collider2D>();
                if (c == null) continue;
                var b = c.bounds;
                if (b.min.y < groundY + shockwaveHeight && Mathf.Abs(b.center.x - x) < b.extents.x + 0.3f) Hurt(p, x - dir);
            }
            yield return null;
        }
    }

    void RollBall()
    {
        var blue = Player.FindInScene(false);
        var go = new GameObject("LavaBall");
        go.transform.position = new Vector3(transform.position.x + face * 2.8f, groundY + 0.15f * ballSize + 0.12f, 0f);
        go.transform.localScale = Vector3.one * ballSize;
        go.AddComponent<MagnetBullet>().InitCustom(blue ? blue.transform : null, deflectKey, deflectRadius,
            new Vector2(face * ballSpeed, 0f), sr, new Color(1f, 0.5f, 0.1f));
        BossHints.Offer(BossHints.Kind.Ball, this);
    }

    public void OnDeflectedHit(Vector3 position)
    {
        if (dead || kneeling || entering) return;
        ballHits++;
        PixelArt.Burst(position, sr, new Color32(255, 255, 255, 255), 8);
    }

    void OnClash(Vector2 point)
    {
        if (dead || entering) return;
        float sy = transform.localScale.y; // diz çökmüşken gövde alçalır
        bool head = Mathf.Abs(point.x - transform.position.x) <= headHalfWidth * S && point.y >= groundY + bodyHeight * headFrom * sy;
        if (head) { HeadHit(point); return; }
        if (!kneeling) return;
        if (Mathf.Abs(point.x - core.position.x) <= 4.5f && point.y < core.position.y + 3f) kneelHit = true; // sersemken çarpışma: geniş tutuldu
    }

    // ------------------------------------------------ her kare
    void Update()
    {
        if (dead) return;
        if (entering)
        {
            hammerPivot.localPosition = hand;
            hammerPivot.localRotation = Quaternion.Euler(0, 0, hammerAngle);
            if (frames != null && frames.Length > 0) sr.sprite = frames[(int)(Time.time / 0.3f) % frames.Length];
            return;
        }
        TestKeys();
        CheckSuperClash();
        if (dead) return;
        UpdateLatch();
        if (dead) return;
        hammerPivot.localPosition = hand;
        if (!stuck) hammerPivot.localRotation = Quaternion.Euler(0, 0, hammerAngle);
        if (poseFrame != null) sr.sprite = poseFrame;
        else if (frames != null && frames.Length > 0) sr.sprite = frames[(int)(Time.time / 0.3f) % frames.Length];

        UpdateDamageLook();
        UpdateStars();
        BossHints.Tick(this, Damage01);
        if (hammerShine != null) hammerShine.on = stuck && redPullsMace;

        // gövdeye değen savrulur (diz çökmüşken zararsız). Omuzların üstü serbest: oraya çıkılabilir.
        if (kneeling || Time.time < harmlessUntil) return;
        // yalnızca bacaklar ve gövdenin alt yarısı savurur: yanından zıplayıp kollara ve omuzlara tırmanılabilir
        var body = new Rect(transform.position.x - BW * 0.5f, groundY, BW, Mathf.Min(shoulder.y - 0.6f, bodyHeight * 0.5f) * S);
        foreach (var p in Players())
        {
            var c = p.GetComponent<Collider2D>();
            if (c == null) continue;
            var b = c.bounds;
            if (body.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y))) Hurt(p, transform.position.x);
        }
    }

    // ------------------------------------------------ can barı
    // Ekranın üst ortasında; her vuruş bir dilim. Vurulunca yumuşakça azalır, boss yenilince söner.
    // ------------------------------------------------ sahne görünümü çizimi
    // Çarpışma alanları oyun başlayınca kodla kurulur; bu çizim Inspector'daki değerlerden aynı alanları
    // Scene penceresinde gösterir (boss seçiliyken). Değeri değiştirince çizim anında güncellenir.
    void OnDrawGizmosSelected()
    {
        float gs = Mathf.Abs(transform.localScale.y);
        Vector3 o = Vector3.zero;
        float gy = 0f;
        Gizmos.matrix = Matrix4x4.TRS(new Vector3(transform.position.x, Application.isPlaying ? groundY : transform.position.y, 0f), Quaternion.identity, new Vector3(gs, gs, 1f));
        // gövde (mermilerin çarptığı tetikleyici)
        Gizmos.color = new Color(1f, 1f, 1f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(o.x, gy + bodyHeight * 0.5f, 0f), new Vector3(bodyWidth, bodyHeight, 0f));
        // oyuncuyu savuran alt gövde
        float hurtH = Mathf.Min(shoulder.y - 0.6f, bodyHeight * 0.5f);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.25f);
        Gizmos.DrawCube(new Vector3(o.x, gy + hurtH * 0.5f, 0f), new Vector3(bodyWidth, hurtH, 0f));
        // üstüne basılan basamaklar: omuzlar ve kollar
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
        for (int i = -1; i <= 1; i += 2)
        {
            Gizmos.DrawCube(new Vector3(o.x + i * (shoulder.x + 0.35f), gy + shoulder.y - shoulderDrop, 0f), new Vector3(shoulderSize.x + 0.9f, shoulderSize.y, 0f));
            if (lowArmSteps) Gizmos.DrawCube(new Vector3(o.x + i * armStepLow.x, gy + armStepLow.y, 0f), armStepSize);
            Gizmos.DrawCube(new Vector3(o.x + i * armStepHigh.x, gy + armStepHigh.y, 0f), armStepSize);
        }
        // kafa vuruşu bölgesi
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        float headY = gy + bodyHeight * headFrom, headH = bodyHeight * (1f - headFrom) + 2.5f;
        Gizmos.DrawWireCube(new Vector3(o.x, headY + headH * 0.5f, 0f), new Vector3(headHalfWidth * 2f, headH, 0f));
        // çekirdek ve Kırmızı'nın yapışma mesafesi
        Vector3 c = o + (Vector3)coreOffset;
        Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(c, 0.3f);
        Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.35f);
        Gizmos.DrawWireSphere(c, latchRadius / gs);
        // yakalama mesafesi
        Gizmos.color = new Color(0.8f, 0.4f, 1f, 0.5f);
        Gizmos.DrawLine(new Vector3(o.x - bodyWidth * 0.5f - grabRange, gy, 0f), new Vector3(o.x - bodyWidth * 0.5f - grabRange, gy + 2f, 0f));
        Gizmos.DrawLine(new Vector3(o.x + bodyWidth * 0.5f + grabRange, gy, 0f), new Vector3(o.x + bodyWidth * 0.5f + grabRange, gy + 2f, 0f));
        Gizmos.matrix = Matrix4x4.identity;
    }

    // ------------------------------------------------ test araçları
    // Inspector'da "Test Passive" açıkken boss saldırmaz ve yürümez (başladığı saldırıyı bitirir, sonra bekler).
    // O sırada klavyeden: 1 = sersemlet, 2 = topuz saldırısı (topuz saplanır), 3 = lav topu atışı, 4 = bir vuruş ver.
    // Aynı işler bileşenin sağ tık (⋮) menüsünde de var.
    [Tooltip("Arenada sağa sola gezen, mıknatıstan etkilenmeyen 3 tahta platform")]
    public bool driftPlanks = true;

    [Header("Giriş")]
    [Tooltip("Açıkken arena boş başlar, Kanzi seslenir, sonra golem yukarıdan düşer")]
    public bool dropIntro = true;
    public float introQuiet = 2.5f;
    public float kanziBeat = 3f;
    public float dropHeight = 24f;

    [Header("Test")]
    [Tooltip("Açıkken boss saldırmaz, yürümez. Klavye: 1 sersemlet, 2 topuz, 3 lav topu, 4 bir vuruş ver")]
    public bool testPassive;
    [Tooltip("Açıkken topuz dalgası ve gövde oyuncuya zarar vermez")]
    public bool testHarmless;

    // Test ayarları yalnızca editörde geçerlidir: işaretli unutulsa bile build'de boss normal dövüşür
    bool TestPassive => Application.isEditor && testPassive;
    bool TestHarmless => Application.isEditor && testHarmless;

    void TestKeys()
    {
        if (!TestPassive) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit1Key.wasPressedThisFrame) TestStun();
        if (kb.digit2Key.wasPressedThisFrame) TestMace();
        if (kb.digit3Key.wasPressedThisFrame) TestBalls();
        if (kb.digit4Key.wasPressedThisFrame) TestHit();
    }

    void TestReset()
    {
        StopAllCoroutines();
        if (latched != null) EndLatch();
        stuck = false; kneeling = false; kneelHit = false;
        transform.rotation = Quaternion.identity; sr.color = Color.white;
        SetPose(null, false); hand = hammerHand; hammerAngle = DragAngle();
    }

    IEnumerator TestRun(IEnumerator what)
    {
        FacePlayers();
        yield return what;
        if (!dead) StartCoroutine(Fight());
    }

    [ContextMenu("Test: Sersemlet")]
    void TestStun() { if (!Application.isPlaying || dead) return; TestReset(); StartCoroutine(TestRun(Kneel())); }
    [ContextMenu("Test: Topuz saldırısı")]
    void TestMace() { if (!Application.isPlaying || dead) return; TestReset(); StartCoroutine(TestRun(MaceAttack())); }
    [ContextMenu("Test: Lav topu atışı")]
    void TestBalls() { if (!Application.isPlaying || dead) return; TestReset(); StartCoroutine(TestRun(BallVolley())); }
    [ContextMenu("Test: Bir vuruş ver")]
    void TestHit() { if (!Application.isPlaying || dead) return; TestReset(); StartCoroutine(HeadStagger()); }

    void OnGUI()
    {
        if (TestPassive && !dead && Event.current.type == EventType.Repaint)
            GUI.Label(new Rect(12, Screen.height - 28, 900, 24), "BOSS TEST:  1 sersemlet   2 topuz   3 lav topu   4 bir vurus ver" + (TestHarmless ? "   (zararsiz)" : ""));
        if (introLine != null && !ScreenFader.Busy && Time.timeScale > 0f)
        {
            PixelUI.Begin();
            PixelUI.Frame(new Rect(560, 410, 800, 96));
            PixelUI.Text(new Rect(560, 424, 800, 26), "KANZI", 2.4f, PixelUI.Gold);
            PixelUI.Text(new Rect(560, 458, 800, 34), introLine, 3.2f, PixelUI.Cream);
            PixelUI.End();
        }
        float target = 1f - Damage01;
        if (Event.current.type == EventType.Repaint)
        {
            shownHealth = Mathf.MoveTowards(shownHealth, target, Time.unscaledDeltaTime * 0.6f);
            barAlpha = Mathf.MoveTowards(barAlpha, dead || entering ? 0f : 1f, Time.unscaledDeltaTime * 1.5f);
        }
        if (barAlpha <= 0.01f || ScreenFader.Busy) return;
        float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1920f * k) * 0.5f, (Screen.height - 1080f * k) * 0.5f, 0f), Quaternion.identity, new Vector3(k, k, 1f));
        var bar = new Rect(610, 54, 700, 24);
        var white = Texture2D.whiteTexture;
        GUI.color = new Color(0.07f, 0.05f, 0.09f, barAlpha); GUI.DrawTexture(new Rect(bar.x - 6, bar.y - 6, bar.width + 12, bar.height + 12), white);
        GUI.color = new Color(0.78f, 0.74f, 0.66f, barAlpha); GUI.DrawTexture(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), white);
        GUI.color = new Color(0.2f, 0.07f, 0.06f, barAlpha); GUI.DrawTexture(bar, white);
        GUI.color = new Color(1f, 0.92f, 0.75f, barAlpha); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * shownHealth, bar.height), white); // azalan kısım açık renk iz bırakır
        GUI.color = (kneeling ? new Color(1f, 0.8f, 0.3f, barAlpha) : new Color(0.95f, 0.36f, 0.1f, barAlpha)); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * target, bar.height), white);
        GUI.color = new Color(1f, 0.62f, 0.25f, barAlpha); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * target, 6), white);
        GUI.color = new Color(0.07f, 0.05f, 0.09f, barAlpha);
        for (int i = 1; i < hitsToWin; i++) GUI.DrawTexture(new Rect(bar.x + bar.width * i / hitsToWin - 2, bar.y, 4, bar.height), white);
        GUI.color = new Color(1f, 1f, 1f, barAlpha);
        PixelUI.Text(new Rect(bar.x, bar.y - 40, bar.width, 28), "LAVA GOLEM", 3f, new Color(1f, 0.85f, 0.6f));
        GUI.color = Color.white;
        GUI.matrix = old;
    }

    // ------------------------------------------------ yardımcılar
    bool BlueBlocks(Vector3 tip)
    {
        if (p2 == null) p2 = Player.FindInScene(false);
        if (p2 == null || !p2.IsGrounded || p2.clashing) return false;
        var kb = Keyboard.current;
        if (!((kb != null && kb.rightShiftKey.isPressed) || PadInput.Power(false)) || !MagnetEnergy.CanUse(false)) return false;
        return Mathf.Abs(p2.transform.position.x - tip.x) <= blockRadius * S;
    }

    bool RedPulling()
    {
        var kb = Keyboard.current;
        if (p1 == null) p1 = Player.FindInScene(true);
        return p1 != null && ((kb != null && kb.spaceKey.isPressed) || PadInput.Power(true)) && MagnetEnergy.CanUse(true)
            && Vector2.Distance(p1.transform.position, HammerTip()) <= pullRadius;
    }

    Player[] Players()
    {
        if (p1 == null) p1 = Player.FindInScene(true);
        if (p2 == null) p2 = Player.FindInScene(false);
        if (p1 != null && p2 != null) return new[] { p1, p2 };
        if (p1 != null) return new[] { p1 };
        return p2 != null ? new[] { p2 } : new Player[0];
    }

    void Kill(Player p)
    {
        if (p == null || p.clashing || p == latched) return;
        var gm = GameManager.FindInScene();
        if (gm != null) gm.Die(p);
    }

    // Gövde aynalandığında (sağa bakarken) transform.up güvenilmez; ucu açıdan hesapla
    Vector3 HammerTip()
    {
        float a = hammerPivot.localEulerAngles.z * Mathf.Deg2Rad;
        return hammerPivot.position + new Vector3(-Mathf.Sin(a) * (face < 0 ? 1f : -1f), Mathf.Cos(a), 0f) * hammerReach * S;
    }

    // topuz kafası yerde, arkada
    float DragAngle()
    {
        float h = hammerHand.y;
        float phi = Mathf.Acos(Mathf.Clamp(h / hammerReach, -1f, 1f)) * Mathf.Rad2Deg;
        return -(180f - phi); // sola bakarken arkası sağ
    }

    // topuz kafası yere değecek açı: el yüksekliği h, dir -1 sol / +1 sağ
    float GroundAngle(float h, int dir)
    {
        float phi = Mathf.Acos(Mathf.Clamp(h / hammerReach, -1f, 1f)) * Mathf.Rad2Deg;
        return dir < 0 ? 180f - phi : -(180f - phi);
    }

    void Shake(float d, float a)
    {
        var f = Camera.main ? Camera.main.GetComponent<CameraFollow2P>() : null;
        if (f) f.Shake(d, a);
    }
}
