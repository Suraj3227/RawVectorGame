using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Horizontal Movement")]
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float groundAcceleration = 55f;
    [SerializeField] private float groundDeceleration = 60f;
    [SerializeField] private float momentumGroundDecay = 8f;
    [SerializeField] private float airAcceleration = 25f;
    [SerializeField] private float airDeceleration = 2f;

    [Header("Jump")]
    [SerializeField] private float jumpVelocity = 12f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;
    [SerializeField] private float jumpCutMultiplier = 0.5f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.4f, 0.12f);
    [SerializeField] private LayerMask groundLayer;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    public float CurrentMoveSpeed => moveSpeed * GetSpeedMultiplier();

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private ContactFilter2D groundFilter;
    private readonly List<Collider2D> groundResults = new List<Collider2D>();
    private readonly Dictionary<object, float> speedMultipliers = new Dictionary<object, float>();

    private float moveInput;
    private bool isGrounded;
    private float coyoteCounter;
    private float jumpBufferCounter;
    private bool hasJumped;
    private bool jumpCutPending;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (Collider2D col in colliders)
        {
            if (!col.isTrigger)
            {
                bodyCollider = col;
                break;
            }
        }

        groundFilter = new ContactFilter2D();
        groundFilter.SetLayerMask(groundLayer);
        groundFilter.useTriggers = false;
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        ReadInput();
        UpdateFacing();
    }

    void FixedUpdate()
    {
        UpdateGroundState();
        UpdateHorizontalVelocity();
        UpdateJump();
    }

    public void SetSpeedMultiplier(object source, float multiplier)
    {
        if (source == null) return;
        speedMultipliers[source] = Mathf.Max(0f, multiplier);
    }

    public void RemoveSpeedMultiplier(object source)
    {
        if (source == null) return;
        speedMultipliers.Remove(source);
    }

    private float GetSpeedMultiplier()
    {
        float combined = 1f;
        foreach (float mult in speedMultipliers.Values)
        {
            combined *= mult;
        }
        return combined;
    }

    private void ReadInput()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null)
        {
            moveInput = 0f;
            return;
        }

        float right = (kb.dKey.isPressed || kb.rightArrowKey.isPressed) ? 1f : 0f;
        float left = (kb.aKey.isPressed || kb.leftArrowKey.isPressed) ? 1f : 0f;
        moveInput = right - left;

        if (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
        {
            jumpBufferCounter = jumpBufferTime;
        }

        if ((kb.spaceKey.wasReleasedThisFrame || kb.wKey.wasReleasedThisFrame || kb.upArrowKey.wasReleasedThisFrame)
            && hasJumped && rb.linearVelocityY > 0f)
        {
            jumpCutPending = true;
        }
    }

    private void UpdateFacing()
    {
        if (spriteRenderer == null || Mathf.Abs(moveInput) < 0.01f) return;
        spriteRenderer.flipX = moveInput < 0f;
    }

    private void UpdateGroundState()
    {
        Vector2 checkCenter = GetGroundCheckCenter();
        groundFilter.SetLayerMask(groundLayer);
        int count = Physics2D.OverlapBox(checkCenter, groundCheckSize, 0f, groundFilter, groundResults);
        isGrounded = false;

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = groundResults[i];
            if (hit != null && !hit.transform.IsChildOf(transform) && hit.gameObject != gameObject)
            {
                isGrounded = true;
                break;
            }
        }

        if (isGrounded)
        {
            coyoteCounter = coyoteTime;
            if (rb.linearVelocityY <= 0.05f)
            {
                hasJumped = false;
            }
        }
        else
        {
            coyoteCounter = Mathf.Max(0f, coyoteCounter - Time.fixedDeltaTime);
        }

        if (jumpBufferCounter > 0f)
        {
            jumpBufferCounter = Mathf.Max(0f, jumpBufferCounter - Time.fixedDeltaTime);
        }
    }

    private void UpdateHorizontalVelocity()
    {
        float currentX = rb.linearVelocityX;
        bool hasInput = Mathf.Abs(moveInput) > 0.01f;
        float targetX = moveInput * CurrentMoveSpeed;

        if (isGrounded)
        {
            if (hasInput)
            {
                bool exceedingInSameDir = Mathf.Sign(currentX) == Mathf.Sign(targetX) && Mathf.Abs(currentX) > Mathf.Abs(targetX);
                float rate = exceedingInSameDir ? momentumGroundDecay : groundAcceleration;
                rb.linearVelocityX = Mathf.MoveTowards(currentX, targetX, rate * Time.fixedDeltaTime);
            }
            else
            {
                rb.linearVelocityX = Mathf.MoveTowards(currentX, 0f, groundDeceleration * Time.fixedDeltaTime);
            }
        }
        else
        {
            if (hasInput)
            {
                bool exceedingInSameDir = Mathf.Sign(currentX) == Mathf.Sign(targetX) && Mathf.Abs(currentX) > Mathf.Abs(targetX);
                if (!exceedingInSameDir)
                {
                    rb.linearVelocityX = Mathf.MoveTowards(currentX, targetX, airAcceleration * Time.fixedDeltaTime);
                }
            }
            else
            {
                rb.linearVelocityX = Mathf.MoveTowards(currentX, 0f, airDeceleration * Time.fixedDeltaTime);
            }
        }
    }

    private void UpdateJump()
    {
        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            rb.linearVelocityY = jumpVelocity;
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
            hasJumped = true;
            jumpCutPending = false;
        }
        else if (jumpCutPending)
        {
            if (rb.linearVelocityY > 0f)
            {
                rb.linearVelocityY *= jumpCutMultiplier;
            }
            jumpCutPending = false;
        }
    }

    private Vector2 GetGroundCheckCenter()
    {
        if (groundCheck != null)
        {
            return groundCheck.position;
        }

        if (bodyCollider != null)
        {
            Bounds b = bodyCollider.bounds;
            return new Vector2(b.center.x, b.min.y);
        }

        return rb.position;
    }

    void OnDrawGizmosSelected()
    {
        Vector2 center;
        if (groundCheck != null)
        {
            center = groundCheck.position;
        }
        else if (bodyCollider != null)
        {
            Bounds b = bodyCollider.bounds;
            center = new Vector2(b.center.x, b.min.y);
        }
        else
        {
            center = transform.position;
        }

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireCube(center, groundCheckSize);
    }
}