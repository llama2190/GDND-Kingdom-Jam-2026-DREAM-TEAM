using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Süs çiçeği: oyuncu yanından geçince geçtiği yöne doğru 1-2 piksel eğilir, sonra sallanarak durulur.
// Çarpışması yok, oyunu etkilemez. Çimenli bölümlerde çiçekler kendiliğinden serpiştirilir (sahneye dokunmak gerekmez);
// yerleşim sahne adına bağlı olduğundan her oyunda aynıdır.
public class FlowerSway : MonoBehaviour
{
    const float PixelScale = 1.4f;   // çiçek pikseli karakter pikseliyle aynı boyda
    const float Reach = 0.75f;       // oyuncu bu kadar yakından geçerse sallanır
    const float FrameTime = 0.09f;

    static Sprite[] frames; // l2, l1, 0, r1, r2
    static readonly List<Player> players = new List<Player>();
    static float playersAt = -1f;

    SpriteRenderer sr;
    readonly Queue<int> queue = new Queue<int>();
    float next;
    bool wasNear;

    static Sprite[] Frames()
    {
        if (frames != null && frames[2] != null) return frames;
        frames = new[] {
            Resources.Load<Sprite>("Flower/flower_l2"), Resources.Load<Sprite>("Flower/flower_l1"),
            Resources.Load<Sprite>("Flower/flower_0"),
            Resources.Load<Sprite>("Flower/flower_r1"), Resources.Load<Sprite>("Flower/flower_r2") };
        return frames;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        frames = null; players.Clear(); playersAt = -1f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstScene() { Scatter(SceneManager.GetActiveScene()); }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) Scatter(s); }

    // Çimen karolarının üstüne, başka bir şeyin (diken, kapı, buton, tahta...) durmadığı yerlere çiçek koyar
    static void Scatter(Scene scene)
    {
        if (!scene.name.StartsWith("Level") || Frames()[2] == null) return;
        if (GameObject.Find("Flowers") != null) return;

        var tiles = new List<BoxCollider2D>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (sr.sprite == null || !sr.sprite.name.StartsWith("grass_floor")) continue;
            var c = sr.GetComponent<BoxCollider2D>();
            if (c != null && c.enabled) tiles.Add(c);
        }
        if (tiles.Count == 0) return;
        tiles.Sort((a, b) => a.bounds.min.x.CompareTo(b.bounds.min.x));
        var all = Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        var rng = new System.Random(scene.name.GetHashCode());
        var parent = new GameObject("Flowers").transform;
        float lastX = float.NegativeInfinity;
        float h = 1f * PixelScale, w = 0.7f * PixelScale;
        foreach (var tile in tiles)
        {
            var tb = tile.bounds;
            int tries = rng.Next(0, 3); // karo başına 0-2 çiçek
            for (int i = 0; i < tries; i++)
            {
                float x = Mathf.Lerp(tb.min.x + 0.4f, tb.max.x - 0.4f, (float)rng.NextDouble());
                if (Mathf.Abs(x - lastX) < 1.6f) continue;
                var box = new Bounds(new Vector3(x, tb.max.y + h * 0.5f + 0.05f, 0f), new Vector3(w, h, 10f));
                bool blocked = false;
                foreach (var c in all)
                {
                    if (c == null || !c.enabled || c == tile) continue;
                    if (c.GetComponentInParent<Player>() != null) continue;
                    var cb = c.bounds; cb.size = new Vector3(cb.size.x, cb.size.y, 10f);
                    cb.center = new Vector3(cb.center.x, cb.center.y, 0f);
                    if (cb.Intersects(box)) { blocked = true; break; }
                }
                if (blocked) continue;
                var go = new GameObject("Flower");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(x, tb.max.y - 0.06f, tile.transform.position.z);
                go.transform.localScale = new Vector3(rng.Next(0, 2) == 0 ? PixelScale : -PixelScale, PixelScale, 1f);
                var fr = go.AddComponent<SpriteRenderer>();
                fr.sprite = Frames()[2];
                var tsr = tile.GetComponent<SpriteRenderer>();
                fr.sortingLayerID = tsr.sortingLayerID;
                fr.sortingOrder = tsr.sortingOrder + 1; // çimenin önünde, oyuncuların arkasında
                fr.sharedMaterial = tsr.sharedMaterial; // sahne ışığından çimen gibi etkilensin
                go.AddComponent<FlowerSway>();
                lastX = x;
            }
        }
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite == null) sr.sprite = Frames()[2];
    }

    void Update()
    {
        if (sr == null || Frames()[2] == null) return;
        if (Time.time - playersAt > 1f || playersAt < 0f)
        {
            playersAt = Time.time;
            players.Clear();
            players.AddRange(FindObjectsByType<Player>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        }

        bool near = false; float dir = 0f;
        Vector2 p = transform.position;
        foreach (var pl in players)
        {
            if (pl == null) continue;
            Vector2 d = (Vector2)pl.transform.position - p;
            if (Mathf.Abs(d.x) > Reach || d.y < -0.5f || d.y > 2.2f) continue;
            var rb = pl.GetComponent<Rigidbody2D>();
            float vx = rb != null ? rb.linearVelocity.x : 0f;
            if (Mathf.Abs(vx) < 0.5f) continue;
            near = true; dir = Mathf.Sign(vx);
        }
        if (near && !wasNear && queue.Count == 0)
        {
            // dünya yönü -> kare yönü (çiçek aynalanmış olabilir)
            int s = (int)(dir * Mathf.Sign(transform.lossyScale.x));
            foreach (int k in new[] { 1, 2, 2, 1, 0, -1, -1, 0, 1, 0 }) queue.Enqueue(2 + k * s);
            next = 0f;
        }
        wasNear = near;

        if (queue.Count > 0 && Time.time >= next)
        {
            sr.sprite = frames[queue.Dequeue()];
            next = Time.time + FrameTime;
        }
    }
}
