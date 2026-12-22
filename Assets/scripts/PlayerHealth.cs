using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float invincibilityDuration = 0.4f;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public bool IsDead { get; private set; }

    public event Action<float, float> OnHealthChanged; // (current, max)
    public event Action OnDeath;

    private float invincibleUntil;

    void Awake()
    {
        CurrentHealth = maxHealth;
    }

    void Start()
    {
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f || Time.time < invincibleUntil) return;

        CurrentHealth = Mathf.Clamp(CurrentHealth - amount, 0f, maxHealth);
        invincibleUntil = Time.time + invincibilityDuration;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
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

    [ContextMenu("Test Damage (-20)")]
    private void TestDamage() => TakeDamage(20f);

    [ContextMenu("Test Heal (+20)")]
    private void TestHeal() => Heal(20f);
}
