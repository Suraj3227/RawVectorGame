using System;
using UnityEngine;
using UnityEngine.Events;

public class Masha : EquipmentBase
{
    private const float Epsilon = 0.001f;

    [Header("HP & Damage Gate")]
    [SerializeField] private float targetMaxHealth = 150f;
    [SerializeField] private float segmentSize = 30f;
    [SerializeField] private bool requireEquipped = false;
    [SerializeField] private bool healAddedHealthOnActivate = true;

    [Header("Hotbar & Optional UI")]
    [SerializeField] private bool showSegmentsAsCharges = true;
    [SerializeField] private HealthBarDividers healthBarDividers;

    [Header("Segment Break (Hook Clear-Stun Here)")]
    [SerializeField] private UnityEvent onBlockTriggered;

    public event Action OnBlockTriggered;

    private PlayerHealth playerHealth;
    private bool isInitialized;
    private bool isEffectActive;
    private int lastSegment;

    public override bool ShowCharges => showSegmentsAsCharges && isEffectActive;
    public override int CurrentCharges =>
        (playerHealth != null && isEffectActive) ? GetSegmentIndex(playerHealth.CurrentHealth) : 0;
    public override bool IsPassive => true;
    public override void Initialize(Rigidbody2D rb, Camera cam)
    {
        base.Initialize(rb, cam);
        playerHealth = rb != null ? rb.GetComponent<PlayerHealth>() : GetComponentInParent<PlayerHealth>();
        isInitialized = true;

        if (!requireEquipped && isActiveAndEnabled)
        {
            ActivateEffect();
        }
    }

    public override void OnEquip()
    {
        base.OnEquip();

        if (requireEquipped)
        {
            ActivateEffect();
        }

        NotifyItemChanged();
    }

    public override void OnUnequip()
    {
        base.OnUnequip();

        if (requireEquipped)
        {
            DeactivateEffect();
        }
    }

    void OnEnable()
    {
        if (isInitialized && !requireEquipped)
        {
            ActivateEffect();
        }
    }

    void OnDisable()
    {
        DeactivateEffect();
    }

    void OnDestroy()
    {
        DeactivateEffect();
    }

    private void ActivateEffect()
    {
        if (isEffectActive || playerHealth == null || segmentSize <= 0f) return;

        isEffectActive = true;
        playerHealth.SetMaxHealth(targetMaxHealth, healAddedHealthOnActivate);
        lastSegment = GetSegmentIndex(playerHealth.CurrentHealth);
        playerHealth.AddDamageModifier(ModifyDamage);
        playerHealth.OnHealthChanged += HandleHealthChanged;

        if (healthBarDividers != null)
        {
            healthBarDividers.SetDivisionSize(segmentSize);
        }

        NotifyItemChanged();
    }

    private void DeactivateEffect()
    {
        if (!isEffectActive) return;

        isEffectActive = false;

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
            playerHealth.RemoveDamageModifier(ModifyDamage);
            playerHealth.SetMaxHealth(playerHealth.BaseMaxHealth, false);
        }

        if (healthBarDividers != null)
        {
            healthBarDividers.ClearDivisions();
        }

        NotifyItemChanged();
    }

    private float ModifyDamage(float incomingDamage, float currentHealth, float maxHealth)
    {
        if (currentHealth <= Epsilon || segmentSize <= 0f) return incomingDamage;

        float segmentFloor = Mathf.Max(0f, (Mathf.Ceil((currentHealth - Epsilon) / segmentSize) - 1f) * segmentSize);
        float remainingInSegment = currentHealth - segmentFloor;

        if (incomingDamage >= remainingInSegment - Epsilon)
        {
            return remainingInSegment;
        }

        return incomingDamage;
    }

    private void HandleHealthChanged(float current, float max)
    {
        int newSegment = GetSegmentIndex(current);
        bool segmentChanged = newSegment != lastSegment;
        bool brokeSegment = current > Epsilon && newSegment < lastSegment;
        lastSegment = newSegment;

        if (showSegmentsAsCharges && segmentChanged)
        {
            NotifyItemChanged();
        }

        if (brokeSegment)
        {
            onBlockTriggered?.Invoke();
            OnBlockTriggered?.Invoke();
        }
    }

    private int GetSegmentIndex(float health)
    {
        if (health <= Epsilon) return 0;
        return Mathf.CeilToInt((health - Epsilon) / segmentSize);
    }
}
