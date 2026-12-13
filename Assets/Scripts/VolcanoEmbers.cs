using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Havada uçuşan yanan közler ve ara sıra kavis çizerek düşen yanan parçalar.
// Volkana yaklaştıkça artar: her bölümün bir başlangıç sıcaklığı var, bölüm içinde de
// oyuncular bitişe (LevelFinish) yaklaştıkça sıcaklık yükselir.
// GameManager kendisi kurar; sahneye eklemek gerekmez. Sıcaklıklar aşağıdaki tabloda.
public class VolcanoEmbers : MonoBehaviour
{
    // bölüm -> (başlangıç sıcaklığı, bitişteki sıcaklık). Tabloda olmayan sahnede köz çıkmaz.
    static readonly Dictionary<string, Vector2> Heat = new Dictionary<string, Vector2>
    {
        { "Game",      new Vector2(0.00f, 0.25f) },
        { "Level1",    new Vector2(0.00f, 0.25f) },
        { "Game25D",   new Vector2(0.00f, 0.25f) },
        { "Level2",    new Vector2(0.25f, 0.50f) },
        { "Level3",    new Vector2(0.50f, 0.75f) },
        { "BossFight", new Vector2(0.85f, 0.85f) },
        { "Level6BOSS", new Vector2(0.85f, 0.85f) },
    };

    [Tooltip("Sıcaklık 1'deyken saniyede kaç köz")]
    public float maxEmberRate = 45f;
    [Tooltip("Sıcaklık 1'deyken saniyede kaç yanan parça")]
    public float maxChunkRate = 0.9f;
    [Tooltip("Rüzgâr: volkan sağda, közler sola sürüklenir")]
    public float wind = -1.2f;

    Vector2 heatRange;
    float startX, endX;
    bool hasFinish;
    float emberAcc, chunkAcc;
    Camera cam;
    SpriteRenderer layerRef;

    class P { public SpriteRenderer r; public Vector2 pos, vel; public float age, life, phase; public bool chunk; public float trailAcc; }
    readonly List<P> live = new List<P>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    static Sprite px1, px2, px3;

    public float CurrentHeat { get; private set; }

    public static void Ensure()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (!Heat.ContainsKey(scene) || FindFirstObjectByType<VolcanoEmbers>() != null) return;
        var go = new GameObject("VolcanoEmbers");
        go.AddComponent<VolcanoEmbers>().heatRange = Heat[scene];
    }

    void Start()
    {
        cam = Camera.main;
        var p1 = Player.FindInScene(true);
        var p2 = Player.FindInScene(false);
        startX = p1 != null ? p1.transform.position.x : 0f;
        if (p2 != null) startX = (startX + p2.transform.position.x) * 0.5f;
        if (p1 != null) layerRef = p1.GetComponent<SpriteRenderer>();
        var finish = FindFirstObjectByType<LevelFinish>();
        hasFinish = finish != null;
        endX = hasFinish ? finish.transform.position.x : startX + 1f;
        if (px1 == null)
        {
            px1 = Box(1); px2 = Box(2); px3 = Box(3);
        }
    }

    static Sprite Box(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) tex.SetPixel(x, y, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 16f);
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float dt = Time.deltaTime;

        // bölüm ilerlemesi: kameranın başlangıçtan bitişe ne kadar gittiği
        float progress = hasFinish ? Mathf.Clamp01(Mathf.InverseLerp(startX, endX, cam.transform.position.x)) : 1f;
        CurrentHeat = Mathf.Lerp(heatRange.x, heatRange.y, progress);
        float h = CurrentHeat;

        // görüş alanı (perspektif kamerada z=0 düzleminde)
        float dist = Mathf.Abs(cam.transform.position.z);
        Vector3 bl = cam.ViewportToWorldPoint(new Vector3(0f, 0f, dist));
        Vector3 tr = cam.ViewportToWorldPoint(new Vector3(1f, 1f, dist));

        emberAcc += dt * maxEmberRate * Mathf.Pow(h, 1.4f);
        while (emberAcc >= 1f) { emberAcc -= 1f; SpawnEmber(bl, tr); }
        if (h > 0.35f)
        {
            chunkAcc += dt * maxChunkRate * Mathf.InverseLerp(0.35f, 1f, h);
            while (chunkAcc >= 1f) { chunkAcc -= 1f; SpawnChunk(bl, tr); }
        }

        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            p.age += dt;
            if (p.age >= p.life || p.pos.y < bl.y - 2f) { Recycle(i); continue; }
            float k = p.age / p.life;

            if (p.chunk)
            {
                p.vel.y -= 7f * dt; // yanan parça kavis çizerek düşer
                p.pos += p.vel * dt;
                p.trailAcc += dt * 40f;
                while (p.trailAcc >= 1f) { p.trailAcc -= 1f; SpawnTrail(p.pos); }
                p.r.color = Color.Lerp(new Color32(255, 220, 120, 255), new Color32(255, 110, 30, 255), Mathf.PingPong(p.age * 6f, 1f));
            }
            else
            {
                // köz: yükselir, rüzgârla sürüklenir, salınır; soğudukça sarıdan kırmızıya döner ve söner
                p.pos += (p.vel + new Vector2(Mathf.Sin(p.age * 3f + p.phase) * 0.6f, 0f)) * dt;
                Color c = k < 0.4f ? Color.Lerp(new Color32(255, 236, 140, 255), new Color32(255, 150, 40, 255), k / 0.4f)
                                   : Color.Lerp(new Color32(255, 150, 40, 255), new Color32(170, 40, 20, 255), (k - 0.4f) / 0.6f);
                float flicker = Mathf.PerlinNoise(p.phase, p.age * 8f) > 0.25f ? 1f : 0.4f;
                c.a = PixelArt.StepAlpha((1f - k * k) * flicker);
                p.r.color = c;
            }
            p.r.transform.position = PixelArt.Snap(p.pos);
        }
    }

    void SpawnEmber(Vector3 bl, Vector3 tr)
    {
        // çoğu alttan yükselir, bir kısmı ekranın her yerinde belirir; rüzgâr soldan esmesin diye sağdan fazladan pay
        float x = Random.Range(bl.x - 1f, tr.x + 4f);
        float y = Random.value < 0.6f ? Random.Range(bl.y - 0.5f, Mathf.Lerp(bl.y, tr.y, 0.3f)) : Random.Range(bl.y, tr.y);
        var p = Take(Random.value < 0.75f ? px1 : px2, Random.value < 0.7f ? -1 : 1);
        p.pos = new Vector2(x, y);
        p.vel = new Vector2(wind * Random.Range(0.5f, 1.5f), Random.Range(0.6f, 1.8f));
        p.life = Random.Range(2f, 4.5f);
        p.phase = Random.value * 10f;
        p.chunk = false;
        live.Add(p);
    }

    void SpawnChunk(Vector3 bl, Vector3 tr)
    {
        // sağ üstten (volkan tarafından) fırlayıp sola doğru kavis çizer
        var p = Take(px3, 1);
        p.pos = new Vector2(Random.Range(Mathf.Lerp(bl.x, tr.x, 0.5f), tr.x + 3f), tr.y + 1f);
        p.vel = new Vector2(Random.Range(-7f, -3f), Random.Range(-1f, 2f));
        p.life = 4f;
        p.chunk = true;
        p.trailAcc = 0f;
        live.Add(p);
    }

    void SpawnTrail(Vector2 pos)
    {
        var p = Take(px1, 1);
        p.pos = pos + Random.insideUnitCircle * 0.06f;
        p.vel = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.2f, 0.8f));
        p.life = Random.Range(0.3f, 0.6f);
        p.phase = Random.value * 10f;
        p.chunk = false;
        live.Add(p);
    }

    P Take(Sprite s, int layer)
    {
        SpriteRenderer r = pool.Count > 0 ? pool.Pop() : null;
        if (r == null)
        {
            r = new GameObject("Ember").AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            UnlitFX.Apply(r);
        }
        r.enabled = true;
        r.sprite = s;
        if (layerRef != null) r.sortingLayerID = layerRef.sortingLayerID;
        // çoğu oyuncuların arkasında, birazı önünde (derinlik hissi)
        r.sortingOrder = layer < 0 ? 40 : 600;
        return new P { r = r, age = 0f };
    }

    void Recycle(int i)
    {
        var p = live[i];
        p.r.enabled = false;
        pool.Push(p.r);
        live.RemoveAt(i);
    }
}
