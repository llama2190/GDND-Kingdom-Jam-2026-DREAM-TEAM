using System.Collections;
using UnityEngine;

// Düğmeye oyuncu basınca kapı yana doğru açılır (kanat menteşeye doğru daralır),
// engel kalkar ve arkadaki tünel görünür.
public class Button : MonoBehaviour
{
    public GameObject gate;

    [Header("Yana açılma")]
    [Tooltip("Açılan kapı kanadı (boşsa gate altındaki DoorArt bulunur)")]
    public Transform doorArt;
    [Tooltip("Kapının arkasındaki tünel (boşsa gate altındaki Tunnel bulunur)")]
    public GameObject tunnel;
    [Tooltip("Açılma süresi (saniye)")]
    public float openDuration = 0.6f;
    [Tooltip("Açıkken kanadın kalan genişliği (0-1)")]
    public float openWidth = 0.12f;

    [Header("Basma animasyonu")]
    [Tooltip("Basılmış düğme görseli")]
    public Sprite pressedSprite;

    // Düğmeye basıldı mı (parlama efekti bakar)
    public bool Pressed => gateActivated;

    private bool gateActivated = false;
    private float openT = 0f;
    private Vector3 doorStartScale, doorStartLocalPos;
    private float hingeLocalX;

    void Start()
    {
        if (gate == null) return;
        if (doorArt == null) doorArt = gate.transform.Find("DoorArt");
        if (tunnel == null) { var t = gate.transform.Find("Tunnel"); if (t != null) tunnel = t.gameObject; }
        if (doorArt != null)
        {
            doorStartScale = doorArt.localScale;
            doorStartLocalPos = doorArt.localPosition;
            var sr = doorArt.GetComponent<SpriteRenderer>();
            float halfW = sr != null ? sr.bounds.extents.x / Mathf.Max(0.0001f, gate.transform.lossyScale.x) : 0f;
            hingeLocalX = doorStartLocalPos.x - halfW; // sol kenar = menteşe
            SplitDoor(sr, halfW);
        }
        if (tunnel != null) tunnel.SetActive(false);
    }

    // Kapı görseli tek parça (çerçeve + taban + kanat). Açılırken sadece kanat daralsın diye
    // çerçeveyi sabit bir kopyaya ayırır, tüneli de kapı boşluğuna tam oturtur.
    // Kapı görseli Door.png değilse (ya da ayrık görseller yoksa) eski davranış sürer.
    const float LeafLeft = 16f / 82f, LeafRight = 66f / 82f, LeafTop = 13f / 81f, LeafBottom = 74f / 81f;
    void SplitDoor(SpriteRenderer sr, float halfW)
    {
        if (sr == null || sr.sprite == null || sr.sprite.texture.name != "Door") return;
        var leaf = Resources.Load<Sprite>("DoorLeaf");
        var frame = Resources.Load<Sprite>("DoorFrame");
        if (leaf == null || frame == null) return;

        Bounds b = sr.bounds; // kapalı kapının dünya sınırları
        var frameGo = new GameObject("DoorFrame");
        frameGo.transform.SetParent(doorArt.parent, false);
        frameGo.transform.localPosition = doorArt.localPosition;
        frameGo.transform.localRotation = doorArt.localRotation;
        frameGo.transform.localScale = doorArt.localScale;
        var fsr = frameGo.AddComponent<SpriteRenderer>();
        fsr.sprite = frame;
        fsr.color = sr.color;
        fsr.sharedMaterial = sr.sharedMaterial;
        fsr.sortingLayerID = sr.sortingLayerID;
        fsr.sortingOrder = sr.sortingOrder; // kanatla pikselleri hiç çakışmaz; aynı sıra, önündeki kalas vb. ile yeni eşitlik yaratmaz
        sr.sprite = leaf;

        // Menteşe = kanadın sol kenarı (çerçevenin iç kenarı)
        hingeLocalX = doorStartLocalPos.x - halfW + 2f * halfW * LeafLeft;

        // Tünel kapı boşluğunu tam doldursun, tabana taşmasın
        var tsr = tunnel != null ? tunnel.GetComponent<SpriteRenderer>() : null;
        if (tsr != null && tsr.sprite != null)
        {
            float x0 = b.min.x + b.size.x * LeafLeft, x1 = b.min.x + b.size.x * LeafRight;
            float y1 = b.max.y - b.size.y * LeafTop, y0 = b.max.y - b.size.y * LeafBottom;
            Vector3 size = tsr.sprite.bounds.size;
            Vector3 ps = tunnel.transform.parent != null ? tunnel.transform.parent.lossyScale : Vector3.one;
            tunnel.transform.localScale = new Vector3((x1 - x0) / size.x / ps.x, (y1 - y0) / size.y / ps.y, 1f);
            // Görselin merkezi boşluğun merkezine gelsin (pivot merkezde olmasa da)
            tunnel.transform.position += new Vector3((x0 + x1) * 0.5f - tsr.bounds.center.x, (y0 + y1) * 0.5f - tsr.bounds.center.y, 0f);
            tsr.sortingOrder = sr.sortingOrder - 1;
        }
    }

    void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player")) return;
        Activate();
    }

    // Oyuncu basınca ya da geri gönderilen mermi çarpınca kapıyı açar
    public void Activate()
    {
        if (gateActivated) return;
        gateActivated = true;
        Sfx.Play("button_klik", 0.6f);
        if (gate != null) Sfx.Play("door_slide_open", 0.55f);
        StartCoroutine(PressAnim());
        if (gate != null)
            foreach (var c in gate.GetComponents<Collider2D>()) c.enabled = false;
        if (tunnel != null) tunnel.SetActive(true);
    }

    // Basınca kubbe çöker, düğme hafifçe esner, tabanından toz kalkar
    IEnumerator PressAnim()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;
        if (pressedSprite != null) sr.sprite = pressedSprite;
        Vector3 s0 = transform.localScale, p0 = transform.position;
        float bottom0 = sr.bounds.min.y;
        PixelArt.Burst(new Vector3(sr.bounds.center.x, bottom0 + 0.1f, 0f), sr, new Color32(170, 160, 150, 255), 6);
        const float dur = 0.2f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.Sin(t / dur * Mathf.PI);
            transform.localScale = new Vector3(s0.x * (1f + 0.12f * k), s0.y * (1f - 0.18f * k), s0.z);
            transform.position = p0;
            transform.position += new Vector3(0f, bottom0 - sr.bounds.min.y, 0f); // tabanı yerinde kalsın
            yield return null;
        }
        transform.localScale = s0;
        transform.position = p0;
    }

    void Update()
    {
        if (!gateActivated || doorArt == null || openT >= 1f) return;
        openT = Mathf.Min(1f, openT + Time.deltaTime / Mathf.Max(0.01f, openDuration));
        float k = Mathf.SmoothStep(0f, 1f, openT);
        float w = Mathf.Lerp(1f, openWidth, k);
        doorArt.localScale = new Vector3(doorStartScale.x * w, doorStartScale.y, doorStartScale.z);
        float x = hingeLocalX + (doorStartLocalPos.x - hingeLocalX) * w;
        doorArt.localPosition = new Vector3(x, doorStartLocalPos.y, doorStartLocalPos.z);
    }
}
