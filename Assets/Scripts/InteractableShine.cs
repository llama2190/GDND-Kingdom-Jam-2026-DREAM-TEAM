using UnityEngine;
using UnityEngine.SceneManagement;

// Etkileşime girilebilen objeleri oyuncuya belli eder: objenin şeklinin içinden
// periyodik olarak metalik bir ışık şeridi geçer.
// Sahne yüklenince mıknatıslara (MagneticObject) ve düğmelere (Button) kendiliğinden eklenir;
// sahnede elle bir şey yapmak gerekmez. Basılmış düğmede parlama durur.
[DisallowMultipleComponent]
public class InteractableShine : MonoBehaviour
{
    [Tooltip("İki parlama arası süre (saniye)")]
    public float interval = 2.4f;
    [Tooltip("Şeridin objenin üstünden geçme süresi")]
    public float sweepTime = 0.55f;
    [Range(0f, 1f)] public float strength = 0.6f;
    public Color tint = new Color(0.85f, 0.95f, 1f);
    [Tooltip("Kapalıyken parlamaz (ör. bossun topuzu yalnızca yere saplıyken çekilebilir)")]
    public bool on = true;

    SpriteRenderer target, band;
    SpriteMask mask;
    Button button;
    float t;
    static Sprite bandSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => AttachAll();
        AttachAll();
    }

    static void AttachAll()
    {
        foreach (var mo in Object.FindObjectsByType<MagneticObject>(FindObjectsSortMode.None)) Attach(mo.gameObject);
        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None)) Attach(b.gameObject);
        foreach (var k in Object.FindObjectsByType<KanziNPC>(FindObjectsSortMode.None)) Attach(k.gameObject);
    }

    // Mıknatısla itilebilen ya da çekilebilen her şeye eklenir (mermiler, lav topları, saplı topuz dahil)
    public static InteractableShine Attach(GameObject go)
    {
        if (go.GetComponent<SpriteRenderer>() == null) return null;
        var s = go.GetComponent<InteractableShine>();
        return s != null ? s : go.AddComponent<InteractableShine>();
    }

    void Start()
    {
        target = GetComponent<SpriteRenderer>();
        button = GetComponent<Button>();
        t = Random.Range(0f, interval); // hepsi aynı anda parlamasın

        var mgo = new GameObject("ShineMask");
        mgo.transform.SetParent(transform, false);
        mask = mgo.AddComponent<SpriteMask>();
        mask.sprite = target.sprite;
        mask.isCustomRangeActive = true;
        mask.frontSortingLayerID = target.sortingLayerID;
        mask.backSortingLayerID = target.sortingLayerID;
        mask.frontSortingOrder = target.sortingOrder + 1;
        mask.backSortingOrder = target.sortingOrder;

        var bgo = new GameObject("ShineBand");
        bgo.transform.SetParent(transform, false);
        band = bgo.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(band);
        band.sprite = BandSprite();
        band.sortingLayerID = target.sortingLayerID;
        band.sortingOrder = target.sortingOrder + 1;
        band.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        band.enabled = false;
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (mask.sprite != target.sprite) mask.sprite = target.sprite;
        mask.transform.localPosition = Vector3.zero;
        mask.transform.localRotation = Quaternion.identity;
        mask.transform.localScale = Vector3.one;

        if (!on || (button != null && button.Pressed)) { band.enabled = false; return; }

        t += Time.deltaTime;
        if (t >= interval) t -= interval;
        if (t > sweepTime || !target.enabled) { band.enabled = false; return; }

        Bounds b = target.bounds;
        float k = t / sweepTime;
        float x = Mathf.Lerp(b.min.x - b.size.y * 0.5f, b.max.x + b.size.y * 0.5f, k);
        band.enabled = true;
        band.transform.position = new Vector3(x, b.center.y, transform.position.z);
        band.transform.rotation = Quaternion.Euler(0f, 0f, -25f);
        // şeridin dünya boyutu: obje yüksekliğinin ~1.6 katı, ince
        float h = b.size.y * 1.6f + 0.5f, w = Mathf.Max(0.18f, Mathf.Min(b.size.x, b.size.y) * 0.22f);
        Vector3 ps = transform.lossyScale;
        Vector2 sz = band.sprite.bounds.size;
        band.transform.localScale = new Vector3(w / sz.x / Mathf.Max(0.0001f, Mathf.Abs(ps.x)), h / sz.y / Mathf.Max(0.0001f, Mathf.Abs(ps.y)), 1f);
        var c = tint; c.a = strength * Mathf.Sin(k * Mathf.PI); band.color = c;
    }

    static Sprite BandSprite()
    {
        if (bandSprite != null) return bandSprite;
        const int w = 8, h = 4;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float[] a = { 0.15f, 0.45f, 0.85f, 1f, 1f, 0.85f, 0.45f, 0.15f };
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a[x]));
        tex.Apply();
        bandSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        return bandSprite;
    }
}
