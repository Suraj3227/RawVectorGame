using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private Image fillImage;
    [SerializeField] private Image trailImage; // Optional
    [SerializeField] private TMP_Text healthText; // Optional

    [Header("Animation & Color")]
    [SerializeField] private float trailDelay = 0.25f;
    [SerializeField] private float trailSpeed = 1.8f;
    [SerializeField] private bool useGradient = false;
    [SerializeField] private Gradient healthGradient;

    private float targetFill = 1f;
    private float trailTimer;

    void OnEnable()
    {
        if (playerHealth == null) return;
        playerHealth.OnHealthChanged += HandleHealthChanged;
    }

    void OnDisable()
    {
        if (playerHealth == null) return;
        playerHealth.OnHealthChanged -= HandleHealthChanged;
    }

    void Start()
    {
        RefreshImmediate();
    }

    void Update()
    {
        if (trailImage == null) return;

        if (trailImage.fillAmount > targetFill)
        {
            if (trailTimer > 0f)
            {
                trailTimer -= Time.unscaledDeltaTime;
            }
            else
            {
                trailImage.fillAmount = Mathf.MoveTowards(
                    trailImage.fillAmount, targetFill, trailSpeed * Time.unscaledDeltaTime);
            }
        }
        else
        {
            trailImage.fillAmount = targetFill;
        }
    }

    public void RefreshImmediate()
    {
        if (playerHealth == null) return;

        float ratio = GetRatio(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        targetFill = ratio;

        if (fillImage != null)
        {
            fillImage.fillAmount = ratio;
            UpdateFillColor(ratio);
        }

        if (trailImage != null)
        {
            trailImage.fillAmount = ratio;
        }

        UpdateText(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void HandleHealthChanged(float current, float max)
    {
        float ratio = GetRatio(current, max);
        bool tookDamage = ratio < targetFill;
        targetFill = ratio;

        if (fillImage != null)
        {
            fillImage.fillAmount = ratio;
            UpdateFillColor(ratio);
        }

        if (trailImage != null)
        {
            if (tookDamage)
            {
                trailTimer = trailDelay;
            }
            else
            {
                trailImage.fillAmount = ratio;
            }
        }

        UpdateText(current, max);
    }

    private float GetRatio(float current, float max)
    {
        return max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }

    private void UpdateFillColor(float ratio)
    {
        if (useGradient && healthGradient != null)
        {
            fillImage.color = healthGradient.Evaluate(ratio);
        }
    }

    private void UpdateText(float current, float max)
    {
        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }
    }
}