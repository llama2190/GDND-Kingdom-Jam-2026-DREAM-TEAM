using UnityEngine;

// Kırılabilir kasa: geri gönderilen mermi çarpınca ya da oyuncular kutuda / kutunun dibinde çarpışınca
// (düşman öldürür gibi) parçalara ayrılır ve içinden şarj pili düşer (ChargePack).
public class BreakableCrate : MonoBehaviour
{
    public int pieces = 8;
    [Tooltip("Kırılınca içinden şarj pili düşsün")]
    public bool dropsCharge = true;
    [Tooltip("Oyuncuların çarpışma noktası kutuya bu kadar yakınsa kutu kırılır")]
    public float clashReach = 1.2f;

    bool broken;

    void OnEnable()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) bc.onClash.AddListener(OnClash);
    }

    void OnDisable()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None)) if (bc != null) bc.onClash.RemoveListener(OnClash);
    }

    void OnClash(Vector2 point)
    {
        var col = GetComponent<Collider2D>();
        if (col == null || broken) return;
        var b = col.bounds; b.Expand(clashReach * 2f);
        if (b.Contains(new Vector3(point.x, point.y, b.center.z))) Break();
    }

    public void Break()
    {
        if (broken) return;
        broken = true;
        var sr = GetComponent<SpriteRenderer>();
        if (dropsCharge)
        {
            var cb = GetComponent<Collider2D>();
            Bounds b = cb != null ? cb.bounds : (sr != null ? sr.bounds : new Bounds(transform.position, Vector3.one));
            ChargePack.Spawn(b.center, b.min.y, sr);
        }
        Sfx.Play("object_tink", 0.6f, 0.8f);
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
        if (sr != null)
        {
            for (int i = 0; i < pieces; i++)
            {
                var g = new GameObject("CratePiece");
                g.transform.position = sr.bounds.center + (Vector3)(Random.insideUnitCircle * 0.3f);
                g.transform.localScale = transform.lossyScale * 0.3f;
                var p = g.AddComponent<SpriteRenderer>();
                p.sprite = sr.sprite; p.sharedMaterial = sr.sharedMaterial;
                p.sortingLayerID = sr.sortingLayerID; p.sortingOrder = sr.sortingOrder + 1;
                var rb = g.AddComponent<Rigidbody2D>();
                rb.gravityScale = 3f;
                float a = (30f + i * (120f / Mathf.Max(1, pieces - 1))) * Mathf.Deg2Rad;
                rb.linearVelocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(4f, 8f);
                rb.angularVelocity = Random.Range(-600f, 600f);
                Destroy(g, 1.2f);
            }
        }
        Destroy(gameObject);
    }
}
