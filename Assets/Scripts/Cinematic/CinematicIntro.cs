using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UIButton = UnityEngine.UI.Button;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

// Açılış akışı (FirstScene):
//  1) Başlık ekranı: Kırmızı, Mavi ve dostları Kanzi kalenin tepesindeki surda takılıyor,
//     aşağıda halk yaşıyor. Tema müziği çalıyor. Önde logo + PLAY / QUIT.
//  2) PLAY: müzik kesilir, butonlar kaybolur, gergin müzik başlar.
//     Lav topu bossu gelir, çekiciyle kaleyi yıkar. Mıknatıslar yukarıdan gizlice izler.
//     Sarsıntıda Kanzi aşağı düşer, boss onu kapıp gider.
//  3) Yolculuk: 1 hareketli sahne (parallax, yürüyen kahramanlar) + diyaloglar.
//  4) Tema müziği %38 yavaş yeniden başlar ve Game sahnesi yüklenir.
// Yanardağ yolculuğu (journeyB) artık burada oynamaz: "Volcano Only" açık olan kopya sahnede (VolcanoWalk)
// boss savaşından hemen önce oynar, sonra Next Scene (boss sahnesi) yüklenir.
public class CinematicIntro : MonoBehaviour
{
    [Header("Başlık")]
    public RectTransform titleUI;
    public UIButton playButton;
    public UIButton quitButton;

    [Header("Karakterler")]
    public Player heroOne;
    public Player heroTwo;
    public Sprite heroOneAngry;
    public Sprite heroTwoSad;
    public CinematicCitizen[] citizens;
    public SpriteRenderer pet;
    public Sprite[] petIdle;
    public Sprite petScared;
    public Sprite exclaimSprite;

    [Header("Kale")]
    public SpriteRenderer castle;
    public Sprite castleLeft, castleCenter, castleRight;
    public Sprite[] rubble;
    public Sprite stoneSprite;
    public Sprite dustSprite;
    public Transform windowLights;

    [Header("Boss")]
    public Sprite[] bossFrames;
    public Sprite hammerSprite;
    [Tooltip("Vuruş pozları: kol havada / öne (sola) vuruş. Boşsa yalnızca topuz döner.")]
    public Sprite bossRaise;
    public Sprite bossSlam;
    public Vector2 raiseHand = new Vector2(3.27f, 9.48f);
    public Vector2 slamHand = new Vector2(-0.39f, 2.44f);
    public float bossPPUScale = 1f;

    [Header("Müzik")]
    public AudioSource themeMusic;
    public AudioClip tenseMusic;
    [Range(0.1f, 1f)] public float gameMusicPitch = 0.62f; // %38 daha yavaş

    [Header("Yolculuk sahneleri")]
    public Sprite[] journeyA; // far, mid, near
    public Sprite[] journeyB;
    public float journeyDuration = 7f;
    [Tooltip("Açıksa başlık ve kale atlanır: sadece yanardağ yolculuğu (journeyB) oynar, sonra Next Scene yüklenir. Boss öncesi sahne için.")]
    public bool volcanoOnly = false;

    [Header("Typing Audio")]
    public AudioClip typingAudio;
    [Range(0f, 1f)] public float typingAudioVolume = 0.5f;

    AudioSource typingAudioSource;

    [Header("Diyalog arayüzü")]
    public CanvasGroup dialogGroup;
    public UIImage portrait;
    public UIText speakerName;
    public UIText dialogText;
    public RectTransform letterboxTop, letterboxBottom;

    [Header("Genel")]
    public SpriteRenderer fade;
    public float groundY = -3.6f;
    public string nextScene = "Game";

    Camera cam;
    Vector3 camPos;
    float camSize;
    float shakeTime, shakeAmount;
    bool started;
    AudioSource tenseSource;
    readonly List<SpriteRenderer> pieces = new List<SpriteRenderer>();

    // ---------------------------------------------------------------- başlangıç
    void Start()
    {
        typingAudioSource = gameObject.AddComponent<AudioSource>();
        typingAudioSource.playOnAwake = false;
        typingAudioSource.loop = true;
        typingAudioSource.volume = typingAudioVolume;
        typingAudioSource.spatialBlend = 0f;
        typingAudioSource.clip = typingAudio;
        cam = Camera.main;
        camPos = cam.transform.position;
        camSize = cam.orthographicSize;
        DialogSkin.Apply(dialogGroup); // kırmızı-mavi çerçeveli konuşma kutusu
        if (volcanoOnly) { StartCoroutine(RunVolcano()); return; }
        if (playButton) playButton.onClick.AddListener(OnPlay);
        if (quitButton) quitButton.onClick.AddListener(OnQuit);
        if (fade) StartCoroutine(Fade(1f, 0f, 1f));
        if (dialogGroup) { dialogGroup.alpha = 0f; dialogGroup.gameObject.SetActive(false); }
        foreach (var h in Heroes()) if (h) h.enabled = false; // oyuncu kontrolü yok
        if (themeMusic && !themeMusic.isPlaying) { themeMusic.pitch = 1f; themeMusic.Play(); }
        StartCoroutine(PetIdle());
        StartCoroutine(HeroesHangOut());
    }

    Player[] Heroes() => new[] { heroOne, heroTwo };

    // Sahneler yeniden adlandırıldı: sahnede eski ad yazılı kaldıysa yenisine çevir
    static string ResolveScene(string n)
    {
        if (Application.CanStreamedLevelBeLoaded(n)) return n;
        string alt = n == "Game" ? (Application.CanStreamedLevelBeLoaded("Tutorial") ? "Tutorial" : "Level1") : n == "BossFight" ? "Level6BOSS" : n == "VolcanoWalk" ? "Level5.1VolcanoWalk" : n;
        return alt;
    }

    public void OnQuit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    public void OnPlay()
    {
        if (started || ControlPicker.Open) return;
        // önce nasıl oynanacağı sorulur (klavye / tek kol / iki kol), seçimden sonra sinematik başlar
        if (!PadInput.Chosen) { ControlPicker.Show(OnPlay); return; }
        started = true;
        StartCoroutine(Run());
    }

    void LateUpdate()
    {
        if (!started && !volcanoOnly && !ControlPicker.Open && PadInput.SubmitDown) OnPlay(); // oyun koluyla PLAY
        if (cam == null) return;
        Vector3 p = camPos;
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            p += (Vector3)(Random.insideUnitCircle * shakeAmount);
        }
        if (cam.orthographic) { p.z = -10f; cam.orthographicSize = camSize; }
        else p.z = -camSize / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad); // 2.5D (Stage25D): zoom = kamerayı yaklaştır/uzaklaştır
        cam.transform.position = p;
    }

    // ---------------------------------------------------------------- başlık ekranı hayatı
    IEnumerator PetIdle()
    {
        int i = 0;
        petHome = pet ? pet.transform.position : Vector3.zero;
        float nextHop = Random.Range(1.5f, 3f);
        while (!started && pet)
        {
            if (petIdle != null && petIdle.Length > 0) pet.sprite = petIdle[i++ % petIdle.Length];
            nextHop -= 0.45f;
            if (nextHop <= 0f)
            {
                // minik neşeli hop (aşağıdaki halk gibi)
                nextHop = Random.Range(2f, 4f);
                for (float t = 0f; t < 0.3f && !started; t += Time.deltaTime)
                {
                    float k = t / 0.3f;
                    pet.transform.position = petHome + Vector3.up * 0.45f * 4f * k * (1f - k);
                    yield return null;
                }
                pet.transform.position = petHome;
            }
            else yield return new WaitForSeconds(0.45f);
        }
        if (pet) pet.transform.position = petHome;
    }

    Vector3 petHome;
    bool petStartled;

    // Şaşırma: "!" + sıçrama, sonra düşene kadar korkudan titrer
    IEnumerator PetStartle()
    {
        if (pet == null) yield break;
        petStartled = true;
        Exclaim(pet.transform, 1.0f);
        Vector3 s0 = pet.transform.localScale;
        for (float t = 0f; t < 0.28f; t += Time.deltaTime)
        {
            float k = t / 0.28f;
            pet.transform.position = petHome + Vector3.up * 0.6f * 4f * k * (1f - k);
            pet.transform.localScale = new Vector3(s0.x * (1f - 0.12f * Mathf.Sin(k * Mathf.PI)), s0.y * (1f + 0.18f * Mathf.Sin(k * Mathf.PI)), s0.z);
            yield return null;
        }
        pet.transform.localScale = s0;
        int n = 0;
        while (petStartled && pet)
        {
            pet.transform.position = petHome + Vector3.right * ((n++ & 1) == 0 ? 0.0625f : -0.0625f);
            if (petIdle != null && petIdle.Length > 0) pet.sprite = petIdle[(n / 2) % petIdle.Length];
            yield return new WaitForSeconds(0.06f);
        }
    }

    IEnumerator HeroesHangOut()
    {
        yield return new WaitForSeconds(1.5f);
        while (!started)
        {
            var h = Random.value < 0.5f ? heroOne : heroTwo;
            var rb = h ? h.GetComponent<Rigidbody2D>() : null;
            if (rb && Mathf.Abs(rb.linearVelocity.y) < 0.01f) rb.linearVelocity = new Vector2(0f, Random.Range(5f, 7f)); // neşeli hop
            yield return new WaitForSeconds(Random.Range(2f, 4f));
        }
    }

    // ---------------------------------------------------------------- ana akış
    IEnumerator Run()
    {
        // Menü kaybolur, tema müziği kesilir, gergin müzik başlar
        if (themeMusic) themeMusic.Stop();
        tenseSource = gameObject.AddComponent<AudioSource>();
        tenseSource.clip = tenseMusic; tenseSource.loop = true; tenseSource.volume = 0.55f;
        if (tenseMusic) tenseSource.Play();
        StartCoroutine(HideTitle());
        foreach (var h in Heroes()) { var a = h ? h.GetComponent<PlayerCuteAnim>() : null; if (a) a.enabled = false; }
        SetHero(heroOne, Normal(heroOne)); SetHero(heroTwo, Normal(heroTwo));

        SplitCastle();
        var boss = MakeBoss(new Vector3(24f, groundY, 0f));

        // SHOT 1 — Geniş plan: yer titriyor, halk donuyor, kamera geri çekiliyor, boss sağdan geliyor
        foreach (var c in citizens) if (c) c.Freeze();
        Shake(0.6f, 0.08f);
        StartCoroutine(CamMove(new Vector3(3f, 1.8f), 7.6f, 2.6f));
        yield return BossWalk(boss, 11f, 2.6f);

        // SHOT 2 — Yakın plan: surdakiler gizlice izliyor
        Cut(new Vector3(-5.4f, 4.6f), 3.6f); // çok yakın plan karakterleri dev gibi gösteriyordu
        yield return new WaitForSeconds(0.25f);
        Exclaim(heroOne.transform, 1.0f); Exclaim(heroTwo.transform, 1.0f);
        SetHero(heroOne, Scared(heroOne)); SetHero(heroTwo, Scared(heroTwo));
        StartCoroutine(PetStartle());
        yield return Crouch(0.35f, true);
        StartCoroutine(CamMove(new Vector3(-5.2f, 4.4f), 3.2f, 1.2f)); // yavaş itme
        yield return new WaitForSeconds(1.3f);

        // SHOT 3 — Geniş plan: ilk darbe, sağ kule yıkılıyor
        Cut(new Vector3(3f, 1.5f), 7.6f);
        yield return Smash(boss, 2);
        foreach (var c in citizens) if (c) c.PanicRun(4f, 4.5f);
        yield return new WaitForSeconds(0.5f);

        // SHOT 4 — Bossa itme: kükreme
        StartCoroutine(CamMove(new Vector3(9f, 1.8f), 5.2f, 0.8f));
        yield return Roar(boss, 1.0f);

        // SHOT 5 — Boss ilerliyor, ikinci darbe merkeze
        StartCoroutine(CamMove(new Vector3(2f, 1.5f), 7f, 1.2f));
        yield return BossWalk(boss, 4.2f, 1.4f);
        yield return Smash(boss, 1);
        yield return new WaitForSeconds(0.3f);

        // SHOT 6 — Yakın plan: Kanzi kayıp düşüyor, kamera onu takip ediyor
        Cut(new Vector3(pet ? petHome.x - 0.6f : -5.4f, pet ? petHome.y + 0.8f : 3.9f), 2.6f);
        Shake(0.4f, 0.05f);
        yield return new WaitForSeconds(0.35f);
        Exclaim(pet.transform, 0.8f);
        yield return new WaitForSeconds(0.45f);
        yield return PetFall();

        // SHOT 7 — Boss Kanzi'yi fark edip kapıyor ve gidiyor
        Cut(new Vector3(0f, 0.8f), 6.2f);
        yield return new WaitForSeconds(0.2f);
        Exclaim(boss.transform, 0.8f, 9f);
        yield return new WaitForSeconds(0.5f);
        yield return BossWalk(boss, pet.transform.position.x - grabHand[0].x, 1.3f);
        yield return Grab(boss);
        yield return Roar(boss, 0.7f);
        boss.flipX = true; // sağa dön, topuz yine arkada sürüklenir
        StartCoroutine(CamMove(new Vector3(3f, 1f), 6.8f, 2f));
        StartCoroutine(BossWalk(boss, 30f, 3.2f));
        yield return new WaitForSeconds(1.6f);

        // SHOT 8 — Yakın plan: Kırmızı öfkeli, Mavi üzgün
        Cut(new Vector3(-5.4f, 4.7f), 3.6f); // çok yakın plan hata gibi görünüyordu (oyuncu geri bildirimi)
        yield return Crouch(0.25f, false);
        SetHero(heroOne, heroOneAngry ? heroOneAngry : Normal(heroOne));
        SetHero(heroTwo, heroTwoSad ? heroTwoSad : Scared(heroTwo));
        yield return Hop(heroOne.transform, 0.9f, 0.3f);
        yield return Hop(heroOne.transform, 0.9f, 0.3f);
        yield return new WaitForSeconds(1.0f);
        yield return Fade(0f, 1f, 0.8f);

        // Yolculuk sahnesi (yanardağ yolculuğu boss'tan önce, VolcanoWalk sahnesinde oynar)
        yield return Journey(journeyA, new[] {
            new Line(heroOne, "RED", "That lava brute took Kanzi!"),
            new Line(heroTwo, "BLUE", "Then we follow its trail... together.") }, true);

        // Oyuna geçiş: gergin müzik biter, tema müziği yavaş başlar ve sahneler arası devam eder
        if (tenseSource) tenseSource.Stop();
        if (themeMusic) { themeMusic.pitch = gameMusicPitch; themeMusic.Play(); }
        GameEntryTransition.Begin(); // oyun sahnesinde siyahtan açılış + kamera yerine oturma
        SceneManager.LoadScene(ResolveScene(nextScene));
    }

    // ---------------------------------------------------------------- boss öncesi: yanardağ yolculuğu
    IEnumerator RunVolcano()
    {
        started = true;
        if (titleUI) titleUI.gameObject.SetActive(false);
        if (fade) { var c = fade.color; c.a = 1f; fade.color = c; } // kale görünmesin, siyahtan açılsın
        foreach (var h in Heroes()) if (h) { h.enabled = false; var rb = h.GetComponent<Rigidbody2D>(); if (rb) rb.simulated = false; }
        yield return null;
        yield return Journey(journeyB, new[] {
            new Line(heroTwo, "BLUE", "Kanzi's tracks lead to the volcano."),
            new Line(heroOne, "RED", "Hang on, Kanzi. We're coming!") }, true);
        yield return ChestScene();
        // Müziğe dokunmuyoruz: oyundan gelen yavaş tema (MusicPersist) çalmaya devam eder
        GameEntryTransition.Begin();
        SceneManager.LoadScene(ResolveScene(nextScene));
    }

    // ---------------------------------------------------------------- kamera
    void Cut(Vector3 pos, float size) { camPos = pos; camSize = size; }

    void Shake(float dur, float amount) { shakeTime = Mathf.Max(shakeTime, dur); shakeAmount = amount; }

    IEnumerator CamMove(Vector3 pos, float size, float dur)
    {
        Vector3 p0 = camPos; float s0 = camSize;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            camPos = Vector3.Lerp(p0, pos, k); camSize = Mathf.Lerp(s0, size, k);
            yield return null;
        }
        camPos = pos; camSize = size;
    }

    IEnumerator Fade(float from, float to, float dur)
    {
        if (fade == null) yield break;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            var c = fade.color; c.a = Mathf.Lerp(from, to, t / dur); fade.color = c;
            yield return null;
        }
        var e = fade.color; e.a = to; fade.color = e;
    }

    IEnumerator HideTitle()
    {
        if (titleUI == null) yield break;
        Vector2 p0 = titleUI.anchoredPosition;
        for (float t = 0; t < 0.45f; t += Time.deltaTime)
        {
            titleUI.anchoredPosition = p0 + Vector2.up * 900f * (t / 0.45f) * (t / 0.45f);
            yield return null;
        }
        titleUI.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- kahramanlar
    Sprite Normal(Player p) { var a = p.GetComponent<PlayerCuteAnim>(); return a && a.runFrames != null && a.runFrames.Length > 0 ? a.runFrames[0] : p.GetComponent<SpriteRenderer>().sprite; }
    Sprite Scared(Player p) { var a = p.GetComponent<PlayerCuteAnim>(); return a && a.fallSprite ? a.fallSprite : Normal(p); }
    void SetHero(Player p, Sprite s) { if (p && s) { var sr = p.GetComponent<SpriteRenderer>(); sr.sprite = s; } }

    IEnumerator Crouch(float dur, bool down)
    {
        var a = heroOne.transform; var b = heroTwo.transform;
        Vector3 sa = a.localScale, sb = b.localScale;
        float target = down ? 0.82f : 1f / 0.82f;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.Lerp(1f, target, t / dur);
            a.localScale = new Vector3(sa.x, sa.y * k, sa.z); b.localScale = new Vector3(sb.x, sb.y * k, sb.z);
            yield return null;
        }
        a.localScale = new Vector3(sa.x, sa.y * target, sa.z); b.localScale = new Vector3(sb.x, sb.y * target, sb.z);
    }

    IEnumerator Hop(Transform t, float height, float dur)
    {
        var rb = t.GetComponent<Rigidbody2D>(); if (rb) rb.simulated = false;
        Vector3 p = t.position;
        for (float x = 0; x < dur; x += Time.deltaTime)
        {
            float k = x / dur; t.position = p + Vector3.up * height * 4f * k * (1f - k);
            yield return null;
        }
        t.position = p;
    }

    void Exclaim(Transform target, float dur, float yOff = 1.6f)
    {
        if (exclaimSprite == null || target == null) return;
        var g = new GameObject("Exclaim");
        g.transform.SetParent(target, false);
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = exclaimSprite; sr.sortingOrder = 60; UnlitFX.Apply(sr);
        var ls = target.lossyScale;
        g.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f) * 0.9f;
        g.transform.position = target.position + Vector3.up * (yOff * (target == pet.transform ? 0.7f : 1f) + (target == heroOne.transform || target == heroTwo.transform ? 0.4f : 0f));
        Destroy(g, dur);
    }

    // ---------------------------------------------------------------- kedi
    IEnumerator PetFall()
    {
        if (pet == null) yield break;
        petStartled = false;
        yield return null;
        if (petScared) pet.sprite = petScared;
        Vector3 p0 = petHome;
        // kenara kayma
        // surun sağ kenarına (kahramanlardan uzağa) kayar, yıkık ortaya düşer
        for (float t = 0; t < 0.35f; t += Time.deltaTime) { pet.transform.position = p0 + Vector3.right * 1.6f * (t / 0.35f); yield return null; }
        Vector3 p1 = pet.transform.position;
        Vector3 fallCam = camPos;
        Vector3 p2 = new Vector3(p1.x + 1.5f, groundY, 0f);
        float dur = 1.1f;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float k = t / dur, e = k * k;
            pet.transform.position = new Vector3(Mathf.Lerp(p1.x, p2.x, k), Mathf.Lerp(p1.y, p2.y, e) + Mathf.Sin(k * Mathf.PI) * 0.6f, 0f);
            pet.transform.rotation = Quaternion.Euler(0, 0, k * 540f);
            camPos = new Vector3(Mathf.Lerp(fallCam.x, p2.x, k), Mathf.Lerp(fallCam.y, groundY + 1.6f, k), 0f); // tilt-down takip
            camSize = Mathf.Lerp(2.6f, 3.4f, k);
            yield return null;
        }
        pet.transform.position = p2; pet.transform.rotation = Quaternion.identity;
        Dust(p2, 3); Shake(0.15f, 0.05f);
        yield return new WaitForSeconds(0.7f);
    }

    // ---------------------------------------------------------------- kale
    void SplitCastle()
    {
        if (castle == null) return;
        foreach (var s in new[] { castleLeft, castleCenter, castleRight })
        {
            var g = new GameObject(s ? s.name : "piece");
            g.transform.SetParent(castle.transform.parent, false);
            g.transform.position = castle.transform.position; g.transform.localScale = castle.transform.localScale;
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingLayerID = castle.sortingLayerID; sr.sortingOrder = castle.sortingOrder; sr.sharedMaterial = castle.sharedMaterial;
            pieces.Add(sr);
        }
        castle.enabled = false;
        // pencere ışıkları kendi parçalarıyla beraber yıkılsın
        if (windowLights)
            foreach (var l in windowLights.GetComponentsInChildren<Light2D>())
            {
                float x = l.transform.position.x;
                int idx = x < -3.4f ? 0 : x > 3.4f ? 2 : 1;
                l.transform.SetParent(pieces[idx].transform, true);
            }
    }

    IEnumerator Collapse(int idx)
    {
        var p = pieces[idx]; if (p == null) yield break;
        float cx = idx == 0 ? -6.7f : idx == 1 ? 0f : 6.7f;
        Vector3 start = p.transform.position;
        float tilt = idx == 2 ? -8f : 6f;
        for (int i = 0; i < 18; i++) Stone(new Vector3(cx + Random.Range(-3f, 3f), groundY + Random.Range(1f, 7f), 0f));
        for (float t = 0; t < 1.3f; t += Time.deltaTime)
        {
            float k = t / 1.3f;
            p.transform.position = start + Vector3.down * 10.5f * k * k + Vector3.right * Mathf.Sin(t * 40f) * 0.08f;
            p.transform.rotation = Quaternion.Euler(0, 0, tilt * k);
            if (Random.value < 0.25f) Dust(new Vector3(cx + Random.Range(-3.5f, 3.5f), groundY + 0.3f, 0f), 1);
            yield return null;
        }
        p.gameObject.SetActive(false);
        if (rubble != null && rubble.Length > 0)
        {
            var g = new GameObject("Rubble");
            g.transform.SetParent(p.transform.parent, false);
            g.transform.position = new Vector3(cx, groundY, 0f);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = rubble[idx % rubble.Length];
            sr.sortingLayerID = p.sortingLayerID; sr.sortingOrder = p.sortingOrder + 2; sr.sharedMaterial = p.sharedMaterial;
        }
    }

    void Stone(Vector3 pos)
    {
        if (stoneSprite == null) return;
        var g = new GameObject("Stone"); g.transform.position = pos;
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = stoneSprite; sr.sortingOrder = 8;
        g.transform.localScale = Vector3.one * Random.Range(0.8f, 2f);
        var rb = g.AddComponent<Rigidbody2D>(); rb.gravityScale = 3f;
        rb.linearVelocity = new Vector2(Random.Range(-6f, 6f), Random.Range(2f, 9f)); rb.angularVelocity = Random.Range(-600f, 600f);
        Destroy(g, 2f);
    }

    void Dust(Vector3 pos, int n)
    {
        if (dustSprite == null) return;
        for (int i = 0; i < n; i++) StartCoroutine(DustPuff(pos + new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f), 1.0f));
    }

    IEnumerator DustPuff(Vector3 pos, float size = 0.8f, int drift = 0)
    {
        var g = new GameObject("Dust"); g.transform.position = pos;
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = dustSprite; sr.sortingOrder = 9; UnlitFX.Apply(sr);
        Vector3 v = new Vector3(drift != 0 ? drift * Random.Range(0.6f, 1.6f) : Random.Range(-1.5f, 1.5f), Random.Range(0.4f, 1.4f), 0f);
        float s = size * Random.Range(0.7f, 1.2f);
        for (float t = 0; t < 0.8f; t += Time.deltaTime)
        {
            g.transform.position += v * Time.deltaTime; g.transform.localScale = Vector3.one * s * (1f + t * 1.2f);
            sr.color = new Color(0.55f, 0.52f, 0.5f, 0.75f * (1f - t / 0.8f));
            yield return null;
        }
        Destroy(g);
    }

    // ---------------------------------------------------------------- boss
    // Yumruk konumları (boss yerel birimi, kare kare). Sprite'tan ölçüldü.
    public Vector2[] hammerHand = { new Vector2(1.91f, 2.11f), new Vector2(1.77f, 2.53f), new Vector2(1.99f, 2.96f), new Vector2(2.15f, 2.47f) };
    public Vector2[] grabHand = { new Vector2(-2.36f, 2.08f), new Vector2(-2.21f, 2.31f), new Vector2(-2.37f, 2.83f), new Vector2(-2.42f, 2.31f) };
    public float hammerReach = 6.1f;   // yumruktan topuzun yere değen ucuna

    SpriteRenderer bossSr, hammerSr;
    Sprite bossPose;          // vuruş pozu (null: yürüyüş kareleri)
    Vector2 poseHand;         // poz sırasında yumruğun yeri (boss yerel, sola bakarken)
    bool handOverride;
    Transform hammerPivot;
    Light2D bossLight;
    int bossFrame;
    float hammerAngle;
    bool bossWalking, bossSmashing, carryingPet;
    float dragDustTimer;

    SpriteRenderer MakeBoss(Vector3 pos)
    {
        var g = new GameObject("Lava Boss");
        g.transform.position = pos; g.transform.localScale = Vector3.one * bossPPUScale;
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = bossFrames[0]; sr.sortingOrder = 5; UnlitFX.Apply(sr);
        bossSr = sr;
        var lg = new GameObject("Glow"); lg.transform.SetParent(g.transform, false); lg.transform.localPosition = new Vector3(0f, 5f, 0f);
        bossLight = lg.AddComponent<Light2D>(); bossLight.lightType = Light2D.LightType.Point;
        bossLight.color = new Color(1f, 0.45f, 0.12f); bossLight.intensity = 1.6f; bossLight.pointLightOuterRadius = 11f; bossLight.pointLightInnerRadius = 1f;
        // Topuz: sap ucu tam yumrukta, kafa sapın öbür ucunda. Sap yumruğun arkasında kalsın diye boss'un arkasında çizilir.
        hammerPivot = new GameObject("HammerPivot").transform;
        hammerPivot.SetParent(g.transform, false);
        var h = new GameObject("Hammer"); h.transform.SetParent(hammerPivot, false);
        var hs = h.AddComponent<SpriteRenderer>(); hs.sprite = hammerSprite; hs.sortingOrder = 4; UnlitFX.Apply(hs);
        hammerSr = hs;
        Bounds b = hammerSprite.bounds;                 // sprite'ta kafa altta, sap üstte
        float k = (hammerReach + 0.6f) / b.size.y;
        h.transform.localScale = Vector3.one * k;
        h.transform.localRotation = Quaternion.Euler(0, 0, 180f); // kafa yukarı (pivotun "up" yönüne)
        // döndürülmüş sap ucu (b.max.y) pivotta olsun, 0.35 birim yumruğun içine girsin
        h.transform.localPosition = new Vector3(b.center.x * k, b.max.y * k - 0.35f, 0f);
        hammerAngle = DragAngle(-1);
        StartCoroutine(BossRig());
        return sr;
    }

    bool Flipped => bossSr != null && bossSr.flipX;
    Vector3 Hand(Vector2[] hands)
    {
        var v = hands[Mathf.Clamp(bossFrame, 0, hands.Length - 1)];
        return new Vector3(Flipped ? -v.x : v.x, v.y, 0f);
    }

    // Topuz kafası yerde, yürüyüş yönünün tersinde sürüklenir
    float DragAngle(int walkDir)
    {
        float h = (hammerPivot ? hammerPivot.position.y : groundY + 2.2f) - groundY;
        float phi = Mathf.Acos(Mathf.Clamp(h / hammerReach, -1f, 1f)) * Mathf.Rad2Deg; // aşağıdan açı
        return walkDir < 0 ? -(180f - phi) : (180f - phi);
    }
    // Vuruş: kafa önde yere iner
    float StrikeAngle(int faceDir) => DragAngle(-faceDir);

    int FaceDir => Flipped ? 1 : -1;

    IEnumerator BossRig()
    {
        while (bossSr != null)
        {
            hammerPivot.localPosition = handOverride ? new Vector3(Flipped ? -poseHand.x : poseHand.x, poseHand.y, 0f) : Hand(hammerHand);
            if (!bossSmashing) hammerAngle = Mathf.MoveTowardsAngle(hammerAngle, DragAngle(FaceDir), 400f * Time.deltaTime);
            hammerPivot.localRotation = Quaternion.Euler(0, 0, hammerAngle);
            if (carryingPet && pet) pet.transform.position = bossSr.transform.position + Hand(grabHand) + Vector3.up * 0.35f;
            if (bossWalking)
            {
                dragDustTimer -= Time.deltaTime;
                if (dragDustTimer <= 0f)
                {
                    dragDustTimer = 0.07f;
                    Vector3 tip = hammerPivot.position + hammerPivot.up * hammerReach;
                    StartCoroutine(DustPuff(new Vector3(tip.x, groundY + 0.15f, 0f), 0.45f, -FaceDir));
                    if (Random.value < 0.3f) Spark(new Vector3(tip.x, groundY + 0.1f, 0f));
                }
            }
            yield return null;
        }
    }

    void SetBossFrame(int i) { bossFrame = i % bossFrames.Length; bossSr.sprite = bossPose ? bossPose : bossFrames[bossFrame]; }

    void SetBossPose(Sprite pose, bool hammerInFront)
    {
        bossPose = pose;
        bossSr.sprite = pose ? pose : bossFrames[bossFrame];
        if (hammerSr) hammerSr.sortingOrder = bossSr.sortingOrder + (hammerInFront ? 1 : -1);
    }

    IEnumerator BossWalk(SpriteRenderer boss, float targetX, float dur)
    {
        Vector3 p0 = boss.transform.position; float lastStep = -1f;
        bossWalking = true;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float step = Mathf.Floor(t / 0.45f);
            SetBossFrame((int)(t / 0.15f));
            if (step != lastStep) { lastStep = step; Shake(0.12f, 0.12f); }
            boss.transform.position = new Vector3(Mathf.Lerp(p0.x, targetX, k), p0.y + Mathf.Abs(Mathf.Sin(t / 0.45f * Mathf.PI)) * 0.2f, 0f);
            yield return null;
        }
        boss.transform.position = new Vector3(targetX, p0.y, 0f);
        bossWalking = false;
    }

    IEnumerator Smash(SpriteRenderer boss, int pieceIdx)
    {
        bossSmashing = true;
        bool posed = bossRaise != null && bossSlam != null;
        float a0 = hammerAngle;
        int face = FaceDir;
        Vector2 rest = hammerHand[Mathf.Clamp(bossFrame, 0, hammerHand.Length - 1)];
        float up, strike;
        if (posed)
        {
            // kol kareleriyle: kol havaya kalkar (topuz başın üstünde), sonra öne iner
            up = face < 0 ? -50f : 50f;
            float phi = Mathf.Acos(Mathf.Clamp(slamHand.y * bossPPUScale / hammerReach, -1f, 1f)) * Mathf.Rad2Deg;
            strike = face < 0 ? 180f - phi : -(180f - phi);
            poseHand = rest; handOverride = true;
            SetBossPose(bossRaise, false);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                poseHand = Vector2.Lerp(rest, raiseHand, k); hammerAngle = Mathf.Lerp(a0, up, k);
                yield return null;
            }
            poseHand = raiseHand; hammerAngle = up;
            yield return new WaitForSeconds(0.15f);
            SetBossPose(bossSlam, true);
            for (float t = 0; t < 0.12f; t += Time.deltaTime)
            {
                float k = t / 0.12f;
                poseHand = Vector2.Lerp(raiseHand, slamHand, k); hammerAngle = Mathf.Lerp(up, strike, k);
                yield return null;
            }
            poseHand = slamHand;
        }
        else
        {
            up = face < 0 ? -15f : 15f;      // başın üstünde hafif geride
            strike = StrikeAngle(face);
            // yerden kaldırıp başın üstüne
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { hammerAngle = Mathf.Lerp(a0, up, Mathf.SmoothStep(0f, 1f, t / 0.6f)); yield return null; }
            yield return new WaitForSeconds(0.15f);
            // indir
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { hammerAngle = Mathf.Lerp(up, strike, t / 0.12f); yield return null; }
        }
        hammerAngle = strike; yield return null;
        Vector3 hit = hammerPivot.position + hammerPivot.up * hammerReach;
        Shake(0.6f, 0.45f);
        if (bossLight) bossLight.intensity = 5f;
        Dust(new Vector3(hit.x, groundY + 0.2f, 0f), 8);
        for (int i = 0; i < 6; i++) Spark(new Vector3(hit.x, groundY + 0.2f, 0f));
        StartCoroutine(Collapse(pieceIdx));
        yield return new WaitForSeconds(0.35f);
        if (bossLight) bossLight.intensity = 1.6f;
        // başın üstünden geçirip tekrar arkada yere bırak
        if (posed) { yield return new WaitForSeconds(0.25f); SetBossPose(null, false); }
        float back = DragAngle(FaceDir);
        Vector2 fromHand = poseHand;
        for (float t = 0; t < 0.55f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.55f);
            hammerAngle = Mathf.Lerp(strike, back, k);
            if (posed) poseHand = Vector2.Lerp(fromHand, rest, k);
            yield return null;
        }
        hammerAngle = back; handOverride = false;
        bossSmashing = false;
    }

    IEnumerator Roar(SpriteRenderer boss, float dur)
    {
        Vector3 s = boss.transform.localScale;
        Shake(dur, 0.18f);
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float w = 1f + Mathf.Sin(t * 30f) * 0.04f;
            boss.transform.localScale = new Vector3(s.x * w, s.y * (2f - w), s.z);
            if (bossLight) bossLight.intensity = 1.6f + Mathf.Abs(Mathf.Sin(t * 12f)) * 2f;
            yield return null;
        }
        boss.transform.localScale = s; if (bossLight) bossLight.intensity = 1.6f;
    }

    IEnumerator Grab(SpriteRenderer boss)
    {
        Vector3 s = boss.transform.localScale;
        for (float t = 0; t < 0.3f; t += Time.deltaTime) { boss.transform.localScale = new Vector3(s.x * 1.06f, s.y * 0.92f, s.z); yield return null; }
        Vector3 from = pet.transform.position;
        for (float t = 0; t < 0.35f; t += Time.deltaTime)
        {
            Vector3 hand = boss.transform.position + Hand(grabHand) + Vector3.up * 0.35f;
            pet.transform.position = Vector3.Lerp(from, hand, t / 0.35f) + Vector3.up * Mathf.Sin(t / 0.35f * Mathf.PI) * 0.6f;
            yield return null;
        }
        carryingPet = true;
        pet.sortingOrder = boss.sortingOrder + 2;
        boss.transform.localScale = s;
        yield return new WaitForSeconds(0.2f);
    }

    void Spark(Vector3 pos)
    {
        var g = new GameObject("Spark"); g.transform.position = pos;
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = stoneSprite; sr.sortingOrder = 9; UnlitFX.Apply(sr);
        sr.color = new Color(1f, Random.Range(0.5f, 0.85f), 0.2f);
        g.transform.localScale = Vector3.one * Random.Range(0.25f, 0.5f);
        var rb = g.AddComponent<Rigidbody2D>(); rb.gravityScale = 2f;
        rb.linearVelocity = new Vector2(Random.Range(-3f, 3f), Random.Range(2f, 5f));
        Destroy(g, 0.6f);
    }

    // ---------------------------------------------------------------- yolculuk sahneleri
    // ---------------------------------------------------------------- yanardağ yolunda Kanzi'nin sandığı
    // İki karelik kısa sahne: (1) sandık bulunur, açılır, Kanzi'nin notu okunur; (2) iki ultra güç pili kullanılır.
    // Güçlenmenin kendisi boss bölümünde UltraPower tarafından uygulanır.
    float noteAlpha, bannerAlpha;
    static readonly string[] NoteLines = {
        "RED, BLUE -",
        "",
        "THE GOLEM IS TOO STRONG.",
        "YOU CAN'T BEAT IT AS YOU ARE.",
        "",
        "I HID TWO ULTRA POWER CELLS HERE.",
        "USE THEM. THEN COME GET ME!",
    };

    static Sprite ChestSprite(bool open)
    {
        string[] rows = open ? new[] {
            "..kkkkkkkkkkkk..", ".kbbbbbbbbbbbbk.", ".kbBBBBBBBBBBbk.", ".kbbbbbbbbbbbbk.", ".kkkkkkkkkkkkkk.", "kwyyyyyyyyyyyywk",
            "kkkkkkkyykkkkkkk", "kbbbbbbyybbbbbbk", "kbBBBBBBBBBBBBbk", "kbBBBBBBBBBBBBbk", "kbbbbbbbbbbbbbbk", "kkkkkkkkkkkkkkkk" }
          : new[] {
            "..kkkkkkkkkkkk..", ".kBBBBBBBBBBBBk.", "kBbbbbbbbbbbbbBk", "kBbbbbbyybbbbbBk", "kkkkkkkyykkkkkkk",
            "kbbbbbbyybbbbbbk", "kbBBBBBBBBBBBBbk", "kbBBBBBBBBBBBBbk", "kbbbbbbbbbbbbbbk", "kkkkkkkkkkkkkkkk" };
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                tex.SetPixel(x, y, c == 'k' ? new Color32(30, 22, 26, 255) : c == 'b' ? new Color32(120, 76, 44, 255) : c == 'B' ? new Color32(172, 114, 62, 255) :
                    c == 'y' ? new Color32(255, 214, 70, 255) : c == 'w' ? new Color32(255, 250, 210, 255) : new Color32(0, 0, 0, 0));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
    }

    IEnumerator ChestScene()
    {
        if (journeyB == null || journeyB.Length == 0 || journeyB[0] == null) yield break;
        Vector3 origin = new Vector3(540f, 0f, 0f);
        var root = new GameObject("ChestScene");
        for (int i = 0; i < journeyB.Length; i++)
        {
            if (journeyB[i] == null) continue;
            var g = new GameObject("Layer" + i); g.transform.SetParent(root.transform, false);
            g.transform.position = origin;
            var lr = g.AddComponent<SpriteRenderer>(); lr.sprite = journeyB[i];
            lr.drawMode = SpriteDrawMode.Tiled; lr.size = new Vector2(journeyB[i].bounds.size.x * 4f, journeyB[i].bounds.size.y);
            lr.sortingOrder = 100 + i; UnlitFX.Apply(lr);
        }
        float layerH = journeyB[0].bounds.size.y;
        float groundLine = origin.y + layerH * 0.5f - layerH * (97f / 110f);

        var hs = Heroes();
        var hsr = new SpriteRenderer[hs.Length];
        for (int i = 0; i < hs.Length; i++)
        {
            var g = new GameObject("Hero" + i); g.transform.SetParent(root.transform, false);
            var r = g.AddComponent<SpriteRenderer>(); r.sortingOrder = 110; UnlitFX.Apply(r);
            var an = hs[i].GetComponent<PlayerCuteAnim>();
            r.sprite = an && an.runFrames != null && an.runFrames.Length > 0 ? an.runFrames[0] : hs[i].GetComponent<SpriteRenderer>().sprite;
            g.transform.localScale = Vector3.one * 0.36f;
            float x = origin.x + (i == 0 ? -1.9f : 1.9f);
            g.transform.position = new Vector3(x, 0f, 0f);
            float feet = g.transform.position.y - r.bounds.min.y;
            g.transform.position = new Vector3(x, groundLine + feet - 0.05f, 0f);
            hsr[i] = r;
        }

        var cg = new GameObject("Chest"); cg.transform.SetParent(root.transform, false);
        var chest = cg.AddComponent<SpriteRenderer>(); chest.sortingOrder = 109; UnlitFX.Apply(chest);
        chest.sprite = ChestSprite(false);
        cg.transform.localScale = Vector3.one * 1.8f;
        cg.transform.position = new Vector3(origin.x, groundLine - 0.05f, 0f);

        Cut(new Vector3(origin.x, groundLine + 2.4f, 0f), 4.8f);
        if (letterboxTop) letterboxTop.gameObject.SetActive(true);
        if (letterboxBottom) letterboxBottom.gameObject.SetActive(true);
        yield return Fade(1f, 0f, 0.6f);

        // ---- kare 1: sandık ve not
        bool done = false;
        StartCoroutine(PlayLines(new[] { new Line(heroTwo, "BLUE", "Wait... a chest. That's Kanzi's paw mark!") }, 0.3f, () => done = true));
        while (!done) yield return null;

        chest.sprite = ChestSprite(true);
        Shake(0.25f, 0.08f); Sfx.Play("object_tink", 0.7f);
        PixelArt.Burst(cg.transform.position + Vector3.up * 1.1f, chest, new Color32(255, 220, 90, 255), 12);
        var cells = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var g = new GameObject("UltraCell" + i); g.transform.SetParent(root.transform, false);
            var r = g.AddComponent<SpriteRenderer>(); r.sortingOrder = 111; UnlitFX.Apply(r);
            r.sprite = ChargePack.Sprite(); r.color = new Color(1f, 0.9f, 0.45f);
            g.transform.localScale = Vector3.one * 1.5f;
            cells[i] = g.transform;
        }
        Vector3 top = cg.transform.position + Vector3.up * 0.9f;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
            for (int i = 0; i < 2; i++) cells[i].position = top + new Vector3((i == 0 ? -0.55f : 0.55f) * k, 1.3f * k, 0f);
            yield return null;
        }

        for (float a = 0f; a < 1f; a += Time.deltaTime * 3f) { noteAlpha = a; Bob(cells, top); yield return null; }
        noteAlpha = 1f;
        for (float w = 0f; w < 9f; w += Time.deltaTime) { Bob(cells, top); if (w > 1.2f && Pressed()) break; yield return null; }
        for (float a = 1f; a > 0f; a -= Time.deltaTime * 4f) { noteAlpha = a; Bob(cells, top); yield return null; }
        noteAlpha = 0f;

        // ---- kare 2: piller kullanılır
        var from = new[] { cells[0].position, cells[1].position };
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = t / 0.45f; k *= k;
            for (int i = 0; i < 2; i++) cells[i].position = Vector3.Lerp(from[i], hsr[i].bounds.center, k);
            yield return null;
        }
        foreach (var c in cells) Destroy(c.gameObject);
        Shake(0.5f, 0.2f); Sfx.Play("pull_on_vuuup", 0.8f, 1.3f);
        for (int i = 0; i < hsr.Length; i++)
        {
            PixelArt.Burst(hsr[i].bounds.center, hsr[i], new Color32(255, 255, 255, 255), 12);
            PixelArt.Burst(hsr[i].bounds.center, hsr[i], new Color32(255, 220, 90, 255), 16);
            StartCoroutine(Hop(hsr[i].transform, 0.9f, 0.45f));
        }
        bannerAlpha = 1f;
        done = false;
        StartCoroutine(PlayLines(new[] {
            new Line(heroOne, "RED", "Whoa! I feel like I could jump over a castle!"),
            new Line(heroTwo, "BLUE", "Then let's go smash that golem. Hold on, Kanzi!") }, 0.8f, () => done = true));
        while (!done)
        {
            float g = 0.75f + 0.25f * Mathf.Sin(Time.time * 8f);
            foreach (var r in hsr) r.color = new Color(1f, 0.9f + 0.1f * g, 0.55f + 0.45f * g);
            if (Random.value < 6f * Time.deltaTime)
            {
                var r = hsr[Random.Range(0, hsr.Length)];
                PixelArt.Sparks(new Vector3(r.bounds.center.x + Random.Range(-0.5f, 0.5f), r.bounds.min.y + 0.2f, 0f), r, new Color32(255, 220, 90, 255), 1, 1.2f, 1.6f, 0.45f);
            }
            yield return null;
        }
        for (float a = 1f; a > 0f; a -= Time.deltaTime * 2f) { bannerAlpha = a; yield return null; }
        bannerAlpha = 0f;
        yield return Fade(0f, 1f, 1.0f);
        if (letterboxTop) letterboxTop.gameObject.SetActive(false);
        if (letterboxBottom) letterboxBottom.gameObject.SetActive(false);
        Destroy(root);
    }

    static void Bob(Transform[] cells, Vector3 top)
    {
        for (int i = 0; i < cells.Length; i++)
            cells[i].position = top + new Vector3(i == 0 ? -0.55f : 0.55f, 1.3f + Mathf.Sin(Time.time * 3f + i * 1.7f) * 0.1f, 0f);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || (noteAlpha <= 0.01f && bannerAlpha <= 0.01f)) return;
        PixelUI.Begin();
        if (noteAlpha > 0.01f)
        {
            GUI.color = new Color(1f, 1f, 1f, noteAlpha);
            var r = new Rect(500, 150, 920, 430);
            PixelUI.Fill(new Rect(r.x - 8, r.y - 8, r.width + 16, r.height + 16), PixelUI.Ink);
            PixelUI.Fill(r, new Color32(236, 222, 184, 255));                                  // parşömen
            PixelUI.Fill(new Rect(r.x, r.y, r.width, 8), new Color32(250, 240, 210, 255));
            PixelUI.Fill(new Rect(r.x, r.yMax - 10, r.width, 10), new Color32(200, 180, 136, 255));
            var ink = new Color32(64, 44, 36, 255);
            for (int i = 0; i < NoteLines.Length; i++)
                PixelUI.Text(new Rect(r.x + 48, r.y + 44 + i * 40, r.width - 96, 30), NoteLines[i], 3.2f, ink, -1, false);
            PixelUI.Text(new Rect(r.x + 48, r.yMax - 84, r.width - 96, 30), "- KANZI", 3.6f, new Color32(150, 70, 40, 255), 1, false);
            if (Mathf.PingPong(Time.time * 1.5f, 1f) > 0.3f)
                PixelUI.Text(new Rect(r.x, r.yMax + 18, r.width, 22), "PRESS ANY KEY", 2.2f, PixelUI.Cream);
        }
        if (bannerAlpha > 0.01f)
        {
            GUI.color = new Color(1f, 1f, 1f, bannerAlpha);
            PixelUI.Text(new Rect(0, 200, 1920, 60), "ULTRA POWER!", 8f, PixelUI.Gold);
        }
        PixelUI.End();
    }

    struct Line { public Player who; public string name, text; public Line(Player w, string n, string t) { who = w; name = n; text = t; } }

    IEnumerator Journey(Sprite[] layers, Line[] lines, bool last = false)
    {
        Vector3 origin = new Vector3(500f, 0f, 0f);
        var root = new GameObject("Journey");
        float[] speeds = { 0.25f, 1.3f, 3.6f };
        var rows = new List<Transform>();
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] == null) continue;
            var g = new GameObject("Layer" + i); g.transform.SetParent(root.transform, false);
            g.transform.position = origin;
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = layers[i];
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(layers[i].bounds.size.x * 4f, layers[i].bounds.size.y);
            sr.sortingOrder = 100 + i; UnlitFX.Apply(sr);
            rows.Add(g.transform);
        }
        float layerW = layers[0].bounds.size.x, layerH = layers[0].bounds.size.y;
        float groundLine = origin.y + layerH * 0.5f - layerH * (97f / 110f); // çimen/zemin üst çizgisi

        // yürüyen kahraman kopyaları
        var walkers = new List<(SpriteRenderer sr, Sprite[] frames, Vector3 basePos)>();
        float scale = 0.36f;
        float[] xs = { -1.5f, 1.3f };
        var hs = Heroes();
        for (int i = 0; i < hs.Length; i++)
        {
            var src = hs[i]; var anim = src.GetComponent<PlayerCuteAnim>();
            var g = new GameObject("Walker" + i); g.transform.SetParent(root.transform, false);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sortingOrder = 110; UnlitFX.Apply(sr);
            var frames = anim && anim.runFramesSide != null && anim.runFramesSide.Length > 0 ? anim.runFramesSide : anim.runFrames;
            sr.sprite = frames[0];
            g.transform.localScale = Vector3.one * scale;
            g.transform.position = new Vector3(origin.x + xs[i], 0f, 0f);
            float feet = g.transform.position.y - sr.bounds.min.y; // sprite'ın gerçek alt kenarı
            var bp = new Vector3(origin.x + xs[i], groundLine + feet - 0.05f, 0f);
            g.transform.position = bp;
            walkers.Add((sr, frames, bp));
        }

        Cut(origin + new Vector3(0f, 0.2f, 0f), layerH * 0.5f);
        float s0 = camSize;
        if (letterboxTop) letterboxTop.gameObject.SetActive(true);
        if (letterboxBottom) letterboxBottom.gameObject.SetActive(true);
        StartCoroutine(Fade(1f, 0f, 0.6f));

        bool done = false;
        StartCoroutine(PlayLines(lines, 0.9f, () => done = true));
        float t = 0f;
        while (!done || t < journeyDuration * 0.6f)
        {
            t += Time.deltaTime;
            for (int i = 0; i < rows.Count; i++)
            {
                float x = -Mathf.Repeat(t * speeds[Mathf.Min(i, speeds.Length - 1)], layerW);
                rows[i].position = origin + new Vector3(x, 0f, 0f);
            }
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                w.sr.sprite = w.frames[(int)((t + i * 0.13f) * 10f) % w.frames.Length];
                w.sr.transform.position = w.basePos + Vector3.up * Mathf.Abs(Mathf.Sin((t + i * 0.13f) * 10f)) * 0.06f;
            }
            // Ken Burns: yavaş yakınlaşma ve kayma -> hareketli fotoğraf hissi
            // yürüyüp konuşurken kamera yavaşça uzaklaşır
            float kz = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / journeyDuration));
            camSize = Mathf.Lerp(s0 * 0.7f, s0, kz);
            camPos = origin + new Vector3(Mathf.Lerp(-0.1f, 0f, kz), Mathf.Lerp(groundLine - origin.y + s0 * 0.7f - 0.6f, 0f, kz), 0f);
            yield return null;
        }
        yield return Fade(0f, 1f, last ? 1.1f : 0.6f);
        if (letterboxTop) letterboxTop.gameObject.SetActive(false);
        if (letterboxBottom) letterboxBottom.gameObject.SetActive(false);
        Destroy(root);
    }

    IEnumerator PlayLines(Line[] lines, float delay, System.Action onDone)
    {
        yield return new WaitForSeconds(delay);

        if (dialogGroup == null)
        {
            onDone();
            yield break;
        }

        dialogGroup.gameObject.SetActive(true);

        for (float a = 0; a < 1f; a += Time.deltaTime * 4f)
        {
            dialogGroup.alpha = a;
            yield return null;
        }

        dialogGroup.alpha = 1f;

        foreach (var l in lines)
        {
            if (speakerName)
            {
                speakerName.text = l.name;
                speakerName.color = l.who == heroOne
                    ? new Color(1f, 0.45f, 0.4f)
                    : new Color(0.45f, 0.7f, 1f);
            }

            if (portrait)
            {
                var an = l.who.GetComponent<PlayerCuteAnim>();

                portrait.sprite = an && an.runFrames != null && an.runFrames.Length > 0
                    ? an.runFrames[0]
                    : l.who.GetComponent<SpriteRenderer>().sprite;

                portrait.preserveAspect = true;
            }

            // Typing animation
            float t = 0f;
            int shown = 0;

            Sprite still = portrait ? portrait.sprite : null;

            TalkAnim.Set(l.who, true);

            // Start typing audio
            if (typingAudioSource != null && typingAudio != null)
            {
                typingAudioSource.clip = typingAudio;
                typingAudioSource.volume = typingAudioVolume;
                typingAudioSource.loop = true;
                typingAudioSource.Play();
            }

            while (shown < l.text.Length)
            {
                t += Time.deltaTime * 22.8f;
                shown = Mathf.Min(l.text.Length, (int)t);

                dialogText.text = l.text.Substring(0, shown);

                if (portrait)
                {
                    var mouth = TalkAnim.Frame(l.who.isPlayerOne);

                    if (mouth != null)
                        portrait.sprite = mouth;
                }

                if (Pressed())
                {
                    shown = l.text.Length;
                    dialogText.text = l.text;
                    yield return null;
                }

                yield return null;
            }

            // Stop typing audio
            if (typingAudioSource != null && typingAudioSource.isPlaying)
                typingAudioSource.Stop();

            TalkAnim.Set(l.who, false);

            if (portrait && still != null)
                portrait.sprite = still;

            float wait = 0f;

            while (wait < 2.4f && !Pressed())
            {
                wait += Time.deltaTime;
                yield return null;
            }

            yield return null;
        }

        for (float a = 1; a > 0f; a -= Time.deltaTime * 4f)
        {
            dialogGroup.alpha = a;
            yield return null;
        }

        dialogGroup.alpha = 0f;
        dialogGroup.gameObject.SetActive(false);

        onDone();
    }

    bool Pressed()
    {
        return PadInput.AnyDown || (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
               (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
    }
}
