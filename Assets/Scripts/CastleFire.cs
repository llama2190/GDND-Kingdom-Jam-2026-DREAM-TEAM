using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Kalede yangın: lav bossunun yıktığı kulelerde titreyen piksel alevler,
// yükselen duman, uçuşan közler ve gökyüzünü turuncuya boyayan titrek bir ışık.
// Alev noktaları bu objenin altına konan boş çocuklardır (adı "Flame" ile başlar).
public class CastleFire : MonoBehaviour
{
    public float pixelsPerUnit = 5f;
    [Tooltip("Her alev noktasının boyu (piksel)")]
    public int flameHeight = 9;
    public float smokeRate = 3f;
    public float emberRate = 6f;
    public Light2D glow;
    public float glowIntensity = 1.6f;
    public string sortingLayer = "Sky";
    public int sortingOrder = -93;
    [Tooltip("Kale uzakta görünsün: 0 = eskisi gibi (yakın, canlı), 1 = çok soluk. Kale ve alevler göğün rengine doğru solar.")]
    [Range(0f, 1f)] public float distanceFade = 0.55f;
    [Tooltip("Uzaklık pusunun rengi")]
    public Color hazeColor = new Color(0.5f, 0.56f, 0.82f);
    static readonly HashSet<int> hazed = new HashSet<int>();
    float FxAlpha => 1f - 0.5f * distanceFade;

    class Flame { public SpriteRenderer r; public float t, speed; public Vector3 basePos; public float scale; }
    class Puff { public SpriteRenderer r; public Vector3 v; public float life, age, grow; }

    readonly List<Flame> flames = new List<Flame>();
    readonly List<Puff> puffs = new List<Puff>();
    Sprite[] flameFrames; Sprite smokeSprite, emberSprite;
    float smokeAcc, emberAcc;
    readonly List<Transform> points = new List<Transform>();

    void Start()
    {
        flameFrames = new Sprite[4];
        for (int i = 0; i < 4; i++) flameFrames[i] = MakeFlame(7, flameHeight, i);
        smokeSprite = MakeBlob(4, new Color32(70, 62, 66, 255));
        emberSprite = MakeBlob(1, new Color32(255, 170, 40, 255));
        foreach (Transform c in transform)
            if (c.name.StartsWith("Flame")) points.Add(c);
        ApplyHaze();
        foreach (var p in points)
            for (int k = 0; k < 2; k++)
            {
                var r = Spawn(flameFrames[0], sortingOrder + k);
                var f = new Flame { r = r, t = Random.value * 4f, speed = Random.Range(9f, 13f), scale = k == 0 ? 1f : 0.65f };
                f.r.transform.SetParent(p, false);
                f.r.transform.localPosition = new Vector3(k == 0 ? 0f : Random.Range(-0.4f, 0.4f), 0f, 0f);
                f.basePos = f.r.transform.localPosition;
                f.r.color = new Color(1f, 1f, 1f, FxAlpha);
                flames.Add(f);
            }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var f in flames)
        {
            f.t += dt * f.speed;
            f.r.sprite = flameFrames[(int)f.t % flameFrames.Length];
            float s = f.scale * (0.9f + 0.15f * Mathf.PerlinNoise(f.t * 0.3f, f.scale * 7f));
            f.r.transform.localScale = new Vector3(Mathf.Sin(f.t * 0.7f) > 0 ? s : -s, s, 1f);
        }
        if (points.Count > 0)
        {
            smokeAcc += dt * smokeRate;
            while (smokeAcc >= 1f) { smokeAcc -= 1f; Emit(smokeSprite, true); }
            emberAcc += dt * emberRate;
            while (emberAcc >= 1f) { emberAcc -= 1f; Emit(emberSprite, false); }
        }
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            p.age += dt;
            float k = p.age / p.life;
            if (k >= 1f) { Destroy(p.r.gameObject); puffs.RemoveAt(i); continue; }
            p.r.transform.localPosition += p.v * dt;
            p.v.x += Mathf.Sin(p.age * 3f + i) * 0.15f * dt; // rüzgarda kıvrılsın
            p.r.transform.localScale = Vector3.one * (1f + p.grow * k);
            var c = p.r.color; c.a = (p.grow > 0 ? 0.55f * (1f - k) : (1f - k * k)) * FxAlpha; p.r.color = c;
        }
        if (glow != null)
            glow.intensity = glowIntensity * (1f - 0.6f * distanceFade) * (0.8f + 0.35f * Mathf.PerlinNoise(Time.time * 4f, 0.5f));
    }

    // Arka plandaki kale parçalarını (gece ve gündüz hali) pus rengine doğru soldurur: uzakta durduğu belli olsun.
    // Yalnızca rengi (RGB) değiştirir; gündüz katmanlarının saydamlığını DayNightCycle yönetmeye devam eder.
    void ApplyHaze()
    {
        if (distanceFade <= 0f) return;
        Transform bg = transform;
        while (bg.parent != null && bg.name != "Background") bg = bg.parent;
        foreach (var r in bg.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool castle = false;
            for (var t = r.transform; t != null && t != bg; t = t.parent) if (t.name.Contains("Castle")) { castle = true; break; }
            if (!castle || r.name == "FireFX" || !hazed.Add(r.GetInstanceID())) continue;
            var c = r.color;
            var h = Color.Lerp(c, new Color(hazeColor.r * c.r + hazeColor.r * 0.25f, hazeColor.g * c.g + hazeColor.g * 0.25f, hazeColor.b * c.b + hazeColor.b * 0.25f, c.a), distanceFade);
            h.a = c.a * (1f - 0.25f * distanceFade);
            r.color = h;
        }
    }

    void Emit(Sprite s, bool smoke)
    {
        var p = points[Random.Range(0, points.Count)];
        var r = Spawn(s, smoke ? sortingOrder - 1 : sortingOrder + 2);
        r.transform.SetParent(transform, false);
        // Kale 2.5D'de derinliğe gidip büyütülünce kıvılcımlar da aynı oranda yayılsın (2D'de ölçek 1, fark yok)
        r.transform.position = p.position + Vector3.Scale(new Vector3(Random.Range(-0.4f, 0.4f), flameHeight / pixelsPerUnit * 0.6f, 0f), transform.lossyScale);
        puffs.Add(new Puff
        {
            r = r,
            v = smoke ? new Vector3(Random.Range(-0.1f, 0.35f), Random.Range(0.7f, 1.1f), 0f)
                      : new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.2f, 2.4f), 0f),
            life = smoke ? Random.Range(3f, 4.5f) : Random.Range(0.8f, 1.5f),
            grow = smoke ? 1.8f : 0f
        });
    }

    SpriteRenderer Spawn(Sprite s, int order)
    {
        var go = new GameObject("FireFX");
        var r = go.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(r); // gece de parlak görünsün
        r.sprite = s;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return r;
    }

    Sprite MakeFlame(int w, int h, int seed)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32[] pal = { new Color32(255, 246, 170, 255), new Color32(255, 200, 50, 255), new Color32(244, 112, 32, 255), new Color32(186, 40, 30, 255) };
        var rnd = new System.Random(seed * 97 + 13);
        float cx = (w - 1) * 0.5f;
        for (int y = 0; y < h; y++)
        {
            float k = (float)y / (h - 1);                      // 0 alt, 1 üst
            float half = (w * 0.5f) * (1f - k * 0.85f) + (float)(rnd.NextDouble() - 0.5) * 1.2f;
            float shift = Mathf.Sin(k * 5f + seed * 1.7f) * k * 1.3f;
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Abs(x - cx - shift);
                if (d > half) { tex.SetPixel(x, y, clear); continue; }
                float edge = d / Mathf.Max(0.5f, half);
                int idx = Mathf.Clamp((int)(edge * 2.2f + k * 1.8f), 0, 3);
                tex.SetPixel(x, y, pal[idx]);
            }
        }
        // ucu kopan küçük alev parçası
        int tx = Mathf.Clamp((int)cx + (seed % 3) - 1, 0, w - 1);
        tex.SetPixel(tx, h - 1, pal[2]);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), pixelsPerUnit);
    }

    Sprite MakeBlob(int size, Color32 c)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool corner = size > 2 && (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                tex.SetPixel(x, y, corner ? new Color32(0, 0, 0, 0) : c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), pixelsPerUnit);
    }
}
