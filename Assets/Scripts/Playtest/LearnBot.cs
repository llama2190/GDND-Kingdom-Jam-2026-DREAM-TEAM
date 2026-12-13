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

// Öğrenen iki kişilik test botu.
// Yöntem (Go-Explore): bot ulaştığı her yeri, oraya götüren tuş dizisiyle birlikte hafızasına yazar. Her denemede
// hafızadan umut vadeden bir nokta seçer, tuşları baştan oynatıp oraya döner ve oradan yeni şeyler dener.
// Oyun sabit adımla (kare başına tam bir fizik adımı) koştuğu için aynı tuşlar aynı sonucu verir.
// Hafıza PlaytestBrain/<sahne>.json dosyasında saklanır: her oturum bir öncekinin kaldığı yerden devam eder.
// Bölüm çözülünce çözüm kaydedilir, birebir ve küçük zamanlama kaymalarıyla tekrar oynatılıp sağlamlığı ölçülür.
// Bot oynarken gördüklerini (mıknatıs ne yaptı, nerede öldük, nerede takıldık) günlüğe yazar ve hataları arar:
// çift bayılma kilidi, dünyadan düşme, konsol hataları, kameranın dışında kalma, düğmesiz bitirme, bitişi olmayan bölüm.
// Başlatma: Tools > Playtest > Öğrenen bot. Çözümü izlemek için: Tools > Playtest > Botun çözümünü izle.
[DefaultExecutionOrder(-10000)]
public class LearnBot : MonoBehaviour
{
    // ---------------------------------------------------------------- veri

    class Traj
    {
        public List<int> f = new List<int>(), m = new List<int>();
        public int len;
        public void Add(int mask) { if (m.Count == 0 || m[m.Count - 1] != mask) { f.Add(len); m.Add(mask); } len++; }
        public Traj Clone() => new Traj { f = new List<int>(f), m = new List<int>(m), len = len };
        public int At(int frame, ref int cursor)
        {
            if (m.Count == 0) return 0;
            while (cursor + 1 < f.Count && f[cursor + 1] <= frame) cursor++;
            return m[cursor];
        }
    }

    class Cell
    {
        public long key; public Traj traj; public float score; public int chosen, deaths, misses;
        public float x1, y1, x2, y2;
    }

    [Serializable] class TrajData { public int[] f = new int[0], m = new int[0]; public int len; }
    [Serializable] class CellData { public long key; public TrajData traj; public float score; public int chosen, deaths; public float x1, y1, x2, y2; }
    [Serializable] class HotData { public int gx, gy, deaths; public string cause; public int[] tries = new int[0], ok = new int[0]; }
    [Serializable] class BrainFile
    {
        public int version; // puanlama değişince artar: eski hücreler atılır, ölüm noktaları ve çözüm kalır
        public string scene; public long sceneStamp; public int sessions, iterations, deaths;
        public bool solved; public TrajData solution = new TrajData();
        public int solveIterations, solveDeaths;
        public CellData[] cells = new CellData[0];
        public HotData[] hots = new HotData[0];
    }

    // Tekrar üretilebilir hata kaydı: aynı sahne + aynı tohum + aynı tuşlar = aynı hata
    [Serializable] class ReproFile
    {
        public string scene, type, description, screenshot = "";
        public int seed = Seed, frames; public float seconds, x1, y1, x2, y2;
        public TrajData keys = new TrajData();
        public string[] readable = new string[0];
    }

    // Çok ölünen yer ve orada denenen taktiklerin karnesi
    class Hot
    {
        public int gx, gy, deaths; public string cause = "";
        public int[] tries = new int[Tactics.Length], ok = new int[Tactics.Length];
        public Vector2 Center => new Vector2(gx * 2f, gy * 2f);
    }

    // Uyarlanma taktikleri: aynı engelde 5 kez ölünce rastgele denemek yerine bunlar sırayla denenir
    static readonly string[] Tactics =
    {
        "engele 0,8 birim kala zıpla", "engele 1,6 birim kala zıpla", "engele 2,4 birim kala zıpla", "engele 3,2 birim kala zıpla", "engele 4 birim kala zıpla",
        "0,8 sn bekle, sonra 2 birim kala zıpla", "mıknatısı tutarak yürü", "1,8 sn bekle (zamanlama), sonra 1,6 birim kala zıpla", "zıplamadan yürü"
    };
    static readonly float[] TacticJump = { 0.8f, 1.6f, 2.4f, 3.2f, 4f, 2f, -1f, 1.6f, -1f };
    static readonly int[] TacticWait = { 0, 0, 0, 0, 0, 40, 0, 90, 0 };
    const int Seed = 12345;

    const int BrainVersion = 2;

    class Bot
    {
        public Vector2 target; public string targetName = "bitiş"; public int hold;
        public bool p1; public Player pl; public Rigidbody2D rb; public MagnetEnergy en; public Collider2D col;
        public int dir, left, jumpPhase; public bool magnet; public string intent = "";
        public bool wasFainted; public int faintFrame;
        public bool holding; public MagneticObject holdObj; public float holdStartDist; public Vector2 holdObjStart; public int holdFrames;
        public int offCam, stuckIn;
        public Hot hot; public int tactic, hotFrames, hotWait, hotDir; public bool hotJumped;
        public string Name => p1 ? "Kırmızı" : "Mavi";
    }

    class Replay { public Traj traj; public int jitter; public string label; }

    class LevelLog
    {
        public string scene; public string note = "";
        public bool solved, solvedBefore, regression; public float solutionSeconds;
        public int solveIterations = -1, solveDeaths = -1, stressRuns;
        public List<string> repros = new List<string>();
        public int[] patternDeaths = new int[StressNames.Length], patternRuns = new int[StressNames.Length];
        public int iterations, deaths, softlocks, fells, newCells, hits, misses, cellsTotal, sessions, iterationsAllTime;
        public int exact, exactOk, j2, j2Ok, j5, j5Ok;
        public float bestProgress; public Vector2 far1, far2; public string farNear = "";
        public List<string> journal = new List<string>();
        public List<string> findings = new List<string>();
        public Dictionary<string, int> hotspots = new Dictionary<string, int>();
        public string solutionNotes = "";
        public float realSeconds;
    }

    static readonly Key[] Keys = { Key.A, Key.D, Key.W, Key.Space, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.RightShift };
    const float Dt = 0.02f;

    static readonly string[] StressNames =
    {
        "aralıksız zıplama", "her karede sağ-sol", "hızlı sağ-sol + zıplama", "bütün tuşlara rastgele basma",
        "duvara yaslanıp zıplama", "mıknatıs tuşunu açıp kapama", "platform kenarında gidip gelme", "ikisi de mıknatısı hiç bırakmıyor"
    };

    PlaytestBot.Config cfg;
    bool watch, stress, repro;
    ReproFile reproFile;
    readonly Dictionary<long, Hot> hots = new Dictionary<long, Hot>();
    int pattern, patternDir;
    readonly List<string> levels = new List<string>();
    readonly List<LevelLog> logs = new List<LevelLog>();
    readonly Dictionary<string, int> errors = new Dictionary<string, int>();
    int errorTotal;
    int levelIndex = -1;
    LevelLog log;
    string path = "";
    System.Random rng;

    enum State { Idle, Loading, Warmup, Running, WaitFader, Done }
    State state = State.Idle;
    bool selfLoad; int warm, waitFrames;
    float levelStartReal;

    // hafıza
    readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
    Traj solution; bool solutionChecked;
    readonly Queue<Replay> replays = new Queue<Replay>();
    float bestScore; int sinceNewCell, sinceBest, lastStagnationNote;
    int brainIterations, brainDeaths, brainSessions; bool brainSolved;
    int solveIterations = -1, solveDeaths = -1;

    // deneme
    Traj cur, prefix; Replay replay; Traj replayTraj;
    Cell source; int cursor, frame, exploreLeft, exploredFrames, iterNew;
    bool reckless; int clashLeft, bothFaint;
    int world0Buttons, world0Enemies, world0Crates, world0Turrets, lastWorld;
    float startDist = -1f;

    // sahne
    readonly Bot[] bots = { new Bot { p1 = true }, new Bot { p1 = false } };
    Vector2 goal; Bounds goalBounds; bool hasFinish; LevelFinish finish;
    MagneticObject[] magnets = new MagneticObject[0];
    Button[] buttons = new Button[0];
    LavaBastard[] enemies = new LavaBastard[0];
    BreakableCrate[] crates = new BreakableCrate[0];
    MagnetTurret[] turrets = new MagnetTurret[0];
    LaserGun[] lasers = new LaserGun[0];
    Camera cam;
    readonly RaycastHit2D[] hits = new RaycastHit2D[16];
    readonly Collider2D[] cols = new Collider2D[24];
    readonly HashSet<string> noted = new HashSet<string>();
    int shots;

    Keyboard vk; int lastMask = -1;
    float sShow, sOut, sHold, sIn; int sTarget, sVsync;
    InputSettings.BackgroundBehavior sBackground;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode sEditorInput;
#endif
    string caption = "";

    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string BrainDir => Path.Combine(Application.isEditor ? Root : Application.persistentDataPath, "PlaytestBrain");
    static string ReportDir => Path.Combine(Application.isEditor ? Root : Application.persistentDataPath, "PlaytestReports");
    static string BrainPath(string scenePath) => Path.Combine(BrainDir, Path.GetFileNameWithoutExtension(scenePath) + ".json");
    static string F(float v, string fmt = "0.0") => v.ToString(fmt, CultureInfo.InvariantCulture);
    string T() => F(frame * Dt) + " sn";

    // ---------------------------------------------------------------- kurulum

    public static void Create(PlaytestBot.Config c)
    {
        var go = new GameObject("LearnBot");
        DontDestroyOnLoad(go);
        var b = go.AddComponent<LearnBot>();
        b.cfg = c;
        b.repro = c.mode == PlaytestBot.Mode.Repro;
        b.watch = c.mode == PlaytestBot.Mode.Watch || b.repro;
        b.stress = c.mode == PlaytestBot.Mode.Stress;
        b.Begin();
    }

    void Begin()
    {
        rng = new System.Random(cfg.seed != 0 ? cfg.seed : Environment.TickCount);
        Application.logMessageReceived += OnLog;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.runInBackground = true;

        vk = InputSystem.AddDevice<Keyboard>("LearnBotKeyboard");
        sBackground = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        // Editörde Game penceresi odakta olmasa da (arka plan, batch) tuşlar oyuna gitsin
        sEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        sShow = ScreenFader.showDeathTime; sOut = ScreenFader.fadeOutTime; sHold = ScreenFader.holdTime; sIn = ScreenFader.fadeInTime;
        if (!watch) { ScreenFader.showDeathTime = 0.02f; ScreenFader.fadeOutTime = 0.02f; ScreenFader.holdTime = 0.01f; ScreenFader.fadeInTime = 0.02f; }
        sTarget = Application.targetFrameRate; sVsync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = watch ? 50 : -1; // izlemede gerçek hız, öğrenmede olabildiğince hızlı
        Time.captureDeltaTime = Dt;                     // her kare tam bir fizik adımı: aynı tuşlar aynı sonucu verir

        if (repro)
        {
            try { reproFile = JsonUtility.FromJson<ReproFile>(File.ReadAllText(cfg.reproFile)); } catch (Exception e) { Debug.LogWarning("[Playtest] Hata kaydı okunamadı: " + e.Message); }
            if (reproFile != null) levels.Add(reproFile.scene);
        }
        else if (cfg.scenes != null && cfg.scenes.Length > 0) levels.AddRange(cfg.scenes);
        else for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++) levels.Add(SceneUtility.GetScenePathByBuildIndex(i));
        if (watch && !repro) levels.RemoveAll(p => !HasSolution(p));
        if (levels.Count == 0) { Debug.LogWarning(watch ? "[Playtest] İzlenecek çözüm yok. Önce öğrenen botu çalıştır." : "[Playtest] Test edilecek sahne yok."); Finish(); return; }
        NextLevel();
    }

    static bool HasSolution(string scenePath)
    {
        try { return File.Exists(BrainPath(scenePath)) && JsonUtility.FromJson<BrainFile>(File.ReadAllText(BrainPath(scenePath))).solved; }
        catch { return false; }
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (vk != null)
        {
            InputSystem.RemoveDevice(vk);
            InputSystem.settings.backgroundBehavior = sBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = sEditorInput;
#endif
            ScreenFader.showDeathTime = sShow; ScreenFader.fadeOutTime = sOut; ScreenFader.holdTime = sHold; ScreenFader.fadeInTime = sIn;
            Application.targetFrameRate = sTarget; QualitySettings.vSyncCount = sVsync;
        }
        Time.captureDeltaTime = 0f;
        Time.timeScale = 1f;
    }

    // ---------------------------------------------------------------- bölüm akışı

    void NextLevel()
    {
        if (log != null) CloseLevel();
        levelIndex++;
        if (levelIndex >= levels.Count) { Finish(); return; }
        path = levels[levelIndex];
        log = new LevelLog { scene = Path.GetFileNameWithoutExtension(path) };
        logs.Add(log);
        cells.Clear(); replays.Clear(); noted.Clear(); hots.Clear();
        solution = null; solutionChecked = false; startDist = -1f; bestScore = float.MinValue;
        sinceNewCell = 0; sinceBest = 0; lastStagnationNote = 0; shots = 0;
        brainIterations = 0; brainDeaths = 0; brainSessions = 0; brainSolved = false; solveIterations = -1; solveDeaths = -1;
        LoadBrain();
        levelStartReal = Time.realtimeSinceStartup;
        if (repro) { replays.Enqueue(new Replay { traj = Unpack(reproFile.keys), label = "izle" }); Debug.Log("[Playtest] Hata tekrar oynatılıyor: " + reproFile.type + " - " + reproFile.description); }
        else if (watch) { if (solution != null) replays.Enqueue(new Replay { traj = solution, label = "izle" }); }
        else if (stress) { }
        else if (solution != null) replays.Enqueue(new Replay { traj = solution, label = "regresyon" });
        LoadLevel();
    }

    void LoadLevel()
    {
        Push(0);
        selfLoad = true;
        state = State.Loading;
        Time.timeScale = 1f;
        int idx = SceneUtility.GetBuildIndexByScenePath(path);
        if (idx >= 0) { SceneManager.LoadScene(idx); return; }
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        log.note = "sahne build listesinde yok, atlandı";
        selfLoad = false;
        NextLevel();
#endif
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || state == State.Done) return;
        if (selfLoad) { selfLoad = false; state = State.Warmup; warm = 3; return; }
        // Oyunun kendi yüklemesi: aynı sahne = ölüm sonrası yeniden başlama; başka sahne = bizim dışımızda geçiş
        if (scene.path == path) { state = State.Warmup; warm = 3; }
        else LoadLevel();
    }

    bool OverBudget(float extra = 0f) => Time.realtimeSinceStartup - levelStartReal > cfg.minutesPerLevel * 60f + extra;

    bool LevelDone()
    {
        if (stress) return log.stressRuns >= Mathf.Max(1, cfg.runsPerLevel);
        // Geliştirici botu: uzun süredir yeni hiçbir yere varamıyorsa burada oyalanmaz, takıldığını yazıp sıradaki sahneye geçer
        if (!watch && solution == null && replays.Count == 0 && sinceBest >= 600)
        {
            if (noted.Add("stuck")) log.findings.Add("**Takıldı:** " + sinceBest + " denemedir daha ileri gidilemiyor. En uzak nokta Kırmızı (" + F(log.far1.x) + ", " + F(log.far1.y) + "), Mavi (" + F(log.far2.x) + ", " + F(log.far2.y) + "); yakında: " + log.farNear + ". Sıradaki sahneye geçildi.");
            return true;
        }
        if (replays.Count == 0 && (watch || (solution != null && solutionChecked) || OverBudget())) return true;
        return OverBudget(120f);
    }

    // Bir deneme bitti: sıradaki ne?
    void AfterIteration(bool sceneAlreadyFresh)
    {
        Push(0);
        if (state == State.Done) return;
        if (LevelDone()) { NextLevel(); return; }
        if (sceneAlreadyFresh) { state = State.Warmup; warm = 3; }
        else LoadLevel();
    }

    // ---------------------------------------------------------------- deneme başlangıcı

    void BeginIteration()
    {
        var a = Player.FindInScene(true);
        var b = Player.FindInScene(false);
        bool cinematic = FindFirstObjectByType<CinematicIntro>() != null;
        if (a == null || b == null || cinematic)
        {
            log.note = cinematic ? "sinematik sahne, atlandı" : "iki oyuncu bulunamadı, atlandı";
            NextLevel();
            return;
        }
        Setup(bots[0], a); Setup(bots[1], b);
        cam = Camera.main;
        finish = FindObjectsByType<LevelFinish>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        hasFinish = finish != null;
        if (hasFinish)
        {
            var fc = finish.GetComponent<Collider2D>();
            // kapalı (inactive) nesnede bounds boş gelir: kutunun boyutunu kendimiz hesaplayalım
            var box = fc as BoxCollider2D;
            Vector2 center = finish.transform.TransformPoint(box != null ? (Vector3)box.offset : Vector3.zero);
            Vector2 size = box != null ? Vector2.Scale(box.size, finish.transform.lossyScale) : Vector2.one * 2f;
            goalBounds = new Bounds(center, new Vector3(Mathf.Abs(size.x) + 1f, Mathf.Abs(size.y) + 1f, 10f));
            goal = center;
        }
        else
        {
            goal = new Vector2(a.transform.position.x + 200f, a.transform.position.y);
            if (noted.Add("nofinish")) log.findings.Add("**Bitiş yok:** sahnede LevelFinish bulunmuyor; bölüm bitirilemez.");
        }
        magnets = FindObjectsByType<MagneticObject>(FindObjectsSortMode.None);
        buttons = FindObjectsByType<Button>(FindObjectsSortMode.None);
        enemies = FindObjectsByType<LavaBastard>(FindObjectsSortMode.None);
        crates = FindObjectsByType<BreakableCrate>(FindObjectsSortMode.None);
        turrets = FindObjectsByType<MagnetTurret>(FindObjectsSortMode.None);
        lasers = FindObjectsByType<LaserGun>(FindObjectsSortMode.None);
        world0Buttons = 0; world0Enemies = enemies.Length; world0Crates = crates.Length; world0Turrets = turrets.Length; lastWorld = 0;

        if (LevelDone()) { NextLevel(); return; } // ölümle biten denemeden sonra buraya doğrudan gelinir
        UnityEngine.Random.InitState(Seed); // oyundaki rastgelelik her denemede aynı başlasın
        frame = 0; cursor = 0; cur = new Traj(); iterNew = 0; exploredFrames = 0; clashLeft = 0; bothFaint = 0;
        if (startDist < 0f) startDist = Mathf.Max(0.01f, MaxDist());

        replay = null; replayTraj = null; prefix = null; source = null;
        if (replays.Count > 0)
        {
            replay = replays.Dequeue();
            replayTraj = replay.jitter > 0 ? Jitter(replay.traj, replay.jitter) : replay.traj;
            caption = replay.label;
        }
        else if (stress)
        {
            // Yarısı bölüm başından, yarısı botun daha önce ulaştığı rastgele bir yerden başlar
            if (cells.Count > 0 && rng.NextDouble() < 0.5) { source = cells.Values.ElementAt(rng.Next(cells.Count)); prefix = source.traj; }
            pattern = log.stressRuns % StressNames.Length; patternDir = (log.stressRuns / StressNames.Length) % 2 == 0 ? 1 : -1;
            log.stressRuns++; log.iterations++; log.patternRuns[pattern]++;
            exploreLeft = 600;
            caption = "stres #" + log.stressRuns + ": " + StressNames[pattern];
        }
        else
        {
            source = ChooseCell();
            if (source != null) { source.chosen++; prefix = source.traj; }
            exploreLeft = 400;
            reckless = rng.NextDouble() < 0.1;
            log.iterations++; brainIterations++; sinceNewCell++; sinceBest++;
            caption = "keşif #" + log.iterations;
        }
        state = State.Running;
    }

    void Setup(Bot b, Player p)
    {
        b.pl = p; b.rb = p.GetComponent<Rigidbody2D>(); b.en = p.GetComponent<MagnetEnergy>(); b.col = p.GetComponent<Collider2D>();
        b.dir = 0; b.left = 0; b.hold = 0; b.target = goal; b.jumpPhase = 0; b.magnet = false; b.intent = ""; b.wasFainted = false; b.holding = false; b.offCam = 0; b.stuckIn = 0; b.hot = null;
    }

    float R() => (float)rng.NextDouble();
    int RInt(int a, int b) => rng.Next(a, b + 1);

    float MaxDist() => Mathf.Max(Vector2.Distance(bots[0].rb.position, goal), Vector2.Distance(bots[1].rb.position, goal));

    Traj Jitter(Traj t, int j)
    {
        // Her tuş değişimi birkaç kare erken ya da geç gelir: çözüm ne kadar hassas zamanlama istiyor?
        var r = new Traj();
        var fs = new List<int>(); int prev = 0;
        for (int i = 0; i < t.f.Count; i++) { int v = Mathf.Max(prev, t.f[i] + (i == 0 ? 0 : rng.Next(-j, j + 1))); fs.Add(v); prev = v; }
        r.f = fs; r.m = new List<int>(t.m); r.len = t.len + j;
        return r;
    }

    // ---------------------------------------------------------------- hafıza: hücreler

    long KeyNow(int world)
    {
        const float q = 1.5f;
        long k = 0;
        foreach (var b in bots)
        {
            Vector2 p = b.rb.position;
            k = (k << 10) | (uint)(Mathf.Clamp(Mathf.RoundToInt(p.x / q) + 512, 0, 1023));
            k = (k << 10) | (uint)(Mathf.Clamp(Mathf.RoundToInt(p.y / q) + 512, 0, 1023));
        }
        return (k << 8) | (uint)Mathf.Clamp(world, 0, 255);
    }

    // Dünyada kalıcı değişen şeyler: basılan düğmeler, ölen düşmanlar, kırılan sandıklar, patlayan taretler
    int World(out int pressed, out int enemiesDead, out int cratesGone, out int turretsGone)
    {
        pressed = 0; foreach (var b in buttons) if (b != null && b.Pressed) pressed++;
        int alive = 0; foreach (var e in enemies) if (e != null && e.gameObject.activeInHierarchy) alive++;
        enemiesDead = world0Enemies - alive;
        alive = 0; foreach (var c in crates) if (c != null && c.gameObject.activeInHierarchy) alive++;
        cratesGone = world0Crates - alive;
        alive = 0; foreach (var t in turrets) if (t != null && t.gameObject.activeInHierarchy) alive++;
        turretsGone = world0Turrets - alive;
        return pressed + enemiesDead * 4 + cratesGone * 16 + turretsGone * 64;
    }

    // Basılmamış düğme: bitişten önceki ara hedef. Yoksa null.
    Button OpenButton(Vector2 from)
    {
        Button best = null; float bd = float.MaxValue;
        foreach (var bt in buttons)
        {
            if (bt == null || bt.Pressed || !bt.gameObject.activeInHierarchy) continue;
            float d = Vector2.Distance(bt.transform.position, from);
            if (d < bd) { bd = d; best = bt; }
        }
        return best;
    }

    float Score(int world)
    {
        int events = 0; for (int w = world; w > 0; w >>= 2) events += w & 3;
        // Önce düğme: biri düğmeye ulaşana kadar puan düğmeye yakınlıktır (bitiş kapalı bir kapının arkasında olabilir)
        float bd = float.MaxValue;
        foreach (var b in bots) { var bt = OpenButton(b.rb.position); if (bt != null) bd = Mathf.Min(bd, Vector2.Distance(bt.transform.position, b.rb.position)); }
        if (bd < float.MaxValue) return -300f - bd + 12f * events;
        float d1 = Vector2.Distance(bots[0].rb.position, goal), d2 = Vector2.Distance(bots[1].rb.position, goal);
        return -(Mathf.Max(d1, d2) + 0.25f * Mathf.Min(d1, d2)) + 12f * events;
    }

    // Bu karar için nereye yöneleyim? Çoğunlukla asıl hedef (düğme varsa düğme, yoksa bitiş);
    // ara sıra arkadaş, yakındaki mıknatıs/sandık ya da geride kalan arkadaşı beklemek.
    void PickTarget(Bot b, Bot o)
    {
        Vector2 pos = b.rb.position;
        var bt = OpenButton(pos);
        float r = R();
        if (r < 0.62f) { if (bt != null) { b.target = bt.transform.position; b.targetName = "düğme"; } else { b.target = goal; b.targetName = "bitiş"; } }
        else if (r < 0.74f) { b.target = o.rb.position; b.targetName = "arkadaş"; }
        else if (r < 0.90f)
        {
            Transform best = null; float bd = 14f;
            foreach (var m in magnets) if (m != null) { float d = Vector2.Distance(m.transform.position, pos); if (d < bd && d > 1f) { bd = d; best = m.transform; } }
            foreach (var c in crates) if (c != null && c.gameObject.activeInHierarchy) { float d = Vector2.Distance(c.transform.position, pos); if (d < bd && d > 1f) { bd = d; best = c.transform; } }
            if (best != null) { b.target = best.position; b.targetName = best.name; } else { b.target = goal; b.targetName = "bitiş"; }
        }
        else { b.target = new Vector2(pos.x + (R() < 0.5f ? -8f : 8f), pos.y + (R() < 0.5f ? 0f : 4f)); b.targetName = "keşif"; }
    }

    Cell ChooseCell()
    {
        if (cells.Count == 0 || rng.NextDouble() < 0.06) return null; // ara sıra en baştan başla
        float min = float.MaxValue, max = float.MinValue;
        foreach (var c in cells.Values) { if (c.score < min) min = c.score; if (c.score > max) max = c.score; }
        float span = Mathf.Max(0.01f, max - min), total = 0f;
        foreach (var c in cells.Values) total += Weight(c, min, span);
        float pick = R() * total;
        foreach (var c in cells.Values) { pick -= Weight(c, min, span); if (pick <= 0f) return c; }
        return null;
    }

    static float Weight(Cell c, float min, float span)
    {
        float n = (c.score - min) / span;                       // ilerleme
        return (0.05f + n * n * n) / Mathf.Sqrt(1f + c.chosen) / (1f + 0.4f * c.deaths); // yenilik, ölüm cezası
    }

    void Archive(int world)
    {
        foreach (var b in bots) if (!b.pl.enabled || (b.en != null && b.en.Down)) return; // kontrolsüz anlar geri dönülecek yer olmaz
        long key = KeyNow(world);
        float score = Score(world);
        if (!cells.TryGetValue(key, out var c))
        {
            c = new Cell { key = key, traj = cur.Clone(), score = score, x1 = bots[0].rb.position.x, y1 = bots[0].rb.position.y, x2 = bots[1].rb.position.x, y2 = bots[1].rb.position.y };
            cells[key] = c;
            log.newCells++; iterNew++; sinceNewCell = 0;
            exploreLeft = Mathf.Max(exploreLeft, 150); // yeni bir yer bulduk: biraz daha devam
            if (score > bestScore + 1.5f)
            {
                bool first = bestScore == float.MinValue;
                bestScore = score; sinceBest = 0;
                log.bestProgress = Mathf.Clamp01(1f - MaxDist() / startDist);
                log.far1 = bots[0].rb.position; log.far2 = bots[1].rb.position;
                if (!first) Note("Daha ileri gittik: Kırmızı " + P(bots[0]) + ", Mavi " + P(bots[1]) + " (ilerleme %" + F(log.bestProgress * 100f, "0") + "). Son denediğim: " + bots[0].intent + " / " + bots[1].intent + ".");
            }
        }
        else if (cur.len < c.traj.len - 10) { c.traj = cur.Clone(); c.score = Mathf.Max(c.score, score); } // aynı yere daha kısa yol
    }

    static string P(Bot b) => "(" + F(b.rb.position.x) + ", " + F(b.rb.position.y) + ")";
    void Note(string s) { if (log.journal.Count < 400) log.journal.Add("[deneme " + log.iterations + ", " + T() + "] " + s); }

    // ---------------------------------------------------------------- döngü

    void Update()
    {
        if (vk != null && Keyboard.current != vk) vk.MakeCurrent();
        switch (state)
        {
            case State.Warmup: if (--warm <= 0) BeginIteration(); break;
            case State.Running: if (!ScreenFader.Busy) Time.timeScale = 1f; InputCheck(); Step(); break;
            case State.WaitFader: if (++waitFrames > 600) LoadLevel(); break; // geçiş yeniden yüklemediyse kendimiz yükleyelim
        }
    }

    void Step()
    {
        int world = World(out int pressed, out int dead, out int cratesGone, out int turretsGone);
        if (world != lastWorld)
        {
            if (pressed > 0 && noted.Add("button")) Note("Düğmeye basınca kapı açıldı. Basan: " + (Near(buttons, bots[0]) < Near(buttons, bots[1]) ? "Kırmızı" : "Mavi") + ".");
            if (dead > 0 && noted.Add("enemy")) Note("Bir Lava Bastard öldü. O sırada: " + bots[0].intent + " / " + bots[1].intent + ".");
            if (cratesGone > 0 && noted.Add("crate")) Note("Bir sandık kırıldı.");
            if (turretsGone > 0 && noted.Add("turret")) Note("Bir taret patladı (Mavi'nin geri çevirdiği mermi olmalı).");
            lastWorld = world;
        }
        foreach (var b in bots) Observe(b);

        // --- bitiş koşulları
        foreach (var b in bots) if (b.en != null && b.en.Dead) { OnDeath(b); return; }
        if (FinishedNow()) { OnFinish(pressed); return; }
        bool f0 = bots[0].en != null && bots[0].en.Fainted, f1 = bots[1].en != null && bots[1].en.Fainted;
        bothFaint = f0 && f1 ? bothFaint + 1 : 0;
        if (bothFaint > 200) { OnSoftlock(); return; }
        foreach (var b in bots) if (b.rb.position.y < -60f) { OnFell(b); return; }

        // --- bu karenin tuşları
        int mask;
        if (replay != null)
        {
            if (frame >= replayTraj.len + 200) { OnReplayEnd(false, "bitişe ulaşmadı"); return; }
            mask = frame < replayTraj.len ? replayTraj.At(frame, ref cursor) : 0;
            if (watch) caption = "Bot çözümü oynuyor: " + Describe(mask);
        }
        else if (prefix != null && frame < prefix.len) mask = prefix.At(frame, ref cursor);
        else
        {
            if (prefix != null && frame == prefix.len)
            {
                // Seçtiğimiz noktaya gerçekten döndük mü? Dönemediysek aynı tuşlar farklı sonuç verdi demektir.
                if (KeyNow(world) == source.key) log.hits++;
                else { log.misses++; if (++source.misses >= 3) cells.Remove(source.key); }
            }
            exploredFrames++;
            if (stress)
            {
                if (StressChecks()) return;
                if (--exploreLeft <= 0) { AfterIteration(false); return; }
                mask = StressMask();
            }
            else
            {
                Archive(world);
                if (--exploreLeft <= 0 || exploredFrames > 1500) { EndExplore(); return; }
                mask = Policy();
            }
        }
        cur.Add(mask);
        Push(mask);
        frame++;
    }

    static float Near<T>(T[] list, Bot b) where T : Component
    {
        float d = float.MaxValue;
        foreach (var o in list) if (o != null) d = Mathf.Min(d, Vector2.Distance(o.transform.position, b.rb.position));
        return d;
    }

    bool FinishedNow()
    {
        if (!hasFinish || finish == null || !finish.gameObject.activeInHierarchy) return false;
        // LevelFinish iki oyuncu da alana girince kontrolleri kapatır
        foreach (var b in bots)
        {
            if (b.pl.enabled || (b.en != null && b.en.Down)) return false;
            if (!goalBounds.Contains(new Vector3(b.rb.position.x, b.rb.position.y, goalBounds.center.z))) return false;
        }
        return true;
    }

    // Oynarken fark edilenler: bayılma, canlanma, mıknatısın etkisi, kamera dışında kalma
    void Observe(Bot b)
    {
        if (b.en != null)
        {
            if (b.en.Fainted && !b.wasFainted)
            {
                b.faintFrame = frame;
                if (noted.Add("faint" + b.p1)) Note(b.Name + ": enerjim bitti, bayıldım " + P(b) + ". Tuşu " + F(b.en.maxSeconds, "0") + " saniyeden uzun tutmamalıyım.");
            }
            if (!b.en.Fainted && b.wasFainted && noted.Add("revive" + b.p1)) Note(b.Name + ": arkadaşım beni canlandırdı (" + F((frame - b.faintFrame) * Dt) + " sn baygın kaldım).");
            b.wasFainted = b.en.Fainted;
        }

        // Mıknatıs tuşu basılıyken en yakın manyetik objeye göre ne oldu?
        if (b.magnet && b.pl.enabled && !b.holding)
        {
            MagneticObject best = null; float bd = 7f;
            foreach (var m in magnets) if (m != null) { float d = Vector2.Distance(m.transform.position, b.rb.position); if (d < bd) { bd = d; best = m; } }
            if (best != null) { b.holding = true; b.holdObj = best; b.holdStartDist = bd; b.holdObjStart = best.transform.position; b.holdFrames = 0; }
        }
        else if (b.holding)
        {
            b.holdFrames++;
            if (!b.magnet || b.holdFrames > 60 || b.holdObj == null)
            {
                if (b.holdObj != null)
                {
                    float d = Vector2.Distance(b.holdObj.transform.position, b.rb.position);
                    float objMoved = Vector2.Distance(b.holdObj.transform.position, b.holdObjStart);
                    string id = b.holdObj.name + (b.p1 ? "K" : "M");
                    if (objMoved > 1f) { if (noted.Add("mov" + id)) Note(b.Name + ": mıknatısı tutunca '" + b.holdObj.name + "' hareket etti (" + (d < b.holdStartDist ? "bana doğru" : "benden uzağa") + ")."); }
                    else if (b.holdStartDist - d > 1.2f) { if (noted.Add("pull" + id)) Note(b.Name + ": '" + b.holdObj.name + "' beni kendine çekti " + P(b) + "."); }
                    else if (d - b.holdStartDist > 1.2f) { if (noted.Add("push" + id)) Note(b.Name + ": '" + b.holdObj.name + "' beni itti " + P(b) + "."); }
                }
                b.holding = false;
            }
        }

        VisualChecks(b);
        if (cam != null && b.pl.enabled)
        {
            Vector3 v = cam.WorldToViewportPoint(b.rb.position);
            bool off = v.x < -0.03f || v.x > 1.03f || v.y < -0.03f || v.y > 1.03f;
            b.offCam = off ? b.offCam + 1 : 0;
            if (b.offCam == 150 && noted.Add("offcam"))
                Bug("kamera_disi", "**Kamera dışı:** " + b.Name + " 3 saniyeden uzun ekranın dışında kaldı " + P(b) + ", diğer oyuncu " + P(b == bots[0] ? bots[1] : bots[0]) + ". Kamera iki oyuncuyu birden gösteremiyor.");
        }
    }

    // ---------------------------------------------------------------- deneme sonları

    void OnDeath(Bot b)
    {
        string cause = HazardName(b.rb.position, 2.5f, true) ?? "bilinmiyor";
        string spot = "x≈" + F(Mathf.Round(b.rb.position.x / 2f) * 2f, "0") + ", y≈" + F(Mathf.Round(b.rb.position.y / 2f) * 2f, "0") + " (" + cause + ")";
        log.hotspots.TryGetValue(spot, out int n); log.hotspots[spot] = n + 1;
        log.deaths++; brainDeaths++;
        if (stress) log.patternDeaths[pattern]++;
        if (source != null && !stress) source.deaths++;
        if (!stress && replay == null)
        {
            int gx = Mathf.RoundToInt(b.rb.position.x / 2f), gy = Mathf.RoundToInt(b.rb.position.y / 2f);
            long hk = ((long)(gx + 100000) << 24) | (uint)(gy + 100000);
            if (!hots.TryGetValue(hk, out var h)) { h = new Hot { gx = gx, gy = gy, cause = cause }; hots[hk] = h; }
            h.deaths++;
            if (h.deaths == 5) Note("Burada 5 kez öldük (" + cause + ", x≈" + F(h.Center.x, "0") + " y≈" + F(h.Center.y, "0") + "). Rastgele denemeyi bırakıyorum; bu engelde sırayla farklı zamanlamalar deneyeceğim.");
        }
        if (n == 0 && log.hotspots.Count <= 12) Note(b.Name + " öldü: " + cause + " yanında " + P(b) + ".");
        if (replay == null && prefix == null && frame < 100 && !stress && noted.Add("spawnkill"))
            Bug("baslangicta_olum", "**Başlangıçta ölüm:** bölüm başladıktan " + T() + " sonra " + b.Name + " öldü (" + cause + "). Oyuncu daha ne olduğunu anlamadan ölebiliyor.");
        if (n == 0 && log.hotspots.Count <= 6) Shot("olum_" + log.hotspots.Count);
        if (replay != null) RecordReplay(false, "ölüm: " + cause);
        Push(0);
        state = State.WaitFader; waitFrames = 0; // oyunun kendi yeniden yüklemesini bekle
    }

    void OnFinish(int pressed)
    {
        if (replay != null) { OnReplayEnd(true, ""); return; }
        if (solution == null || cur.len < solution.len)
        {
            bool first = solution == null;
            float old = solution != null ? solution.len * Dt : 0f;
            solution = cur.Clone(); solutionChecked = false; brainSolved = true;
            if (first) { solveIterations = brainIterations; solveDeaths = brainDeaths; }
            log.solved = true; log.solutionSeconds = solution.len * Dt;
            Note(first ? "Bölümü bitirdik! " + F(log.solutionSeconds) + " saniyelik bir yol buldum (" + log.iterations + ". denemede, " + log.deaths + " ölümden sonra)."
                       : "Daha kısa bir yol buldum: " + F(old) + " sn yerine " + F(log.solutionSeconds) + " sn.");
            if (buttons.Length > 0 && pressed == 0 && noted.Add("skip"))
                Bug("kisayol", "**Kısayol:** sahnede " + buttons.Length + " düğme var ama bölüm hiçbirine basılmadan bitirildi. Kapı/düğme bulmacası atlanabiliyor.");
            log.solutionNotes = Analyze(solution);
            Shot("bitis");
            replays.Clear();
            for (int i = 0; i < 3; i++) replays.Enqueue(new Replay { traj = solution, label = "doğrulama" });
            for (int i = 0; i < 8; i++) replays.Enqueue(new Replay { traj = solution, jitter = 2, label = "±2 kare" });
            for (int i = 0; i < 8; i++) replays.Enqueue(new Replay { traj = solution, jitter = 5, label = "±5 kare" });
            log.exact = log.exactOk = log.j2 = log.j2Ok = log.j5 = log.j5Ok = 0;
            SaveBrain();
        }
        AfterIteration(false);
    }

    void OnReplayEnd(bool ok, string why)
    {
        RecordReplay(ok, why);
        AfterIteration(false);
    }

    void RecordReplay(bool ok, string why)
    {
        if (replay == null) return;
        switch (replay.label)
        {
            case "regresyon":
                if (ok) { Note("Önceki oturumda bulduğum çözüm hâlâ çalışıyor (" + F(solution.len * Dt) + " sn)."); log.solved = true; log.solvedBefore = true; log.solutionSeconds = solution.len * Dt; log.solutionNotes = Analyze(solution);
                    for (int i = 0; i < 2; i++) replays.Enqueue(new Replay { traj = solution, label = "doğrulama" });
                    for (int i = 0; i < 8; i++) replays.Enqueue(new Replay { traj = solution, jitter = 2, label = "±2 kare" });
                    for (int i = 0; i < 8; i++) replays.Enqueue(new Replay { traj = solution, jitter = 5, label = "±5 kare" }); }
                else
                {
                    log.regression = true;
                    log.findings.Add("**Bölüm değişmiş:** önceki oturumda çalışan çözüm artık çalışmıyor (" + why + "). Bölümde ya da oyun kodunda bir şey değişti; hafızayı sıfırlayıp baştan öğreniyorum.");
                    solution = null; brainSolved = false; cells.Clear(); bestScore = float.MinValue;
                }
                break;
            case "doğrulama": log.exact++; if (ok) log.exactOk++; break;
            case "±2 kare": log.j2++; if (ok) log.j2Ok++; break;
            case "±5 kare": log.j5++; if (ok) log.j5Ok++; break;
        }
        if (replays.Count == 0 && solution != null && replay.label != "izle") solutionChecked = true;
        replay = null;
    }

    void EndExplore()
    {
        if (sinceBest - lastStagnationNote >= 150 && !log.solved)
        {
            lastStagnationNote = sinceBest;
            log.farNear = Nearby((log.far1 + log.far2) * 0.5f);
            Note(sinceBest + " denemedir daha ileri gidemiyoruz. En uzak nokta: Kırmızı (" + F(log.far1.x) + ", " + F(log.far1.y) + "), Mavi (" + F(log.far2.x) + ", " + F(log.far2.y) + "). Yakında: " + log.farNear + ".");
            if (noted.Add("stuckshot")) Shot("takildik");
        }
        if (log.iterations % 40 == 0) SaveBrain();
        AfterIteration(false);
    }

    void OnSoftlock()
    {
        log.softlocks++;
        if (noted.Add("softlock"))
        {
            Bug("cift_bayilma", "**Kilitlenme (çift bayılma):** iki oyuncu birden bayıldı ve 4 saniye boyunca hiçbir şey olmadı. Kırmızı " + P(bots[0]) + ", Mavi " + P(bots[1]) + ". Oyun bu durumdan kendiliğinden çıkmıyor.");
            Note("İkimiz de bayıldık. Bekliyorum... hiçbir şey olmuyor. Oyun kilitlendi.");
            Shot("kilit");
        }
        if (replay != null) RecordReplay(false, "çift bayılma");
        AfterIteration(false);
    }

    void OnFell(Bot b)
    {
        log.fells++;
        if (noted.Add("fell"))
            Bug("dunyadan_dusme", "**Dünyadan düşme:** " + b.Name + " x=" + F(b.rb.position.x) + " hizasında aşağı düştü ve ölmeden düşmeye devam etti. Ölüm bölgesi yok; oyuncu geri gelemez.");
        if (replay != null) RecordReplay(false, "dünyadan düştü");
        AfterIteration(false);
    }

    // ---------------------------------------------------------------- oyuncu gibi deneme politikası

    int Policy()
    {
        Bot a = bots[0], b = bots[1];
        if (clashLeft > 0)
        {
            // Birlikte: yüz yüze dön, ikimiz de mıknatısı tutalım (BondClash)
            clashLeft--;
            int d = b.rb.position.x > a.rb.position.x ? 1 : -1;
            a.dir = clashLeft > 26 ? d : 0; b.dir = clashLeft > 26 ? -d : 0;
            a.magnet = b.magnet = clashLeft <= 26;
            a.intent = b.intent = "birlikte mıknatıs (çarpışma denemesi)";
        }
        else
        {
            Think(a, b); Think(b, a);
            float dx = Mathf.Abs(a.rb.position.x - b.rb.position.x), dy = Mathf.Abs(a.rb.position.y - b.rb.position.y);
            if (a.pl.enabled && b.pl.enabled && dy < 1f && dx > 2f && dx < 11f && R() < 0.004f) clashLeft = 30;
        }
        return MaskOf(a) | MaskOf(b);
    }

    void Jump(Bot b) { if (b.jumpPhase == 0) b.jumpPhase = 3; }

    bool InMagnetZone(Vector2 pos)
    {
        foreach (var m in magnets)
        {
            if (m == null) continue;
            foreach (var c in m.GetComponents<Collider2D>()) if (c.isTrigger && c.enabled && c.OverlapPoint(pos)) return true;
        }
        return false;
    }

    void Think(Bot b, Bot o)
    {
        if (!b.pl.enabled || (b.en != null && b.en.Down)) { b.dir = 0; b.magnet = false; return; }
        Vector2 pos = b.rb.position;

        if (o.en != null && o.en.Fainted)
        {
            // Arkadaş bayıldı: yanına git ve mıknatısı tut
            Vector2 pp = o.rb.position;
            b.dir = Mathf.Abs(pp.x - pos.x) > 1.2f ? (pp.x > pos.x ? 1 : -1) : 0;
            if (pp.y - pos.y > 1.2f && R() < 0.05f) Jump(b);
            b.magnet = Vector2.Distance(pp, pos) <= 2.3f && b.en != null && b.en.Normalized > 0.25f;
            b.intent = "arkadaşı canlandır";
            b.left = 0;
        }
        else
        {
            if (--b.left <= 0)
            {
                if (--b.hold <= 0) { PickTarget(b, o); b.hold = RInt(2, 6); } // hedefi birkaç karar boyunca koru
                float tdx = b.target.x - pos.x;
                int toGoal = Mathf.Abs(tdx) < 0.6f ? 0 : tdx > 0f ? 1 : -1;
                float r = R();
                int prev = b.dir;
                b.dir = r < 0.6f ? toGoal : r < 0.72f ? -toGoal : r < 0.84f ? 0 : prev;
                b.left = RInt(6, 45);
                // Mıknatısın etki alanı uzun bir sütun olabilir: merkeze uzaklık değil, alanın içinde olmak önemli
                bool inZone = InMagnetZone(pos);
                bool nearMagnet = inZone || Near(magnets, b) < 7f;
                b.magnet = R() < (inZone ? 0.65f : nearMagnet ? 0.45f : 0.08f);
                if (inZone && b.magnet) b.left = RInt(30, 110); // çekilmek zaman alır: tuşu uzun tut
                bool jump = R() < (b.target.y - pos.y > 1.5f ? 0.6f : 0.3f);
                if (jump) Jump(b);
                b.intent = (b.dir > 0 ? "sağa" : b.dir < 0 ? "sola" : "bekle") + (jump ? " + zıpla" : "") + (b.magnet ? " + mıknatıs" : "") + " (hedef: " + b.targetName + ")";
            }
            if (!reckless && b.magnet && b.en != null && b.en.Normalized < 0.18f) b.magnet = false; // bayılmamak için bırak
            if (R() < 0.008f) Jump(b);
        }

        if (Adapt(b, pos)) return; // çok ölünen bir engeldeyiz: taktik yönetiyor, refleks karışmasın

        // Refleks: önünde tehlike ya da boşluk varsa zıpla (her zaman değil, bazen dener)
        if (b.dir != 0 && b.pl.IsGrounded && frame % 3 == 0)
        {
            Vector2 ahead = pos + new Vector2(b.dir * 1.4f, 0f);
            if ((HazardName(ahead, 1.2f, false) != null || !GroundBelow(ahead + Vector2.up * 0.5f, 5f)) && R() < 0.8f) Jump(b);
        }
    }

    // A. Uyarlanma: aynı yerde 5+ ölüm varsa o engele her yaklaşmada bir taktik seçilir ve sonucu not edilir.
    // Seçim: önce hiç denenmemiş taktik, sonra hayatta kalma oranı en yüksek olan (ara sıra yine başkası).
    bool Adapt(Bot b, Vector2 pos)
    {
        if (b.hot == null)
        {
            if (b.dir == 0) return false;
            foreach (var h in hots.Values)
            {
                if (h.deaths < 5) continue;
                Vector2 c = h.Center;
                float dx = c.x - pos.x;
                if (Mathf.Abs(dx) > 6f || Mathf.Abs(dx) < 1f || Mathf.Abs(c.y - pos.y) > 3f || Mathf.Sign(dx) != b.dir) continue;
                int best = 0; float bestV = -1f;
                for (int i = 0; i < Tactics.Length; i++)
                {
                    float v = h.tries[i] == 0 ? 2f + R() : (h.ok[i] + 0.5f) / (h.tries[i] + 1f) + R() * 0.25f;
                    if (v > bestV) { bestV = v; best = i; }
                }
                b.hot = h; b.tactic = best; b.hotFrames = 0; b.hotWait = TacticWait[best]; b.hotDir = b.dir; b.hotJumped = false;
                h.tries[best]++;
                break;
            }
            if (b.hot == null) return false;
        }

        Vector2 hc = b.hot.Center;
        b.hotFrames++;
        b.intent = "taktik: " + Tactics[b.tactic];
        if ((pos.x - hc.x) * b.hotDir > 2.5f)
        {
            // Engeli geçtik
            b.hot.ok[b.tactic]++;
            if (b.hot.ok[b.tactic] == 1) Note(b.Name + ": " + b.hot.cause + " (x≈" + F(hc.x, "0") + ") engelinde '" + Tactics[b.tactic] + "' işe yaradı (" + b.hot.deaths + " ölümden sonra).");
            b.hot = null;
            return false;
        }
        if (b.hotFrames > 300) { b.hot = null; return false; }
        if (b.hotWait > 0) { b.hotWait--; b.dir = 0; b.magnet = false; return true; }
        b.dir = b.hotDir;
        b.magnet = b.tactic == 6 && (b.en == null || b.en.Normalized > 0.2f);
        float jd = TacticJump[b.tactic];
        if (jd > 0f && !b.hotJumped && Mathf.Abs(hc.x - pos.x) <= jd && b.pl.IsGrounded) { Jump(b); b.hotJumped = true; }
        return true;
    }

    // C. Stres testi: insanın yapmayacağı kadar kaba ve hızlı girdiler
    int StressMask()
    {
        int m = 0;
        for (int p = 0; p < 2; p++)
        {
            Bot b = bots[p]; int o = p * 4;
            int toGoal = goal.x > b.rb.position.x ? 1 : -1;
            int dir = 0; bool jump = false, mag = false;
            switch (pattern)
            {
                case 0: dir = toGoal; jump = frame % 2 == 0; break;                                    // aralıksız zıplama
                case 1: dir = frame % 2 == 0 ? 1 : -1; break;                                          // her karede sağ-sol
                case 2: dir = (frame / (3 + p)) % 2 == 0 ? 1 : -1; jump = frame % 5 < 2; break;        // hızlı sağ-sol + zıplama
                case 3: dir = rng.Next(3) - 1; jump = rng.Next(2) == 0; mag = rng.Next(2) == 0; break; // rastgele ezme
                case 4: dir = patternDir; jump = frame % 3 == 0; break;                                // duvara yaslan + zıpla
                case 5: dir = (frame / 40) % 2 == 0 ? toGoal : -toGoal; mag = frame % 4 < 2; break;    // mıknatıs aç-kapa
                case 6:                                                                                // kenarda gidip gel
                    if (b.dir == 0) b.dir = patternDir;
                    if (b.pl.IsGrounded && !GroundBelow(b.rb.position + new Vector2(b.dir * 0.7f, 0.5f), 3f)) { b.dir = -b.dir; jump = frame % 7 == 0; }
                    dir = b.dir; break;
                case 7: dir = p == 0 ? 1 : -1; if (bots[1].rb.position.x < bots[0].rb.position.x) dir = -dir; mag = true; break; // birbirine doğru, mıknatıs hep açık
            }
            if (dir < 0) m |= 1 << o;
            if (dir > 0) m |= 1 << (o + 1);
            if (jump) m |= 1 << (o + 2);
            if (mag) m |= 1 << (o + 3);
        }
        return m;
    }

    // Stres sırasında fizik hataları: sonsuz/NaN konum, aşırı hız, duvarın içinde sıkışma
    bool StressChecks()
    {
        foreach (var b in bots)
        {
            Vector2 p = b.rb.position, v = b.rb.linearVelocity;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y))
            {
                if (noted.Add("nan")) Bug("gecersiz_konum", "**Geçersiz konum:** " + b.Name + " konumu sayı olmaktan çıktı (NaN/sonsuz). Girdi: " + StressNames[pattern] + ".");
                AfterIteration(false); return true;
            }
            if (v.magnitude > 80f && noted.Add("speed"))
                Bug("asiri_hiz", "**Aşırı hız:** " + b.Name + " saniyede " + F(v.magnitude, "0") + " birim hıza çıktı " + P(b) + " (normal koşu " + F(b.pl.maxSpeed, "0") + "). Girdi: " + StressNames[pattern] + ".");
            // Katı bir collider'ın içine 0,3 birimden fazla girmiş ve çıkamıyor mu?
            bool inside = false;
            if (b.col != null && b.pl.enabled)
            {
                int n = Physics2D.OverlapCollider(b.col, ContactFilter2D.noFilter, cols);
                for (int i = 0; i < n && !inside; i++)
                {
                    var c = cols[i];
                    if (c == null || c.isTrigger || c.GetComponentInParent<Player>() != null) continue;
                    var d = Physics2D.Distance(b.col, c);
                    if (d.isValid && d.distance < -0.3f) inside = true;
                }
            }
            b.stuckIn = inside ? b.stuckIn + 1 : 0;
            if (b.stuckIn == 100 && noted.Add("stuck"))
                Bug("duvar_icinde", "**Duvarın içinde sıkışma:** " + b.Name + " 2 saniyedir katı bir nesnenin içinde " + P(b) + ". Girdi: " + StressNames[pattern] + ".");
        }
        return false;
    }

    // B. Hata bulundu: rapora yaz ve tekrar üretilebilir kayıt bırak (sahne, tohum, tuşlar, süre, konum, ekran görüntüsü)
    void Bug(string type, string text)
    {
        string file = "";
        try
        {
            string dir = Path.Combine(ReportDir, "hatalar");
            Directory.CreateDirectory(dir);
            var keys = cur != null ? cur : new Traj();
            var lines = new List<string>(); int c = 0, last = -1;
            for (int i = 0; i < keys.f.Count && lines.Count < 400; i++)
            {
                int m = keys.m[i];
                if (m == last) continue; last = m;
                lines.Add(F(keys.f[i] * Dt, "0.00") + " sn  " + Describe(m));
            }
            c = lines.Count;
            var rf = new ReproFile
            {
                scene = path, type = type, description = text.Replace("**", ""), frames = frame, seconds = frame * Dt,
                x1 = bots[0].rb != null ? bots[0].rb.position.x : 0f, y1 = bots[0].rb != null ? bots[0].rb.position.y : 0f,
                x2 = bots[1].rb != null ? bots[1].rb.position.x : 0f, y2 = bots[1].rb != null ? bots[1].rb.position.y : 0f,
                keys = Pack(keys), readable = lines.ToArray()
            };
            Shot("hata_" + type);
            rf.screenshot = "ekran/" + log.scene + "_hata_" + type + ".png";
            file = Path.Combine(dir, log.scene + "_" + type + ".json");
            File.WriteAllText(file, JsonUtility.ToJson(rf, true));
            log.repros.Add("hatalar/" + log.scene + "_" + type + ".json");
        }
        catch (Exception e) { Debug.LogWarning("[Playtest] Hata kaydı yazılamadı: " + e.Message); }
        log.findings.Add(text + " Bölüm süresi: " + T() + (file.Length > 0 ? ". Tekrar oynatma kaydı: `hatalar/" + log.scene + "_" + type + ".json`" : "") + ".");
    }

    int MaskOf(Bot b)
    {
        int o = b.p1 ? 0 : 4, m = 0;
        if (b.dir < 0) m |= 1 << o;
        if (b.dir > 0) m |= 1 << (o + 1);
        if (b.jumpPhase > 0) { m |= 1 << (o + 2); if (--b.jumpPhase == 0) b.jumpPhase = -2; }
        else if (b.jumpPhase < 0) b.jumpPhase++;
        if (b.magnet) m |= 1 << (o + 3);
        return m;
    }

    static string Describe(int mask)
    {
        string One(int o) => ((mask & (1 << o)) != 0 ? "sola " : "") + ((mask & (1 << (o + 1))) != 0 ? "sağa " : "") + ((mask & (1 << (o + 2))) != 0 ? "zıpla " : "") + ((mask & (1 << (o + 3))) != 0 ? "mıknatıs" : "");
        string a = One(0).Trim(), b = One(4).Trim();
        return "Kırmızı: " + (a.Length > 0 ? a : "bekle") + "   Mavi: " + (b.Length > 0 ? b : "bekle");
    }

    // Sıraya konan tuş olayları oyuna ulaşmıyorsa (pencere odakta değil, batch) durumu doğrudan yazarız.
    bool directInput; int inputMiss, diagCount;

    void InputCheck()
    {
        if (vk == null) return;
        if (!directInput && lastMask > 0)
        {
            bool ok = true;
            for (int i = 0; i < Keys.Length; i++) if (((lastMask & (1 << i)) != 0) != vk[Keys[i]].isPressed) { ok = false; break; }
            inputMiss = ok ? 0 : inputMiss + 1;
            if (inputMiss > 3)
            {
                directInput = true;
                Debug.Log("[Playtest] Tuş olayları oyuna ulaşmıyor; doğrudan durum yazmaya geçildi.");
                int m = lastMask; lastMask = -1; Push(m);
            }
        }
        if (diagCount < 2 && frame % 50 == 25 && bots != null && bots.Length == 2 && bots[0] != null && bots[0].rb != null)
        {
            diagCount++;
            Debug.Log("[Playtest] tanı: kare " + frame + " mask " + lastMask + " vkEnabled " + vk.enabled + " current " + (Keyboard.current == vk)
                + " D " + vk.dKey.isPressed + " sağ " + vk.rightArrowKey.isPressed + " direct " + directInput
                + " plEnabled " + bots[0].pl.enabled + "/" + bots[1].pl.enabled + " K " + bots[0].rb.position + " v " + bots[0].rb.linearVelocity
                + " M " + bots[1].rb.position + " ts " + Time.timeScale + " dt " + Time.deltaTime + " fader " + ScreenFader.Busy);
        }
    }

    void Push(int mask)
    {
        if (vk == null || mask == lastMask) return;
        lastMask = mask;
        var st = new KeyboardState();
        for (int i = 0; i < Keys.Length; i++) if ((mask & (1 << i)) != 0) st.Set(Keys[i], true);
        if (directInput) InputState.Change(vk, st);
        else InputSystem.QueueStateEvent(vk, st);
    }

    bool GroundBelow(Vector2 from, float dist)
    {
        int n = Physics2D.Raycast(from, Vector2.down, ContactFilter2D.noFilter, hits, dist);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger || c.GetComponentInParent<Player>() != null) continue;
            return true;
        }
        return false;
    }

    string HazardName(Vector2 at, float radius, bool guessLaser)
    {
        int n = Physics2D.OverlapCircle(at, radius, ContactFilter2D.noFilter, cols);
        string best = null; float bestD = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var c = cols[i];
            if (c == null) continue;
            string name = c.GetComponentInParent<Spikes>() != null ? "diken"
                : c.GetComponentInParent<LavaBastard>() != null ? "Lava Bastard"
                : c.GetComponentInParent<MagnetBullet>() != null ? "taret mermisi"
                : c.GetComponentInParent<IronGolem>() != null ? "demir golem"
                : c.GetComponentInParent<LavaBoss>() != null ? "boss" : null;
            if (name == null) continue;
            float d = Vector2.Distance(c.ClosestPoint(at), at);
            if (d < bestD) { bestD = d; best = name; }
        }
        if (best == null && guessLaser)
            foreach (var l in lasers)
                if (l != null && (Mathf.Abs(l.transform.position.x - at.x) < 2f || Mathf.Abs(l.transform.position.y - at.y) < 2f)) { best = "lazer (tahmin)"; break; }
        return best;
    }

    // Takıldığımız yerin çevresinde ne var (çözüm için neye ihtiyaç olabilir)
    string Nearby(Vector2 at)
    {
        var parts = new List<string>();
        void Count<T>(T[] list, string label) where T : Component { int n = list.Count(o => o != null && Vector2.Distance(o.transform.position, at) < 10f); if (n > 0) parts.Add(n + " " + label); }
        Count(magnets, "manyetik obje"); Count(buttons, "düğme"); Count(enemies, "Lava Bastard"); Count(turrets, "taret"); Count(crates, "sandık"); Count(lasers, "lazer");
        return parts.Count > 0 ? string.Join(", ", parts) : "etkileşimli obje yok";
    }

    // Çözümde kim ne kadar iş yaptı (co-op gerçekten gerekli mi?)
    string Analyze(Traj t)
    {
        int[] mag = new int[2], move = new int[2], jumps = new int[2]; int idle = 0, both = 0, c = 0, prev = 0;
        for (int fr = 0; fr < t.len; fr++)
        {
            int m = t.At(fr, ref c);
            for (int p = 0; p < 2; p++)
            {
                int o = p * 4;
                if ((m & (1 << (o + 3))) != 0) mag[p]++;
                if ((m & (3 << o)) != 0) move[p]++;
                if ((m & (1 << (o + 2))) != 0 && (prev & (1 << (o + 2))) == 0) jumps[p]++;
            }
            if ((m & 0x33) == 0) idle++;
            if ((m & 8) != 0 && (m & 128) != 0) both++;
            prev = m;
        }
        var sb = new StringBuilder();
        sb.Append("Kırmızı: " + F(mag[0] * Dt) + " sn mıknatıs, " + jumps[0] + " zıplama. Mavi: " + F(mag[1] * Dt) + " sn mıknatıs, " + jumps[1] + " zıplama. ");
        sb.Append("İkisi birlikte mıknatıs: " + F(both * Dt) + " sn. Kimsenin yürümediği süre: " + F(idle * Dt) + " sn (%" + F(100f * idle / Mathf.Max(1, t.len), "0") + ").");
        if (mag[0] == 0) sb.Append(" **Kırmızı mıknatısını hiç kullanmadan bitirdi.**");
        if (mag[1] == 0) sb.Append(" **Mavi mıknatısını hiç kullanmadan bitirdi.**");
        return sb.ToString();
    }

    // Oyun kamerasının o anki görüntüsünü PNG olarak kaydeder. Pencere olmadan (batch) da çalışır:
    // kamera bir dokuya çizdirilir. Ekran üstü arayüz (enerji barları) bu görüntüde yer almaz.
    void Shot(string name)
    {
        if (shots >= 14) return;
        var c = cam != null ? cam : Camera.main;
        if (c == null) return;
        RenderTexture rt = null; Texture2D tex = null;
        var prevTarget = c.targetTexture; var prevActive = RenderTexture.active;
        try
        {
            string dir = Path.Combine(ReportDir, "ekran");
            Directory.CreateDirectory(dir);
            rt = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32);
            c.targetTexture = rt;
            c.Render();
            RenderTexture.active = rt;
            tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, log.scene + "_" + name + ".png"), tex.EncodeToPNG());
            shots++;
        }
        catch (Exception e) { Debug.LogWarning("[Playtest] Ekran görüntüsü alınamadı: " + e.Message); shots = 99; }
        finally
        {
            c.targetTexture = prevTarget; RenderTexture.active = prevActive;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
            if (tex != null) Destroy(tex);
        }
    }

    // Görsel hata dedektörleri: oyuncu görünmüyor, ekrana göre dev/cüce, ters dönmüş ya da bozuk konumda.
    // Her biri bölüm başına bir kez yazılır ve o anın ekran görüntüsü alınır.
    void VisualChecks(Bot b)
    {
        if (cam == null || b.pl == null || !b.pl.enabled || (b.en != null && b.en.Down) || frame < 30 || frame % 10 != 0) return;
        var sr = b.pl.GetComponent<SpriteRenderer>();
        if (sr == null) return;
        Vector2 pos = b.rb.position;
        if (float.IsNaN(pos.x) || float.IsNaN(pos.y) || Mathf.Abs(pos.x) > 5000f || Mathf.Abs(pos.y) > 5000f)
        { if (noted.Add("vis_nan" + b.p1)) Bug("gorsel_bozuk_konum", "**Görsel/fizik hatası:** " + b.Name + " bozuk bir konuma gitti " + P(b) + "."); return; }
        if (!sr.enabled || sr.sprite == null || sr.color.a < 0.15f)
        { if (noted.Add("vis_hidden" + b.p1)) Bug("gorsel_gorunmez", "**Görsel hata:** " + b.Name + " kontrol edilebilirken görünmüyor " + P(b) + " (sprite kapalı, boş ya da saydam)."); return; }
        if (cam.orthographic)
        {
            float view = cam.orthographicSize * 2f, hgt = sr.bounds.size.y;
            if (hgt > view * 0.4f && noted.Add("vis_big" + b.p1))
                Bug("gorsel_dev_karakter", "**Görsel hata:** " + b.Name + " ekranın %" + F(hgt / view * 100f, "0") + " kadarını kaplıyor " + P(b) + " (karakter dev görünüyor; kamera boyu " + F(cam.orthographicSize) + ").");
            else if (hgt < view * 0.025f && noted.Add("vis_small" + b.p1))
                Bug("gorsel_minik_karakter", "**Görsel hata:** " + b.Name + " ekranda neredeyse görünmeyecek kadar küçük (ekranın %" + F(hgt / view * 100f, "0.0") + ") " + P(b) + ".");
        }
        float rot = Mathf.Abs(Mathf.DeltaAngle(0f, b.rb.rotation));
        if (rot > 25f && noted.Add("vis_rot" + b.p1))
            Bug("gorsel_egik_karakter", "**Görsel hata:** " + b.Name + " ayaktayken " + F(rot, "0") + " derece eğik duruyor " + P(b) + " (bayılma/ölüm dönüşü sıfırlanmamış olabilir).");
    }

    // ---------------------------------------------------------------- hafıza dosyası

    static TrajData Pack(Traj t) => new TrajData { f = t.f.ToArray(), m = t.m.ToArray(), len = t.len };
    static Traj Unpack(TrajData d) => new Traj { f = new List<int>(d.f), m = new List<int>(d.m), len = d.len };

    void LoadBrain()
    {
        try
        {
            if (!File.Exists(BrainPath(path))) return;
            var bf = JsonUtility.FromJson<BrainFile>(File.ReadAllText(BrainPath(path)));
            brainIterations = bf.iterations; brainDeaths = bf.deaths; brainSessions = bf.sessions; brainSolved = bf.solved;
            if (bf.solved && bf.solution != null && bf.solution.len > 0) solution = Unpack(bf.solution);
            if (bf.version == BrainVersion) foreach (var c in bf.cells)
            {
                cells[c.key] = new Cell { key = c.key, traj = Unpack(c.traj), score = c.score, chosen = c.chosen / 2, deaths = c.deaths, x1 = c.x1, y1 = c.y1, x2 = c.x2, y2 = c.y2 };
                if (c.score > bestScore) { bestScore = c.score; log.far1 = new Vector2(c.x1, c.y1); log.far2 = new Vector2(c.x2, c.y2); }
            }
            solveIterations = bf.solveIterations; solveDeaths = bf.solveDeaths;
            if (bf.hots != null) foreach (var h in bf.hots)
            {
                var hot = new Hot { gx = h.gx, gy = h.gy, deaths = h.deaths, cause = h.cause ?? "" };
                for (int i = 0; i < Tactics.Length && i < h.tries.Length; i++) { hot.tries[i] = h.tries[i]; hot.ok[i] = h.ok[i]; }
                hots[((long)(h.gx + 100000) << 24) | (uint)(h.gy + 100000)] = hot;
            }
            if (!watch && !stress) log.journal.Add("[oturum " + (bf.sessions + 1) + "] Önceki " + bf.sessions + " oturumdan " + bf.iterations + " deneme ve " + cells.Count + " hatırladığım yerle devam ediyorum" + (bf.solved ? "; bu bölümün çözümünü biliyorum." : "."));
        }
        catch (Exception e) { Debug.LogWarning("[Playtest] Hafıza okunamadı, baştan başlıyorum: " + e.Message); cells.Clear(); solution = null; }
    }

    void SaveBrain()
    {
        if (watch || stress || string.IsNullOrEmpty(path)) return;
        try
        {
            Directory.CreateDirectory(BrainDir);
            // En umut vadeden 500 yeri sakla: dosya küçük kalsın, sonraki oturum buradan devam etsin
            var keep = cells.Values.OrderByDescending(c => c.score).Take(500);
            var bf = new BrainFile
            {
                version = BrainVersion, scene = log.scene, sessions = brainSessions + 1, iterations = brainIterations, deaths = brainDeaths,
                solved = solution != null, solution = solution != null ? Pack(solution) : new TrajData(),
                solveIterations = solveIterations, solveDeaths = solveDeaths,
                hots = hots.Values.Select(h => new HotData { gx = h.gx, gy = h.gy, deaths = h.deaths, cause = h.cause, tries = h.tries, ok = h.ok }).ToArray(),
                cells = keep.Select(c => new CellData { key = c.key, traj = Pack(c.traj), score = c.score, chosen = c.chosen, deaths = c.deaths, x1 = c.x1, y1 = c.y1, x2 = c.x2, y2 = c.y2 }).ToArray()
            };
            File.WriteAllText(BrainPath(path), JsonUtility.ToJson(bf));
        }
        catch (Exception e) { Debug.LogWarning("[Playtest] Hafıza yazılamadı: " + e.Message); }
    }

    void CloseLevel()
    {
        log.realSeconds = Time.realtimeSinceStartup - levelStartReal;
        log.cellsTotal = cells.Count; log.sessions = brainSessions + 1; log.iterationsAllTime = brainIterations;
        log.solveIterations = solveIterations; log.solveDeaths = solveDeaths;
        if (!watch && log.note.Length == 0) SaveBrain();
    }

    // ---------------------------------------------------------------- log ve rapor

    void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (msg == null || msg.StartsWith("[Playtest]")) return;
        string first = stack != null ? stack.Split('\n')[0] : "";
        string key = (log != null ? log.scene : "?") + ": " + msg + (first.Length > 0 ? "  @ " + first : "");
        errors.TryGetValue(key, out int n); errors[key] = n + 1;
        if (++errorTotal == 2000 && state != State.Done) { Debug.LogWarning("[Playtest] 2000 konsol hatası: test durduruluyor."); Finish(); return; }
        if (n == 0 && log != null && state == State.Running && bots[0].rb != null && errors.Count <= 6)
            Bug("konsol_hatasi_" + errors.Count, "**Konsol hatası:** " + msg + (first.Length > 0 ? " @ " + first : ""));
    }

    void Finish()
    {
        if (state == State.Done) return;
        if (log != null) { CloseLevel(); log = null; }
        state = State.Done;
        Push(0);
        string p = watch ? "" : WriteReport();
        Debug.Log("[Playtest] Bitti." + (p.Length > 0 ? " Rapor: " + p : ""));
#if UNITY_EDITOR
        if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        else UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnApplicationQuit()
    {
        // Elle durdurulursa o ana kadar öğrenilenler ve rapor yine yazılsın
        if (state == State.Done || watch) return;
        if (log != null) { CloseLevel(); log = null; }
        state = State.Done;
        if (logs.Any(l => l.iterations > 0)) WriteReport();
        Time.captureDeltaTime = 0f;
    }

    string WriteReport()
    {
        Directory.CreateDirectory(ReportDir);
        string file = Path.Combine(ReportDir, (stress ? "stres_testi_" : "ogrenen_bot_") + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".md");
        File.WriteAllText(file, Markdown());
        return file;
    }

    static string Pct(int ok, int n) => n > 0 ? ok + "/" + n : "-";

    // D. Zorluk puanı (0-100): çözüme kadar deneme ve ölüm sayısı, çözümün zamanlama hassasiyeti, çözüm uzunluğu
    static float Difficulty(LevelLog l, out string label)
    {
        float score;
        if (!l.solved) score = 100f;
        else
        {
            float it = Mathf.Clamp01(Mathf.Log10(1 + Mathf.Max(0, l.solveIterations)) / 3f);
            float de = Mathf.Clamp01(Mathf.Log10(1 + Mathf.Max(0, l.solveDeaths)) / 2.5f);
            float fragile = l.j5 > 0 ? 1f - (float)l.j5Ok / l.j5 : 0.5f;
            float len = Mathf.Clamp01(l.solutionSeconds / 60f);
            score = 100f * (0.35f * it + 0.25f * de + 0.25f * fragile + 0.15f * len);
        }
        label = !l.solved ? "çözülemedi" : score < 20f ? "çok kolay" : score < 40f ? "kolay" : score < 60f ? "orta" : score < 80f ? "zor" : "çok zor";
        return score;
    }

    string Markdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Öğrenen bot raporu");
        sb.AppendLine();
        sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " | bölüm başına süre: " + F(cfg.minutesPerLevel) + " dk | hafıza: PlaytestBrain/");
        sb.AppendLine();
        sb.AppendLine("| Bölüm | Çözüldü | Çözüm (sn) | Bu oturum deneme | Toplam deneme | Ölüm | Keşfedilen yer | En uzak ilerleme | Birebir tekrar | ±2 kare | ±5 kare |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var l in logs)
        {
            if (l.note.Length > 0) { sb.AppendLine("| " + l.scene + " | " + l.note + " | | | | | | | | | |"); continue; }
            sb.AppendLine("| " + l.scene + " | " + (l.solved ? (l.solvedBefore ? "evet (önceden)" : "evet") : "hayır") + " | " + (l.solved ? F(l.solutionSeconds) : "-") + " | " + l.iterations + " | " + l.iterationsAllTime +
                " | " + l.deaths + " | " + l.cellsTotal + " | " + (l.solved ? "%100" : "%" + F(l.bestProgress * 100f, "0")) + " | " + Pct(l.exactOk, l.exact) + " | " + Pct(l.j2Ok, l.j2) + " | " + Pct(l.j5Ok, l.j5) + " |");
        }

        if (!stress)
        {
            var played = logs.Where(l => l.note.Length == 0 && l.iterationsAllTime > 0).ToList();
            sb.AppendLine();
            sb.AppendLine("## Zorluk eğrisi");
            sb.AppendLine();
            sb.AppendLine("| Bölüm | Puan (0-100) | Seviye | Çözüme kadar deneme | Çözüme kadar ölüm | ±5 karede başarı | Çözüm (sn) |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            float prev = -1f; string prevName = ""; var jumps = new List<string>();
            foreach (var l in played)
            {
                float d = Difficulty(l, out string label);
                sb.AppendLine("| " + l.scene + " | " + F(d, "0") + " | " + label + " | " + (l.solveIterations >= 0 ? l.solveIterations.ToString() : "-") + " | " + (l.solveDeaths >= 0 ? l.solveDeaths.ToString() : "-") + " | " + Pct(l.j5Ok, l.j5) + " | " + (l.solved ? F(l.solutionSeconds) : "-") + " |");
                if (prev >= 0f && d - prev >= 30f) jumps.Add("**Ani zorluk sıçraması:** " + prevName + " (" + F(prev, "0") + ") → " + l.scene + " (" + F(d, "0") + ").");
                if (prev >= 0f && prev - d >= 30f) jumps.Add("**Ani zorluk düşüşü:** " + prevName + " (" + F(prev, "0") + ") → " + l.scene + " (" + F(d, "0") + ").");
                prev = d; prevName = l.scene;
            }
            sb.AppendLine();
            foreach (var j in jumps) sb.AppendLine("- " + j);
            sb.AppendLine("- Not: puan botun zorlandığı yeri gösterir. Bot zamanlamada insandan iyi, bulmaca çözmede insandan kötüdür; \"çözülemedi\" bölümün imkânsız olduğu anlamına gelmez.");
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine("## Stres testi");
            sb.AppendLine();
            sb.AppendLine("| Bölüm | Koşu | " + string.Join(" | ", StressNames) + " |");
            sb.AppendLine("|---|---|" + string.Concat(StressNames.Select(_ => "---|")));
            foreach (var l in logs)
                if (l.note.Length == 0)
                    sb.AppendLine("| " + l.scene + " | " + l.stressRuns + " | " + string.Join(" | ", StressNames.Select((_, i) => l.patternDeaths[i] + " ölüm / " + l.patternRuns[i])) + " |");
        }

        sb.AppendLine();
        sb.AppendLine("## Bulgular");
        sb.AppendLine();
        bool any = false;
        foreach (var l in logs)
        {
            var list = new List<string>(l.findings);
            if (l.note.Length == 0)
            {
                if (!stress && !l.solved && l.iterations > 0)
                    list.Add("**Çözülemedi:** " + l.iterationsAllTime + " denemede bitişe ulaşılamadı. En uzak nokta Kırmızı (" + F(l.far1.x) + ", " + F(l.far1.y) + "), Mavi (" + F(l.far2.x) + ", " + F(l.far2.y) + ")" + (l.farNear.Length > 0 ? "; yakında: " + l.farNear : "") + ". Bot yeterince denemedi ya da burada iş birliği gerektiren bir adım var; botu tekrar çalıştırmak kaldığı yerden devam ettirir.");
                if (l.solved && l.exact > 0 && l.exactOk < l.exact)
                    list.Add("**Tutarsızlık:** aynı tuşlar birebir oynatıldığında " + l.exact + " tekrarın " + (l.exact - l.exactOk) + " tanesi başarısız. Bölümde rastgele ya da zamana bağlı bir öğe sonucu değiştiriyor.");
                if (l.solved && l.j2 > 0 && l.j2Ok * 2 < l.j2)
                    list.Add("**Çok hassas zamanlama:** tuşlar yalnızca ±2 kare (0,04 sn) kaydığında çözüm " + l.j2 + " denemenin " + (l.j2 - l.j2Ok) + " tanesinde bozuluyor. Bu yol insan için çok dar olabilir (bot daha kolay bir yol bulamamış da olabilir).");
                int tries = l.hits + l.misses;
                if (tries > 20 && l.misses * 5 > tries)
                    list.Add("**Tekrarlanamayan durumlar:** hafızadaki bir noktaya dönme denemelerinin %" + F(100f * l.misses / tries, "0") + " kadarı başka bir yerde bitti. Oyunda sonucu etkileyen rastgelelik var.");
                var top = l.hotspots.OrderByDescending(h => h.Value).FirstOrDefault();
                if (l.deaths >= 10 && top.Value * 2 >= l.deaths)
                    list.Add("**Ölüm yoğunlaşması:** " + l.deaths + " ölümün " + top.Value + " tanesi tek noktada: " + top.Key + ". Bu geçit bölümün geri kalanına göre orantısız zor.");
            }
            if (list.Count == 0) continue;
            any = true;
            sb.AppendLine("**" + l.scene + "**");
            foreach (var f in list) sb.AppendLine("- " + f);
            sb.AppendLine();
        }
        if (errors.Count > 0)
        {
            any = true;
            sb.AppendLine("**Konsol hataları**");
            foreach (var e in errors.OrderByDescending(e => e.Value)) sb.AppendLine("- " + e.Value + "x " + e.Key);
            sb.AppendLine();
        }
        if (!any) sb.AppendLine("Bu oturumda hata bulunmadı.");
        if (logs.Any(l => l.repros.Count > 0))
        {
            sb.AppendLine();
            sb.AppendLine("Hata kayıtları (Tools > Playtest > Hata kaydını tekrar oynat ile aynı tuşlar yeniden oynatılır; tohum " + Seed + "):");
            foreach (var l in logs) foreach (var r in l.repros) sb.AppendLine("- `" + r + "`");
        }

        foreach (var l in logs)
        {
            if (l.note.Length > 0) continue;
            sb.AppendLine();
            sb.AppendLine("## " + l.scene);
            sb.AppendLine();
            if (l.solved) sb.AppendLine("Çözüm analizi: " + l.solutionNotes);
            sb.AppendLine();
            sb.AppendLine("Dönülen nokta tutarlılığı: " + l.hits + " isabet, " + l.misses + " sapma. Çift bayılma: " + l.softlocks + ", dünyadan düşme: " + l.fells + ". Gerçek süre: " + F(l.realSeconds, "0") + " sn.");
            if (l.hotspots.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Ölüm noktaları:");
                foreach (var h in l.hotspots.OrderByDescending(h => h.Value).Take(10)) sb.AppendLine("- " + h.Value + " ölüm: " + h.Key);
            }
            sb.AppendLine();
            sb.AppendLine("Botun günlüğü:");
            foreach (var j in l.journal.Take(80)) sb.AppendLine("- " + j);
            if (l.journal.Count > 80) sb.AppendLine("- ... (" + (l.journal.Count - 80) + " not daha)");
        }
        return sb.ToString();
    }

    void OnGUI()
    {
        if (state == State.Done || log == null) return;
        GUI.color = new Color(1f, 1f, 1f, 0.9f);
        string s = watch ? log.scene + "  " + caption
            : "ÖĞRENEN BOT  " + log.scene + "  " + caption + "  yer: " + cells.Count + "  ölüm: " + log.deaths + (solution != null ? "  ÇÖZÜLDÜ " + F(solution.len * Dt) + " sn" : "  ilerleme %" + F(log.bestProgress * 100f, "0"));
        GUI.Label(new Rect(10, Screen.height - 26, 1100, 22), s);
    }
}
