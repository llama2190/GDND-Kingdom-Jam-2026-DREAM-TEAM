using UnityEngine;
using UnityEngine.SceneManagement;

// "StrongMagnet" etiketli (sürekli çalışan, sabit) mıknatıslara kendiliğinden eklenir; sahneye dokunmak gerekmez.
// Şarjlı oyuncudaki gibi piksel kıvılcımlar saçar, etrafında küçük pikseller döner ve hafifçe nabız atar:
// "bu mıknatıs hep açık" olduğu uzaktan belli olsun.
public class StrongMagnetFX : MonoBehaviour
{
    const string Tag = "StrongMagnet";
    const int OrbitCount = 10;

    public float sparkRate = 26f;
    [Tooltip("Açık: efekt yalnızca bir oyuncu bu mıknatısla etkileşirken görünür (MagnetFX her mıknatıslı objeye böyle ekler)")]
    public bool onlyWhileActive;
    MagneticObject mo;

    SpriteRenderer sr;
    SpriteRenderer[] orbit;
    GameObject holder;
    Color32 color;
    float sparkAcc, phase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { AttachAll(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstScene() { AttachAll(); }

    static void AttachAll()
    {
        GameObject[] found;
        try { found = GameObject.FindGameObjectsWithTag(Tag); }
        catch (UnityException) { return; } // etiket tanımlı değilse
        foreach (var g in found)
            if (g.GetComponent<StrongMagnetFX>() == null) g.AddComponent<StrongMagnetFX>();
    }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null) { enabled = false; return; }
        mo = GetComponent<MagneticObject>();

        string n = name.ToLowerInvariant();
        if (n.Contains("red")) color = new Color32(255, 90, 80, 255);
        else if (n.Contains("blue")) color = new Color32(90, 175, 255, 255);
        else color = new Color32(190, 150, 255, 255); // gri mıknatıs: mor-beyaz manyetik parıltı

        holder = new GameObject(name + "_StrongFX");
        orbit = new SpriteRenderer[OrbitCount];
        for (int i = 0; i < OrbitCount; i++)
        {
            var g = new GameObject("Orbit");
            g.transform.SetParent(holder.transform, false);
            var r = g.AddComponent<SpriteRenderer>();
            UnlitFX.Apply(r);
            r.sprite = PixelArt.Pixel();
            r.sortingLayerID = sr.sortingLayerID;
            r.sortingOrder = sr.sortingOrder + 3;
            g.transform.localScale = (i & 1) == 0 ? new Vector3(2f, 2f, 1f) : Vector3.one;
            orbit[i] = r;
        }
        phase = Random.value * 10f;
    }

    void OnDestroy()
    {
        if (holder != null) Destroy(holder);
    }

    void OnDisable()
    {
        if (holder != null) holder.SetActive(false);
    }

    void OnEnable()
    {
        if (holder != null) holder.SetActive(true);
    }

    void Update()
    {
        if (sr == null) return;
        var cam = Camera.main;
        bool one = mo != null && mo.PlayerOneActive, two = mo != null && mo.PlayerTwoActive;
        if (onlyWhileActive)
        {
            if (!one && !two) { if (holder.activeSelf) holder.SetActive(false); return; }
            // etkileşen oyuncunun rengi; ikisi birdense sarı-beyaz
            color = one && two ? new Color32(255, 235, 140, 255) : MagnetCharge.ColorOf(one);
        }
        bool show = sr.enabled && (cam == null || Mathf.Abs(cam.transform.position.x - transform.position.x) < 40f); // ekrandan çok uzaksa boşuna çizme
        if (holder.activeSelf != show) holder.SetActive(show);
        if (!show) return;

        Bounds b = sr.bounds;
        float t = Time.time + phase;

        // Kıvılcımlar: şarjlı oyuncudaki ile aynı görünüm
        sparkAcc += Time.deltaTime * sparkRate;
        while (sparkAcc >= 1f)
        {
            sparkAcc -= 1f;
            var p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
            Color32 col = Random.value < 0.3f ? new Color32(255, 250, 200, 255) : color;
            PixelArt.Sparks(p, sr, col, 1, 2.2f, 0.8f, 0.5f);
        }

        // Etrafında dönen pikseller: yarıçap nabız gibi açılıp kapanır
        float rx = b.extents.x + 0.35f + Mathf.Sin(t * 3f) * 0.12f;
        float ry = b.extents.y + 0.35f + Mathf.Sin(t * 3f) * 0.12f;
        for (int i = 0; i < OrbitCount; i++)
        {
            float a = t * 2.4f + i * Mathf.PI * 2f / OrbitCount;
            Vector2 p = (Vector2)b.center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
            orbit[i].transform.position = PixelArt.Snap(p);
            Color c = (i & 1) == 0 ? (Color)color : new Color(1f, 0.98f, 0.8f, 1f);
            c.a = PixelArt.StepAlpha(0.55f + 0.45f * Mathf.Sin(t * 6f + i * 1.7f), 4);
            orbit[i].color = c;
        }
    }
}
