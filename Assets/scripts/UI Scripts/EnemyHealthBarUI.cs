using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class EnemyHealthBarUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyHealth enemyHealth;
    [SerializeField] private Image fillImage;
    [SerializeField] private Image trailImage; // Optional

    [Header("Display & Color")]
    [SerializeField] private bool hideWhenFull = false;
    [SerializeField] private bool useGradient = false;
    [SerializeField] private Gradient healthGradient;
    [SerializeField] private bool lockRotation = true;
    [SerializeField] private bool preventMirroring = true;

    [Header("Damage Trail")]
    [SerializeField] private float trailDelay = 0.2f;
    [SerializeField] private float trailSpeed = 2f;

    private Canvas worldCanvas;
    private Vector3 baseScale;
    private float targetFill = 1f;
    private float trailTimer;

    void Awake()
    {
        worldCanvas = GetComponent<Canvas>();
        baseScale = new Vector3(
            Mathf.Abs(transform.localScale.x),
            Mathf.Abs(transform.localScale.y),
            Mathf.Abs(transform.localScale.z)
        );

        if (enemyHealth == null)
        {
            enemyHealth = GetComponentInParent<EnemyHealth>();
        }
    }

    void OnEnable()
    {
        if (enemyHealth == null) return;
        enemyHealth.OnHealthChanged += HandleHealthChanged;
    }

    void OnDisable()
    {
        if (enemyHealth == null) return;
        enemyHealth.OnHealthChanged -= HandleHealthChanged;
    }

    void Start()
    {
        if (enemyHealth != null)
        {
            float ratio = GetRatio(enemyHealth.CurrentHealth, enemyHealth.MaxHealth);
            targetFill = ratio;
            ApplyFill(ratio);
            if (trailImage != null) trailImage.fillAmount = ratio;
            UpdateVisibility(ratio);
        }
    }

    void Update()
    {
        if (trailImage == null) return;

        if (trailImage.fillAmount > targetFill)
        {
            if (trailTimer > 0f)
            {
                trailTimer -= Time.deltaTime;
            }
            else
            {
                trailImage.fillAmount = Mathf.MoveTowards(
                    trailImage.fillAmount, targetFill, trailSpeed * Time.deltaTime);
            }
        }
        else
        {
            trailImage.fillAmount = targetFill;
        }
    }

    void LateUpdate()
    {
        if (lockRotation)
        {
            transform.rotation = Quaternion.identity;
        }

        if (preventMirroring && transform.parent != null)
        {
            float parentSign = transform.parent.lossyScale.x < 0f ? -1f : 1f;
            transform.localScale = new Vector3(baseScale.x * parentSign, baseScale.y, baseScale.z);
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        float ratio = GetRatio(current, max);
        bool tookDamage = ratio < targetFill;
        targetFill = ratio;

        ApplyFill(ratio);

        if (trailImage != null)
        {
            if (tookDamage) trailTimer = trailDelay;
            else trailImage.fillAmount = ratio;
        }

        UpdateVisibility(ratio);
    }

    private void ApplyFill(float ratio)
    {
        if (fillImage == null) return;
        fillImage.fillAmount = ratio;

        if (useGradient && healthGradient != null)
        {
            fillImage.color = healthGradient.Evaluate(ratio);
        }
    }

    private void UpdateVisibility(float ratio)
    {
        if (worldCanvas != null && hideWhenFull)
        {
            worldCanvas.enabled = ratio < 0.999f;
        }
    }

    private float GetRatio(float current, float max)
    {
        return max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }
}