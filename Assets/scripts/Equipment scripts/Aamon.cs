using UnityEngine;

public class Aamon : EquipmentBase
{
    private enum State
    {
        Ready,
        Camouflaged,
        GracePeriod,
        Cooldown
    }

    [Header("Camouflage")]
    [SerializeField] private float camouflageDuration = 4f;
    [SerializeField] private float postCamoGraceDuration = 1f;
    [SerializeField] private float moveSpeedBoost = 0.30f;
    [SerializeField] private float cooldownDuration = 8f;
    [SerializeField] private bool startCooldownOnCast = false;
    [SerializeField] private bool cancelCamoOnUnequip = false;

    [Header("Stacks & Strike")]
    [SerializeField] private int maxStacks = 5;
    [SerializeField] private float damagePerStack = 8f;
    [SerializeField, Range(0f, 1f)] private float healRatio = 0.6f;
    [SerializeField] private float attackRange = 3f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer playerSpriteRenderer;
    [SerializeField, Range(0.05f, 1f)] private float camouflageAlpha = 0.4f;

    public bool IsCamouflaged => state == State.Camouflaged;
    public bool IsInGracePeriod => state == State.GracePeriod;
    public bool IsOnCooldown => state == State.Cooldown;
    public int CurrentStacks => Mathf.Clamp(Mathf.FloorToInt(stackProgress + 0.0001f), 0, maxStacks);
    public int MaxStacks => maxStacks;
    public float CooldownRemaining => cooldownTimer;
    public float CooldownNormalized => cooldownDuration > 0f ? Mathf.Clamp01(cooldownTimer / cooldownDuration) : 0f;

    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;

    private State state = State.Ready;
    private float stateTimer;
    private float cooldownTimer;
    private float stackProgress;

    private bool effectsActive;
    private bool alphaApplied;
    private float savedAlpha = 1f;

    private State lastReportedState = (State)(-1);
    private int lastReportedCharges = int.MinValue;

    public override bool ShowCharges => state != State.Ready;
    public override int CurrentCharges =>
        state == State.Cooldown ? Mathf.CeilToInt(cooldownTimer) : CurrentStacks;

    public override void Initialize(Rigidbody2D rb, Camera cam)
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        base.Initialize(rb, cam);

        playerMovement = rb != null ? rb.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();
        playerHealth = rb != null ? rb.GetComponent<PlayerHealth>() : GetComponentInParent<PlayerHealth>();

        if (playerSpriteRenderer == null && rb != null)
        {
            playerSpriteRenderer = rb.GetComponentInChildren<SpriteRenderer>();
        }

        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
        }

        RefreshUI(true);
    }

    public override void OnEquip()
    {
        base.OnEquip();
        RefreshUI(true);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();

        if (cancelCamoOnUnequip && state == State.Camouflaged)
        {
            RemoveCamouflageEffects();
            state = State.GracePeriod;
            stateTimer = postCamoGraceDuration;
            RefreshUI(true);
        }
    }

    public override void OnPrimaryDown()
    {
        if (!isEquipped || (playerHealth != null && playerHealth.IsDead)) return;

        if (state == State.Ready)
        {
            EnterCamouflage();
            return;
        }

        if (state == State.Camouflaged || state == State.GracePeriod)
        {
            if (CurrentStacks <= 0) return;

            if (!TryFindClosestTarget(GetOrigin(), out EnemyHealth target)) return;

            ExecuteStrike(target);
        }
    }

    void Update()
    {
        switch (state)
        {
            case State.Camouflaged:
                TickCooldownIfActive();
                stateTimer -= Time.deltaTime;

                if (camouflageDuration > 0f)
                {
                    float stacksPerSecond = maxStacks / camouflageDuration;
                    stackProgress = Mathf.Min(maxStacks, stackProgress + stacksPerSecond * Time.deltaTime);
                }
                else
                {
                    stackProgress = maxStacks;
                }

                if (stateTimer <= 0f)
                {
                    stackProgress = maxStacks;
                    RemoveCamouflageEffects();
                    state = State.GracePeriod;
                    stateTimer = postCamoGraceDuration;
                }

                RefreshUI(false);
                break;

            case State.GracePeriod:
                TickCooldownIfActive();
                stateTimer -= Time.deltaTime;

                if (stateTimer <= 0f)
                {
                    stackProgress = 0f;
                    EnterCooldownOrReady();
                }

                RefreshUI(false);
                break;

            case State.Cooldown:
                cooldownTimer -= Time.deltaTime;

                if (cooldownTimer <= 0f)
                {
                    cooldownTimer = 0f;
                    state = State.Ready;
                }

                RefreshUI(false);
                break;
        }
    }

    void OnDisable()
    {
        RemoveCamouflageEffects();
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        RemoveCamouflageEffects();
    }

    private void EnterCamouflage()
    {
        state = State.Camouflaged;
        stateTimer = camouflageDuration;
        stackProgress = 0f;

        if (startCooldownOnCast)
        {
            cooldownTimer = cooldownDuration;
        }

        ApplyCamouflageEffects();
        RefreshUI(true);
    }

    private void ExecuteStrike(EnemyHealth target)
    {
        int stacksUsed = CurrentStacks;
        float rawDamage = stacksUsed * damagePerStack;

        RemoveCamouflageEffects();
        stackProgress = 0f;
        EnterCooldownOrReady();

        target.TakeDamage(rawDamage);
        float actualDamage = target != null ? target.LastDamageDealt : 0f;

        if (actualDamage > 0f && playerHealth != null)
        {
            playerHealth.Heal(actualDamage * healRatio);
        }

        RefreshUI(true);
    }

    private void EnterCooldownOrReady()
    {
        if (!startCooldownOnCast)
        {
            cooldownTimer = cooldownDuration;
        }

        if (cooldownTimer > 0f)
        {
            state = State.Cooldown;
        }
        else
        {
            cooldownTimer = 0f;
            state = State.Ready;
        }
    }

    private void TickCooldownIfActive()
    {
        if (startCooldownOnCast && cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);
        }
    }

    private void ApplyCamouflageEffects()
    {
        if (effectsActive) return;

        effectsActive = true;
        playerMovement?.SetSpeedMultiplier(this, 1f + moveSpeedBoost);
        playerHealth?.SetUntargetable(this, true);

        if (playerSpriteRenderer != null)
        {
            Color c = playerSpriteRenderer.color;
            savedAlpha = c.a;
            c.a = camouflageAlpha;
            playerSpriteRenderer.color = c;
            alphaApplied = true;
        }
    }

    private void RemoveCamouflageEffects()
    {
        if (!effectsActive) return;

        effectsActive = false;
        playerMovement?.RemoveSpeedMultiplier(this);
        playerHealth?.SetUntargetable(this, false);

        if (alphaApplied && playerSpriteRenderer != null)
        {
            Color c = playerSpriteRenderer.color;
            c.a = savedAlpha;
            playerSpriteRenderer.color = c;
            alphaApplied = false;
        }
    }

    private void HandlePlayerDeath()
    {
        RemoveCamouflageEffects();
        stackProgress = 0f;
        stateTimer = 0f;
        cooldownTimer = 0f;
        state = State.Ready;
        RefreshUI(true);
    }

    private bool TryFindClosestTarget(Vector2 origin, out EnemyHealth bestTarget)
    {
        bestTarget = null;
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, attackRange, enemyLayer);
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
            }
        }

        return bestTarget != null;
    }

    private void RefreshUI(bool force)
    {
        int currentCharges = CurrentCharges;
        if (!force && state == lastReportedState && currentCharges == lastReportedCharges) return;

        lastReportedState = state;
        lastReportedCharges = currentCharges;
        NotifyItemChanged();
    }

    private Vector2 GetOrigin()
    {
        return playerRb != null ? playerRb.position : (Vector2)transform.position;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 center = playerRb != null ? (Vector3)playerRb.position : transform.position;
        Gizmos.color = (state == State.Camouflaged || state == State.GracePeriod) ? Color.cyan : new Color(0.3f, 0.9f, 1f, 0.5f);
        Gizmos.DrawWireSphere(center, attackRange);
    }
}