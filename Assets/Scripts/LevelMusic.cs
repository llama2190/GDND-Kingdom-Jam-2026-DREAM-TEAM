using UnityEngine;
using UnityEngine.SceneManagement;

// Her sahnenin kendi müziği. Sahneye dokunmak gerekmez: sahne adına göre Resources/Music içinden yüklenir,
// sahne değişince yumuşak geçiş yapılır, aynı sahne yeniden başlarsa müzik kesilmeden sürer.
// Eski tek tema müziği (MusicPersist objesi) susturulur; giriş sinematiğinin gergin müziği çalarken bu müzik kısılır.
public static class LevelMusic
{
    const float Volume = 0.45f;
    const float FadeTime = 0.8f;

    static GameObject host;
    static AudioSource src;
    static string current, wanted;
    static float level, nextScan;
    static bool ducked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        host = null; src = null; current = null; wanted = null; level = 0f; nextScan = 0f; ducked = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstScene() { Apply(SceneManager.GetActiveScene()); }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) Apply(s); }

    static string TrackFor(string scene)
    {
        switch (scene)
        {
            case "FirstScene": return "menu";
            case "Level1": return "level1";
            case "Level2": return "level2";
            case "Level3": return "level3";
            case "Level4": return "level4";
            case "Level5": return "level5";
            case "Level5.1VolcanoWalk": return "volcano";
            case "Level6BOSS": return "boss";
            default: return null; // test sahneleri vb.: eski davranış
        }
    }

    static void Apply(Scene s)
    {
        var track = TrackFor(s.name);
        if (track == null) return;
        if (host == null)
        {
            host = new GameObject("LevelMusic");
            Object.DontDestroyOnLoad(host);
            src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true; // PauseMenu "MUSIC" ayarı döngüdeki kaynakları susturur
            src.spatialBlend = 0f;
            src.volume = 0f;
            host.AddComponent<LevelMusicRunner>();
        }
        wanted = track;
        nextScan = 0f;
        Scan();
    }

    // Eski tema kaynağını sustur, gergin sinematik müziği çalıyor mu bak
    static void Scan()
    {
        bool tense = false;
        foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (a == src || Sfx.Owns(a)) continue;
            if (a.GetComponent<MusicPersist>() != null) { a.volume = 0f; continue; }
            if (a.isPlaying && a.clip != null && a.clip.name.StartsWith("tense")) tense = true;
        }
        ducked = tense;
    }

    internal static void Tick()
    {
        if (src == null) return;
        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.25f; Scan(); }

        float step = Time.unscaledDeltaTime / FadeTime;
        if (current != wanted)
        {
            level = Mathf.MoveTowards(level, 0f, step);
            if (level <= 0f)
            {
                var clip = Resources.Load<AudioClip>("Music/" + wanted);
                current = wanted;
                src.Stop();
                src.clip = clip;
                if (clip != null) src.Play();
                else Debug.LogWarning("LevelMusic: Resources/Music/" + wanted + " bulunamadı");
            }
        }
        else level = Mathf.MoveTowards(level, ducked ? 0f : 1f, step);
        src.volume = Volume * level;
    }
}

public class LevelMusicRunner : MonoBehaviour
{
    void Update() { LevelMusic.Tick(); }
}
