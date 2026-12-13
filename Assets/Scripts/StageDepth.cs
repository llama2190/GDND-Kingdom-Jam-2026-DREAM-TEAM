using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// 2.5D derinlik katmanı. Sahnede açık bir Stage25D varsa oyun başlayınca nesneyi gerçek derinliğe (z) taşır
// ve 2D'deki boyutuyla görünsün diye büyütür.
//  - Arka plan katmanı (ParallaxLayer'lı ya da lockToCamera): kamera başlangıç yerindeyken 2D'deki yerinde görünür.
//  - Seviye dekoru (ParallaxLayer'sız): x yerinde kalır, y zemin çizgisinde kalsın diye kamera satırına göre ölçeklenir.
//    Dekoru sahnede z=0'da, 2D'de durması gereken yere koy; derinliği bileşen verir.
//  - Aynı nesnede ParallaxLayer varsa onu kapatır; parallax'ı artık perspektif kamera üretir.
//    matchParallax açıkken derinlik, ParallaxLayer'ın takip oranından hesaplanır:
//    yürürken kayma 2D'dekiyle birebir aynı olur, fark zoom ve kamera hareketlerinde çıkar.
//  - Point Light2D'ler transform ölçeğini görmez; alttaki point ışıkların yarıçapı da aynı oranda büyütülür.
// Stage25D yoksa ya da kapalıysa hiçbir şey yapmaz.
// Not: Collider'lı (oynanış) nesnelere koyma; fizik z=0'da kalmalı, yoksa görüntü ile çarpışma ayrışır.
[DefaultExecutionOrder(1000)]
public class StageDepth : MonoBehaviour
{
    [Tooltip("Oyun düzleminin (z=0) ne kadar arkasında (dünya birimi). Eksi değer = önde.")]
    public float depth = 10f;

    [Tooltip("Aynı nesnede ParallaxLayer varsa derinliği onun takip oranından hesapla")]
    public bool matchParallax = true;

    [Tooltip("Kamerayla birlikte gelir ve ekranı hep aynı oranda kaplar (gökyüzü gibi)")]
    public bool lockToCamera = false;

    [Tooltip("Yatayda sonsuz tekrarlansın")]
    public bool repeatX = false;

    Stage25D stage;
    Transform cam;
    Vector3 baseScale, lockOffset;
    float tileW, homeX;
    readonly List<(Light2D light, float outer, float inner)> lights = new List<(Light2D, float, float)>();

    public bool Applied { get; private set; }

    // CameraFollow2P bu nesneyi kendisi taşımasın diye sorar
    public static bool Handles(Transform t)
    {
        var d = t.GetComponent<StageDepth>();
        return d != null && d.Applied && d.enabled;
    }

    void Awake()
    {
        stage = Stage25D.Find();
        if (stage == null) { enabled = false; return; }
        cam = stage.transform;

        var parallax = GetComponent<ParallaxLayer>();
        if (parallax != null)
        {
            parallax.enabled = false; // Start'ı da çalışmaz, karo ayarını burada yapıyoruz
            if (matchParallax)
            {
                float f = parallax.followX;
                if (f >= 0.999f) lockToCamera = true;
                else depth = stage.ReferenceDistance * f / (1f - f);
                repeatX = parallax.repeatX;
            }
        }

        Vector3 c = stage.StartPosition;
        Vector3 p = transform.position;
        float s = stage.ScaleAt(depth);
        baseScale = transform.localScale;
        lockOffset = new Vector3(p.x - c.x, p.y - c.y, 0f);

        if (parallax != null || lockToCamera)
        {
            // Arka plan katmanı (ParallaxLayer'daki gibi): kamera başlangıç yerindeyken 2D'deki yerinde görünür
            transform.position = new Vector3(c.x + lockOffset.x * s, c.y + lockOffset.y * s, depth);
        }
        else
        {
            // Seviye dekoru: görselin x merkezi yerinde kalır (kamera önüne gelince oraya oturur;
            // pivot görselden uzakta olsa da kaymaz), y kameranın satırına göre ölçeklenir ki zemin çizgisinde dursun
            float cx = p.x;
            var rends = GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                cx = b.center.x;
            }
            transform.position = new Vector3(cx - (cx - p.x) * s, c.y + lockOffset.y * s, depth);
        }
        transform.localScale = baseScale * s;

        foreach (var l in GetComponentsInChildren<Light2D>(true))
            if (l.lightType == Light2D.LightType.Point)
                lights.Add((l, l.pointLightOuterRadius, l.pointLightInnerRadius));
        ScaleLights(s);

        var sr = GetComponent<SpriteRenderer>();
        if (repeatX && sr != null && sr.sprite != null)
        {
            float w = sr.sprite.bounds.size.x;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(w * 3f, sr.sprite.bounds.size.y);
            tileW = w * transform.lossyScale.x;
        }
        homeX = transform.position.x;
        Applied = true;
    }

    void ScaleLights(float s)
    {
        foreach (var (light, outer, inner) in lights)
        {
            if (light == null) continue;
            light.pointLightOuterRadius = outer * s;
            light.pointLightInnerRadius = inner * s;
        }
    }

    void LateUpdate()
    {
        if (!Applied) return;
        Vector3 cp = cam.position;

        if (lockToCamera)
        {
            // Kamera geri çekilse ya da dönse de ekranı aynı oranda kaplasın (kamera uzayında sabit)
            float s = stage.ScaleAtNow(depth);
            Quaternion r = cam.rotation;
            transform.position = cp + r * new Vector3(lockOffset.x * s, lockOffset.y * s, stage.CameraDistance + depth);
            transform.rotation = r;
            transform.localScale = baseScale * s;
            ScaleLights(s);
        }
        else if (tileW > 0f)
        {
            // Kamera bir karo kadar uzaklaşınca katmanı bir karo kaydır
            var pos = transform.position;
            pos.x = homeX + Mathf.Round((cp.x - homeX) / tileW) * tileW;
            transform.position = pos;
        }
    }
}
