
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class Player : MonoBehaviour
{
    [Header("Player Settings")]
    public bool isPlayerOne = true;

    [Header("Movement")]
    public float maxSpeed = 7f;
    public float groundAcceleration = 65f;
    public float groundDeceleration = 75f;
    public float airAcceleration = 35f;
    public float airDeceleration = 15f;

    [Header("Jump")]
    public float jumpPower = 18f;
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.15f;

    [Header("Gravity")]
    public float jumpGravityMultiplier = 1.9f;
    public float fallGravityMultiplier = 2.2f;

    [Header("Ground Detection")]
    public float groundNormalThreshold = 0.6f;

    private Rigidbody2D rb;

    private float movementInput;
    private float coyoteCounter;
    private float jumpBufferCounter;
    private float baseGravityScale;
    public bool clashing = false; //disable collisions if clashing enemy

    private readonly HashSet<Collider2D> groundColliders =
        new HashSet<Collider2D>();

    public bool IsGrounded => groundColliders.Count > 0;

    // Ses: havada geçen süre (iniş sesi) ve adım sesi zamanlaması
    private float sfxAirTime;
    private float sfxNextStep;
    private bool sfxStepAlt;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        baseGravityScale = rb.gravityScale;

        IgnoreCollisionsWithTag("Player");
        IgnoreCollisionsWithTag("IgnoreCollisions");

        rb.freezeRotation = true;
    }

    private void Update()
    {
        if (PauseMenu.Paused) return; // menü açıkken tuşlar karaktere gitmesin
        movementInput = 0f;

        if (Keyboard.current == null) { } // klavye yoksa yalnızca oyun kolu okunur
        // PLAYER ONE
        else if (isPlayerOne)
        {
            if (Keyboard.current.aKey.isPressed)
                movementInput = -1f;

            if (Keyboard.current.dKey.isPressed)
                movementInput = 1f;

            if (Keyboard.current.wKey.wasPressedThisFrame)
                RegisterJump();
        }

        // PLAYER TWO
        else
        {
            if (Keyboard.current.leftArrowKey.isPressed)
                movementInput = -1f;

            if (Keyboard.current.rightArrowKey.isPressed)
                movementInput = 1f;

            if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                RegisterJump();
        }

        // Oyun kolu (klavyeyle birlikte çalışır)
        float padX = PadInput.MoveX(isPlayerOne);
        if (padX != 0f) movementInput = padX;
        if (PadInput.JumpDown(isPlayerOne)) RegisterJump();

        // Jump buffering
        if (jumpBufferCounter > 0f)
            jumpBufferCounter -= Time.deltaTime;

        // Coyote time
        if (IsGrounded)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter -= Time.deltaTime;
    }

    private void FixedUpdate()
    {
        HandleMovement();
        HandleJump();
        HandleGravity();
        HandleSfx();
    }

    // İniş ve adım sesleri
    private void HandleSfx()
    {
        if (IsGrounded)
        {
            if (sfxAirTime > 0.2f && Time.timeSinceLevelLoad > 1f)
            {
                Sfx.Play("land_pit", 0.5f);
            }
            sfxAirTime = 0f;

            if (Mathf.Abs(movementInput) > 0.01f &&
                Mathf.Abs(rb.linearVelocity.x) > 1.5f &&
                Time.time >= sfxNextStep)
            {
                sfxNextStep = Time.time + 0.28f;
                sfxStepAlt = !sfxStepAlt;
                Sfx.Play(sfxStepAlt ? "step_tick_1" : "step_tick_2", 0.25f);
            }
        }
        else
        {
            sfxAirTime += Time.fixedDeltaTime;
        }
    }

    // MOVEMENT

    private void HandleMovement()
    {
        float targetSpeed = movementInput * maxSpeed;

        float acceleration;

        if (IsGrounded)
        {
            acceleration = Mathf.Abs(movementInput) > 0.01f
                ? groundAcceleration
                : groundDeceleration;
        }
        else
        {
            acceleration = Mathf.Abs(movementInput) > 0.01f
                ? airAcceleration
                : airDeceleration;
        }

        float newVelocityX = Mathf.MoveTowards(
            rb.linearVelocity.x,
            targetSpeed,
            acceleration * Time.fixedDeltaTime
        );

        rb.linearVelocity = new Vector2(
            newVelocityX,
            rb.linearVelocity.y
        );
    }

    // JUMPING

    private void RegisterJump()
    {
        jumpBufferCounter = jumpBufferTime;
    }

    private void HandleJump()
    {
        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            rb.linearVelocity = new Vector2(
                rb.linearVelocity.x,
                jumpPower
            );

            jumpBufferCounter = 0f;
            coyoteCounter = 0f;

            groundColliders.Clear();

            Sfx.Play("jump_boing", 0.5f);
        }
    }

    // GRAVITY

    private void HandleGravity()
    {
        if (rb.linearVelocity.y < 0f)
        {
            // Faster descent
            rb.gravityScale =
                baseGravityScale * fallGravityMultiplier;
        }
        else
        {
            // Faster ascent and quicker arrival at jump peak
            rb.gravityScale =
                baseGravityScale * jumpGravityMultiplier;
        }
    }

    // GROUND DETECTION

    private void OnCollisionStay2D(Collision2D collision)
    {
        bool touchingGround = false;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint2D contact = collision.GetContact(i);

            if (contact.normal.y >= groundNormalThreshold)
            {
                touchingGround = true;
                break;
            }
        }

        if (touchingGround)
            groundColliders.Add(collision.collider);
        else
            groundColliders.Remove(collision.collider);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        groundColliders.Remove(collision.collider);
    }

    // COLLISION IGNORING

    private void IgnoreCollisionsWithTag(string tag) // yo
    {
        GameObject[] objects = GameObject.FindGameObjectsWithTag(tag);

        Collider2D[] myColliders = GetComponents<Collider2D>();

        foreach (GameObject obj in objects)
        {
            if (obj == gameObject)
                continue;

            Collider2D[] otherColliders =
                obj.GetComponents<Collider2D>();

            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D otherCol in otherColliders)
                {
                    if (myCol != null && otherCol != null)
                    {
                        Physics2D.IgnoreCollision(
                            myCol,
                            otherCol,
                            true
                        );
                    }
                }
            }
        }
    }

    // Sahnedeki birinci ya da ikinci oyuncuyu bulur.
    // Inspector'da oyuncu referansı bağlanmamış bileşenler (ör. prefab'dan konan objeler) bunu kullanır.
    public static Player FindInScene(bool playerOne)
    {
        foreach (var p in FindObjectsByType<Player>(FindObjectsSortMode.None))
            if (p.isPlayerOne == playerOne)
                return p;
        return null;
    }
}
