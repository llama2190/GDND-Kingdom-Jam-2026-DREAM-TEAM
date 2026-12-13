
using UnityEngine;

// Geri dönen mermiyle vurulabilen şeyler (ör. LavaBoss)
public interface IDeflectTarget
{
    void OnDeflectedHit(Vector3 position);
}

public class MagnetBullet : MonoBehaviour
{
    public float lifetime = 6f;

    [Header("Mavi: itme alanı")]
    public float pushFieldScale = 1.5f;
    public float pushAccel = 5f;
    public float returnSpeedScale = 1.4f;
    public float turnStrength = 1f;

    [Header("Kırmızı: çekip tutma")]
    public float catchRadius = 3.2f;
    public float holdOrbitRadius = 0.95f;
    public float throwStagger = 0.12f;

    enum State { Fly, Held }
    State state;

    bool physical;
    bool thrownByRed;

    float baseSpeed;
    Vector2 origDir;
    Color baseColor;
    float throwAt = -1f;

    static readonly System.Collections.Generic.List<MagnetBullet> held =
        new System.Collections.Generic.List<MagnetBullet>();

    static Player red;
    static Rigidbody2D redBody;
    static float redFacing = 1f;

    static readonly Color BlueTint =
        new Color(0.35f, 0.7f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        held.Clear();
        red = null;
        redBody = null;
        redFacing = 1f;
    }

    MagnetTurret owner;

    Transform deflector;
    UnityEngine.InputSystem.Key deflectKey;
    float deflectRadius;

    Vector2 vel;
    bool deflected;
    SpriteRenderer sr;
    float age;

    // Check death through MagnetEnergy, not Player.
    static bool RedIsDead()
    {
        var energy = MagnetEnergy.Of(true);
        return energy != null && energy.Dead;
    }

    public void Init(
        MagnetTurret turret,
        Vector2 velocity,
        SpriteRenderer reference)
    {
        owner = turret;

        if (turret != null)
        {
            deflector = turret.deflector;
            deflectKey = turret.deflectKey;
            deflectRadius = turret.deflectRadius;
        }

        physical = true;

        Setup(velocity, reference, new Color(1f, 0.35f, 0.3f));
    }

    public void InitCustom(
        Transform deflectBy,
        UnityEngine.InputSystem.Key key,
        float radius,
        Vector2 velocity,
        SpriteRenderer reference,
        Color color)
    {
        deflector = deflectBy;
        deflectKey = key;
        deflectRadius = radius;

        Setup(velocity, reference, color);
    }

    void Setup(
        Vector2 velocity,
        SpriteRenderer reference,
        Color color)
    {
        vel = velocity;
        baseSpeed = Mathf.Max(0.1f, velocity.magnitude);

        origDir = velocity.sqrMagnitude > 0.0001f
            ? velocity.normalized
            : Vector2.left;

        baseColor = color;

        sr = gameObject.AddComponent<SpriteRenderer>();
        UnlitFX.Apply(sr);

        sr.sprite = PixelArt.Bullet();

        var shine = InteractableShine.Attach(gameObject);

        if (shine != null)
        {
            shine.interval = 0.8f;
            shine.sweepTime = 0.4f;
            shine.strength = 0.85f;
        }

        sr.color = color;

        if (reference != null)
        {
            sr.sortingLayerID = reference.sortingLayerID;
            sr.sortingOrder = reference.sortingOrder + 1;
        }

        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.15f;
    }

    void Update()
    {
        if (state == State.Held)
        {
            HeldUpdate();
            return;
        }

        age += Time.deltaTime;

        if (age > lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (!physical)
        {
            if (!deflected &&
                MagnetTurret.CanDeflect(
                    deflector,
                    deflectKey,
                    deflectRadius,
                    transform.position))
            {
                Deflect(deflector.position);
            }
        }
        else if (!deflected)
        {
            if (TryCatchByRed())
                return;

            BlueField();
        }
        else
        {
            float dir = Mathf.Abs(vel.x) > 0.01f
                ? Mathf.Sign(vel.x)
                : -origDir.x;

            vel = Vector2.MoveTowards(
                vel,
                new Vector2(dir * baseSpeed * returnSpeedScale, 0f),
                14f * Time.deltaTime
            );
        }

        transform.position += (Vector3)(vel * Time.deltaTime);

        transform.rotation = Quaternion.Euler(
            0f,
            0f,
            age * 720f
        );
    }

    // ------------------------------------------------------------
    // BLUE MAGNET
    // ------------------------------------------------------------

    void BlueField()
    {
        float radius = deflectRadius * pushFieldScale;

        bool insideField = MagnetTurret.CanDeflect(
            deflector,
            deflectKey,
            radius,
            transform.position
        );

        if (!insideField)
        {
            vel = Vector2.MoveTowards(
                vel,
                origDir * baseSpeed,
                baseSpeed * 4f * Time.deltaTime
            );

            sr.color = Color.Lerp(
                sr.color,
                baseColor,
                6f * Time.deltaTime
            );

            return;
        }

        Vector2 away =
            (Vector2)transform.position -
            (Vector2)deflector.position;

        float dirX = Mathf.Abs(away.x) > 0.05f
            ? Mathf.Sign(away.x)
            : -Mathf.Sign(origDir.x);

        float distanceFactor = Mathf.Lerp(
            1f,
            0.45f,
            Mathf.Clamp01(
                away.magnitude / Mathf.Max(0.01f, radius)
            )
        );

        float speedRelativeForce =
            baseSpeed * pushAccel * distanceFactor * turnStrength;

        vel.x += dirX * speedRelativeForce * Time.deltaTime;

        vel.y = Mathf.MoveTowards(
            vel.y,
            0f,
            speedRelativeForce * Time.deltaTime
        );

        vel = Vector2.ClampMagnitude(
            vel,
            baseSpeed * returnSpeedScale
        );

        float outSpeed = vel.x * dirX;

        float colourProgress = Mathf.InverseLerp(
            -baseSpeed,
            baseSpeed * 0.5f,
            outSpeed
        );

        sr.color = Color.Lerp(
            baseColor,
            BlueTint,
            colourProgress
        );

        if (Random.value < 10f * Time.deltaTime)
        {
            PixelArt.Sparks(
                transform.position,
                sr,
                new Color32(110, 180, 255, 255),
                1,
                2f,
                0.25f,
                0.25f
            );
        }

        if (outSpeed > baseSpeed * 0.5f)
        {
            deflected = true;
            sr.color = BlueTint;

            PixelArt.Burst(
                transform.position,
                sr,
                new Color32(110, 180, 255, 255),
                6
            );
        }
    }

    // ------------------------------------------------------------
    // RED MAGNET
    // ------------------------------------------------------------

    static bool RedPulling()
    {
        if (red == null)
        {
            red = Player.FindInScene(true);

            redBody = red != null
                ? red.GetComponent<Rigidbody2D>()
                : null;
        }

        if (red == null || RedIsDead() || !MagnetEnergy.CanUse(true))
            return false;

        var en = MagnetEnergy.Of(true);

        var key = en != null
            ? en.PowerKey
            : UnityEngine.InputSystem.Key.Space;

        var kb = UnityEngine.InputSystem.Keyboard.current;

        return (kb != null && kb[key].isPressed)
            || PadInput.Power(true);
    }


    bool TryCatchByRed()
    {
        held.RemoveAll(h => h == null);

        // If red already has a bullet, disable his magnetic
        // absorption. The incoming bullet must hit him normally.
        if (held.Count >= 1)
            return false;

        if (!RedPulling())
            return false;

        if (Vector2.Distance(
            transform.position,
            red.transform.position) > catchRadius)
            return false;

        redFacing = -Mathf.Sign(origDir.x);

        held.Add(this);

        state = State.Held;
        throwAt = -1f;

        sr.color = new Color(1f, 0.6f, 0.45f);

        PixelArt.Sparks(
            transform.position,
            sr,
            new Color32(255, 120, 100, 255),
            5,
            3f,
            0.3f,
            0.3f
        );

        Sfx.Play("object_tink", 0.35f, 1.4f);

        return true;
    }


    void HeldUpdate()
    {
        if (red == null)
        {
            held.Remove(this);
            Pop();
            return;
        }

        // If red dies, leave the bullet stored and frozen.
        if (RedIsDead())
            return;

        if (redBody != null &&
            Mathf.Abs(redBody.linearVelocity.x) > 0.5f)
        {
            redFacing = Mathf.Sign(redBody.linearVelocity.x);
        }

        int i = Mathf.Max(0, held.IndexOf(this));
        int n = Mathf.Max(1, held.Count);

        if (throwAt < 0f && !RedPulling())
            throwAt = Time.time + i * throwStagger;

        if (throwAt >= 0f && Time.time >= throwAt)
        {
            Throw();
            return;
        }

        float a = Time.time * 3f + i * Mathf.PI * 2f / n;

        Vector2 target =
            (Vector2)red.transform.position +
            new Vector2(
                Mathf.Cos(a),
                Mathf.Sin(a) * 0.75f
            ) * holdOrbitRadius;

        transform.position = Vector2.Lerp(
            transform.position,
            target,
            1f - Mathf.Exp(-12f * Time.deltaTime)
        );

        transform.rotation = Quaternion.Euler(
            0f,
            0f,
            Time.time * 720f
        );
    }

    void Throw()
    {
        // Never release a bullet after red dies.
        if (red == null || RedIsDead())
            return;

        held.Remove(this);

        state = State.Fly;
        deflected = true;
        thrownByRed = true;

        age = 0f;

        transform.position =
            (Vector2)red.transform.position +
            new Vector2(redFacing * 0.8f, 0f);

        vel = new Vector2(
            redFacing * baseSpeed * returnSpeedScale,
            0f
        );

        sr.color = new Color(1f, 0.75f, 0.35f);

        PixelArt.Burst(
            transform.position,
            sr,
            new Color32(255, 150, 90, 255),
            5
        );

        Sfx.Play(
            "magnet_pop_" + Random.Range(1, 7),
            0.5f,
            1.2f
        );
    }

    void OnDestroy()
    {
        held.Remove(this);
    }

    // ------------------------------------------------------------
    // BOSS DEFLECTION
    // ------------------------------------------------------------

    void Deflect(Vector2 from)
    {
        deflected = true;

        Vector2 away =
            (Vector2)transform.position - from;

        float dirX = Mathf.Abs(away.x) > 0.01f
            ? Mathf.Sign(away.x)
            : -Mathf.Sign(vel.x);

        vel = new Vector2(
            dirX * vel.magnitude * 1.4f,
            0f
        );

        sr.color = new Color(0.35f, 0.7f, 1f);

        PixelArt.Burst(
            transform.position,
            sr,
            new Color32(110, 180, 255, 255),
            6
        );
    }

    // ------------------------------------------------------------
    // COLLISIONS
    // ------------------------------------------------------------

    void OnTriggerEnter2D(Collider2D other)
    {
        if (state == State.Held)
            return;

        if (other.CompareTag("Player"))
        {
            if (deflected)
                return;

            var gm = GameManager.FindInScene();

            if (gm != null)
                gm.Die(other.GetComponentInParent<Player>());

            Pop();
            return;
        }

        var target = other.GetComponentInParent<IDeflectTarget>();

        if (target != null)
        {
            if (!deflected)
                return;

            target.OnDeflectedHit(transform.position);

            Pop();
            return;
        }

        var turret = other.GetComponentInParent<MagnetTurret>();

        if (turret != null)
        {
            if (turret == owner && !deflected)
                return;

            if (deflected)
                turret.Explode();

            Pop();
            return;
        }

        if (!deflected)
        {
            if (!other.isTrigger)
                Pop();

            return;
        }

        var lava = other.GetComponentInParent<LavaBastard>();

        if (lava != null)
        {
            lava.Kill();
            Pop();
            return;
        }

        var button = other.GetComponentInParent<Button>();

        if (button != null)
        {
            button.Activate();
            Pop();
            return;
        }

        var crate = other.GetComponentInParent<BreakableCrate>();

        if (crate != null)
        {
            crate.Break();
            Pop();
            return;
        }

        if (!other.isTrigger)
            Pop();
    }

    void Pop()
    {
        PixelArt.Burst(
            transform.position,
            sr,
            deflected && !thrownByRed
                ? new Color32(110, 180, 255, 255)
                : new Color32(255, 110, 90, 255),
            5
        );

        Destroy(gameObject);
    }
}
