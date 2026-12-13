using UnityEngine;
using UnityEngine.Rendering.Universal;

// Meşale: alev kareleri arasında geçer, ışığın şiddeti ve yarıçapı titrer.
public class TorchFlicker : MonoBehaviour
{
    // Gece-gündüz döngüsü bunu ayarlar (gündüz meşaleler kısılır)
    public static float GlobalScale = 1f;

    public Sprite[] frames;
    public float frameTime = 0.14f;
    public Light2D torchLight;
    [Tooltip("Işık şiddetinin ne kadar oynayacağı")]
    public float intensityJitter = 0.25f;
    [Tooltip("Işık yarıçapının ne kadar oynayacağı")]
    public float radiusJitter = 0.3f;
    [Tooltip("Alevin arkasındaki sıcak hale (ışıkla birlikte titrer)")]
    public SpriteRenderer halo;

    SpriteRenderer sr;
    float baseIntensity, baseRadius, seed, nextFrame;
    float baseHaloAlpha = 1f;
    Vector3 baseHaloScale = Vector3.one;
    int frame;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (torchLight == null) torchLight = GetComponentInChildren<Light2D>();
        if (torchLight != null) baseIntensity = torchLight.intensity;
        if (halo != null) { baseHaloAlpha = halo.color.a; baseHaloScale = halo.transform.localScale; }
        seed = Random.Range(0f, 100f);
    }

    void Start()
    {
        // Yarıçap Start'ta okunur: 2.5D'de meşale derinliğe itildiyse StageDepth onu Awake'te büyütmüş olur
        if (torchLight != null) baseRadius = torchLight.pointLightOuterRadius;
    }

    void Update()
    {
        if (sr != null && frames != null && frames.Length > 0 && Time.time >= nextFrame)
        {
            frame = (frame + 1 + Random.Range(0, 2)) % frames.Length;
            sr.sprite = frames[frame];
            nextFrame = Time.time + frameTime * Random.Range(0.7f, 1.3f);
        }
        if (torchLight != null)
        {
            float n = Mathf.PerlinNoise(seed, Time.time * 6f) - 0.5f;
            torchLight.intensity = baseIntensity * GlobalScale * (1f + n * 2f * intensityJitter);
            torchLight.pointLightOuterRadius = baseRadius * (1f + n * radiusJitter);
        }
        if (halo != null)
        {
            float h = Mathf.PerlinNoise(seed, Time.time * 6f) - 0.5f;
            var c = halo.color; c.a = baseHaloAlpha * (1f + h * 2f * intensityJitter); halo.color = c;
            halo.transform.localScale = baseHaloScale * (1f + h * radiusJitter * 0.5f);
        }
    }
}
