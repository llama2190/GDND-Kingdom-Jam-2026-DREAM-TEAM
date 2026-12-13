using System.Collections;
using UnityEngine;

// Prototip NPC Kanzi: oyuncular yaklaşınca başında '!' çıkar ve konuşma balonunda satırlarını söyler.
// Satırlar Inspector'dan yazılır; her satır birkaç saniye kalır, sonra sıradakine geçer.
public class KanziNPC : MonoBehaviour
{
    [TextArea] public string[] lines = { "Merhaba yolcular! Ben Kanzi.", "Yanardağa gidiyorsanız dikkatli olun!" };
    public float talkRadius = 3f;
    public float secondsPerLine = 3f;
    [Tooltip("Oyuncular uzaklaşıp geri gelince baştan konuşsun mu?")]
    public bool repeat = true;
    [Tooltip("Nefes alma kareleri (2 kare). Boşsa yer tutucu çizim kullanılır.")]
    public Sprite[] idleFrames;

    SpriteRenderer sr;
    Transform p1, p2;
    GameObject bang, bubble;
    SpriteRenderer bubbleBg;
    TextMesh text;
    Sprite idleA, idleB;
    Coroutine talking;
    bool talkedOnce, playerNear;
    float bangY;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        bool placeholder = sr.sprite == null || sr.sprite.name == "kanzi"; // yer tutucu çizimse nefes animasyonu oynar
        idleA = PixelArt.Kanzi(false); idleB = PixelArt.Kanzi(true);
        if (idleFrames != null && idleFrames.Length >= 2 && idleFrames[0] != null && idleFrames[1] != null) { idleA = idleFrames[0]; idleB = idleFrames[1]; sr.sprite = idleA; }
        else if (placeholder) sr.sprite = idleA; else { idleA = idleB = sr.sprite; }
        var a = GameObject.Find("PlayerOne"); if (a) p1 = a.transform;
        var b = GameObject.Find("PlayerTwo"); if (b) p2 = b.transform;

        float top = sr.bounds.size.y / Mathf.Max(0.0001f, transform.lossyScale.y);
        bangY = top + 0.3f;
        bang = new GameObject("Bang");
        bang.transform.SetParent(transform, false);
        bang.transform.localPosition = new Vector3(0f, bangY, 0f);
        var br = bang.AddComponent<SpriteRenderer>(); UnlitFX.Apply(br); br.sprite = PixelArt.Bang();
        br.sortingLayerID = sr.sortingLayerID; br.sortingOrder = sr.sortingOrder + 20;
        bang.SetActive(false);

        bubble = new GameObject("SpeechBubble");
        bubble.transform.SetParent(transform, false);
        bubble.transform.localPosition = new Vector3(0f, top + 1.1f, 0f);
        bubbleBg = bubble.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(bubbleBg);
        bubbleBg.sprite = PixelArt.Bubble();
        bubbleBg.drawMode = SpriteDrawMode.Sliced;
        bubbleBg.sortingLayerID = sr.sortingLayerID; bubbleBg.sortingOrder = sr.sortingOrder + 20;
        var tgo = new GameObject("Text"); tgo.transform.SetParent(bubble.transform, false);
        tgo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        text = tgo.AddComponent<TextMesh>();
        text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
        text.characterSize = 0.06f; text.fontSize = 48; text.color = new Color32(40, 30, 40, 255);
        var mr = tgo.GetComponent<MeshRenderer>();
        mr.sortingLayerID = sr.sortingLayerID; mr.sortingOrder = sr.sortingOrder + 21;
        bubble.SetActive(false);
    }

    void Update()
    {
        sr.sprite = (Time.time % 1.2f) < 0.6f ? idleA : idleB; // nefes alır gibi
        Transform near = Nearest();
        if (near != null) sr.flipX = near.position.x < transform.position.x;

        bool nowNear = near != null && Vector2.Distance(near.position, transform.position) <= talkRadius;
        if (nowNear && !playerNear && (repeat || !talkedOnce))
        {
            if (talking != null) StopCoroutine(talking);
            talking = StartCoroutine(Talk());
        }
        if (!nowNear && playerNear)
        {
            if (talking != null) StopCoroutine(talking);
            bubble.SetActive(false); bang.SetActive(false);
        }
        playerNear = nowNear;
        if (bang.activeSelf) bang.transform.localPosition = new Vector3(0f, bangY + Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.15f, 0f);
    }

    Transform Nearest()
    {
        Transform best = null; float d = float.MaxValue;
        foreach (var t in new[] { p1, p2 })
        {
            if (t == null) continue;
            float k = Vector2.Distance(t.position, transform.position);
            if (k < d) { d = k; best = t; }
        }
        return best;
    }

    IEnumerator Talk()
    {
        talkedOnce = true;
        bang.SetActive(true);
        yield return new WaitForSeconds(0.6f);
        bang.SetActive(false);
        foreach (var line in lines)
        {
            string full = Wrap(line, 26);
            Fit(full);
            bubble.SetActive(true);
            for (int i = 0; i <= line.Length; i++) // harf harf yaz
            {
                text.text = Wrap(line.Substring(0, i), 26);
                yield return new WaitForSeconds(0.03f);
            }
            yield return new WaitForSeconds(secondsPerLine);
        }
        bubble.SetActive(false);
    }

    void Fit(string full)
    {
        var ls = full.Split('\n');
        int w = 0; foreach (var l in ls) w = Mathf.Max(w, l.Length);
        bubbleBg.size = new Vector2(w * 0.15f + 0.6f, ls.Length * 0.32f + 0.4f);
    }

    static string Wrap(string s, int max)
    {
        var words = s.Split(' '); var sb = new System.Text.StringBuilder(); int len = 0;
        foreach (var w in words)
        {
            if (len > 0 && len + w.Length + 1 > max) { sb.Append('\n'); len = 0; }
            else if (len > 0) { sb.Append(' '); len++; }
            sb.Append(w); len += w.Length;
        }
        return sb.ToString();
    }
}
