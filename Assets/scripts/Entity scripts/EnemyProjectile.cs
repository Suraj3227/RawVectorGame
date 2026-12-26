using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyProjectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private float damage = 15f;
    [SerializeField] private float speed = 9f;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private float gravityScale = 0f; // Raise (~1.5) for a thrown arc
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private bool rotateTowardVelocity = true;

    private Rigidbody2D rb;
    private bool hasHit;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = gravityScale;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        Collider2D col = GetComponent<Collider2D>();
        if (col == null)
        {
            Debug.LogWarning($"{name}: EnemyProjectile needs a Collider2D set to Is Trigger.", this);
        }
        else if (!col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    void Start()
    {
        if (lifetime > 0f)
        {
            Destroy(gameObject, lifetime);
        }
    }

    public void Launch(Vector2 direction, float arcUpwardBoost = 0f)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = gravityScale;

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        rb.linearVelocity = dir * speed + Vector2.up * arcUpwardBoost;
        UpdateRotation();
    }

    void FixedUpdate()
    {
        if (rotateTowardVelocity)
        {
            UpdateRotation();
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit) return;

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            if (!playerHealth.IsDead)
            {
                playerHealth.TakeDamage(damage);
                hasHit = true;
                Destroy(gameObject);
            }
            return;
        }

        if ((obstacleLayer.value & (1 << other.gameObject.layer)) != 0)
        {
            hasHit = true;
            Destroy(gameObject);
        }
    }

    private void UpdateRotation()
    {
        if (!rotateTowardVelocity || rb == null || rb.linearVelocity.sqrMagnitude < 0.001f) return;

        float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
