using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrolShooter : MonoBehaviour
{
    [Header("Patrol Area")]
    [Tooltip("Optional. If both are assigned, enemy patrols between their X positions (cached on Awake).")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [SerializeField] private float patrolLeftDistance = 3f;
    [SerializeField] private float patrolRightDistance = 3f;
    [SerializeField] private float patrolSpeed = 2.5f;
    [SerializeField] private float waitAtEdgeDuration = 0.4f;
    [SerializeField] private bool startMovingRight = true;

    [Header("Detection")]
    [SerializeField] private float detectionRange = 7f;
    [SerializeField] private float loseRangeBuffer = 0.5f;
    [SerializeField] private LayerMask playerLayer = ~0;
    [SerializeField] private bool requireLineOfSight = false;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Projectile Attack")]
    [SerializeField] private EnemyProjectile projectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float throwWindup = 0.35f;
    [SerializeField] private float attackCooldown = 1.5f;
    [Tooltip("Add upward velocity (~2–4) if your projectile prefab uses gravityScale > 0 for an arc throw.")]
    [SerializeField] private float arcUpwardBoost = 0f;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;

    private float minX;
    private float maxX;
    private bool movingRight;
    private float edgeWaitTimer;

    private bool isEngaged;
    private bool isWindingUp;
    private float windupTimer;
    private float cooldownTimer;
    private Transform currentTarget;

    private float firePointBaseLocalX;
    private bool hasFirePoint;
    private readonly List<Collider2D> overlapResults = new List<Collider2D>();

    private CharacterStun stun;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        stun = GetComponent<CharacterStun>();

        enemyHealth = GetComponent<EnemyHealth>();

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (firePoint != null)
        {
            firePointBaseLocalX = Mathf.Abs(firePoint.localPosition.x);
            hasFirePoint = true;
        }

        if (pointA != null && pointB != null)
        {
            minX = Mathf.Min(pointA.position.x, pointB.position.x);
            maxX = Mathf.Max(pointA.position.x, pointB.position.x);
        }
        else
        {
            minX = rb.position.x - Mathf.Abs(patrolLeftDistance);
            maxX = rb.position.x + Mathf.Abs(patrolRightDistance);
        }

        movingRight = startMovingRight;
        FaceDirection(movingRight ? 1f : -1f);
    }

    void FixedUpdate()
    {
        if (enemyHealth != null && enemyHealth.IsDead)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        if (stun != null && stun.IsStunned)
        {
            isWindingUp = false;
            rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 8f * Time.fixedDeltaTime), rb.linearVelocity.y);
            return;
        }

        float checkRange = isEngaged ? detectionRange + loseRangeBuffer : detectionRange;
        Transform target = FindPlayerInRange(checkRange);

        if (target != null)
        {
            isEngaged = true;
            currentTarget = target;
            AttackTick(target);
        }
        else
        {
            if (isEngaged)
            {
                isEngaged = false;
                currentTarget = null;
                isWindingUp = false;
            }

            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.fixedDeltaTime;
            }

            PatrolTick();
        }
    }

    private void AttackTick(Transform target)
    {
        // Pause horizontal movement while throwing
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        float deltaX = target.position.x - rb.position.x;
        if (Mathf.Abs(deltaX) > 0.05f)
        {
            FaceDirection(Mathf.Sign(deltaX));
        }

        if (!isWindingUp)
        {
            cooldownTimer -= Time.fixedDeltaTime;
            if (cooldownTimer <= 0f)
            {
                isWindingUp = true;
                windupTimer = throwWindup;
            }
        }
        else
        {
            windupTimer -= Time.fixedDeltaTime;
            if (windupTimer <= 0f)
            {
                ThrowProjectile(target);
                isWindingUp = false;
                cooldownTimer = attackCooldown;
            }
        }
    }

    private void PatrolTick()
    {
        if (edgeWaitTimer > 0f)
        {
            edgeWaitTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (maxX - minX < 0.05f)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (movingRight && rb.position.x >= maxX)
        {
            movingRight = false;
            edgeWaitTimer = waitAtEdgeDuration;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (!movingRight && rb.position.x <= minX)
        {
            movingRight = true;
            edgeWaitTimer = waitAtEdgeDuration;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float dirX = movingRight ? 1f : -1f;
        rb.linearVelocity = new Vector2(dirX * patrolSpeed, rb.linearVelocity.y);
        FaceDirection(dirX);
    }

    private Transform FindPlayerInRange(float range)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(playerLayer);
        filter.useTriggers = true;

        int count = Physics2D.OverlapCircle(rb.position, range, filter, overlapResults);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapResults[i];
            if (col == null) continue;

            PlayerHealth health = col.GetComponentInParent<PlayerHealth>();
            if (health == null || health.IsDead || health.IsUntargetable) continue;

            if (requireLineOfSight && !HasLineOfSight(health.transform.position))
            {
                continue;
            }

            return health.transform;
        }

        return null;
    }

    private bool HasLineOfSight(Vector2 targetPos)
    {
        Vector2 origin = hasFirePoint ? (Vector2)firePoint.position : rb.position;
        Vector2 toTarget = targetPos - origin;
        float dist = toTarget.magnitude;
        if (dist < 0.001f) return true;

        RaycastHit2D hit = Physics2D.Raycast(origin, toTarget / dist, dist, obstacleLayer);
        return hit.collider == null;
    }

    private void ThrowProjectile(Transform target)
    {
        if (projectilePrefab == null || target == null) return;

        Vector2 spawnPos = hasFirePoint ? (Vector2)firePoint.position : rb.position;
        Vector2 dir = (Vector2)target.position - spawnPos;

        EnemyProjectile proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        proj.Launch(dir, arcUpwardBoost);
    }

    private void FaceDirection(float dirX)
    {
        bool facingLeft = dirX < 0f;

        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = facingLeft;
        }

        if (hasFirePoint)
        {
            Vector3 lp = firePoint.localPosition;
            lp.x = facingLeft ? -firePointBaseLocalX : firePointBaseLocalX;
            firePoint.localPosition = lp;
        }
    }

    void OnDrawGizmosSelected()
    {
        float drawMinX;
        float drawMaxX;
        float drawY = transform.position.y;

        if (Application.isPlaying)
        {
            drawMinX = minX;
            drawMaxX = maxX;
        }
        else if (pointA != null && pointB != null)
        {
            drawMinX = Mathf.Min(pointA.position.x, pointB.position.x);
            drawMaxX = Mathf.Max(pointA.position.x, pointB.position.x);
        }
        else
        {
            drawMinX = transform.position.x - Mathf.Abs(patrolLeftDistance);
            drawMaxX = transform.position.x + Mathf.Abs(patrolRightDistance);
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(drawMinX, drawY, 0f), new Vector3(drawMaxX, drawY, 0f));
        Gizmos.DrawWireSphere(new Vector3(drawMinX, drawY, 0f), 0.15f);
        Gizmos.DrawWireSphere(new Vector3(drawMaxX, drawY, 0f), 0.15f);

        Gizmos.color = isEngaged ? Color.red : new Color(1f, 0.7f, 0.1f, 0.75f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}