using UnityEngine;

public class Aldous : EquipmentBase
{
    [Header("Stack Settings")]
    [SerializeField] private int maxStacks = 100;
    [SerializeField] private float stacksPerHit = 8f;
    [SerializeField] private float fullChargeDuration = 45f;
    [SerializeField] private bool resetStacksOnUnequip = false;

    [Header("Stance Effects (While Active)")]
    [SerializeField, Range(0f, 0.95f)] private float damageReduction = 0.4f;
    [SerializeField, Range(0f, 0.95f)] private float moveSpeedPenalty = 0.2f;
    [SerializeField] private int damageModifierPriority = -10;

    [Header("Punch Settings")]
    [SerializeField] private float punchRange = 2.5f;
    [SerializeField] private float castDelay = 0.2f;
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private bool damageBasedOnMaxHealth = true;
    [SerializeField] private bool refundStacksOnCancel = false;

    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private bool stanceActive;

    private float stackProgress;
    private int lastReportedStacks;

    private bool isCasting;
    private float castTimer;
    private int committedStacks;
    private EnemyHealth lockedTarget;
    private Collider2D lockedCollider;

    public override bool ShowCharges => true;
    public override int CurrentCharges => Mathf.Clamp(Mathf.FloorToInt(stackProgress + 0.0001f), 0, maxStacks);

    public override void Initialize(Rigidbody2D rb, Camera cam)
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        base.Initialize(rb, cam);
        playerMovement = rb != null ? rb.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();
        playerHealth = rb != null ? rb.GetComponent<PlayerHealth>() : GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
        }

        if (isEquipped && isActiveAndEnabled && (playerHealth == null || !playerHealth.IsDead))
        {
            ApplyStanceEffects();
        }
    }

    public override void OnEquip()
    {
        base.OnEquip();
        if (isActiveAndEnabled && (playerHealth == null || !playerHealth.IsDead))
        {
            ApplyStanceEffects();
        }
        lastReportedStacks = CurrentCharges;
        NotifyItemChanged();
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        CancelCast();
        RemoveStanceEffects();

        if (resetStacksOnUnequip)
        {
            ResetStacks();
        }
    }

    public override void OnStunned(float duration)
    {
        CancelCast();
    }

    void OnEnable()
    {
        if (isEquipped && (playerHealth == null || !playerHealth.IsDead))
        {
            ApplyStanceEffects();
        }
    }

    void OnDisable()
    {
        CancelCast();
        RemoveStanceEffects();
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        RemoveStanceEffects();
    }

    public override void OnPrimaryDown()
    {
        if (!isEquipped || isCasting || Time.timeScale <= 0f) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (CurrentCharges <= 0) return;

        Vector2 origin = GetOrigin();
        if (!TryFindClosestTarget(origin, out EnemyHealth target, out Collider2D targetCollider))
        {
            return;
        }

        isCasting = true;
        castTimer = castDelay;
        committedStacks = CurrentCharges;
        lockedTarget = target;
        lockedCollider = targetCollider;

        ResetStacks();

        Debug.Log($"Winding up punch ({committedStacks} stacks) on {target.name}...");
    }

    void Update()
    {
        if (!isEquipped || (playerHealth != null && playerHealth.IsDead)) return;

        if (isCasting)
        {
            castTimer -= Time.deltaTime;
            if (castTimer <= 0f)
            {
                ResolvePunch();
            }
            return;
        }

        if (stackProgress < maxStacks && fullChargeDuration > 0f)
        {
            float stacksPerSecond = maxStacks / fullChargeDuration;
            stackProgress = Mathf.Min(maxStacks, stackProgress + stacksPerSecond * Time.deltaTime);

            int current = CurrentCharges;
            if (current != lastReportedStacks)
            {
                lastReportedStacks = current;
                NotifyItemChanged();
            }
        }
    }

    private float ModifyDamage(float incomingDamage, float currentHealth, float maxHealth)
    {
        return incomingDamage * (1f - Mathf.Clamp01(damageReduction));
    }

    private void HandleDamageTaken(float damageTaken)
    {
        if (!isEquipped || stacksPerHit <= 0f || stackProgress >= maxStacks) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        stackProgress = Mathf.Min(maxStacks, stackProgress + stacksPerHit);

        int current = CurrentCharges;
        if (current != lastReportedStacks)
        {
            lastReportedStacks = current;
            NotifyItemChanged();
        }
    }

    private void HandlePlayerDeath()
    {
        ClearCast();
        RemoveStanceEffects();
    }

    private void ApplyStanceEffects()
    {
        if (stanceActive) return;

        stanceActive = true;
        playerMovement?.SetSpeedMultiplier(this, 1f - Mathf.Clamp01(moveSpeedPenalty));

        if (playerHealth != null)
        {
            playerHealth.AddDamageModifier(ModifyDamage, damageModifierPriority);
            playerHealth.OnDamageTaken += HandleDamageTaken;
        }
    }

    private void RemoveStanceEffects()
    {
        if (!stanceActive) return;

        stanceActive = false;
        playerMovement?.RemoveSpeedMultiplier(this);

        if (playerHealth != null)
        {
            playerHealth.RemoveDamageModifier(ModifyDamage);
            playerHealth.OnDamageTaken -= HandleDamageTaken;
        }
    }

    private void ResolvePunch()
    {
        EnemyHealth target = lockedTarget;
        Collider2D targetCollider = lockedCollider;
        int stacksUsed = committedStacks;

        ClearCast();

        if (target == null || target.IsDead || targetCollider == null)
        {
            Debug.Log("Punch missed - target is gone.");
            return;
        }

        Vector2 origin = GetOrigin();
        Vector2 closestPoint = targetCollider.ClosestPoint(origin);
        if (Vector2.Distance(origin, closestPoint) > punchRange)
        {
            Debug.Log("Punch missed - target left range.");
            return;
        }

        float baseHp = damageBasedOnMaxHealth ? target.MaxHealth : target.CurrentHealth;
        float damage = baseHp * (stacksUsed / 100f);

        target.TakeDamage(damage);

        Debug.Log($"Punch hit {target.name} for {target.LastDamageDealt:F1} ({damage:F1} raw, {stacksUsed}% of {(damageBasedOnMaxHealth ? "Max" : "Current")} HP).");
    }

    private bool TryFindClosestTarget(Vector2 origin, out EnemyHealth bestTarget, out Collider2D bestCollider)
    {
        bestTarget = null;
        bestCollider = null;

        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, punchRange, enemyLayer);
        float bestSqrDist = float.MaxValue;

        foreach (Collider2D hit in hits)
        {
            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead || enemy.IsUntargetable) continue;

            float sqrDist = (hit.ClosestPoint(origin) - origin).sqrMagnitude;
            if (sqrDist < bestSqrDist)
            {
                bestSqrDist = sqrDist;
                bestTarget = enemy;
                bestCollider = hit;
            }
        }

        return bestTarget != null;
    }

    private void ResetStacks()
    {
        stackProgress = 0f;
        lastReportedStacks = 0;
        NotifyItemChanged();
    }

    private void CancelCast()
    {
        if (isCasting && refundStacksOnCancel && committedStacks > 0)
        {
            stackProgress = Mathf.Min(maxStacks, stackProgress + committedStacks);
            lastReportedStacks = CurrentCharges;
            NotifyItemChanged();
        }

        ClearCast();
    }

    private void ClearCast()
    {
        isCasting = false;
        castTimer = 0f;
        committedStacks = 0;
        lockedTarget = null;
        lockedCollider = null;
    }

    private Vector2 GetOrigin()
    {
        return playerRb != null ? playerRb.position : (Vector2)transform.position;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 center = playerRb != null ? (Vector3)playerRb.position : transform.position;
        Gizmos.color = isCasting ? Color.red : new Color(1f, 0.7f, 0.1f, 0.85f);
        Gizmos.DrawWireSphere(center, punchRange);
    }
}