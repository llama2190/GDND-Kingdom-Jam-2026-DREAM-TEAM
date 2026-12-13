using System.Collections;
using UnityEngine;

// Sinematikteki bir mıknatıs: kendi kendine yaşar (dolaşır, durur, hoplar, göz kırpar),
// panik anında "!" çıkarıp korkmuş suratla ekrandan kaçar.
public class CinematicCitizen : MonoBehaviour
{
    [Header("Kareler")]
    public Sprite idle;
    public Sprite blink;
    [Tooltip("Sağa bakan koşma kareleri, sola giderken aynalanır")]
    public Sprite[] walk;
    public Sprite cheer;
    public Sprite scared;
    public Sprite exclaimSprite;

    [Header("Yaşam")]
    public float groundY = -3.6f;
    public float walkSpeed = 1.2f;
    public float minX = -8f;
    public float maxX = 8f;
    [Range(0f, 1f)] public float cheerChance = 0.3f;
    [Tooltip("Kıpırdamadan dursun (ör. sohbet eden kahramanlar)")]
    public bool stayPut = false;

    public bool Panicking { get; private set; }

    SpriteRenderer sr;
    float feet, hop;
    Coroutine life;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        // Ayakların zemine oturması için (32px çizimde ayak tabanı merkezden 14.9 piksel aşağıda)
        feet = 3.73f * transform.localScale.y;
        Place(transform.position.x);
    }

    void OnEnable() { life = StartCoroutine(Live()); }

    void Place(float x) { transform.position = new Vector3(x, groundY + feet + hop, transform.position.z); }

    IEnumerator Live()
    {
        yield return new WaitForSeconds(Random.Range(0f, 0.6f));
        while (!Panicking)
        {
            if (!stayPut)
            {
                float target = Mathf.Clamp(transform.position.x + Random.Range(-3f, 3f), minX, maxX);
                yield return WalkTo(target, walkSpeed);
            }
            float wait = Random.Range(0.4f, 1.3f);
            if (cheer != null && Random.value < cheerChance) { yield return Hop(cheer); wait *= 0.5f; }
            for (float t = 0f; t < wait && !Panicking; t += Time.deltaTime)
            {
                sr.flipX = false;
                sr.sprite = (blink != null && Mathf.Repeat(t + transform.position.x, 1.6f) < 0.12f) ? blink : idle;
                yield return null;
            }
        }
    }

    IEnumerator WalkTo(float x, float speed)
    {
        float t = 0f;
        while (Mathf.Abs(transform.position.x - x) > 0.02f)
        {
            float dir = Mathf.Sign(x - transform.position.x);
            t += Time.deltaTime;
            if (walk != null && walk.Length > 0) sr.sprite = walk[(int)(t * 10f) % walk.Length];
            sr.flipX = dir < 0f;
            Place(Mathf.MoveTowards(transform.position.x, x, speed * Time.deltaTime));
            yield return null;
        }
        sr.flipX = false;
    }

    IEnumerator Hop(Sprite s)
    {
        sr.flipX = false;
        sr.sprite = s;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float k = t / 0.35f;
            hop = 4f * 0.5f * transform.localScale.y * k * (1f - k);
            Place(transform.position.x);
            yield return null;
        }
        hop = 0f;
        Place(transform.position.x);
    }

    // Tehlike! "!" çıkar, korkar, sonra dir yönünde kaçar (delay sonra)
    public void Panic(int dir, float delay, float runSpeed = 7f)
    {
        if (Panicking) return;
        Panicking = true;
        if (life != null) StopCoroutine(life);
        StartCoroutine(Flee(dir, delay, runSpeed));
    }

    // Saldırı boyunca korkmuş suratla sağa sola koşturur, süre bitince ekrandan kaçar
    public void PanicRun(float duration, float speed = 4f)
    {
        if (Panicking) return;
        Panicking = true;
        if (life != null) StopCoroutine(life);
        StartCoroutine(RunAround(duration, speed));
    }

    IEnumerator RunAround(float duration, float speed)
    {
        Freeze();
        yield return new WaitForSeconds(Random.Range(0.2f, 0.5f));
        int dir = Random.value < 0.5f ? -1 : 1;
        float t = 0f, lo = minX - 1.5f, hi = maxX + 1.5f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float x = transform.position.x + dir * speed * Time.deltaTime;
            if (x < lo || x > hi || Random.value < 0.004f) dir = -dir;
            if (walk != null && walk.Length > 0) sr.sprite = (Mathf.Repeat(t, 0.3f) < 0.15f && scared != null) ? scared : walk[(int)(t * 14f) % walk.Length];
            sr.flipX = dir < 0;
            Place(x);
            yield return null;
        }
        if (exclaim != null) Destroy(exclaim);
        yield return Flee(transform.position.x >= 0f ? 1 : -1, 0f, speed * 1.8f);
    }

    // Sadece korkup donakal (kaçmadan)
    public void Freeze()
    {
        if (life != null) StopCoroutine(life);
        hop = 0f; Place(transform.position.x);
        sr.flipX = false;
        if (scared != null) sr.sprite = scared;
        ShowExclaim();
    }

    GameObject exclaim;
    void ShowExclaim()
    {
        if (exclaim != null || exclaimSprite == null) return;
        exclaim = new GameObject("!");
        exclaim.transform.SetParent(transform, false);
        exclaim.transform.localPosition = new Vector3(0f, 5.2f, 0f);
        exclaim.transform.localScale = Vector3.one / Mathf.Max(0.01f, transform.localScale.x) * 0.5f;
        var r = exclaim.AddComponent<SpriteRenderer>();
        r.sprite = exclaimSprite;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + 1;
        UnlitFX.Apply(r);
    }

    IEnumerator Flee(int dir, float delay, float runSpeed)
    {
        Freeze();
        yield return new WaitForSeconds(delay);
        if (exclaim != null) Destroy(exclaim);
        float t = 0f;
        var cam = Camera.main;
        while (true)
        {
            t += Time.deltaTime;
            if (walk != null && walk.Length > 0) sr.sprite = (Mathf.Repeat(t, 0.3f) < 0.15f && scared != null) ? scared : walk[(int)(t * 16f) % walk.Length];
            sr.flipX = dir < 0;
            Place(transform.position.x + dir * runSpeed * Time.deltaTime);
            if (cam != null)
            {
                float half = cam.orthographicSize * cam.aspect + 2f;
                if (Mathf.Abs(transform.position.x - cam.transform.position.x) > half) { gameObject.SetActive(false); yield break; }
            }
            yield return null;
        }
    }
}
