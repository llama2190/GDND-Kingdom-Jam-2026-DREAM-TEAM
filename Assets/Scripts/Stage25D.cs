using UnityEngine;

// 2.5D sahne kamerası (karton tiyatro).
// Oyun başlayınca kamerayı perspektife çevirir. z=0 oyun düzlemi ortografik kameradakiyle
// aynı karede görünür: kamera, baseSize kadar yarı yüksekliği gösterecek uzaklığa yerleşir.
//  - CameraFollow2P zoom'u kamerayı geri çekerek yapar (orthographicSize yerine).
//  - StageDepth katmanları gerçek derinliğe taşır; parallax'ı perspektif kendisi üretir.
// Bileşen kapalıysa (oyun başlamadan önce) hiçbir şey değişmez, oyun eski 2D haliyle çalışır.
// Fizik ve oyuncular z=0'da kalır; Physics2D z'yi zaten görmez.
[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(Camera))]
public class Stage25D : MonoBehaviour
{
    [Tooltip("Dikey görüş açısı. Küçük değer = daha az derinlik hissi, büyük değer = daha güçlü.")]
    [Range(15f, 70f)] public float fieldOfView = 35f;
    public float farClip = 3000f;

    // Kamera bu uzaklıktayken z=0 düzlemi tam baseSize yarı yüksekliğinde görünür
    public float ReferenceDistance { get; private set; }
    // Kameranın oyun başındaki yeri (z dahil); katmanlar 2D'deki yerlerini buna göre korur
    public Vector3 StartPosition { get; private set; }
    // Kameranın z=0 oyun düzlemine şu anki uzaklığı
    public float CameraDistance => -transform.position.z;

    static Stage25D active;
    bool ready;

    // Sahnedeki açık Stage25D'yi verir; yoksa ya da kapalıysa null (2D mod)
    public static Stage25D Find()
    {
        if (active != null && active.ready) return active;
        var s = FindFirstObjectByType<Stage25D>();
        if (s != null && s.enabled && s.gameObject.activeInHierarchy)
        {
            s.Init();
            return s;
        }
        return null;
    }

    void Awake()
    {
        // Awake kapalı bileşende de çalışır; kapalıysa 2D kalsın
        if (enabled) Init();
    }

    void Init()
    {
        if (ready) return;
        var cam = GetComponent<Camera>();
        var follow = GetComponent<CameraFollow2P>();
        float halfHeight = follow != null && follow.baseSize > 0f ? follow.baseSize : cam.orthographicSize;

        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;
        if (cam.farClipPlane < farClip) cam.farClipPlane = farClip;

        ReferenceDistance = halfHeight / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        var p = transform.position;
        p.z = -ReferenceDistance;
        transform.position = p;
        StartPosition = p;

        active = this;
        ready = true;
    }

    void OnDestroy()
    {
        if (active == this) active = null;
    }

    // depth kadar arkadaki bir şeyin, kamera başlangıç uzaklığındayken 2D'deki boyutunda görünmesi için gereken büyütme
    public float ScaleAt(float depth) => (ReferenceDistance + depth) / ReferenceDistance;

    // Aynısı, kameranın şu anki uzaklığına göre (ekrana kilitli katmanlar için)
    public float ScaleAtNow(float depth) => (CameraDistance + depth) / ReferenceDistance;
}
