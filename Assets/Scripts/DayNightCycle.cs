using UnityEngine;
using UnityEngine.Rendering.Universal;

// Gece-gündüz döngüsü:
//  - Genel ışık gece mavimsi/loş, gündüz beyaz/parlak, şafak ve gün batımında turuncu
//  - Gündüz katmanları (gökyüzü, dağlar) gündüz belirir, gece kaybolur
//  - Güneş ve ay gökyüzünde yay çizer: şafakta güneş soldan doğar, ay sağdan dağların arkasına batar
//  - Şafak ve gün batımında ufukta, güneşin olduğu tarafta turuncu-pembe bir parıltı yayılır
//  - Meşaleler ve karakter ışıkları gündüz kısılır
//  - Gün doğumu kendi paletini kullanır: hafif pembe-mor gökyüzü, mercan ışık, ufukta turuncu (Vice City tonları);
//    gün batımı eskisi gibi turuncu kalır
// Time Of Day: 0 = gece yarısı, 0.25 = şafak, 0.5 = öğlen, 0.75 = gün batımı
public class DayNightCycle : MonoBehaviour
{
    [Tooltip("Bir tam gün (gece -> gündüz -> gece) kaç saniye sürsün")]
    public float dayLengthSeconds = 180f;
    [Range(0f, 1f)]
    [Tooltip("0 = gece yarısı, 0.5 = öğlen")]
    public float timeOfDay = 0f;
    public bool running = true;
    [Tooltip("Döngüyü yavaşlatır: bir gün = dayLengthSeconds x bu çarpan")]
    public float slowdown = 3.5f;

    [Header("Işık")]
    public Light2D globalLight;
    public Color nightColor = new Color(0.5f, 0.55f, 0.9f);
    public float nightIntensity = 0.35f;
    public Color dayColor = Color.white;
    public float dayIntensity = 1f;
    public Color sunsetColor = new Color(1f, 0.6f, 0.4f);
    [Range(0f, 1f)] public float sunsetStrength = 0.5f;

    [Header("Gün doğumu (pembe-mor tonlar)")]
    [Tooltip("Gün doğumunda sahne ışığının kaydığı renk (mercan pembe)")]
    public Color sunriseLightColor = new Color(1f, 0.62f, 0.74f);
    [Tooltip("Gün doğumunda gökyüzünün tonu (pembe-mor)")]
    public Color sunriseSkyColor = new Color(0.95f, 0.55f, 0.9f);
    [Tooltip("Ufuk parıltısının rengi (sıcak pembe)")]
    public Color sunriseGlowColor = new Color(1f, 0.45f, 0.68f);
    [Tooltip("Ufuk ışığının rengi (turuncu)")]
    public Color sunriseHorizonColor = new Color(1f, 0.58f, 0.3f);
    [Range(0f, 1f)]
    [Tooltip("Gün doğumu tonlarının şiddeti (hafif tutmak için düşük)")]
    public float sunriseStrength = 0.55f;

    [Header("Gökyüzü")]
    [Tooltip("Gündüz görünen katmanlar (gündüz gökyüzü, gündüz dağları)")]
    public SpriteRenderer[] dayLayers;
    public Transform sun;
    public Transform moon;
    [Tooltip("Güneş/ayın yayının yatay ve dikey yarıçapı")]
    public Vector2 arcRadius = new Vector2(13f, 12f);
    [Tooltip("Yayın merkezinin yüksekliği (ufkun biraz altı)")]
    public float horizonY = -4f;
    [Tooltip("Şafak ve gün batımı parıltısı")]
    public SpriteRenderer horizonGlow;
    [Range(0f, 1f)] public float glowStrength = 1f;
    public float glowY = 1.5f;
    [Tooltip("Parıltı güneşi en fazla bu kadar yana takip eder")]
    public float glowFollowLimit = 10f;

    [Header("Gökyüzü ışıkları (sadece Sky katmanını aydınlatır)")]
    [Tooltip("Gökyüzünün genel ışığı; şafak ve gün batımında ısınır")]
    public Light2D skyLight;
    [Range(0f, 1f)] public float skySunsetTint = 0.45f;
    [Tooltip("Güneşin çevresindeki gerçek ışık")]
    public Light2D sunLight;
    public float sunLightIntensity = 1.2f;
    [Tooltip("Ayın çevresindeki gerçek ışık")]
    public Light2D moonLight;
    public float moonLightIntensity = 0.9f;
    [Tooltip("Şafak ve gün batımında ufukta yanan ışık")]
    public Light2D horizonLight;
    public float horizonLightIntensity = 1.6f;
    [Tooltip("Ufuk ışığının yüksekliği")]
    public float horizonLightY = -3f;

    [Header("Gündüz kısılacak ışıklar")]
    [Tooltip("Gündüz meşale ışıklarının oranı")]
    [Range(0f, 1f)] public float torchDayScale = 0.25f;
    [Tooltip("Gündüz kısılan diğer ışıklar (ör. karakter ışıkları)")]
    public Light2D[] fadeAtDay;
    [Range(0f, 1f)] public float fadeAtDayAmount = 0.8f;

    // 0 = tam gece, 1 = tam gündüz
    public float Daylight { get; private set; }

    float[] fadeBase;
    Color glowBase = Color.white, horizonLightBase = Color.white;

    void Awake()
    {
        fadeBase = new float[fadeAtDay != null ? fadeAtDay.Length : 0];
        for (int i = 0; i < fadeBase.Length; i++) fadeBase[i] = fadeAtDay[i] != null ? fadeAtDay[i].intensity : 0f;
        if (horizonGlow != null) glowBase = horizonGlow.color;
        if (horizonLight != null) horizonLightBase = horizonLight.color;
        Apply();
    }

    void Update()
    {
        if (running && dayLengthSeconds > 0f)
            timeOfDay = Mathf.Repeat(timeOfDay + Time.deltaTime / (dayLengthSeconds * Mathf.Max(0.01f, slowdown)), 1f);
        Apply();
    }

    Vector3 Arc(float peakTime)
    {
        float ph = (timeOfDay - peakTime) * Mathf.PI * 2f;
        return new Vector3(Mathf.Sin(ph) * arcRadius.x, horizonY + Mathf.Cos(ph) * arcRadius.y, 0f);
    }

    void Apply()
    {
        float sunH = 0.5f - 0.5f * Mathf.Cos(timeOfDay * Mathf.PI * 2f);
        float d = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, sunH));
        Daylight = d;
        float sunset = 1f - Mathf.Abs(2f * d - 1f); // şafak ve gün batımında en yüksek
        // sabah mı akşam mı: gün doğumu pembe-mor paleti, gün batımı turuncu. Geçiş gece yarısı/öğlen olur, görünmez
        float dawn = timeOfDay < 0.5f ? sunriseStrength : 0f;

        if (globalLight != null)
        {
            Color c = Color.Lerp(nightColor, dayColor, d);
            Color tint = Color.Lerp(sunsetColor, sunriseLightColor, dawn / Mathf.Max(0.01f, sunriseStrength));
            globalLight.color = Color.Lerp(c, tint, sunset * Mathf.Lerp(sunsetStrength, sunsetStrength * (0.6f + sunriseStrength), dawn > 0f ? 1f : 0f));
            globalLight.intensity = Mathf.Lerp(nightIntensity, dayIntensity, d);
        }
        if (dayLayers != null)
            foreach (var l in dayLayers)
                if (l != null) { var k = l.color; k.a = d; l.color = k; }

        if (sun != null) sun.localPosition = Arc(0.5f);
        if (moon != null) moon.localPosition = Arc(0f);

        if (horizonGlow != null)
        {
            var g = Color.Lerp(glowBase, sunriseGlowColor, dawn); g.a = sunset * glowStrength; horizonGlow.color = g;
            float gx = sun != null ? Mathf.Clamp(sun.localPosition.x, -glowFollowLimit, glowFollowLimit) : 0f;
            horizonGlow.transform.localPosition = new Vector3(gx, glowY, 0f);
        }

        if (skyLight != null)
        {
            Color skyTint = Color.Lerp(sunsetColor, sunriseSkyColor, dawn / Mathf.Max(0.01f, sunriseStrength));
            skyLight.color = Color.Lerp(Color.white, skyTint, sunset * (dawn > 0f ? skySunsetTint * (0.5f + sunriseStrength) : skySunsetTint));
            skyLight.intensity = 1f;
        }
        // Ufkun üstüne çıktıkça ışıklar yanar, dağların arkasına inince söner
        if (sun != null && sunLight != null)
            sunLight.intensity = sunLightIntensity * Mathf.Clamp01((sun.localPosition.y - horizonLightY) / 4f);
        if (moon != null && moonLight != null)
            moonLight.intensity = moonLightIntensity * Mathf.Clamp01((moon.localPosition.y - horizonLightY) / 4f) * (1f - d * 0.8f);
        if (horizonLight != null)
        {
            horizonLight.intensity = horizonLightIntensity * sunset;
            horizonLight.color = Color.Lerp(horizonLightBase, sunriseHorizonColor, dawn);
            float hx = sun != null ? Mathf.Clamp(sun.localPosition.x, -glowFollowLimit, glowFollowLimit) : 0f;
            horizonLight.transform.localPosition = new Vector3(hx, horizonLightY, 0f);
        }

        TorchFlicker.GlobalScale = Mathf.Lerp(1f, torchDayScale, d);
        if (fadeBase != null)
            for (int i = 0; i < fadeBase.Length; i++)
                if (fadeAtDay[i] != null) fadeAtDay[i].intensity = fadeBase[i] * (1f - d * fadeAtDayAmount);
    }
}
