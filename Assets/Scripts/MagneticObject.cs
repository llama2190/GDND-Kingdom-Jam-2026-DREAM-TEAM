
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class MagneticObject : MonoBehaviour
{
    [Header("Player References")]
    public Rigidbody2D playerOne;
    public Rigidbody2D playerTwo;

    [Header("Player Magnetic Abilities")]
    public bool pullsPlayerOne;
    public bool pushesPlayerOne;
    public bool pullsPlayerTwo;
    public bool pushesPlayerTwo;

    [Header("Object Magnetic Abilities")]
    public bool canBePulledByPlayerOne;
    public bool canBePushedByPlayerOne;
    public bool canBePulledByPlayerTwo;
    public bool canBePushedByPlayerTwo;

    [Header("Magnetic Force")]
    public float magneticForce = 10f;
    public float pushForceMultiplier = 1.5f;

    [Header("Object Movement")]
    public float maxMagneticSpeed = 12f;
    public float magneticDrag = 4f;

    [Header("Activation")]
    public bool requiresSpace = true;
    public Key playerOnePowerKey = Key.Space;
    public Key playerTwoPowerKey = Key.RightShift;

    [Header("Platform Settings")]
    public bool carryPlayers = true;

    [Header("Automatic Platform Return")]
    public bool isPlatform = false;
    public float returnDelay = 7.5f;
    public float returnSpeed = 5f;

    [Header("Rail Limits")]
    [Tooltip("Left AND bottom boundary")]
    public Collider2D leftLimit;

    [Tooltip("Right AND top boundary")]
    public Collider2D rightLimit;

    private Rigidbody2D rb;

    private SpriteRenderer sr;
    private Color originalColor;

    private bool playerOneInside;
    private bool playerTwoInside;

    private readonly HashSet<Collider2D> playerOneColliders =
        new HashSet<Collider2D>();

    private readonly HashSet<Collider2D> playerTwoColliders =
        new HashSet<Collider2D>();

    private readonly HashSet<Rigidbody2D> playersStandingOnPlatform =
        new HashSet<Rigidbody2D>();

    private Vector2 magneticVelocity;
    private Vector2 lastCarryPosition;
    private Vector2 originalPosition;

    private float returnTimer;
    private bool returningToStart;

    public bool PlayerOneActive { get; private set; }
    public bool PlayerTwoActive { get; private set; }

    private Collider2D solidCollider;

    // Sound effects
    private bool sfxAtLimit;
    private float sfxNextImpact;
    private const float SfxMinImpactSpeed = 2f;

    private void PlayImpactSfx(float speed)
    {
        if (speed < SfxMinImpactSpeed || Time.time < sfxNextImpact)
            return;

        sfxNextImpact = Time.time + 0.3f;

        if (CompareTag("Ground"))
            Sfx.Play("platform_dunk", 0.55f);
        else
            Sfx.Play("object_tink", 0.5f);
    }

    // ==============================================
    // INITIALIZATION
    // ==============================================

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
            originalColor = sr.color;

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.constraints |= RigidbodyConstraints2D.FreezeRotation;

        originalPosition = rb.position;
        lastCarryPosition = rb.position;

        if (playerOne == null &&
            (pullsPlayerOne || pushesPlayerOne ||
             canBePulledByPlayerOne || canBePushedByPlayerOne))
        {
            playerOne = FindPlayerBody(true);
        }

        if (playerTwo == null &&
            (pullsPlayerTwo || pushesPlayerTwo ||
             canBePulledByPlayerTwo || canBePushedByPlayerTwo))
        {
            playerTwo = FindPlayerBody(false);
        }
    }

    private static Rigidbody2D FindPlayerBody(bool isPlayerOne)
    {
        var p = Player.FindInScene(isPlayerOne);
        return p != null ? p.GetComponent<Rigidbody2D>() : null;
    }

    // ==============================================
    // BOUNDARY LIMITS
    // ==============================================

    private Vector2 ApplyRailLimits(Vector2 movement)
    {
        if (leftLimit == null && rightLimit == null)
            return movement;

        if (solidCollider == null)
        {
            foreach (var col in GetComponentsInChildren<Collider2D>())
            {
                if (!col.isTrigger &&
                    col != leftLimit &&
                    col != rightLimit)
                {
                    solidCollider = col;
                    break;
                }
            }

            if (solidCollider == null)
                solidCollider = GetComponent<Collider2D>();

            if (solidCollider == null)
                return movement;
        }

        Bounds b = solidCollider.bounds;

        Vector2 requested = movement;
        bool clamped = false;

        // LEFT BOUNDARY
        if (leftLimit != null)
        {
            float minX = leftLimit.bounds.max.x - b.min.x;

            if (movement.x < minX)
            {
                movement.x = minX;
                clamped = true;
                magneticVelocity.x = 0f;
            }
        }

        // RIGHT BOUNDARY
        if (rightLimit != null)
        {
            float maxX = rightLimit.bounds.min.x - b.max.x;

            if (movement.x > maxX)
            {
                movement.x = maxX;
                clamped = true;
                magneticVelocity.x = 0f;
            }
        }

        // BOTTOM BOUNDARY
        if (leftLimit != null)
        {
            float minY = leftLimit.bounds.max.y - b.min.y;

            if (movement.y < minY)
            {
                movement.y = minY;
                clamped = true;
                magneticVelocity.y = 0f;
            }
        }

        // TOP BOUNDARY
        if (rightLimit != null)
        {
            float maxY = rightLimit.bounds.min.y - b.max.y;

            if (movement.y > maxY)
            {
                movement.y = maxY;
                clamped = true;
                magneticVelocity.y = 0f;
            }
        }

        if (clamped && !sfxAtLimit)
            PlayImpactSfx(requested.magnitude / Mathf.Max(Time.fixedDeltaTime, 0.0001f));

        sfxAtLimit = clamped;

        return movement;
    }

    // ==============================================
    // PHYSICS UPDATE
    // ==============================================

    private void FixedUpdate()
    {
        // Carry players using actual platform movement.
        Vector2 actual = rb.position - lastCarryPosition;
        lastCarryPosition = rb.position;

        if (carryPlayers && CompareTag("Ground"))
        {
            CarryStandingPlayers(actual);
        }

        var kb = Keyboard.current;

        bool p1Power =
            (!requiresSpace ||
             (kb != null && kb[playerOnePowerKey].isPressed) || PadInput.Power(true)) &&
            MagnetEnergy.CanUse(true);

        bool p2Power =
            (!requiresSpace ||
             (kb != null && kb[playerTwoPowerKey].isPressed) || PadInput.Power(false)) &&
            MagnetEnergy.CanUse(false);

        bool spacePressed = p1Power || p2Power;

        PlayerOneActive = p1Power && playerOne != null && playerOneInside;
        PlayerTwoActive = p2Power && playerTwo != null && playerTwoInside;

        // ==========================================
        // CHANGE MAGNET COLOUR
        // ==========================================

        if (!isPlatform && sr != null)
        {
            bool interacting = PlayerOneActive || PlayerTwoActive;

            sr.color = interacting
                ? new Color32(255, 255, 255, 255)
                : originalColor;
        }

        Vector2 objectForce = Vector2.zero;

        float m1 = MagnetCharge.ForceMultiplier(true);
        float m2 = MagnetCharge.ForceMultiplier(false);

        // ==========================================
        // PLAYER MAGNETIC EFFECTS
        // ==========================================

        if (spacePressed)
        {
            if (p1Power && playerOne != null && playerOneInside)
            {
                if (pullsPlayerOne)
                    ApplyPlayerPull(playerOne, m1);

                if (pushesPlayerOne)
                    ApplyPlayerPush(playerOne, m1);
            }

            if (p2Power && playerTwo != null && playerTwoInside)
            {
                if (pullsPlayerTwo)
                    ApplyPlayerPull(playerTwo, m2);

                if (pushesPlayerTwo)
                    ApplyPlayerPush(playerTwo, m2);
            }

            // OBJECT MAGNETIC EFFECTS
            if (p1Power && playerOne != null && playerOneInside)
            {
                if (canBePulledByPlayerOne)
                    objectForce += GetPullDirection(playerOne) * m1;

                if (canBePushedByPlayerOne)
                    objectForce += GetPushDirection(playerOne) * m1;
            }

            if (p2Power && playerTwo != null && playerTwoInside)
            {
                if (canBePulledByPlayerTwo)
                    objectForce += GetPullDirection(playerTwo) * m2;

                if (canBePushedByPlayerTwo)
                    objectForce += GetPushDirection(playerTwo) * m2;
            }
        }

        // ==========================================
        // AUTOMATIC PLATFORM RETURN
        // ==========================================

        if (isPlatform && returningToStart)
        {
            ReturnToOriginalPosition();
            return;
        }

        // ==========================================
        // OBJECT MOVEMENT
        // ==========================================

        if (spacePressed && objectForce.sqrMagnitude > 0.001f)
        {
            float mass = Mathf.Max(rb.mass, 0.01f);

            magneticVelocity +=
                objectForce / mass * Time.fixedDeltaTime;
        }
        else
        {
            magneticVelocity = Vector2.MoveTowards(
                magneticVelocity,
                Vector2.zero,
                magneticDrag * Time.fixedDeltaTime
            );
        }

        float speedCap = maxMagneticSpeed * Mathf.Max(
            PlayerOneActive ? m1 : 1f,
            PlayerTwoActive ? m2 : 1f
        );

        magneticVelocity = Vector2.ClampMagnitude(
            magneticVelocity,
            speedCap
        );

        Vector2 movement =
            magneticVelocity * Time.fixedDeltaTime;

        movement = ApplyRailLimits(movement);

        rb.MovePosition(rb.position + movement);

        // Platform sliding sound.
        if ((PlayerOneActive || PlayerTwoActive) &&
            movement.sqrMagnitude > 0.0001f &&
            CompareTag("Ground"))
        {
            Sfx.Loop("platform_slide", "platform_slide_loop", true, 0.3f);
        }

        // ==========================================
        // START RETURN COUNTDOWN
        // ==========================================

        if (isPlatform)
        {
            bool hasMoved =
                Vector2.Distance(rb.position, originalPosition) > 0.05f;

            if (hasMoved)
            {
                returnTimer += Time.fixedDeltaTime;

                if (returnTimer >= returnDelay)
                {
                    returningToStart = true;
                    magneticVelocity = Vector2.zero;
                }
            }
        }
    }

    // ==============================================
    // RETURN TO ORIGINAL POSITION
    // ==============================================

    private void ReturnToOriginalPosition()
    {
        magneticVelocity = Vector2.zero;

        Vector2 difference = originalPosition - rb.position;

        float distance = difference.magnitude;

        float step = returnSpeed * Time.fixedDeltaTime;

        Vector2 movement;

        if (distance <= step || distance < 0.01f)
        {
            movement = difference;
        }
        else
        {
            movement = difference.normalized * step;
        }

        movement = ApplyRailLimits(movement);

        rb.MovePosition(rb.position + movement);

        if (distance <= step || distance < 0.01f)
        {
            returningToStart = false;
            returnTimer = 0f;
            magneticVelocity = Vector2.zero;
            rb.MovePosition(originalPosition);
        }
    }

    // ==============================================
    // PLAYER MAGNETIC EFFECTS
    // ==============================================

    private void ApplyPlayerPull(Rigidbody2D player, float mult = 1f)
    {
        Vector2 direction =
            ((Vector2)transform.position - player.position).normalized;

        player.AddForce(
            direction * magneticForce * mult,
            ForceMode2D.Force
        );
    }

    private void ApplyPlayerPush(Rigidbody2D player, float mult = 1f)
    {
        Vector2 direction =
            (player.position - (Vector2)transform.position).normalized;

        player.AddForce(
            direction * magneticForce * pushForceMultiplier * mult,
            ForceMode2D.Force
        );
    }

    // ==============================================
    // OBJECT MAGNETIC EFFECTS
    // ==============================================

    private Vector2 GetPullDirection(Rigidbody2D player)
    {
        Vector2 direction = player.position - rb.position;

        return direction.sqrMagnitude > 0.001f
            ? direction.normalized * magneticForce
            : Vector2.zero;
    }

    private Vector2 GetPushDirection(Rigidbody2D player)
    {
        Vector2 direction = rb.position - player.position;

        return direction.sqrMagnitude > 0.001f
            ? direction.normalized * magneticForce * pushForceMultiplier
            : Vector2.zero;
    }

    // ==============================================
    // MAGNETIC TRIGGER DETECTION
    // ==============================================

    private void OnTriggerEnter2D(Collider2D other)
    {
        Rigidbody2D attachedBody = other.attachedRigidbody;

        if (attachedBody == playerOne)
        {
            playerOneColliders.Add(other);
            playerOneInside = true;
        }

        if (attachedBody == playerTwo)
        {
            playerTwoColliders.Add(other);
            playerTwoInside = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        Rigidbody2D attachedBody = other.attachedRigidbody;

        if (attachedBody == playerOne)
        {
            playerOneColliders.Remove(other);
            playerOneInside = playerOneColliders.Count > 0;
        }

        if (attachedBody == playerTwo)
        {
            playerTwoColliders.Remove(other);
            playerTwoInside = playerTwoColliders.Count > 0;
        }
    }

    // ==============================================
    // COLLISION DETECTION
    // ==============================================

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.rigidbody == null ||
            collision.rigidbody.GetComponent<Player>() == null)
        {
            PlayImpactSfx(magneticVelocity.magnitude);
        }

        if (collision.collider.CompareTag("IgnoreCollisions"))
        {
            magneticVelocity = Vector2.zero;
        }

        HandlePlatformCollision(collision);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        HandlePlatformCollision(collision);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        Rigidbody2D player = collision.rigidbody;

        if (player != null)
        {
            playersStandingOnPlatform.Remove(player);
        }
    }

    // ==============================================
    // PLATFORM PASSENGER DETECTION
    // ==============================================

    private void HandlePlatformCollision(Collision2D collision)
    {
        if (!carryPlayers || !CompareTag("Ground"))
            return;

        Rigidbody2D player = collision.rigidbody;

        if (player != playerOne && player != playerTwo)
            return;

        Collider2D playerCollider = collision.collider;
        Collider2D platformCollider = collision.otherCollider;

        if (playerCollider == null || platformCollider == null)
            return;

        float platformTop = platformCollider.bounds.max.y;
        float playerBottom = playerCollider.bounds.min.y;

        bool standingOnTop =
            playerBottom >= platformTop - 0.15f &&
            player.position.y > rb.position.y;

        if (standingOnTop)
        {
            playersStandingOnPlatform.Add(player);
        }
        else
        {
            playersStandingOnPlatform.Remove(player);
        }
    }

    // ==============================================
    // CARRY PLAYERS
    // ==============================================

    private void CarryStandingPlayers(Vector2 movement)
    {
        if (movement.sqrMagnitude < 1e-10f) return;

        playersStandingOnPlatform.RemoveWhere(
            player => player == null
        );

        foreach (Rigidbody2D player in playersStandingOnPlatform)
        {
            if (player != null)
            {
                player.position += movement;
            }
        }
    }
}
