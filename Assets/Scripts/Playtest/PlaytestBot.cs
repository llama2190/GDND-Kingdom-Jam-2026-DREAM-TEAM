using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// İki kişilik otomatik test botu. Oyun koduna dokunmaz: sanal bir klavyeden iki oyuncunun tuşlarına basar.
//  - Explore (keşif): iki bot bitişe doğru yürür, takılınca zıplar/geri döner, mıknatısı rastgele kullanır,
//    bayılan arkadaşını canlandırmaya gider. Her koşuda kişilikleri değişir (temkinli, pervasız...).
//  - Record (kayıt): iki insan oynar, tuşlar fizik adımı bazında PlaytestRoutes/<sahne>.route dosyasına yazılır.
//  - Replay (tekrar): kayıtlı rota defalarca oynatılır; ilk koşu birebir, sonrakiler küçük zamanlama kaymalarıyla.
// Her koşunun sonucu (bitti / öldü / kilitlendi / süre doldu / dünyadan düştü), ölüm ve bayılma yerleri,
// konsol hataları ve kare takılmaları PlaytestReports/ altına .md ve .json olarak yazılır.
// Başlatma: Unity menüsü Tools > Playtest. Build'de: -playtest explore|replay [-runs N] [-speed X]
[DefaultExecutionOrder(-10000)]
public class PlaytestBot : MonoBehaviour
{
    public enum Mode { Explore, Record, Replay, Learn, Watch, Stress, Repro }

    [Serializable]
    public class Config
    {
        public Mode mode = Mode.Explore;
        public string[] scenes = new string[0]; // sahne yolları (Assets/Scenes/...); boşsa build listesindeki bütün sahneler
        public int runsPerLevel = 20;
        public float speed = 4f;
        public float maxRunSeconds = 75f;       // oyun saniyesi
        public int jitterTicks = 2;             // Replay: tuş değişimleri en çok bu kadar fizik adımı kayar
        public int seed = 0;                    // 0 = her seferinde farklı
        public float minutesPerLevel = 4f;      // Learn: bölüm başına gerçek süre bütçesi
        public string reproFile = "";           // Repro: tekrar oynatılacak hata kaydı
    }

    public const string ConfigKey = "Playtest.Config";
    static PlaytestBot inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Config cfg = null;
#if UNITY_EDITOR
        string json = UnityEditor.SessionState.GetString(ConfigKey, "");
        UnityEditor.SessionState.EraseString(ConfigKey); // sonraki normal Play'i etkilemesin
        if (!string.IsNullOrEmpty(json)) cfg = JsonUtility.FromJson<Config>(json);
#endif
        if (cfg == null) cfg = FromCommandLine();
        if (cfg == null || inst != null) return;
        if (cfg.mode == Mode.Learn || cfg.mode == Mode.Watch || cfg.mode == Mode.Stress || cfg.mode == Mode.Repro) { LearnBot.Create(cfg); return; }
        var go = new GameObject("PlaytestBot");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<PlaytestBot>();
        inst.cfg = cfg;
        inst.Begin();
    }

    static Config FromCommandLine()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-playtest");
        if (i < 0) return null;
        var c = new Config();
        if (i + 1 < a.Length && a[i + 1].ToLowerInvariant() == "replay") c.mode = Mode.Replay;
        int r = Array.IndexOf(a, "-runs"); if (r >= 0 && r + 1 < a.Length) int.TryParse(a[r + 1], out c.runsPerLevel);
        int s = Array.IndexOf(a, "-speed"); if (s >= 0 && s + 1 < a.Length) float.TryParse(a[s + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out c.speed);
        return c;
    }

    // ---------------------------------------------------------------- veri

    enum Outcome { Finished, Died, Softlock, Timeout, FellOut, Skipped }

    [Serializable] class Spot { public string who; public float x, y; public string near; public float t; }
    [Serializable] class Run
    {
        public int index; public string outcome; public float seconds; public float progress;
        public string personality = "";
        public List<Spot> deaths = new List<Spot>();
        public List<Spot> faints = new List<Spot>();
        public int errors; public float longestFaint;
    }
    [Serializable] class Level
    {
        public string scene; public string note = "";
        public List<Run> runs = new List<Run>();
        public int frames, hitches; public float worstFrameMs, frameMsSum;
        public float worstX, worstY;
    }
    [Serializable] class Report
    {
        public string mode, started; public float speed; public int runsPerLevel, seed;
        public List<Level> levels = new List<Level>();
        public List<string> errorTexts = new List<string>();
        public List<int> errorCounts = new List<int>();
    }

    class Brain
    {
        public bool p1; public Player pl; public Rigidbody2D rb; public MagnetEnergy en;
        public int dir, jumpPhase; public float magnetUntil, nextDecision, stuckX, stuckT, wanderUntil, faintStart = -1f;
        public int stuckCount, wanderDir;
        public bool wasDead, wasFainted;
        public float jumpiness, magnetLove, energyFloor, careful; public bool waits;
    }

    // tuş bitleri: P1 A D W Space, P2 Left Right Up RightShift
    static readonly Key[] Keys = { Key.A, Key.D, Key.W, Key.Space, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.RightShift };

    Config cfg;
    Report report;
    Level level; Run run;
    readonly List<string> levels = new List<string>();
    int levelIndex = -1, runIndex;
    System.Random rng;

    enum State { Idle, Loading, Starting, Running, Ending, Done }
    State state = State.Idle;
    bool selfLoad, finishedLogged;
    string currentPath = "";
    int startFrames;
    float runStart, bothFaintSince = -1f, startDist;
    float bestDist;
    Outcome pendingOutcome; float endAt;

    Keyboard vk; int lastMask = -1;
    readonly Brain[] brains = { new Brain { p1 = true }, new Brain { p1 = false } };
    Transform finish; Vector2 goal; bool hasFinish;
    MagneticObject[] magnets = new MagneticObject[0];
    readonly RaycastHit2D[] hits = new RaycastHit2D[16];
    readonly Collider2D[] cols = new Collider2D[24];
    static readonly ContactFilter2D AnyCollider = ContactFilter2D.noFilter;

    // kayıt / tekrar
    int tick; readonly List<int> routeTicks = new List<int>(); readonly List<int> routeMasks = new List<int>();
    int routePos, recMask = -1;

    float savedShow, savedOut, savedHold, savedIn;
    InputSettings.BackgroundBehavior savedBackground;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode sEditorInput;
#endif
    string status = "";

    // ---------------------------------------------------------------- kurulum

    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string RouteDir => Path.Combine(Application.isEditor ? Root : Application.persistentDataPath, "PlaytestRoutes");
    static string ReportDir => Path.Combine(Application.isEditor ? Root : Application.persistentDataPath, "PlaytestReports");
    static string RouteFile(string scenePath) => Path.Combine(RouteDir, Path.GetFileNameWithoutExtension(scenePath) + ".route");

    void Begin()
    {
        rng = new System.Random(cfg.seed != 0 ? cfg.seed : Environment.TickCount);
        report = new Report { mode = cfg.mode.ToString(), started = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), speed = cfg.speed, runsPerLevel = cfg.runsPerLevel, seed = cfg.seed };
        Application.logMessageReceived += OnLog;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.runInBackground = true;

        if (cfg.mode != Mode.Record)
        {
            // Sanal klavye: gerçek klavyeye dokunulsa da botun tuşları geçerli olsun
            vk = InputSystem.AddDevice<Keyboard>("PlaytestKeyboard");
            savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            // Editörde Game penceresi odakta olmasa da (arka plan, batch) tuşlar oyuna gitsin
            sEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            // Ölüm geçişi her koşuda 2 saniye yemesin
            savedShow = ScreenFader.showDeathTime; savedOut = ScreenFader.fadeOutTime; savedHold = ScreenFader.holdTime; savedIn = ScreenFader.fadeInTime;
            ScreenFader.showDeathTime = 0.05f; ScreenFader.fadeOutTime = 0.05f; ScreenFader.holdTime = 0.02f; ScreenFader.fadeInTime = 0.05f;
        }

        if (cfg.mode == Mode.Record)
        {
            // Kayıtta sahne akışını oyun yönetir; açık sahneden başla
            currentPath = SceneManager.GetActiveScene().path;
            BeginLevel(currentPath);
            state = State.Starting; startFrames = 2;
            Debug.Log("[Playtest] Kayıt modu: iki kişi oynayın. Bölüm bitince rota kaydedilir: " + RouteDir);
            return;
        }

        if (cfg.scenes != null && cfg.scenes.Length > 0) levels.AddRange(cfg.scenes);
        else for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++) levels.Add(SceneUtility.GetScenePathByBuildIndex(i));
        if (cfg.mode == Mode.Replay) levels.RemoveAll(p => !File.Exists(RouteFile(p)));
        if (levels.Count == 0)
        {
            Debug.LogWarning(cfg.mode == Mode.Replay ? "[Playtest] Kayıtlı rota yok (" + RouteDir + "). Önce Tools > Playtest > Rota kaydet." : "[Playtest] Test edilecek sahne yok.");
            Finish();
            return;
        }
        NextLevel();
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (vk != null)
        {
            InputSystem.RemoveDevice(vk);
            InputSystem.settings.backgroundBehavior = savedBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = sEditorInput;
#endif
            ScreenFader.showDeathTime = savedShow; ScreenFader.fadeOutTime = savedOut; ScreenFader.holdTime = savedHold; ScreenFader.fadeInTime = savedIn;
        }
        Time.timeScale = 1f;
        if (inst == this) inst = null;
    }

    // ---------------------------------------------------------------- sahne akışı

    void BeginLevel(string path)
    {
        currentPath = path;
        level = new Level { scene = Path.GetFileNameWithoutExtension(path) };
        report.levels.Add(level);
        runIndex = 0;
    }

    void NextLevel()
    {
        levelIndex++;
        if (levelIndex >= levels.Count) { Finish(); return; }
        BeginLevel(levels[levelIndex]);
        if (cfg.mode == Mode.Replay) LoadRoute(currentPath);
        LoadCurrent();
    }

    void LoadCurrent()
    {
        selfLoad = true;
        state = State.Loading;
        Time.timeScale = 1f;
        int idx = SceneUtility.GetBuildIndexByScenePath(currentPath);
        if (idx >= 0) { SceneManager.LoadScene(idx); return; }
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(currentPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        level.note = "sahne build listesinde yok, atlandı";
        selfLoad = false;
        NextLevel();
#endif
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (cfg.mode == Mode.Record)
        {
            // Aynı sahne = ölüm sonrası yeniden başlama; farklı sahne = yeni bölüm
            if (scene.path != currentPath) BeginLevel(scene.path);
            else if (state == State.Running) Close(run != null && run.deaths.Count > 0 ? Outcome.Died : Outcome.Timeout);
            state = State.Starting; startFrames = 2;
            return;
        }
        if (selfLoad) { selfLoad = false; state = State.Starting; startFrames = 2; return; }
        if (state == State.Running || state == State.Ending)
        {
            // Oyunun kendi yüklemesi: aynı sahne = ölüm, başka sahne = bölüm bitti
            bool same = scene.path == currentPath;
            if (state == State.Running) Close(same ? Outcome.Died : Outcome.Finished);
            AfterRun(same);
        }
    }

    // Koşu kapandıktan sonra: sıradaki koşu ya da sıradaki bölüm
    void AfterRun(bool freshSceneLoaded)
    {
        runIndex++;
        // Bitişi olmayan sahnede 20 koşu boşa zaman: iki koşu yeter
        int limit = hasFinish ? cfg.runsPerLevel : Mathf.Min(2, cfg.runsPerLevel);
        if (runIndex >= limit) { NextLevel(); return; }
        if (freshSceneLoaded) { state = State.Starting; startFrames = 2; }
        else LoadCurrent();
    }

    void StartRun()
    {
        var a = Player.FindInScene(true);
        var b = Player.FindInScene(false);
        bool cinematic = FindFirstObjectByType<CinematicIntro>() != null;
        if (a == null || b == null || cinematic)
        {
            level.note = cinematic ? "sinematik sahne, atlandı" : "iki oyuncu bulunamadı, atlandı";
            level.runs.Add(new Run { index = 0, outcome = Outcome.Skipped.ToString() });
            if (cfg.mode == Mode.Record) { state = State.Idle; return; }
            NextLevel();
            return;
        }

        Setup(brains[0], a); Setup(brains[1], b);
        var lf = FindFirstObjectByType<LevelFinish>();
        hasFinish = lf != null;
        finish = hasFinish ? lf.transform : null;
        goal = hasFinish ? (Vector2)lf.GetComponent<Collider2D>().bounds.center : new Vector2(a.transform.position.x + 200f, a.transform.position.y);
        if (!hasFinish) level.note = "sahnede LevelFinish yok: bölüm bitirilemez";
        magnets = FindObjectsByType<MagneticObject>(FindObjectsSortMode.None);

        run = new Run { index = runIndex };
        run.personality = Personality(brains[0]) + " | " + Personality(brains[1]);
        startDist = Mathf.Max(0.01f, Dist());
        bestDist = startDist;
        runStart = Time.time;
        bothFaintSince = -1f;
        finishedLogged = false;
        tick = 0; routePos = 0; recMask = -1;
        if (cfg.mode == Mode.Record) { routeTicks.Clear(); routeMasks.Clear(); }
        if (cfg.mode == Mode.Replay) JitterRoute();
        state = State.Running;
    }

    void Setup(Brain br, Player p)
    {
        br.pl = p; br.rb = p.GetComponent<Rigidbody2D>(); br.en = p.GetComponent<MagnetEnergy>();
        br.dir = 0; br.jumpPhase = 0; br.magnetUntil = 0f; br.nextDecision = 0f; br.wanderUntil = 0f;
        br.stuckX = p.transform.position.x; br.stuckT = Time.time; br.stuckCount = 0;
        br.wasDead = false; br.wasFainted = false; br.faintStart = -1f;
        // Her koşuda farklı kişilik: aynı bölüm farklı biçimlerde denensin
        br.jumpiness = Mathf.Lerp(0.01f, 0.12f, R());
        br.magnetLove = Mathf.Lerp(0.15f, 0.9f, R());
        br.energyFloor = R() < 0.25f ? 0f : Mathf.Lerp(0.15f, 0.45f, R()); // dörtte biri enerjiyi sonuna kadar yakar
        br.careful = Mathf.Lerp(0.3f, 1f, R());
        br.waits = R() < 0.7f;
    }

    static string Personality(Brain b) =>
        (b.p1 ? "K:" : "M:") + (b.energyFloor <= 0f ? "pervasız" : "temkinli") + " zıpla=" + b.jumpiness.ToString("0.00", CultureInfo.InvariantCulture) +
        " mıknatıs=" + b.magnetLove.ToString("0.0", CultureInfo.InvariantCulture) + (b.waits ? " bekler" : " beklemez");

    float R() => (float)rng.NextDouble();
    float Range(float a, float b) => a + (b - a) * R();

    float Dist()
    {
        float d = 0f;
        foreach (var b in brains) if (b.rb != null) d = Mathf.Max(d, Vector2.Distance(b.rb.position, goal));
        return d;
    }

    void Close(Outcome o)
    {
        if (run == null) return;
        run.outcome = o.ToString();
        run.seconds = Time.time - runStart;
        run.progress = o == Outcome.Finished ? 1f : Mathf.Clamp01(1f - bestDist / startDist);
        foreach (var b in brains) if (b.faintStart >= 0f) run.longestFaint = Mathf.Max(run.longestFaint, Time.time - b.faintStart);
        level.runs.Add(run);
        if (cfg.mode == Mode.Record && o == Outcome.Finished) SaveRoute();
        run = null;
        Push(0);
        state = State.Ending;
        pendingOutcome = o;
    }

    // Botun kendi sonlandırdığı koşu (kilitlenme, süre, düşme): sahneyi kendisi yeniden yükler
    void EndBySelf(Outcome o)
    {
        Close(o);
        if (cfg.mode == Mode.Record) { state = State.Idle; return; }
        AfterRun(false);
    }

    // ---------------------------------------------------------------- döngü

    void Update()
    {
        if (vk != null && Keyboard.current != vk) vk.MakeCurrent();

        if (state == State.Starting)
        {
            if (--startFrames <= 0) StartRun();
            return;
        }
        if (state == State.Ending)
        {
            // Bölüm bitti logu geldi ama oyun sonraki sahneyi yükleyemedi (son bölüm): kendimiz ilerleyelim
            if (pendingOutcome == Outcome.Finished && cfg.mode != Mode.Record && Time.unscaledTime > endAt) AfterRun(false);
            return;
        }
        if (state != State.Running) return;

        if (cfg.mode != Mode.Record && !ScreenFader.Busy) Time.timeScale = cfg.speed;
        float now = Time.time;
        float elapsed = now - runStart;
        status = level.scene + "  koşu " + (runIndex + 1) + "/" + (cfg.mode == Mode.Record ? "-" : cfg.runsPerLevel.ToString()) + "  " + elapsed.ToString("0") + " sn";

        // kare süresi (ilk yarım saniye sahne yüklemesi sayılmasın)
        if (elapsed > 0.5f)
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            level.frames++; level.frameMsSum += ms;
            if (ms > 50f) level.hitches++;
            if (ms > level.worstFrameMs) { level.worstFrameMs = ms; var p = brains[0].rb != null ? brains[0].rb.position : Vector2.zero; level.worstX = p.x; level.worstY = p.y; }
        }

        Track(brains[0], now); Track(brains[1], now);
        bestDist = Mathf.Min(bestDist, Dist());

        if (finishedLogged)
        {
            Close(Outcome.Finished);
            endAt = Time.unscaledTime + 3f; // oyun sonraki sahneyi yüklerse OnSceneLoaded devralır
            return;
        }
        if (ScreenFader.Busy) return; // ölüm geçişi sürüyor; yeniden yüklenince kapanır

        bool f0 = brains[0].en != null && brains[0].en.Fainted, f1 = brains[1].en != null && brains[1].en.Fainted;
        if (f0 && f1) { if (bothFaintSince < 0f) bothFaintSince = now; }
        else bothFaintSince = -1f;

        if (bothFaintSince >= 0f && now - bothFaintSince > 3f) { EndBySelf(Outcome.Softlock); return; }
        foreach (var b in brains)
            if (b.rb != null && b.rb.position.y < -60f) { run.deaths.Add(new Spot { who = Who(b), x = b.rb.position.x, y = b.rb.position.y, near = "dünyanın altı", t = elapsed }); EndBySelf(Outcome.FellOut); return; }
        if (cfg.mode != Mode.Record && elapsed > cfg.maxRunSeconds) { EndBySelf(Outcome.Timeout); return; }

        if (cfg.mode == Mode.Explore)
        {
            Think(brains[0], brains[1], now); Think(brains[1], brains[0], now);
            Push(MaskOf(brains[0], now) | MaskOf(brains[1], now));
        }
    }

    void FixedUpdate()
    {
        if (state != State.Running) return;
        if (cfg.mode == Mode.Record)
        {
            var kb = Keyboard.current;
            int m = 0;
            if (kb != null) for (int i = 0; i < Keys.Length; i++) if (kb[Keys[i]].isPressed) m |= 1 << i;
            if (m != recMask) { routeTicks.Add(tick); routeMasks.Add(m); recMask = m; }
        }
        else if (cfg.mode == Mode.Replay)
        {
            while (routePos < routeTicks.Count && routeTicks[routePos] <= tick) { Push(routeMasks[routePos]); routePos++; }
        }
        tick++;
    }

    static string Who(Brain b) => b.p1 ? "Kırmızı" : "Mavi";

    void Track(Brain b, float now)
    {
        if (b.en == null || run == null) return;
        if (b.en.Dead && !b.wasDead)
            run.deaths.Add(new Spot { who = Who(b), x = b.rb.position.x, y = b.rb.position.y, near = HazardName(b.rb.position), t = now - runStart });
        if (b.en.Fainted && !b.wasFainted)
        {
            b.faintStart = now;
            run.faints.Add(new Spot { who = Who(b), x = b.rb.position.x, y = b.rb.position.y, near = "", t = now - runStart });
        }
        if (!b.en.Fainted && b.wasFainted && b.faintStart >= 0f) { run.longestFaint = Mathf.Max(run.longestFaint, now - b.faintStart); b.faintStart = -1f; }
        b.wasDead = b.en.Dead; b.wasFainted = b.en.Fainted;
    }

    // ---------------------------------------------------------------- keşif zekâsı

    void Jump(Brain b) { if (b.jumpPhase == 0) b.jumpPhase = 3; }

    void Think(Brain b, Brain partner, float now)
    {
        if (b.pl == null || b.rb == null) return;
        bool down = b.en != null && b.en.Down;
        if (!b.pl.enabled || down) { b.dir = 0; b.magnetUntil = 0f; return; }
        if (now < b.nextDecision) return;
        b.nextDecision = now + 0.1f;

        Vector2 pos = b.rb.position;
        bool reviving = false;

        if (partner.en != null && partner.en.Fainted && partner.rb != null)
        {
            // Arkadaş bayıldı: yanına git, mıknatısı tut
            Vector2 pp = partner.rb.position;
            float d = Vector2.Distance(pp, pos);
            b.dir = Mathf.Abs(pp.x - pos.x) > 1.2f ? (pp.x > pos.x ? 1 : -1) : 0;
            if (pp.y - pos.y > 1.2f && Mathf.Abs(pp.x - pos.x) < 3f && R() < 0.5f) Jump(b);
            if (d <= 2.2f && b.en != null && b.en.Normalized > 0.3f) { b.magnetUntil = now + 0.3f; reviving = true; }
        }
        else if (now < b.wanderUntil)
        {
            b.dir = b.wanderDir;
            if (R() < 0.25f) Jump(b);
        }
        else
        {
            float tx = goal.x;
            bool partnerUp = partner.rb != null && !(partner.en != null && partner.en.Down);
            float lead = (pos.x - (partnerUp ? partner.rb.position.x : pos.x)) * Mathf.Sign(tx - pos.x);
            if (b.waits && partnerUp && lead > 7f) b.dir = 0;                 // arkadaşını bekle
            else b.dir = Mathf.Abs(tx - pos.x) > 0.5f ? (tx > pos.x ? 1 : -1) : 0;
            if (goal.y - pos.y > 1.5f && Mathf.Abs(tx - pos.x) < 4f && R() < 0.5f) Jump(b);
        }

        // Takıldı mı: önce zıpla, olmuyorsa bir süre başka bir şey dene
        if (b.dir != 0)
        {
            if (now - b.stuckT > 0.6f)
            {
                if (Mathf.Abs(pos.x - b.stuckX) < 0.25f)
                {
                    Jump(b);
                    if (++b.stuckCount >= 3)
                    {
                        b.stuckCount = 0;
                        b.wanderUntil = now + Range(0.8f, 2.5f);
                        b.wanderDir = R() < 0.65f ? -b.dir : b.dir;
                        if (R() < b.magnetLove) b.magnetUntil = now + Range(0.3f, 2f);
                    }
                }
                else b.stuckCount = 0;
                b.stuckX = pos.x; b.stuckT = now;
            }
        }
        else { b.stuckX = pos.x; b.stuckT = now; }

        // Önünde tehlike ya da boşluk varsa zıpla (temkinlilik oranında)
        if (b.dir != 0 && b.pl.IsGrounded)
        {
            Vector2 ahead = pos + new Vector2(b.dir * 1.4f, 0f);
            if (HazardName(ahead, 1.2f) != null) { if (R() < b.careful) Jump(b); }
            else if (!GroundBelow(ahead + Vector2.up * 0.5f, 5f) && R() < b.careful) Jump(b);
        }
        if (R() < b.jumpiness) Jump(b);

        // Mıknatıs: yakında manyetik obje varsa sık, yoksa ara sıra
        if (!reviving && now >= b.magnetUntil)
        {
            float near = float.MaxValue;
            foreach (var m in magnets) if (m != null) near = Mathf.Min(near, Vector2.Distance(m.transform.position, pos));
            if (near < 7f) { if (R() < b.magnetLove * 0.35f) b.magnetUntil = now + Range(0.4f, 2.5f); }
            else if (R() < 0.02f) b.magnetUntil = now + Range(0.2f, 1f);
        }
        if (!reviving && b.en != null && b.en.Normalized < b.energyFloor) b.magnetUntil = 0f;
    }

    int MaskOf(Brain b, float now)
    {
        int o = b.p1 ? 0 : 4, m = 0;
        if (b.dir < 0) m |= 1 << o;
        if (b.dir > 0) m |= 1 << (o + 1);
        // zıplama tuşu 3 kare basılı, 2 kare bırakılmış: her zıplama yeni bir basış sayılsın
        if (b.jumpPhase > 0) { m |= 1 << (o + 2); if (--b.jumpPhase == 0) b.jumpPhase = -2; }
        else if (b.jumpPhase < 0) b.jumpPhase++;
        if (now < b.magnetUntil) m |= 1 << (o + 3);
        return m;
    }

    void Push(int mask)
    {
        if (vk == null || mask == lastMask) return;
        lastMask = mask;
        var st = new KeyboardState();
        for (int i = 0; i < Keys.Length; i++) if ((mask & (1 << i)) != 0) st.Set(Keys[i], true);
        // Pencere odakta değilse sanal klavye devre dışı kalır ve olaylar düşer; o zaman durumu doğrudan yaz
        if (!vk.enabled) InputState.Change(vk, st);
        else InputSystem.QueueStateEvent(vk, st);
    }

    bool GroundBelow(Vector2 from, float dist)
    {
        int n = Physics2D.Raycast(from, Vector2.down, AnyCollider, hits, dist);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger || c.GetComponentInParent<Player>() != null) continue;
            return true;
        }
        return false;
    }

    // Yakındaki tehlikenin türü (ölüm sebebi tahmini ve zıplama refleksi için); yoksa null
    string HazardName(Vector2 at, float radius = 2.5f)
    {
        int n = Physics2D.OverlapCircle(at, radius, AnyCollider, cols);
        string best = null; float bestD = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var c = cols[i];
            if (c == null) continue;
            string name = c.GetComponentInParent<Spikes>() != null ? "Spikes"
                : c.GetComponentInParent<LavaBastard>() != null ? "LavaBastard"
                : c.GetComponentInParent<MagnetBullet>() != null ? "MagnetBullet"
                : c.GetComponentInParent<IronGolem>() != null ? "IronGolem"
                : c.GetComponentInParent<LavaBoss>() != null ? "LavaBoss" : null;
            if (name == null) continue;
            float d = Vector2.Distance(c.ClosestPoint(at), at);
            if (d < bestD) { bestD = d; best = name; }
        }
        if (best == null && radius >= 2.5f)
            foreach (var l in FindObjectsByType<LaserGun>(FindObjectsSortMode.None))
                if (Mathf.Abs(l.transform.position.x - at.x) < 2f || Mathf.Abs(l.transform.position.y - at.y) < 2f) { best = "LaserGun (tahmin)"; break; }
        return best;
    }

    // ---------------------------------------------------------------- rota

    void SaveRoute()
    {
        Directory.CreateDirectory(RouteDir);
        var sb = new StringBuilder();
        for (int i = 0; i < routeTicks.Count; i++) sb.Append(routeTicks[i]).Append(' ').Append(routeMasks[i]).Append('\n');
        File.WriteAllText(RouteFile(currentPath), sb.ToString());
        Debug.Log("[Playtest] Rota kaydedildi: " + RouteFile(currentPath) + " (" + routeTicks.Count + " tuş değişimi, " + tick + " adım)");
    }

    readonly List<int> baseTicks = new List<int>();
    void LoadRoute(string scenePath)
    {
        baseTicks.Clear(); routeMasks.Clear();
        foreach (var line in File.ReadAllLines(RouteFile(scenePath)))
        {
            var p = line.Split(' ');
            if (p.Length == 2 && int.TryParse(p[0], out int t) && int.TryParse(p[1], out int m)) { baseTicks.Add(t); routeMasks.Add(m); }
        }
    }

    // İlk koşu birebir; sonrakilerde her tuş değişimi birkaç fizik adımı erken ya da geç gelir
    void JitterRoute()
    {
        routeTicks.Clear();
        int prev = 0;
        for (int i = 0; i < baseTicks.Count; i++)
        {
            int t = baseTicks[i];
            if (runIndex > 0 && cfg.jitterTicks > 0) t += rng.Next(-cfg.jitterTicks, cfg.jitterTicks + 1);
            t = Mathf.Max(t, prev);
            routeTicks.Add(t); prev = t;
        }
    }

    // ---------------------------------------------------------------- log ve rapor

    void OnLog(string msg, string stack, LogType type)
    {
        if (msg != null && msg.StartsWith("Bölüm tamamlandı")) { finishedLogged = true; return; }
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (msg == null || msg.StartsWith("[Playtest]")) return;
        string first = stack != null ? stack.Split('\n')[0] : "";
        string key = (level != null ? level.scene : "?") + ": " + msg + (first.Length > 0 ? "  @ " + first : "");
        int i = report.errorTexts.IndexOf(key);
        if (i < 0) { report.errorTexts.Add(key); report.errorCounts.Add(1); } else report.errorCounts[i]++;
        if (run != null) run.errors++;
    }

    void Finish()
    {
        if (state == State.Done) return;
        state = State.Done;
        Push(0);
        Time.timeScale = 1f;
        string path = WriteReport();
        Debug.Log("[Playtest] Bitti. Rapor: " + path);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnApplicationQuit()
    {
        // Kayıt modu ya da elle durdurma: o ana kadarki sonuçlar yine yazılsın
        if (state != State.Done && report != null && report.levels.Any(l => l.runs.Count > 0)) { state = State.Done; WriteReport(); }
    }

    string WriteReport()
    {
        Directory.CreateDirectory(ReportDir);
        string name = "playtest_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + cfg.mode.ToString().ToLowerInvariant();
        File.WriteAllText(Path.Combine(ReportDir, name + ".json"), JsonUtility.ToJson(report, true));
        string md = Path.Combine(ReportDir, name + ".md");
        File.WriteAllText(md, Markdown());
        return md;
    }

    static string F(float v, string fmt = "0.0") => v.ToString(fmt, CultureInfo.InvariantCulture);

    string Markdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Playtest raporu (" + report.mode + ")");
        sb.AppendLine();
        sb.AppendLine("Başlangıç: " + report.started + " | hız: " + F(report.speed) + "x | bölüm başına koşu: " + report.runsPerLevel);
        sb.AppendLine();
        sb.AppendLine("| Bölüm | Koşu | Bitti | Öldü | Kilitlendi | Süre doldu | Düştü | Ort. bitiş (sn) | Ort. ilerleme | Bayılma | Not |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var l in report.levels)
        {
            int C(Outcome o) => l.runs.Count(r => r.outcome == o.ToString());
            var real = l.runs.Where(r => r.outcome != Outcome.Skipped.ToString()).ToList();
            var fin = real.Where(r => r.outcome == Outcome.Finished.ToString()).ToList();
            sb.AppendLine("| " + l.scene + " | " + real.Count + " | " + C(Outcome.Finished) + " | " + C(Outcome.Died) + " | " + C(Outcome.Softlock) + " | " + C(Outcome.Timeout) + " | " + C(Outcome.FellOut) +
                " | " + (fin.Count > 0 ? F(fin.Average(r => r.seconds)) : "-") + " | " + (real.Count > 0 ? F(real.Average(r => r.progress) * 100f, "0") + "%" : "-") +
                " | " + real.Sum(r => r.faints.Count) + " | " + l.note + " |");
        }

        sb.AppendLine();
        sb.AppendLine("## Ölüm yerleri (2 birimlik kareler)");
        sb.AppendLine();
        foreach (var l in report.levels)
        {
            var groups = l.runs.SelectMany(r => r.deaths)
                .GroupBy(d => (Mathf.Round(d.x / 2f) * 2f, Mathf.Round(d.y / 2f) * 2f, d.near ?? "bilinmiyor"))
                .OrderByDescending(g => g.Count()).Take(8).ToList();
            if (groups.Count == 0) continue;
            sb.AppendLine("**" + l.scene + "**");
            foreach (var g in groups)
                sb.AppendLine("- x≈" + F(g.Key.Item1, "0") + ", y≈" + F(g.Key.Item2, "0") + ": " + g.Count() + " ölüm, yakındaki tehlike: " + g.Key.Item3 +
                    " (Kırmızı " + g.Count(d => d.who == "Kırmızı") + ", Mavi " + g.Count(d => d.who == "Mavi") + ")");
            sb.AppendLine();
        }

        sb.AppendLine("## Kilitlenmeler ve uzun bayılmalar");
        sb.AppendLine();
        bool any = false;
        foreach (var l in report.levels)
            foreach (var r in l.runs)
            {
                if (r.outcome == Outcome.Softlock.ToString())
                { any = true; sb.AppendLine("- " + l.scene + " koşu " + (r.index + 1) + ": iki oyuncu birden bayıldı, " + F(r.seconds) + ". saniyede. Yerler: " + string.Join("; ", r.faints.Select(f => f.who + " x=" + F(f.x) + " y=" + F(f.y)))); }
                else if (r.longestFaint > 10f)
                { any = true; sb.AppendLine("- " + l.scene + " koşu " + (r.index + 1) + ": bir oyuncu " + F(r.longestFaint, "0") + " sn baygın kaldı (arkadaşı ulaşamadı ya da canlandıramadı)."); }
                else if (r.outcome == Outcome.FellOut.ToString())
                { any = true; sb.AppendLine("- " + l.scene + " koşu " + (r.index + 1) + ": oyuncu dünyanın altına düştü (x=" + (r.deaths.Count > 0 ? F(r.deaths[r.deaths.Count - 1].x) : "?") + "). Ölüm bölgesi yok."); }
            }
        if (!any) sb.AppendLine("Yok.");

        sb.AppendLine();
        sb.AppendLine("## Konsol hataları");
        sb.AppendLine();
        if (report.errorTexts.Count == 0) sb.AppendLine("Yok.");
        for (int i = 0; i < report.errorTexts.Count; i++) sb.AppendLine("- " + report.errorCounts[i] + "x " + report.errorTexts[i]);

        sb.AppendLine();
        sb.AppendLine("## Kare süreleri (" + F(report.speed) + "x hızda; yüksek hız kare süresini uzatır)");
        sb.AppendLine();
        sb.AppendLine("| Bölüm | Kare | Ort. ms | 50 ms üstü | En kötü ms | En kötü karede Kırmızı |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var l in report.levels)
            if (l.frames > 0)
                sb.AppendLine("| " + l.scene + " | " + l.frames + " | " + F(l.frameMsSum / l.frames) + " | " + l.hitches + " | " + F(l.worstFrameMs, "0") + " | x=" + F(l.worstX) + " y=" + F(l.worstY) + " |");

        sb.AppendLine();
        sb.AppendLine("## Koşular");
        sb.AppendLine();
        foreach (var l in report.levels)
            foreach (var r in l.runs)
                if (r.outcome != Outcome.Skipped.ToString())
                    sb.AppendLine("- " + l.scene + " #" + (r.index + 1) + ": " + r.outcome + ", " + F(r.seconds) + " sn, ilerleme " + F(r.progress * 100f, "0") + "%, bayılma " + r.faints.Count + (r.errors > 0 ? ", hata " + r.errors : "") + " [" + r.personality + "]");
        return sb.ToString();
    }

    void OnGUI()
    {
        if (state == State.Done) return;
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(new Rect(10, Screen.height - 26, 700, 22), "PLAYTEST " + cfg.mode + (cfg.mode == Mode.Record ? "" : " " + cfg.speed + "x") + "  " + status);
    }
}
