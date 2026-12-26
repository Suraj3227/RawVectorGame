using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public delegate float DamageModifier(float incomingDamage, float currentHealth, float maxHealth);

    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private bool isBoss = false;
    [SerializeField] private bool destroyOnDeath = true;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public float BaseMaxHealth => baseMaxHealth;
    public float HealthRatio => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
    public bool IsBoss => isBoss;
    public bool IsDead { get; private set; }
    public bool IsUntargetable => untargetableSources.Count > 0;
    public float LastDamageDealt { get; private set; }

    public event Action<float, float> OnHealthChanged;
    public event Action OnDeath;

    private readonly List<DamageModifier> damageModifiers = new List<DamageModifier>();
    private readonly HashSet<object> untargetableSources = new HashSet<object>();
    private float baseMaxHealth;

    void Awake()
    {
        baseMaxHealth = maxHealth;
        CurrentHealth = maxHealth;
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

    public void AddDamageModifier(DamageModifier modifier)
    {
        if (modifier != null && !damageModifiers.Contains(modifier))
        {
            damageModifiers.Add(modifier);
        }
    }

    public void RemoveDamageModifier(DamageModifier modifier)
    {
        if (modifier != null)
        {
            damageModifiers.Remove(modifier);
        }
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
        if (IsDead || amount <= 0f) return;

        float finalDamage = amount;
        for (int i = 0; i < damageModifiers.Count; i++)
        {
            finalDamage = damageModifiers[i](finalDamage, CurrentHealth, maxHealth);
        }

        finalDamage = Mathf.Max(0f, finalDamage);
        if (finalDamage <= 0f) return;

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Clamp(CurrentHealth - finalDamage, 0f, maxHealth);
        LastDamageDealt = Mathf.Max(0f, previous - CurrentHealth);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            untargetableSources.Clear();
            OnDeath?.Invoke();

            if (destroyOnDeath)
            {
                Destroy(gameObject);
            }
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

            if (destroyOnDeath)
            {
                Destroy(gameObject);
            }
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
}