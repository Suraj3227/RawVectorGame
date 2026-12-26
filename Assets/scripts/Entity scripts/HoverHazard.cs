using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class HoverHazard : MonoBehaviour
{
    [Header("Hover Motion")]
    [SerializeField] private float hoverAmplitude = 0.6f;
    [SerializeField] private float hoverSpeed = 2f;
    [SerializeField] private float horizontalAmplitude = 0f;
    [SerializeField] private float horizontalSpeed = 1f;
    [SerializeField] private bool randomizePhase = false;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Damage")]
    [SerializeField] private float damage = 20f;
    [SerializeField] private bool continuousContactDamage = true;

    [Header("Knockback")]
    [SerializeField] private bool enableKnockback = true;
    [SerializeField] private float knockbackForce = 8f;
    [SerializeField] private float upwardBias = 0.3f;

    [Header("Stun")]
    [SerializeField] private float stunDuration = 1f;

    private Rigidbody2D rb;
    private Vector2 startPosition;
    private float elapsed;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        startPosition = rb.position;

        Collider2D col = GetComponent<Collider2D>();
        if (col == null)
        {
            Debug.LogWarning($"{name}: HoverHazard needs a Collider2D (CircleCollider2D or BoxCollider2D) set to Is Trigger.", this);
        }
        else if (!col.isTrigger)
        {
            col.isTrigger = true;
        }

        if (randomizePhase)
        {
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        }
    }

    void FixedUpdate()
    {
        elapsed += Time.fixedDeltaTime;

        float offsetX = Mathf.Sin(elapsed * horizontalSpeed + phaseOffset) * horizontalAmplitude;
        float offsetY = Mathf.Sin(elapsed * hoverSpeed + phaseOffset) * hoverAmplitude;
        rb.MovePosition(startPosition + new Vector2(offsetX, offsetY));
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryDamage(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (continuousContactDamage)
        {
            TryDamage(other);
        }
    }

    private void TryDamage(Collider2D other)
    {
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health == null || health.IsDead) return;

        float healthBefore = health.CurrentHealth;
        health.TakeDamage(damage);

        // if (health.CurrentHealth < healthBefore && enableKnockback)
        // {
        //     ApplyKnockback(other, health.transform);
        // }
        if (health.CurrentHealth < healthBefore)
        {
            if (stunDuration > 0f)
            {
                CharacterStun targetStun = other.GetComponentInParent<CharacterStun>();
                targetStun?.ApplyStun(stunDuration);
            }

            if (enableKnockback)
            {
                ApplyKnockback(other, health.transform);
            }
        }
    }

    private void ApplyKnockback(Collider2D other, Transform healthTransform)
    {
        Rigidbody2D targetRb = other.attachedRigidbody;
        if (targetRb == null)
        {
            targetRb = healthTransform.GetComponent<Rigidbody2D>();
        }
        if (targetRb == null) return;

        Vector2 pushDir = targetRb.position - rb.position;
        pushDir = pushDir.sqrMagnitude < 0.0001f ? Vector2.up : pushDir.normalized;

        Vector2 biased = pushDir + Vector2.up * upwardBias;
        pushDir = biased.sqrMagnitude < 0.0001f ? Vector2.up : biased.normalized;

        targetRb.linearVelocity = pushDir * knockbackForce;
    }

    void OnDrawGizmosSelected()
    {
        Vector2 center = Application.isPlaying ? startPosition : (Vector2)transform.position;
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);

        if (hoverAmplitude > 0f)
        {
            Gizmos.DrawLine(center + Vector2.down * hoverAmplitude, center + Vector2.up * hoverAmplitude);
        }
        if (horizontalAmplitude > 0f)
        {
            Gizmos.DrawLine(center + Vector2.left * horizontalAmplitude, center + Vector2.right * horizontalAmplitude);
        }
    }
}
