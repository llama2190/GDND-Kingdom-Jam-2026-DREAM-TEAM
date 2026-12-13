using System.Collections.Generic;
using UnityEngine;

// Oyuncunun mıknatıs "ekstra şarj"ı. MagnetCharger bunu oyuncuya kendisi ekler (prefab'a eklemek gerekmez).
//  - Şarjlı oyuncunun mıknatıs gücü 1.5 kat olur
//  - İKİSİ birden şarjlıysa süper mod: güç 3 kat, Kırmızı demir golemi kendine çekebilir,
//    Mavi tutulan golemi fırlatabilir (bkz. IronGolem)
//  - Şarj süresi dolunca ya da golem fırlatılınca biter; bayılan oyuncunun şarjı söner
//  - Şarjlıyken oyuncunun etrafında piksel kıvılcımlar uçuşur; ikisi şarjlıysa aralarında şimşek bağı çakar
[RequireComponent(typeof(Player))]
public class MagnetCharge : MonoBehaviour
{
    public float sparkRate = 18f;

    static readonly Dictionary<bool, MagnetCharge> byPlayer = new Dictionary<bool, MagnetCharge>();

    Player player;
    SpriteRenderer sr;
    float remaining, sparkAcc, arcTimer;
    SpriteRenderer[] arc;
    const int ArcPixels = 18;

    public bool Charged => remaining > 0f;
    public float Remaining => remaining;

    public static MagnetCharge For(Player p)
    {
        if (p == null) return null;
        var c = p.GetComponent<MagnetCharge>();
        return c != null ? c : p.gameObject.AddComponent<MagnetCharge>();
    }

    public static MagnetCharge Of(bool isPlayerOne)
    {
        byPlayer.TryGetValue(isPlayerOne, out var c);
        return c;
    }

    public static bool IsCharged(bool isPlayerOne)
    {
        var c = Of(isPlayerOne);
        return c != null && c.Charged;
    }

    public static bool BothCharged => IsCharged(true) && IsCharged(false);

    // Mıknatıs kuvveti çarpanı: tek şarj 1.5x, ikisi şarjlı 3x
    public static float ForceMultiplier(bool isPlayerOne)
    {
        if (BothCharged) return 3f;
        return IsCharged(isPlayerOne) ? 1.5f : 1f;
    }

    public static void ConsumeAll()
    {
        foreach (var c in byPlayer.Values) if (c != null) c.remaining = 0f;
    }

    public static Color32 ColorOf(bool isPlayerOne) =>
        isPlayerOne ? new Color32(255, 90, 80, 255) : new Color32(90, 175, 255, 255);

    public void Grant(float seconds)
    {
        remaining = Mathf.Max(remaining, seconds);
        if (sr != null)
        {
            PixelArt.Sparks(sr.bounds.center, sr, ColorOf(player.isPlayerOne), 14, 5f);
            PixelArt.Sparks(sr.bounds.center, sr, new Color32(255, 250, 200, 255), 8, 4f);
        }
    }

    void Awake()
    {
        player = GetComponent<Player>();
        sr = GetComponent<SpriteRenderer>();
        byPlayer[player.isPlayerOne] = this;
    }

    void OnDestroy()
    {
        if (byPlayer.TryGetValue(player.isPlayerOne, out var c) && c == this) byPlayer.Remove(player.isPlayerOne);
        if (arc != null) foreach (var a in arc) if (a != null) Destroy(a.gameObject);
    }

    void Update()
    {
        var energy = MagnetEnergy.Of(player.isPlayerOne);
        if (Charged && energy != null && energy.Down) remaining = 0f;

        if (Charged)
        {
            remaining -= Time.deltaTime;
            if (remaining <= 0f && sr != null)
                PixelArt.Burst(sr.bounds.center, sr, new Color32(150, 150, 160, 255), 6); // söndü

            // son 2 saniyede kıvılcımlar seyrekleşip yanıp söner
            bool blinkOff = remaining < 2f && Mathf.Repeat(remaining, 0.3f) < 0.15f;
            if (!blinkOff && sr != null)
            {
                sparkAcc += Time.deltaTime * sparkRate * (BothCharged ? 1.6f : 1f);
                while (sparkAcc >= 1f)
                {
                    sparkAcc -= 1f;
                    var b = sr.bounds;
                    var p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
                    var col = Random.value < 0.3f ? new Color32(255, 250, 200, 255) : ColorOf(player.isPlayerOne);
                    PixelArt.Sparks(p, sr, col, 1, 1.5f, 0.8f, 0.3f);
                }
            }
        }

        // Şimşek bağı: yalnızca Kırmızı'nın bileşeni çizer
        bool showArc = player.isPlayerOne && BothCharged;
        if (showArc) DrawArc();
        else if (arc != null) foreach (var a in arc) a.enabled = false;
    }

    void DrawArc()
    {
        var other = Of(false);
        if (other == null || sr == null || other.sr == null) return;
        if (arc == null)
        {
            arc = new SpriteRenderer[ArcPixels];
            for (int i = 0; i < ArcPixels; i++)
            {
                var g = new GameObject("ChargeArc");
                var r = g.AddComponent<SpriteRenderer>();
                UnlitFX.Apply(r);
                r.sprite = PixelArt.Pixel();
                r.sortingLayerID = sr.sortingLayerID;
                r.sortingOrder = sr.sortingOrder + 4;
                arc[i] = r;
            }
        }

        // her 0.07 sn'de bir yeni zikzak, arada sabit (piksel oyunlarındaki "kare kare" şimşek hissi)
        arcTimer -= Time.deltaTime;
        if (arcTimer > 0f) return;
        arcTimer = 0.07f;

        Vector2 a0 = sr.bounds.center, a1 = other.sr.bounds.center;
        Vector2 perp = Vector2.Perpendicular((a1 - a0).normalized);
        float dist = Vector2.Distance(a0, a1);
        float jitter = 0f;
        for (int i = 0; i < ArcPixels; i++)
        {
            float t = (i + 0.5f) / ArcPixels;
            jitter = Mathf.Clamp(jitter + Random.Range(-0.18f, 0.18f), -0.35f, 0.35f) * Mathf.Sin(t * Mathf.PI);
            Vector2 p = Vector2.Lerp(a0, a1, t) + perp * jitter;
            var r = arc[i];
            r.enabled = Random.value > 0.15f; // kesik kesik
            r.transform.position = PixelArt.Snap(p);
            // uzun bağ daha soluk: oyuncular birbirinden uzaklaştıkça şimşek saydamlaşır
            float a = PixelArt.StepAlpha(Mathf.Lerp(0.85f, 0.3f, Mathf.Clamp01(dist / 16f)));
            r.color = new Color(1f, 0.97f, 0.7f, a);
        }
    }
}
