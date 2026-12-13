using System.Collections;
using UnityEngine;

// Magnet turret: periodically fires bullets in the direction it faces.
// Reflected bullets can destroy the turret only if breakable is enabled.

public class MagnetTurret : MonoBehaviour
{
    [Tooltip("Should it shoot right? (false = left)")]
    public bool facingRight = false;

    public bool breakable = false;

    [Header("Firing Settings")]
    public float fireInterval = 2f;
    public float firstShotDelay = 1f;
    public float bulletSpeed = 6f;

    [Header("Bullet Settings")]
    [Tooltip("Bullet size (1 = original small bullet)")]
    public float bulletSize = 2.5f;

    [Tooltip("Time before the bullet is destroyed.")]
    public float bulletBreakTime = 5f;

    [Tooltip("Bullet spawn position. If empty, muzzle position is calculated.")]
    public Transform muzzle;

    [Header("Deflection")]
    [Tooltip("Player who can deflect bullets. If empty, PlayerTwo is found.")]
    public Transform deflector;

    public UnityEngine.InputSystem.Key deflectKey =
        UnityEngine.InputSystem.Key.RightShift;

    public float deflectRadius = 2.2f;

    private SpriteRenderer sr;
    private bool dead;
    private float recoil;
    private Vector3 baseScale;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();

        if (sr == null)
            sr = gameObject.AddComponent<SpriteRenderer>();

        if (sr.sprite == null)
            sr.sprite = PixelArt.Turret();

        baseScale = transform.localScale;

        if (GetComponent<Collider2D>() == null)
            gameObject.AddComponent<BoxCollider2D>();

        if (deflector == null)
        {
            var p = GameObject.Find("PlayerTwo");

            if (p)
                deflector = p.transform;
            else
            {
                var pl = Player.FindInScene(false);

                if (pl != null)
                    deflector = pl.transform;
            }
        }

        StartCoroutine(Fire());
    }

    void Update()
    {
        sr.flipX = facingRight;

        if (recoil > 0f)
        {
            recoil -= Time.deltaTime * 6f;

            float k = Mathf.Max(0f, recoil);

            transform.localScale = new Vector3(
                baseScale.x * (1f + 0.15f * k),
                baseScale.y * (1f - 0.1f * k),
                baseScale.z
            );
        }
    }

    IEnumerator Fire()
    {
        yield return new WaitForSeconds(firstShotDelay);

        while (!dead)
        {
            Shoot();

            yield return new WaitForSeconds(fireInterval);
        }
    }

    void Shoot()
    {
        float dir = facingRight ? 1f : -1f;

        Vector3 pos = muzzle != null
            ? muzzle.position
            : sr.bounds.center + new Vector3(
                dir * (sr.bounds.extents.x + 0.05f + 0.125f * bulletSize),
                sr.bounds.extents.y * 0.25f,
                0f
            );

        WorldSfx.At("turret_shot", pos, 0.45f);
        var go = new GameObject("MagnetBullet");

        go.transform.position = pos;
        go.transform.localScale =
            Vector3.one * Mathf.Max(0.1f, bulletSize);

        var b = go.AddComponent<MagnetBullet>();

        // Keep the original three-argument Init method.
        b.Init(
            this,
            new Vector2(dir * bulletSpeed, 0f),
            sr
        );

        // Destroy bullet after the configured lifetime.
        if (bulletBreakTime > 0f)
            Destroy(go, bulletBreakTime);

        recoil = 1f;
    }

    public static bool CanDeflect(
        Transform deflector,
        UnityEngine.InputSystem.Key key,
        float radius,
        Vector3 bulletPos)
    {
        if (deflector == null)
            return false;

        var kb = UnityEngine.InputSystem.Keyboard.current;

        if ((kb == null || !kb[key].isPressed) && !PadInput.Power(key))
            return false;

        var pl = deflector.GetComponent<Player>();

        if (pl != null &&
            (!MagnetEnergy.CanUse(pl.isPlayerOne) || !pl.IsGrounded))
            return false;

        return Vector2.Distance(
            bulletPos,
            deflector.position
        ) <= radius;
    }

    public bool CanDeflect(Vector3 bulletPos)
    {
        return CanDeflect(
            deflector,
            deflectKey,
            deflectRadius,
            bulletPos
        );
    }

    public void Explode()
    {
        if (dead || !breakable)
            return;

        dead = true;

        StopAllCoroutines();

        foreach (var c in GetComponents<Collider2D>())
            c.enabled = false;

        PixelArt.Burst(
            sr.bounds.center,
            sr,
            new Color32(120, 130, 150, 255),
            10
        );

        PixelArt.Burst(
            sr.bounds.center,
            sr,
            new Color32(255, 180, 60, 255),
            8
        );

        var cam = Camera.main != null
            ? Camera.main.GetComponent<CameraFollow2P>()
            : null;

        if (cam != null)
            cam.Shake(0.25f, 0.2f);

        Destroy(gameObject);
    }
}