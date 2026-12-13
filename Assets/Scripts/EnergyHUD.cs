using UnityEngine;
using UnityEngine.UI;

// Ekranın üstünde iki güç barı: Kırmızı sol üstte, Mavi sağ üstte (MagnetEnergy).
// Oyuncuların olduğu her sahnede MagnetEnergy kendisi kurar; sahneye elle eklemek gerekmez.
//  - Bar parça parça (piksel hücreler) dolar/boşalır; Kırmızı soldan sağa, Mavi sağdan sola
//  - %25'in altında yanıp söner
//  - Bayılınca gri olur; arkadaşı canlandırdıkça gri hücreler dolar
//  - Ölünce koyu kırmızı yanıp söner ve diriltilmek için kalan süreyi gösterir
//  - Ekstra şarjlıyken (MagnetCharger) çerçeve sarı parlar ve altında şarjın kalan süresi şerit olarak görünür
public class EnergyHUD : MonoBehaviour
{
    const int Cells = 16;
    const float Px = 3f;            // bir sanat pikseli kaç UI birimi
    const float CellW = 5 * Px, CellH = 8 * Px, Gap = 1 * Px;
    const float Pad = 2 * Px;

    static EnergyHUD inst;
    static Sprite cellSprite, whiteSprite, iconRed, iconBlue;
    static readonly string[] IconRows = {
            "kkkk....kkkk",
            "kwwk....kwwk",
            "kwwk....kwwk",
            "kmmk....kmmk",
            "kmmk....kmmk",
            "kmmk....kmmk",
            "kmmhk..kmmdk",
            "kmmmhkkhmmdk",
            ".kmmmmmmmdk.",
            "..kmmmmmdk..",
            "...kkkkkk...",
            "............" };

    class Bar
    {
        public bool isP1;
        public RectTransform root;
        public Image frame, track, icon, chargeStrip;
        public Image[] cells;
        public float chargeMax = 1f;
        public Color color;
    }

    Bar red, blue;

    public static void Ensure()
    {
        if (inst != null) return;
        var go = new GameObject("EnergyHUD");
        inst = go.AddComponent<EnergyHUD>();
    }

    void Awake()
    {
        BuildSprites();
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.pixelPerfect = true;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        red = MakeBar(true, new Color32(235, 60, 50, 255));
        blue = MakeBar(false, new Color32(50, 150, 245, 255));
    }

    void OnDestroy()
    {
        if (inst == this) inst = null;
    }

    // ------------------------------------------------ kurulum
    Bar MakeBar(bool isP1, Color color)
    {
        var b = new Bar { isP1 = isP1, color = color, cells = new Image[Cells] };
        float side = isP1 ? 1f : -1f;
        float barW = Cells * CellW + (Cells - 1) * Gap;
        float iconSize = 12 * Px;

        b.root = new GameObject(isP1 ? "RedBar" : "BlueBar", typeof(RectTransform)).GetComponent<RectTransform>();
        b.root.SetParent(transform, false);
        b.root.anchorMin = b.root.anchorMax = b.root.pivot = new Vector2(isP1 ? 0f : 1f, 1f);
        b.root.anchoredPosition = new Vector2(30f * side, -26f);
        b.root.sizeDelta = new Vector2(iconSize + 4 * Px + barW + Pad * 2, iconSize);

        // simge: ekranın kenarında, bar onun yanından içeri doğru uzanır
        b.icon = Img(b.root, "Icon", isP1 ? iconRed : iconBlue, Color.white, new Vector2(0f, 0f), new Vector2(iconSize, iconSize), isP1);

        float barX = iconSize + 3 * Px;
        float barY = -(iconSize - (CellH + Pad * 2)) * 0.5f;
        b.frame = Img(b.root, "Frame", whiteSprite, new Color32(24, 20, 30, 255),
            new Vector2(barX, barY), new Vector2(barW + Pad * 2, CellH + Pad * 2), isP1);
        b.track = Img(b.root, "Track", whiteSprite, new Color32(52, 46, 62, 255),
            new Vector2(barX + Px, barY - Px), new Vector2(barW + Pad * 2 - 2 * Px, CellH + Pad * 2 - 2 * Px), isP1);
        for (int i = 0; i < Cells; i++)
            b.cells[i] = Img(b.root, "Cell" + i, cellSprite, color,
                new Vector2(barX + Pad + i * (CellW + Gap), barY - Pad), new Vector2(CellW, CellH), isP1);

        b.chargeStrip = Img(b.root, "ChargeStrip", whiteSprite, new Color32(255, 214, 40, 255),
            new Vector2(barX + Pad, barY - (CellH + Pad * 2) - Px), new Vector2(barW, 2 * Px), isP1);
        b.chargeStrip.enabled = false;
        return b;
    }

    // Sol üst köşeye göre yerleşim; Mavi için yatayda aynalanır
    Image Img(RectTransform parent, string n, Sprite s, Color c, Vector2 pos, Vector2 size, bool isP1)
    {
        var img = new GameObject(n, typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        float ax = isP1 ? 0f : 1f;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, 1f);
        rt.anchoredPosition = new Vector2(isP1 ? pos.x : -pos.x, pos.y);
        rt.sizeDelta = size;
        return img;
    }

    static void BuildSprites()
    {
        if (cellSprite != null) return;
        // hücre: üstte parlak şerit, altta gölge (renk Image.color ile verilir)
        cellSprite = Art(new[] {
            "hhhhh",
            "hmmmm",
            "mmmmm",
            "mmmmm",
            "mmmmm",
            "mmmmd",
            "ddddd",
            "ddddd" });
        iconRed = Art(IconRows, new Color32(235, 60, 50, 255));
        iconBlue = Art(IconRows, new Color32(50, 150, 245, 255));
        whiteSprite = Art(new[] { "m" });
    }

    // tint verilirse m/h/d pikselleri o renkle gölgelenir, w (uç) beyaz kalır
    static Sprite Art(string[] rows, Color? tint = null)
    {
        Color baseCol = tint ?? Color.white;
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = rows[h - 1 - y][x];
                Color c = ch == 'h' ? (tint.HasValue ? Color.Lerp(baseCol, Color.white, 0.45f) : Color.white)
                        : ch == 'm' ? baseCol * new Color(0.85f, 0.85f, 0.85f, 1f)
                        : ch == 'd' ? baseCol * new Color(0.55f, 0.55f, 0.55f, 1f)
                        : ch == 'k' ? new Color(0.09f, 0.08f, 0.12f)
                        : ch == 'w' ? new Color(0.93f, 0.93f, 0.96f)
                        : Color.clear;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    // ------------------------------------------------ her kare
    void LateUpdate()
    {
        UpdateBar(red);
        UpdateBar(blue);
    }

    void UpdateBar(Bar b)
    {
        var e = MagnetEnergy.Of(b.isP1);
        b.root.gameObject.SetActive(e != null);
        if (e == null) return;

        float n = Mathf.Clamp01(e.Dead ? e.BleedNormalized : e.Normalized);
        // kaybedilen kapasite (ör. boss fırlatınca): sondaki hücreler "kırık" görünür, bar o kadar kısalır
        int usable = e.Dead ? Cells : Mathf.Clamp(Mathf.RoundToInt((1f - e.CapacityLost) * Cells), 1, Cells);
        int filled = Mathf.CeilToInt(n * usable - 0.001f);
        float t = Time.unscaledTime;
        bool low = !e.Down && n < 0.25f;
        bool blinkOff = low && Mathf.Repeat(t, 0.3f) < 0.15f;

        Color on = e.Dead ? (Mathf.Repeat(t, 0.5f) < 0.25f ? new Color32(150, 20, 30, 255) : new Color32(95, 12, 20, 255))
                 : e.Fainted ? new Color(0.62f, 0.62f, 0.66f) : b.color;
        if (low && !blinkOff) on = Color.Lerp(b.color, Color.white, 0.35f);
        Color off = new Color32(34, 30, 42, 255);

        for (int i = 0; i < Cells; i++)
            b.cells[i].color = i >= usable ? new Color32(70, 22, 26, 255) : i < filled && !(blinkOff && i == filled - 1) ? on : off;

        // simge: bayılınca gri ve sallanır
        b.icon.color = e.Dead ? new Color(0.35f, 0.3f, 0.35f) : e.Fainted ? new Color(0.6f, 0.6f, 0.65f) : Color.white;
        b.icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, e.Down ? Mathf.Round(Mathf.Sin(t * 6f) * 2f) * 6f : 0f);

        // ekstra şarj: sarı çerçeve + kalan süre şeridi
        var ch = MagnetCharge.Of(b.isP1);
        bool charged = ch != null && ch.Charged;
        if (charged)
        {
            if (ch.Remaining > b.chargeMax || b.chargeMax <= 0f) b.chargeMax = ch.Remaining;
            float k = Mathf.Clamp01(ch.Remaining / b.chargeMax);
            float barW = Cells * CellW + (Cells - 1) * Gap;
            float w = Mathf.Max(Px, Mathf.Round(barW * k / Px) * Px);
            b.chargeStrip.enabled = true;
            b.chargeStrip.rectTransform.sizeDelta = new Vector2(w, 2 * Px);
            b.frame.color = Mathf.Repeat(t, 0.5f) < 0.25f ? new Color32(255, 214, 40, 255) : new Color32(200, 140, 20, 255);
        }
        else
        {
            b.chargeMax = 0f;
            b.chargeStrip.enabled = false;
            b.frame.color = new Color32(24, 20, 30, 255);
        }
    }
}
