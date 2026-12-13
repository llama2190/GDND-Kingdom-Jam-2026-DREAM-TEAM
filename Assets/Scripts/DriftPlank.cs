using UnityEngine;

// Boss arenasında sağa sola gezen tahta platform. Mıknatıstan etkilenmez; yalnızca üstüne basılır (alttan geçilir).
public class DriftPlank : MonoBehaviour
{
    public float range = 3f, speed = 1.4f, phase;
    Vector2 home; Rigidbody2D rb;

    public static DriftPlank Create(Vector2 pos, float width, float range, float speed, float phase, int order)
    {
        var go = new GameObject("Drift Plank");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Wood(Mathf.Max(8, Mathf.RoundToInt(width * 8f)));
        sr.sortingOrder = order;
        UnlitFX.Apply(sr);
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        var c = go.AddComponent<BoxCollider2D>();
        c.size = new Vector2(width, 0.5f); c.usedByEffector = true;
        var e = go.AddComponent<PlatformEffector2D>();
        e.useOneWay = true; e.surfaceArc = 150f; e.useSideFriction = false; e.useSideBounce = false;
        var p = go.AddComponent<DriftPlank>();
        p.range = range; p.speed = speed; p.phase = phase;
        return p;
    }

    void Awake() { home = transform.position; rb = GetComponent<Rigidbody2D>(); }

    Collider2D col;

    void FixedUpdate()
    {
        float x = home.x + Mathf.Sin((Time.time + phase) * speed / Mathf.Max(0.5f, range)) * range;
        float dx = x - rb.position.x;
        rb.MovePosition(new Vector2(x, home.y));
        if (Mathf.Abs(dx) < 0.00001f) return;

        // Üstünde duran oyuncuyu birlikte taşı (yalnızca ayakları tahtanın üst yüzündeyse)
        if (col == null) col = GetComponent<Collider2D>();
        Bounds pb = col.bounds;
        for (int i = 0; i < 2; i++)
        {
            var p = Player.FindInScene(i == 0);
            if (p == null) continue;
            var pc = p.GetComponent<Collider2D>(); var prb = p.GetComponent<Rigidbody2D>();
            if (pc == null || prb == null || prb.bodyType != RigidbodyType2D.Dynamic) continue;
            Bounds b = pc.bounds;
            bool overX = b.max.x > pb.min.x && b.min.x < pb.max.x;
            bool onTop = b.min.y > pb.max.y - 0.2f && b.min.y < pb.max.y + 0.15f;
            if (overX && onTop && prb.linearVelocity.y < 1f) prb.position += new Vector2(dx, 0f);
        }
    }

    static Sprite Wood(int w)
    {
        const int h = 5;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var rng = new System.Random(w * 17);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 col = y == h - 1 ? new Color32(214, 150, 84, 255) : y == 0 ? new Color32(92, 54, 30, 255) : new Color32(168, 106, 56, 255);
                if (y > 0 && y < h - 1 && rng.Next(7) == 0) col = new Color32(140, 86, 46, 255);   // damar
                if (x % 12 == 11 && y > 0) col = new Color32(92, 54, 30, 255);                       // tahta aralığı
                if (x == 0 || x == w - 1) col = new Color32(70, 40, 24, 255);
                tex.SetPixel(x, y, col);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 8f);
    }
}
