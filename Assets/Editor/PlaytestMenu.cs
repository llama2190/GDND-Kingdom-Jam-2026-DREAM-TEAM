using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Playtest: iki kişilik test botunu başlatır (bkz. Assets/Scripts/Playtest/PlaytestBot.cs).
// Ayar SessionState ile oyuna taşınır; normal Play'i etkilemez.
static class PlaytestMenu
{
    static void Launch(PlaytestBot.Config cfg)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Playtest] Önce Play modundan çık."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SessionState.SetString(PlaytestBot.ConfigKey, JsonUtility.ToJson(cfg));
        EditorApplication.EnterPlaymode();
    }

    static string[] Current() => new[] { EditorSceneManager.GetActiveScene().path };

    [MenuItem("Tools/Playtest/Keşif botu: bütün build bölümleri (20 koşu, 4x)")]
    static void ExploreAll() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Explore, runsPerLevel = 20, speed = 4f });

    [MenuItem("Tools/Playtest/Keşif botu: açık sahne (20 koşu, 4x)")]
    static void ExploreCurrent() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Explore, scenes = Current(), runsPerLevel = 20, speed = 4f });

    [MenuItem("Tools/Playtest/Hızlı duman testi: bütün build bölümleri (3 koşu, 4x)")]
    static void Smoke() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Explore, runsPerLevel = 3, speed = 4f, maxRunSeconds = 45f });

    [MenuItem("Tools/Playtest/Keşif botu: açık sahne, normal hızda izle (5 koşu)")]
    static void Watch() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Explore, scenes = Current(), runsPerLevel = 5, speed = 1f });

    [MenuItem("Tools/Playtest/Rota kaydet: açık sahneden başla (iki kişi oynar)")]
    static void Record() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Record, speed = 1f });

    [MenuItem("Tools/Playtest/Kayıtlı rotaları tekrar oynat (20 koşu, 1x)")]
    static void Replay() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Replay, runsPerLevel = 20, speed = 1f, maxRunSeconds = 180f });

    [MenuItem("Tools/Playtest/Öğrenen bot: bütün build bölümleri (bölüm başına 4 dk)", priority = 0)]
    static void LearnAll() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Learn, minutesPerLevel = 4f });

    [MenuItem("Tools/Playtest/Öğrenen bot: açık sahne (10 dk)", priority = 1)]
    static void LearnCurrent() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Learn, scenes = Current(), minutesPerLevel = 10f });

    [MenuItem("Tools/Playtest/Botun çözümünü izle: bütün bölümler", priority = 2)]
    static void WatchAll() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Watch });

    [MenuItem("Tools/Playtest/Stres testi: bütün build bölümleri (bölüm başına 100 koşu)", priority = 3)]
    static void StressAll() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Stress, runsPerLevel = 100 });

    [MenuItem("Tools/Playtest/Stres testi: açık sahne (100 koşu)", priority = 4)]
    static void StressCurrent() => Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Stress, scenes = Current(), runsPerLevel = 100 });

    [MenuItem("Tools/Playtest/Hata kaydını tekrar oynat...", priority = 5)]
    static void Repro()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "PlaytestReports", "hatalar"));
        string file = EditorUtility.OpenFilePanel("Hata kaydı seç", Directory.Exists(dir) ? dir : Application.dataPath, "json");
        if (string.IsNullOrEmpty(file)) return;
        Launch(new PlaytestBot.Config { mode = PlaytestBot.Mode.Repro, reproFile = file });
    }

    // Komut satırı: Unity -batchmode -projectPath ... -executeMethod PlaytestMenu.Batch
    // Ortam değişkenleri: BOND_PT_MODE (Learn|Stress), BOND_PT_MINUTES, BOND_PT_SCENES (noktalı virgülle sahne yolları), BOND_PT_RUNS
    public static void Batch()
    {
        var cfg = new PlaytestBot.Config { mode = PlaytestBot.Mode.Learn };
        string m = System.Environment.GetEnvironmentVariable("BOND_PT_MODE");
        if (!string.IsNullOrEmpty(m)) cfg.mode = (PlaytestBot.Mode)System.Enum.Parse(typeof(PlaytestBot.Mode), m, true);
        string min = System.Environment.GetEnvironmentVariable("BOND_PT_MINUTES");
        if (!string.IsNullOrEmpty(min)) cfg.minutesPerLevel = float.Parse(min, System.Globalization.CultureInfo.InvariantCulture);
        string sc = System.Environment.GetEnvironmentVariable("BOND_PT_SCENES");
        if (!string.IsNullOrEmpty(sc)) cfg.scenes = sc.Split(';');
        string runs = System.Environment.GetEnvironmentVariable("BOND_PT_RUNS");
        if (!string.IsNullOrEmpty(runs)) cfg.runsPerLevel = int.Parse(runs);
        SessionState.SetString(BatchKey, JsonUtility.ToJson(cfg));
        EditorApplication.update += BatchWait;
    }

    // Play'e ancak derleme ve içe aktarma tamamen bitince girilir. Play sırasında script yeniden yüklenirse
    // bütün nesnelerin bellekteki durumu silinir; bunu önlemek için yeniden yükleme kilitlenir.
    const string BatchKey = "Playtest.BatchPending";
    static int batchTicks;

    [InitializeOnLoadMethod]
    static void BatchResume()
    {
        if (Application.isBatchMode && !string.IsNullOrEmpty(SessionState.GetString(BatchKey, "")) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            batchTicks = 0;
            EditorApplication.update -= BatchWait;
            EditorApplication.update += BatchWait;
        }
    }

    static void BatchWait()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { batchTicks = 0; return; }
        if (++batchTicks < 200) return;
        EditorApplication.update -= BatchWait;
        string json = SessionState.GetString(BatchKey, "");
        SessionState.EraseString(BatchKey);
        if (string.IsNullOrEmpty(json)) return;
        EditorApplication.LockReloadAssemblies();
        SessionState.SetString(PlaytestBot.ConfigKey, json);
        Debug.Log("[Playtest] Batch: Play moduna giriliyor");
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Playtest/Rapor klasörünü aç")]
    static void OpenReports()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "PlaytestReports"));
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }
}
