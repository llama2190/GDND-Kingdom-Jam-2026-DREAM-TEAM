using UnityEngine;
using UnityEngine.InputSystem;

// Oyuncu mıknatıs tuşuna basılı tuttuğu sürece etrafında
// bir halka gösterir: çeken oyuncuda içe çöker, iten oyuncuda dışa yayılır.
// Halka piksel çizimdir: her yarıçap için 2 piksel kalınlıkta ayrı kare (ölçeklenmez, bulanıklaşmaz),
// saydamlık basamaklıdır. Şarjlıyken (MagnetCharger) halka daha hızlı atar ve beyaza kayar.
public class PlayerMagnetFX : MonoBehaviour
{
    [Tooltip("MagneticObject'teki bu oyuncunun güç tuşuyla aynı olmalı")]
    public Key powerKey = Key.Space;
    public Color color = new Color(0.4f, 0.85f, 1f, 0.9f);
    [Tooltip("Halkanın en büyük yarıçapı (birim)")]
    public float radius = 1.2f;
    [Tooltip("Saniyedeki atım sayısı")]
    public float pulseSpeed = 2f;
    [Tooltip("Açık: halka içe çöker (çekme). Kapalı: dışa yayılır (itme).")]
    public bool inward = false;

    SpriteRenderer ring;
    float t;
    Player pl;
    Sprite[] frames;
    const float PPU = 16f;

    void Awake()
    {
        var go = new GameObject("MagnetRing");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(ring);
        frames = CreateRingFrames(radius);
        ring.sprite = frames[frames.Length - 1];
        var parentSr = GetComponent<SpriteRenderer>();
        if (parentSr != null)
        {
            ring.sortingLayerID = parentSr.sortingLayerID;
            ring.sortingOrder = parentSr.sortingOrder - 1;
        }
        ring.enabled = false;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (pl == null) pl = GetComponent<Player>();
        bool on = ((kb != null && kb[powerKey].isPressed) || PadInput.Power(powerKey)) && (pl == null || MagnetEnergy.CanGlow(pl.isPlayerOne)); // bayıldıysa halka çıkmaz; canlandırırken görünür
        ring.enabled = on;
        if (!on) { t = 0f; return; }

        bool charged = pl != null && MagnetCharge.IsCharged(pl.isPlayerOne);
        t = (t + Time.deltaTime * pulseSpeed * (charged ? 1.8f : 1f)) % 1f;
        float k = inward ? 1f - t : t;
        ring.sprite = frames[Mathf.Clamp(Mathf.RoundToInt(k * (frames.Length - 1)), 0, frames.Length - 1)];
        // ebeveyn ölçeğini iptal et: halka pikselleri dünyada 1/16 birim kalsın
        Vector3 ps = transform.lossyScale;
        ring.transform.localScale = new Vector3(
            1f / Mathf.Max(Mathf.Abs(ps.x), 0.0001f),
            1f / Mathf.Max(Mathf.Abs(ps.y), 0.0001f), 1f);
        ring.transform.position = PixelArt.Snap(transform.position, ring.transform.position.z);
        Color c = charged ? Color.Lerp(color, Color.white, 0.35f) : color;
        c.a = PixelArt.StepAlpha(color.a * (inward ? Mathf.Sin(t * Mathf.PI) : 1f - t));
        ring.color = c;
    }

    // Yarıçapı yarıdan tama kadar her piksel adımı için bir halka karesi
    static Sprite[] CreateRingFrames(float radiusWorld)
    {
        int rMax = Mathf.Max(4, Mathf.RoundToInt(radiusWorld * PPU));
        int rMin = Mathf.Max(2, rMax / 2);
        var list = new Sprite[rMax - rMin + 1];
        for (int r = rMin; r <= rMax; r++)
        {
            int n = r * 2 + 1;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
                tex.SetPixel(x, y, d <= r + 0.5f && d > r - 1.5f ? Color.white : Color.clear);
            }
            tex.Apply();
            list[r - rMin] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), PPU);
        }
        return list;
    }
}
