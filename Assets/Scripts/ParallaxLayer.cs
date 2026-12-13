using UnityEngine;

// Parallax katmanı: kamera ilerledikçe katman kameradan daha yavaş kayar.
// follow = 1 kamerayla birlikte gider (en uzak), 0 dünyaya sabit (en yakın).
// SpriteRenderer Tiled modda 3 kat genişlikte çizilir; kamera bir genişlik kadar uzaklaşınca katman sarar.
[DefaultExecutionOrder(1000)]
public class ParallaxLayer : MonoBehaviour
{
    [Range(0f, 1f)] public float followX = 0.5f;
    [Range(0f, 1f)] public float followY = 0.5f;
    [Tooltip("Yatayda sonsuz tekrarlansın")]
    public bool repeatX = true;

    Transform cam;
    Vector3 startPos, camStart;
    float tileW;

    void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        startPos = transform.position;
        if (cam != null) camStart = cam.position;
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null && repeatX)
        {
            tileW = sr.sprite.bounds.size.x;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(tileW * 3f, sr.sprite.bounds.size.y);
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 d = cam.position - camStart;
        float x = startPos.x + d.x * followX;
        if (repeatX && tileW > 0f)
        {
            float rel = cam.position.x - x;               // kamera katmanın merkezinden ne kadar uzakta
            x += Mathf.Round(rel / tileW) * tileW;        // bir karo kadar kaydır
        }
        transform.position = new Vector3(x, startPos.y + d.y * followY, startPos.z);
    }
}
