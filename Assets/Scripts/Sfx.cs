using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Kısa efekt sesleri. Klipler Resources/Audio içinden adla yüklenir (sahnelere tek tek bağlamak gerekmez),
// 2D çalınır ve sahne değişince kesilmez (ör. bölüm sonu sesi yeni bölüm yüklenirken devam eder).
//   Sfx.Play("kapi_acilisi", 0.8f);
//   Sfx.PlayRandom("magnet_pop_", 6, 0.5f);   // magnet_pop_1 .. magnet_pop_6 arasından biri
public static class Sfx
{
    public static float Level = 1f; // menüdeki SOUND FX seviyesi (0..1)
    const int MaxSources = 12;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly List<AudioSource> sources = new List<AudioSource>();
    static GameObject host;
    static int lastRandom = -1, nextBusy;

    // Döngü sesleri (mıknatıs uğultusu vb.): anahtar başına tek kaynak
    class LoopState { public AudioSource src; public float volume, lastOn; }
    static readonly Dictionary<string, LoopState> loops = new Dictionary<string, LoopState>();
    const float LoopKeepAlive = 0.15f; // bu kadar süre yenilenmeyen döngü kendiliğinden susar

    // Domain reload kapalı (Enter Play Mode Options): önceki oyundan kalan referansları temizle
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        clips.Clear();
        sources.Clear();
        loops.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        host = null;
        lastRandom = -1;
        nextBusy = 0;
    }

    public static void Play(string name, float volume = 1f, float pitch = 1f)
    {
        if (!Application.isPlaying) return;
        var clip = Clip(name);
        if (clip == null) return;
        var src = Source();
        src.clip = clip;
        src.volume = volume * Level;
        src.pitch = pitch;
        src.Play();
    }

    // prefix1 .. prefixN arasından rastgele biri (aynısı art arda gelmez), hafif perde farkıyla
    public static void PlayRandom(string prefix, int count, float volume = 1f, float pitchJitter = 0.08f)
    {
        if (count <= 0) return;
        int i = Random.Range(0, count);
        if (count > 1 && i == lastRandom) i = (i + 1 + Random.Range(0, count - 1)) % count;
        lastRandom = i;
        Play(prefix + (i + 1), volume, 1f + Random.Range(-pitchJitter, pitchJitter));
    }

    // Döngü sesi. Çalması istendiği sürece her karede / fizik adımında on=true ile çağrılır;
    // on=false gelince ya da çağrılar kesilince (obje yok oldu, sahne değişti) susar. Oyun durunca (timeScale 0) sessizdir.
    public static void Loop(string key, string clipName, bool on, float volume = 0.25f)
    {
        if (!Application.isPlaying) return;
        loops.TryGetValue(key, out var st);
        if (!on)
        {
            if (st != null && st.src != null && st.src.isPlaying) st.src.Stop();
            return;
        }
        var clip = Clip(clipName);
        if (clip == null) return;
        EnsureHost();
        if (st == null || st.src == null)
        {
            st = new LoopState { src = host.AddComponent<AudioSource>() };
            st.src.playOnAwake = false;
            st.src.loop = true;
            st.src.spatialBlend = 0f;
            loops[key] = st;
        }
        st.volume = volume;
        st.lastOn = Time.time;
        if (st.src.clip != clip) { st.src.Stop(); st.src.clip = clip; }
        if (!st.src.isPlaying && Time.timeScale > 0f)
        {
            st.src.volume = volume * Level;
            st.src.Play();
        }
    }

    // Bu kaynak Sfx'e mi ait (PauseMenu müzik kapatırken döngü efektlerini müzik sanmasın)
    public static bool Owns(AudioSource a)
    {
        return a != null && host != null && a.gameObject == host;
    }

    static void StopLoops()
    {
        foreach (var st in loops.Values)
            if (st.src != null && st.src.isPlaying) st.src.Stop();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { StopLoops(); }

    // SfxRunner her karede çağırır
    internal static void Tick()
    {
        foreach (var st in loops.Values)
        {
            if (st.src == null || !st.src.isPlaying) continue;
            if (Time.time - st.lastOn > LoopKeepAlive) { st.src.Stop(); continue; }
            st.src.volume = Time.timeScale > 0f ? st.volume * Level : 0f;
        }
    }

    static void EnsureHost()
    {
        if (host != null) return;
        host = new GameObject("Sfx");
        Object.DontDestroyOnLoad(host);
        host.AddComponent<SfxRunner>();
        sources.Clear();
        loops.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static AudioClip Clip(string name)
    {
        if (clips.TryGetValue(name, out var c)) return c;
        c = Resources.Load<AudioClip>("Audio/" + name);
        if (c == null) Debug.LogWarning("Sfx: Resources/Audio/" + name + " bulunamadı");
        clips[name] = c; // bulunamadıysa da kaydet: uyarı bir kez çıksın
        return c;
    }

    // Boşta bir kaynak; hepsi çalıyorsa yenisini ekler, sınıra gelince sırayla birini keser
    static AudioSource Source()
    {
        EnsureHost();
        foreach (var s in sources) if (!s.isPlaying) return s;
        if (sources.Count < MaxSources)
        {
            var added = host.AddComponent<AudioSource>();
            added.playOnAwake = false;
            added.loop = false;
            added.spatialBlend = 0f;
            sources.Add(added);
            return added;
        }
        nextBusy = (nextBusy + 1) % sources.Count;
        return sources[nextBusy];
    }
}

// Sfx objesinde durur: döngü seslerini her karede denetler
public class SfxRunner : MonoBehaviour
{
    void Update() { Sfx.Tick(); }
}
