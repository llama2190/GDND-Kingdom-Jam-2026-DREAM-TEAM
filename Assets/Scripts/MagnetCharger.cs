using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// Mıknatıs şarj cihazı.
// Oyuncu cihazın üstünde dururken kendi mıknatıs tuşunu (Kırmızı: Space, Mavi: Sağ Shift) basılı tutarsa
// chargeTime saniyede ekstra şarj yüklenir (MagnetCharge). İkisi de şarjlıyken süper çekim açılır.
// Sprite atanmazsa yer tutucu piksel çizim kullanılır. Pivot alt orta: objeyi zemine oturt.
public class MagnetCharger : MonoBehaviour
{
    public enum Who { Both, Red, Blue }
    [Tooltip("Both: eski birleşik cihaz (iki bobin). Red / Blue: yalnızca o oyuncuyu şarj eden tek bobinli cihaz")]
    public Who forPlayer = Who.Both;

    [Tooltip("Tuşu kaç saniye basılı tutunca şarj dolar")]
    public float chargeTime = 0.8f;
    [Tooltip("Şarj kaç saniye sürer")]
    public float chargeDuration = 12f;
    [Tooltip("Oyuncunun durması gereken alan (dünya birimi, objenin altına göre)")]
    public Vector2 zoneSize = new Vector2(2.6f, 2.6f);
    public Vector2 zoneOffset = new Vector2(0f, 1.3f);
    [Tooltip("Dolum çubuklarının yerden yüksekliği (oyuncu kafasının üstü)")]
    public float barHeight = 2.7f;

    float CoilX => forPlayer == Who.Both ? 7f / 16f : 0f; // yer tutucu çizimde bobinlerin merkezden uzaklığı (yerel birim)
    bool Serves(bool isP1) => forPlayer == Who.Both || (forPlayer == Who.Red) == isP1;

    SpriteRenderer sr;
    Light2D glow;
    readonly float[] progress = new float[2];
    readonly SpriteRenderer[] bars = new SpriteRenderer[2];
    readonly Player[] players = new Player[2];

    void Start()
    {
        if (ChargeStock.ReplaceStations) { gameObject.SetActive(false); return; } // yerini kutulardan çıkan piller aldı
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        if (sr.sprite == null) sr.sprite = forPlayer == Who.Both ? PixelArt.Charger() : PixelArt.ChargerSingle(forPlayer == Who.Red);

        for (int i = 0; i < 2; i++)
        {
            var g = new GameObject(i == 0 ? "RedBar" : "BlueBar");
            g.transform.SetParent(transform, false);
            var r = g.AddComponent<SpriteRenderer>();
            UnlitFX.Apply(r);
            r.sprite = PixelArt.Px();
            r.sortingLayerID = sr.sortingLayerID;
            r.sortingOrder = 1000; // oyuncuların da önünde
            r.enabled = false;
            bars[i] = r;
        }

        var lg = new GameObject("Glow");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        glow = lg.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = forPlayer == Who.Both ? new Color(1f, 0.9f, 0.5f) : Color.Lerp(MagnetCharge.ColorOf(forPlayer == Who.Red), Color.white, 0.35f);
        glow.pointLightOuterRadius = 3f;
        glow.pointLightInnerRadius = 0.3f;
        glow.intensity = 0.5f;
    }

    Rect Zone()
    {
        Vector2 c = (Vector2)transform.position + zoneOffset;
        return new Rect(c - zoneSize * 0.5f, zoneSize);
    }

    void Update()
    {
        var kb = Keyboard.current;
        var zone = Zone();
        float glowTarget = 0.5f + Mathf.Sin(Time.time * 3f) * 0.1f;

        for (int i = 0; i < 2; i++)
        {
            bool isP1 = i == 0;
            if (!Serves(isP1)) continue;
            if (players[i] == null) players[i] = Player.FindInScene(isP1);
            var p = players[i];
            bool inside = false;
            if (p != null)
            {
                var col = p.GetComponent<Collider2D>();
                if (col != null)
                {
                    var b = col.bounds;
                    inside = zone.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y));
                }
            }

            var energy = MagnetEnergy.Of(isP1);
            Key key = energy != null ? energy.PowerKey : (isP1 ? Key.Space : Key.RightShift);
            bool holding = ((kb != null && kb[key].isPressed) || PadInput.Power(isP1)) && MagnetEnergy.CanUse(isP1);

            if (inside && holding)
            {
                progress[i] += Time.deltaTime / Mathf.Max(0.05f, chargeTime);
                glowTarget = 1.5f + Mathf.Sin(Time.time * 30f) * 0.4f;

                // bobinden oyuncuya akan kıvılcımlar
                if (Random.value < 0.6f)
                {
                    Vector3 coil = transform.TransformPoint(new Vector3(isP1 ? -CoilX : CoilX, 15f / 16f, 0f));
                    PixelArt.Sparks(coil, sr, MagnetCharge.ColorOf(isP1), 1, 2.5f, -0.4f, 0.25f);
                }

                if (progress[i] >= 1f)
                {
                    progress[i] = 0f;
                    MagnetCharge.For(p).Grant(chargeDuration);
                    Shake(0.15f, 0.12f);
                }
            }
            else progress[i] = Mathf.MoveTowards(progress[i], 0f, Time.deltaTime * 2f);

            DrawBar(i, isP1);
        }

        if (glow != null) glow.intensity = Mathf.MoveTowards(glow.intensity, glowTarget, Time.deltaTime * 6f);
    }

    // Bobinlerin üstünde yükleme çubuğu; şarjlıyken dolu çubuk yavaşça yanıp söner
    void DrawBar(int i, bool isP1)
    {
        var bar = bars[i];
        bool charged = MagnetCharge.IsCharged(isP1);
        float fill = charged ? 1f : progress[i];
        bar.enabled = fill > 0.01f && !(charged && Mathf.Repeat(Time.time, 0.8f) < 0.25f);
        if (!bar.enabled) return;

        const int maxPx = 12;
        int px = Mathf.Clamp(Mathf.CeilToInt(fill * maxPx), 1, maxPx);
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Max(Mathf.Abs(s.x), 0.0001f), sy = Mathf.Max(Mathf.Abs(s.y), 0.0001f);
        // dünya konumu: bobinin ortasından başlayarak sağa dolar, 2 piksel kalın
        // çubuklar oyuncuların kafasının üstünde dursun (cihaz ne kadar ölçeklenirse ölçeklensin)
        Vector3 coilTop = transform.TransformPoint(new Vector3(isP1 ? -CoilX : CoilX, 0f, 0f));
        Vector3 start = new Vector3(coilTop.x - maxPx / 32f, transform.position.y + barHeight, 0f);
        bar.transform.position = PixelArt.Snap(start);
        bar.transform.localScale = new Vector3(px / sx, 2f / sy, 1f);
        Color c = MagnetCharge.ColorOf(isP1);
        if (charged) c = Color.Lerp(c, Color.white, 0.25f);
        bar.color = c;
    }

    void Shake(float d, float a)
    {
        var f = Camera.main ? Camera.main.GetComponent<CameraFollow2P>() : null;
        if (f) f.Shake(d, a);
    }

    void OnDrawGizmos()
    {
        var z = Zone();
        Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(z.center, z.size);
    }
}
