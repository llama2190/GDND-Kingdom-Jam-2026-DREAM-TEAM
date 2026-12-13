using UnityEngine;

// Lazer silahı: objenin sağ yönüne (transform.right) kırmızı ışın atar.
// Değen oyuncu ölür. Işın ilk katı engelde (trigger olmayan collider) durur.
// alwaysOn kapalıysa açık/kapalı döngüsü yapar; açılmadan önce ince, yanıp sönen
// bir uyarı çizgisi gösterir (uyarıda ve kapalıyken zararsız).
// Objeyi döndürerek yukarı/aşağı/çapraz ateş ettirilebilir.
public class LaserGun : MonoBehaviour
{
    [Tooltip("Işının en fazla uzunluğu")]
    public float length = 10f;
    public float thickness = 0.15f;
    public Color color = new Color(1f, 0.1f, 0.1f, 1f);
    [Tooltip("Açık: ışın duvar/zemin gibi katı engellerde durur")]
    public bool stopAtWalls = true;
    [Tooltip("Silah gövdesini çiz (kapalıysa sadece ışın)")]
    public bool showGun = true;

    [Header("Zamanlama")]
    public bool alwaysOn = false;
    public float onTime = 2f;
    public float offTime = 2f;
    float warnTime = 0.6f;
    [Tooltip("Birden fazla lazer farklı zamanda yansın diye başlangıç kayması")]
    public float startOffset = 0f;

    SpriteRenderer beam, tip;
    GameManager gm;
    float curLength;
    static Sprite pixel;

    void Start()
    {
        warnTime = offTime * 0.4f;
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply();
            tex.filterMode = FilterMode.Point;
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
        }
        beam = MakePart("Beam", new Vector2(0f, 0f), Vector2.one, Color.white, 5);
        if (showGun)
        {
            var dark = new Color(0.22f, 0.22f, 0.26f);
            MakePart("Body", new Vector2(-0.9f, 0f), new Vector2(0.7f, 0.55f), dark, 6);
            MakePart("Barrel", new Vector2(-0.2f, 0f), new Vector2(0.2f, 0.25f), new Color(0.35f, 0.35f, 0.4f), 6);
            MakePart("Stand", new Vector2(-0.65f, -0.35f), new Vector2(0.2f, 0.25f), dark, 6);
            tip = MakePart("Tip", new Vector2(-0.05f, 0f), new Vector2(0.08f, 0.3f), color, 7);
        }
        gm = GameManager.FindInScene();
    }

    SpriteRenderer MakePart(string n, Vector2 pos, Vector2 size, Color c, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = pixel; r.color = c; r.sortingOrder = order;
        UnlitFX.Apply(r);
        return r;
    }

    void Update()
    {
        bool on = true, warn = false;
        if (!alwaysOn)
        {
            float cycle = onTime + offTime;
            float t = Mathf.Repeat(Time.time + startOffset, cycle);
            on = t < onTime;
            warn = !on && t > cycle - warnTime;
        }

        curLength = stopAtWalls ? WallDistance() : length;
        beam.enabled = on || warn;
        float th = on ? thickness * (1f + Mathf.Sin(Time.time * 50f) * 0.15f) : thickness * 0.3f;
        beam.transform.localScale = new Vector3(curLength, th, 1f);
        var c = color;
        if (warn) c.a = Mathf.Sin(Time.time * 30f) > 0f ? 0.6f : 0.15f;
        beam.color = c;
        if (tip != null) tip.color = on ? color : (warn ? c : color * 0.4f);

        WorldSfx.Laser(this, on, transform.position);
        if (on) HitPlayers();
    }

    // Işın yönündeki ilk katı engele mesafe (oyuncular ve trigger'lar sayılmaz)
    float WallDistance()
    {
        float best = length;
        foreach (var h in Physics2D.RaycastAll(transform.position, transform.right, length))
        {
            if (h.collider.isTrigger || h.collider.CompareTag("Player")) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < best) best = h.distance;
        }
        return best;
    }

    void HitPlayers()
    {
        Vector2 center = transform.position + transform.right * (curLength * 0.5f);
        var hits = Physics2D.OverlapBoxAll(center, new Vector2(curLength, thickness), transform.eulerAngles.z);
        foreach (var h in hits)
        {
            if (!h.CompareTag("Player")) continue;
            var p = h.GetComponent<Player>();
            if (p != null && p.clashing) continue;
            if (gm == null) gm = GameManager.FindInScene();
            if (gm != null) gm.Die(p);
            return;
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = color;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(length * 0.5f, 0f), new Vector3(length, thickness, 0f));
        Gizmos.DrawWireCube(new Vector3(-0.6f, 0f), new Vector3(1.2f, 0.55f, 0f));
    }
}
