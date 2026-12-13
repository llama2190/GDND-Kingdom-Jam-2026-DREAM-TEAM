
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class LavaBastard : MonoBehaviour
{
    public Sprite[] frames;
    public float speed = 1.6f;
    public float patrolDistance = 3f;
    public float frameTime = 0.18f;
    public float killRadius = 2.2f;

    [Header("Death Particles")]
    public int particleCount = 16;
    public float particleSpeed = 7f;
    public float particleLifetime = 1.2f;
    public float particleGravity = 3f;
    public float minParticleSize = 0.08f;
    public float maxParticleSize = 0.18f;

    private SpriteRenderer sr;
    private Light2D glow;
    private Vector3 start;
    private int dir = 1;
    private bool dead;
    private GameManager gameManager;

    private static Sprite circleSprite;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        glow = GetComponentInChildren<Light2D>();
        start = transform.position;
        gameManager = GameManager.FindInScene();

        if (gameManager == null)
            Debug.LogWarning("LavaBastard: No GameManager found.", this);

        if (circleSprite == null)
            circleSprite = CreateCircleSprite();
    }

    void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player")) return;

        var player = collider.GetComponent<Player>();

        if (player == null && collider.attachedRigidbody != null)
            player = collider.attachedRigidbody.GetComponent<Player>();

        if (player != null && player.clashing) return;

        if (gameManager == null)
            gameManager = GameManager.FindInScene();

        if (gameManager != null)
            gameManager.Die(player);
    }

    void OnEnable()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None))
            bc.onClash.AddListener(OnClash);
    }

    void OnDisable()
    {
        foreach (var bc in FindObjectsByType<BondClash>(FindObjectsSortMode.None))
            if (bc != null)
                bc.onClash.RemoveListener(OnClash);
    }

    void Update()
    {
        if (dead) return;

        var p = transform.position;
        p.x += dir * speed * Time.deltaTime;

        if (p.x > start.x + patrolDistance) dir = -1;
        if (p.x < start.x - patrolDistance) dir = 1;

        transform.position = p;
        sr.flipX = dir < 0;
        WorldSfx.Grunt(p);

        if (frames != null && frames.Length > 0)
            sr.sprite = frames[(int)(Time.time / frameTime) % frames.Length];

        if (glow)
            glow.intensity = 1.2f + Mathf.Sin(Time.time * 9f) * 0.25f;
    }

    void OnClash(Vector2 point)
    {
        if (dead) return;

        if (Vector2.Distance(point, sr.bounds.center) > killRadius)
            return;

        StartCoroutine(Die());
    }

    public void Kill()
    {
        if (dead) return;

        WorldSfx.At("enemy_squish", transform.position, 0.7f);
        StartCoroutine(Die());
    }

    IEnumerator Die()
    {
        dead = true;

        foreach (var c in GetComponents<Collider2D>())
            c.enabled = false;

        Vector3 originalScale = transform.localScale;

        // Squash and flash
        for (float t = 0; t < 0.12f; t += Time.deltaTime)
        {
            transform.localScale = new Vector3(
                originalScale.x * 1.5f,
                originalScale.y * 0.4f,
                originalScale.z
            );

            sr.color = Color.white;

            if (glow)
                glow.intensity = 4f;

            yield return null;
        }

        // Spawn particles BEFORE disabling the original sprite
        SpawnParticles();

        sr.enabled = false;

        // Fade glow
        for (float t = 0; t < 0.5f && glow; t += Time.deltaTime)
        {
            glow.intensity = Mathf.Lerp(4f, 0f, t / 0.5f);
            yield return null;
        }

        Destroy(gameObject);
    }

    void SpawnParticles()
    {
        Vector3 spawnPosition = sr.bounds.center;

        for (int i = 0; i < particleCount; i++)
        {
            GameObject particle = new GameObject("LavaParticle");

            particle.transform.position = spawnPosition;

            float angle = (360f / particleCount) * i
                        + Random.Range(-12f, 12f);

            float radians = angle * Mathf.Deg2Rad;

            Vector2 direction = new Vector2(
                Mathf.Cos(radians),
                Mathf.Sin(radians)
            );

            float size = Random.Range(
                minParticleSize,
                maxParticleSize
            );

            particle.transform.localScale = Vector3.one * size;

            SpriteRenderer particleRenderer =
                particle.AddComponent<SpriteRenderer>();

            particleRenderer.sprite = circleSprite;
            particleRenderer.color = new Color(1f, 0.05f, 0.02f, 1f);
            particleRenderer.sortingLayerID = sr.sortingLayerID;
            particleRenderer.sortingOrder = sr.sortingOrder + 10;

            Rigidbody2D rb = particle.AddComponent<Rigidbody2D>();

            rb.gravityScale = particleGravity;
            rb.linearVelocity = direction * Random.Range(
                particleSpeed * 0.6f,
                particleSpeed * 1.4f
            );

            rb.angularVelocity = Random.Range(-360f, 360f);

            LavaParticleFade fade =
                particle.AddComponent<LavaParticleFade>();

            fade.lifetime = particleLifetime;

            fade.spriteRenderer = particleRenderer;
        }
    }

    static Sprite CreateCircleSprite()
    {
        int size = 64;

        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false
        );

        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float dx = x - (size - 1) / 2f;
                float dy = y - (size - 1) / 2f;

                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.Clamp01(
                    (size / 2f - distance) / 1.5f
                );

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
    }
}

// Handles individual particle fading and destruction
public class LavaParticleFade : MonoBehaviour
{
    public float lifetime = 1.2f;
    public SpriteRenderer spriteRenderer;

    private float timer;

    void Update()
    {
        timer += Time.deltaTime;

        float alpha = Mathf.Clamp01(1f - timer / lifetime);

        if (spriteRenderer != null)
        {
            Color c = spriteRenderer.color;
            c.a = alpha;
            spriteRenderer.color = c;
        }

        if (timer >= lifetime)
            Destroy(gameObject);
    }
}
