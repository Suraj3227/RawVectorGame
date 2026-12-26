using UnityEngine;

public class dolia : EquipmentBase
{
    [Header("Movement & Healing")]
    [SerializeField] private float distancePerHeal = 4f;
    [SerializeField] private float healPerTrigger = 0.5f;
    [SerializeField] private float minHealInterval = 0.25f;
    [SerializeField] private float moveSpeedBoost = 0.04f;

    [Header("Distance Tracking")]
    [SerializeField] private bool horizontalOnly = false;
    [SerializeField] private bool resetProgressAtFullHealth = true;
    [SerializeField] private float minStepDistance = 0.001f;
    [SerializeField] private float maxStepDistance = 3f;

    [Header("Optional Hotbar Readout")]
    [SerializeField] private bool showProgressAsCharges = false;

    public override bool IsPassive => true;
    public override bool ShowCharges => showProgressAsCharges && isEffectActive;
    public override int CurrentCharges => Mathf.FloorToInt(accumulatedDistance);

    public float AccumulatedDistance => accumulatedDistance;
    public float ProgressNormalized => distancePerHeal > 0f ? Mathf.Clamp01(accumulatedDistance / distancePerHeal) : 0f;
    public float HealCooldownRemaining => healCooldownTimer;

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;

    private bool isEffectActive;
    private bool hasLastPosition;
    private Vector2 lastPosition;
    private float accumulatedDistance;
    private float healCooldownTimer;
    private int lastReportedCharges = int.MinValue;
    private bool lastReportedShowCharges;

    public override void Initialize(Rigidbody2D rb, Camera cam)
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        base.Initialize(rb, cam);
        playerHealth = rb != null ? rb.GetComponent<PlayerHealth>() : GetComponentInParent<PlayerHealth>();
        playerMovement = rb != null ? rb.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();

        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
        }

        if (isEquipped && isActiveAndEnabled && (playerHealth == null || !playerHealth.IsDead))
        {
            ActivateEffect();
        }
    }

    public override void OnEquip()
    {
        base.OnEquip();

        if (isActiveAndEnabled && (playerHealth == null || !playerHealth.IsDead))
        {
            ActivateEffect();
        }

        RefreshUI(true);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        DeactivateEffect(true);
    }

    void OnEnable()
    {
        if (isEquipped && (playerHealth == null || !playerHealth.IsDead))
        {
            ActivateEffect();
        }
    }

    void OnDisable()
    {
        DeactivateEffect(true);
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        DeactivateEffect(false);
    }

    void FixedUpdate()
    {
        if (!isEffectActive || Time.timeScale <= 0f) return;
        if (playerHealth == null || playerHealth.IsDead) return;
        if (distancePerHeal <= 0f || healPerTrigger <= 0f) return;

        Vector2 currentPos = GetOrigin();
        if (!hasLastPosition)
        {
            lastPosition = currentPos;
            hasLastPosition = true;
            return;
        }

        float step = horizontalOnly
            ? Mathf.Abs(currentPos.x - lastPosition.x)
            : Vector2.Distance(currentPos, lastPosition);

        lastPosition = currentPos;

        if (step > maxStepDistance)
        {
            return;
        }

        if (healCooldownTimer > 0f)
        {
            healCooldownTimer = Mathf.Max(0f, healCooldownTimer - Time.fixedDeltaTime);
        }

        if (resetProgressAtFullHealth && playerHealth.CurrentHealth >= playerHealth.MaxHealth - 0.001f)
        {
            accumulatedDistance = 0f;
            RefreshUI(false);
            return;
        }

        if (step < minStepDistance)
        {
            return;
        }

        accumulatedDistance += step;

        if (healCooldownTimer > 0f)
        {
            accumulatedDistance = Mathf.Min(accumulatedDistance, distancePerHeal);
            RefreshUI(false);
            return;
        }

        if (accumulatedDistance >= distancePerHeal)
        {
            playerHealth.Heal(healPerTrigger);
            accumulatedDistance = Mathf.Min(accumulatedDistance - distancePerHeal, distancePerHeal);
            healCooldownTimer = Mathf.Max(0f, minHealInterval);
        }

        RefreshUI(false);
    }

    private void ActivateEffect()
    {
        if (isEffectActive) return;

        isEffectActive = true;
        lastPosition = GetOrigin();
        hasLastPosition = true;
        accumulatedDistance = 0f;
        healCooldownTimer = 0f;

        playerMovement?.SetSpeedMultiplier(this, 1f + Mathf.Max(0f, moveSpeedBoost));
        RefreshUI(true);
    }

    private void DeactivateEffect(bool notify)
    {
        if (!isEffectActive) return;

        isEffectActive = false;
        hasLastPosition = false;
        accumulatedDistance = 0f;
        healCooldownTimer = 0f;

        playerMovement?.RemoveSpeedMultiplier(this);

        if (notify)
        {
            RefreshUI(true);
        }
    }

    private void HandlePlayerDeath()
    {
        DeactivateEffect(true);
    }

    private void RefreshUI(bool force)
    {
        bool show = ShowCharges;
        int charges = CurrentCharges;
        if (!force && show == lastReportedShowCharges && charges == lastReportedCharges) return;

        lastReportedShowCharges = show;
        lastReportedCharges = charges;
        NotifyItemChanged();
    }

    private Vector2 GetOrigin()
    {
        return playerRb != null ? playerRb.position : (Vector2)transform.position;
    }
}
