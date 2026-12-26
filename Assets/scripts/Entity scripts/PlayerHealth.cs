using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public delegate float DamageModifier(float incomingDamage, float currentHealth, float maxHealth);

    private struct PrioritizedModifier
    {
        public DamageModifier modifier;
        public int priority;
    }

    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float invincibilityDuration = 0.4f;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public float BaseMaxHealth => baseMaxHealth;
    public float HealthRatio => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
    public bool IsDead { get; private set; }
    public bool IsUntargetable => untargetableSources.Count > 0;
    public float LastDamageDealt { get; private set; }

    public event Action<float, float> OnHealthChanged;
    public event Action<float> OnDamageTaken;
    public event Action OnDeath;

    private readonly List<PrioritizedModifier> damageModifiers = new List<PrioritizedModifier>();
    private readonly HashSet<object> untargetableSources = new HashSet<object>();
    private float baseMaxHealth;
    private float invincibleUntil;

    void Awake()
    {
        baseMaxHealth = maxHealth;
        CurrentHealth = maxHealth;
    }

    void Start()
    {
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void SetUntargetable(object source, bool untargetable)
    {
        if (source == null) return;

        if (untargetable)
        {
            untargetableSources.Add(source);
        }
        else
        {
            untargetableSources.Remove(source);
        }
    }

    public void AddDamageModifier(DamageModifier modifier, int priority = 0)
    {
        if (modifier == null) return;

        for (int i = 0; i < damageModifiers.Count; i++)
        {
            if (damageModifiers[i].modifier == modifier)
            {
                damageModifiers[i] = new PrioritizedModifier { modifier = modifier, priority = priority };
                SortDamageModifiers();
                return;
            }
        }

        damageModifiers.Add(new PrioritizedModifier { modifier = modifier, priority = priority });
        SortDamageModifiers();
    }

    public void RemoveDamageModifier(DamageModifier modifier)
    {
        if (modifier == null) return;

        for (int i = damageModifiers.Count - 1; i >= 0; i--)
        {
            if (damageModifiers[i].modifier == modifier)
            {
                damageModifiers.RemoveAt(i);
            }
        }
    }

    private void SortDamageModifiers()
    {
        damageModifiers.Sort((a, b) => a.priority.CompareTo(b.priority));
    }

    public void SetMaxHealth(float newMaxHealth, bool healAddedHealth = false)
    {
        float clampedMax = Mathf.Max(1f, newMaxHealth);
        float delta = clampedMax - maxHealth;
        maxHealth = clampedMax;

        if (healAddedHealth && delta > 0f && !IsDead)
        {
            CurrentHealth = Mathf.Clamp(CurrentHealth + delta, 0f, maxHealth);
        }
        else
        {
            CurrentHealth = Mathf.Clamp(CurrentHealth, 0f, maxHealth);
        }

        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void TakeDamage(float amount)
    {
        LastDamageDealt = 0f;
        if (IsDead || amount <= 0f || Time.time < invincibleUntil) return;

        float finalDamage = amount;
        for (int i = 0; i < damageModifiers.Count; i++)
        {
            finalDamage = damageModifiers[i].modifier(finalDamage, CurrentHealth, maxHealth);
        }

        finalDamage = Mathf.Max(0f, finalDamage);
        if (finalDamage <= 0f) return;

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Clamp(CurrentHealth - finalDamage, 0f, maxHealth);
        LastDamageDealt = Mathf.Max(0f, previous - CurrentHealth);
        invincibleUntil = Time.time + invincibilityDuration;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (LastDamageDealt > 0f)
        {
            OnDamageTaken?.Invoke(LastDamageDealt);
        }

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            untargetableSources.Clear();
            OnDeath?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0f, maxHealth);

        if (!Mathf.Approximately(previous, CurrentHealth))
        {
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }
    }

    public void SetHealth(float newHealth)
    {
        if (IsDead) return;

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Clamp(newHealth, 0f, maxHealth);

        if (!Mathf.Approximately(previous, CurrentHealth))
        {
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            untargetableSources.Clear();
            OnDeath?.Invoke();
        }
    }

    public void SetHealthRatio(float ratio, float minHealth = 0f)
    {
        if (IsDead) return;

        float target = Mathf.Clamp01(ratio) * maxHealth;
        if (minHealth > 0f)
        {
            target = Mathf.Max(target, Mathf.Min(minHealth, maxHealth));
        }

        SetHealth(target);
    }

    [ContextMenu("Test Damage (-20)")]
    private void TestDamage20() => TakeDamage(20f);

    [ContextMenu("Test Damage (-40)")]
    private void TestDamage40() => TakeDamage(40f);

    [ContextMenu("Test Heal (+20)")]
    private void TestHeal() => Heal(20f);
}