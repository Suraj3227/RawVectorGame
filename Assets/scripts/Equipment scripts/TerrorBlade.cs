using System.Collections.Generic;
using UnityEngine;

public class Terrorblade : EquipmentBase
{
    private const float BossBoundaryEpsilon = 0.0001f;

    [Header("Targeting & Cooldowns")]
    [SerializeField] private float castRange = 7f;
    [SerializeField] private float swapCooldownDuration = 40f;
    [SerializeField] private float balanceCooldownDuration = 25f;
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private bool selectHighestByPercentage = false;
    [SerializeField] private float minResultHealth = 1f;
    [SerializeField] private bool resetCooldownOnDeath = true;

    [Header("Boss Resistance")]
    [SerializeField, Range(0.02f, 1f)] private float bossWindowRatio = 0.1f;

    [Header("Range Visual")]
    [SerializeField] private bool showRangeVisual = true;
    [SerializeField] private LineRenderer rangeVisual;
    [SerializeField] private int rangeSegments = 48;
    [SerializeField] private float rangeLineWidth = 0.05f;
    [SerializeField] private Color rangeColor = new Color(0.35f, 1f, 0.7f, 0.35f);
    [SerializeField] private Color rangeCooldownColor = new Color(0.6f, 0.6f, 0.6f, 0.18f);

    [Header("Cast Link Visual")]
    [SerializeField] private LineRenderer linkVisual;
    [SerializeField] private float linkLineWidth = 0.12f;
    [SerializeField] private float linkVisualDuration = 0.35f;
    [SerializeField] private Color swapLinkColor = new Color(0.95f, 0.3f, 0.6f, 0.95f);
    [SerializeField] private Color balanceLinkColor = new Color(0.3f, 1f, 0.7f, 0.95f);
    [SerializeField] private Material lineMaterial;
    [SerializeField] private int sortingOrder = 6;

    public float CooldownRemaining => cooldownTimer;
    public float CooldownNormalized => activeCooldownDuration > 0f ? Mathf.Clamp01(cooldownTimer / activeCooldownDuration) : 0f;
    public bool IsOnCooldown => cooldownTimer > 0f;

    public override bool ShowCharges => cooldownTimer > 0f;
    public override int CurrentCharges => Mathf.CeilToInt(cooldownTimer);

    private PlayerHealth playerHealth;
    private ContactFilter2D enemyFilter;
    private readonly List<Collider2D> hitResults = new List<Collider2D>();

    private Material runtimeLineMaterial;
    private bool createdRangeVisual;
    private bool createdLinkVisual;
    private Vector3[] rangePoints;

    private float cooldownTimer;
    private float activeCooldownDuration;
    private int lastReportedCharges = int.MinValue;
    private bool lastReportedShowCharges;

    private float linkTimer;
    private Transform linkTarget;
    private Vector3 lastLinkEnd;
    private Color activeLinkColor;

    void Awake()
    {
        enemyFilter = new ContactFilter2D();
        enemyFilter.useTriggers = Physics2D.queriesHitTriggers;
        enemyFilter.SetLayerMask(enemyLayer);
        EnsureVisuals();
    }

    public override void Initialize(Rigidbody2D rb, Camera cam)
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        base.Initialize(rb, cam);
        playerHealth = rb != null ? rb.GetComponent<PlayerHealth>() : GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
        }

        EnsureVisuals();
        UpdateRangeVisual();
        RefreshUI(true);
    }

    public override void OnEquip()
    {
        base.OnEquip();
        EnsureVisuals();
        UpdateRangeVisual();
        RefreshUI(true);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        UpdateRangeVisual();
    }

    public override void OnPrimaryDown()
    {
        TryCast(true);
    }

    public override void OnSecondaryDown()
    {
        TryCast(false);
    }

    void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);
            if (cooldownTimer <= 0f)
            {
                activeCooldownDuration = 0f;
            }
            RefreshUI(false);
        }

        if (linkTimer > 0f)
        {
            linkTimer = Mathf.Max(0f, linkTimer - Time.deltaTime);
            UpdateLinkVisual();
        }
    }

    void LateUpdate()
    {
        UpdateRangeVisual();
    }

    void OnDisable()
    {
        if (rangeVisual != null)
        {
            rangeVisual.gameObject.SetActive(false);
        }

        HideLinkVisual();
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        if (createdRangeVisual && rangeVisual != null)
        {
            Destroy(rangeVisual.gameObject);
        }

        if (createdLinkVisual && linkVisual != null)
        {
            Destroy(linkVisual.gameObject);
        }

        if (runtimeLineMaterial != null)
        {
            Destroy(runtimeLineMaterial);
        }
    }

    private void TryCast(bool swapMode)
    {
        if (!isEquipped || Time.timeScale <= 0f || cooldownTimer > 0f) return;
        if (playerHealth == null || playerHealth.IsDead) return;

        if (!TryFindTarget(GetOrigin(), out EnemyHealth target)) return;

        float playerRatio = playerHealth.HealthRatio;
        float enemyRatio = target.HealthRatio;
        float newPlayerRatio;
        float newEnemyRatio;

        if (target.IsBoss)
        {
            GetBossWindow(enemyRatio, out float untouchedFloor, out float enemyEffectiveRatio);

            float newEnemyEffectiveRatio;
            if (swapMode)
            {
                newPlayerRatio = enemyEffectiveRatio;
                newEnemyEffectiveRatio = playerRatio;
            }
            else
            {
                float sharedRatio = (playerRatio + enemyEffectiveRatio) * 0.5f;
                newPlayerRatio = sharedRatio;
                newEnemyEffectiveRatio = sharedRatio;
            }

            newEnemyRatio = Mathf.Clamp01(untouchedFloor + newEnemyEffectiveRatio * bossWindowRatio);
        }
        else
        {
            if (swapMode)
            {
                newPlayerRatio = enemyRatio;
                newEnemyRatio = playerRatio;
            }
            else
            {
                float sharedRatio = (playerRatio + enemyRatio) * 0.5f;
                newPlayerRatio = sharedRatio;
                newEnemyRatio = sharedRatio;
            }
        }

        playerHealth.SetHealthRatio(newPlayerRatio, minResultHealth);
        target.SetHealthRatio(newEnemyRatio, minResultHealth);

        float duration = swapMode ? swapCooldownDuration : balanceCooldownDuration;
        activeCooldownDuration = Mathf.Max(0f, duration);
        cooldownTimer = activeCooldownDuration;

        ShowLink(target.transform, swapMode ? swapLinkColor : balanceLinkColor);
        RefreshUI(true);
    }

    private void GetBossWindow(float bossRatio, out float untouchedFloor, out float enemyEffectiveRatio)
    {
        float halfWindow = bossWindowRatio * 0.5f;
        int x = Mathf.CeilToInt((bossRatio - BossBoundaryEpsilon) / halfWindow) - 1;
        untouchedFloor = Mathf.Max(0f, (x - 1) * halfWindow);
        enemyEffectiveRatio = Mathf.Clamp01((bossRatio - untouchedFloor) / bossWindowRatio);
    }

    private bool TryFindTarget(Vector2 origin, out EnemyHealth bestTarget)
    {
        bestTarget = null;
        float bestMetric = -1f;
        float bestDist = float.MaxValue;

        enemyFilter.useTriggers = Physics2D.queriesHitTriggers;
        enemyFilter.SetLayerMask(enemyLayer);
        int count = Physics2D.OverlapCircle(origin, castRange, enemyFilter, hitResults);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = hitResults[i];
            if (hit == null) continue;

            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead || enemy.IsUntargetable) continue;

            float dist = Vector2.Distance(origin, hit.ClosestPoint(origin));
            if (dist > castRange) continue;

            float metric = selectHighestByPercentage ? enemy.HealthRatio : enemy.CurrentHealth;
            if (metric > bestMetric + 0.0001f || (Mathf.Abs(metric - bestMetric) <= 0.0001f && dist < bestDist))
            {
                bestMetric = metric;
                bestDist = dist;
                bestTarget = enemy;
            }
        }

        return bestTarget != null;
    }

    private void HandlePlayerDeath()
    {
        HideLinkVisual();

        if (resetCooldownOnDeath)
        {
            cooldownTimer = 0f;
            activeCooldownDuration = 0f;
        }

        UpdateRangeVisual();
        RefreshUI(true);
    }

    private void EnsureVisuals()
    {
        Material mat = GetActiveMaterial();

        if (rangeVisual == null)
        {
            GameObject rangeObj = new GameObject("TerrorbladeCastRange");
            rangeObj.transform.SetParent(transform, false);
            rangeVisual = rangeObj.AddComponent<LineRenderer>();
            rangeVisual.useWorldSpace = true;
            rangeVisual.loop = true;
            rangeVisual.sortingOrder = sortingOrder - 1;
            createdRangeVisual = true;
        }

        rangeVisual.useWorldSpace = true;
        rangeVisual.loop = true;
        rangeVisual.startWidth = rangeLineWidth;
        rangeVisual.endWidth = rangeLineWidth;
        rangeVisual.sortingOrder = sortingOrder - 1;

        if (mat != null)
        {
            rangeVisual.sharedMaterial = mat;
        }

        if (!isEquipped || !showRangeVisual || castRange <= 0f)
        {
            rangeVisual.gameObject.SetActive(false);
        }

        if (linkVisual == null)
        {
            GameObject linkObj = new GameObject("TerrorbladeLink");
            linkObj.transform.SetParent(transform, false);
            linkVisual = linkObj.AddComponent<LineRenderer>();
            linkVisual.useWorldSpace = true;
            linkVisual.positionCount = 2;
            linkVisual.numCapVertices = 4;
            linkVisual.sortingOrder = sortingOrder;
            createdLinkVisual = true;
        }

        linkVisual.useWorldSpace = true;
        linkVisual.positionCount = 2;
        linkVisual.startWidth = linkLineWidth;
        linkVisual.endWidth = linkLineWidth;
        linkVisual.sortingOrder = sortingOrder;

        if (mat != null)
        {
            linkVisual.sharedMaterial = mat;
        }

        if (linkTimer <= 0f)
        {
            linkVisual.gameObject.SetActive(false);
        }
    }

    private Material GetActiveMaterial()
    {
        if (lineMaterial != null) return lineMaterial;

        if (runtimeLineMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                runtimeLineMaterial = new Material(shader);
            }
        }

        return runtimeLineMaterial;
    }

    private void UpdateRangeVisual()
    {
        if (rangeVisual == null) return;

        bool shouldShow = isEquipped && showRangeVisual && castRange > 0f && (playerHealth == null || !playerHealth.IsDead);
        if (!shouldShow)
        {
            if (rangeVisual.gameObject.activeSelf)
            {
                rangeVisual.gameObject.SetActive(false);
            }
            return;
        }

        int segments = Mathf.Max(16, rangeSegments);
        if (rangePoints == null || rangePoints.Length != segments)
        {
            rangePoints = new Vector3[segments];
            rangeVisual.positionCount = segments;
        }

        Vector2 origin = GetOrigin();
        float step = (Mathf.PI * 2f) / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * step;
            rangePoints[i] = new Vector3(
                origin.x + Mathf.Cos(angle) * castRange,
                origin.y + Mathf.Sin(angle) * castRange,
                0f);
        }

        rangeVisual.loop = true;
        rangeVisual.startWidth = rangeLineWidth;
        rangeVisual.endWidth = rangeLineWidth;
        rangeVisual.SetPositions(rangePoints);

        Color c = cooldownTimer > 0f ? rangeCooldownColor : rangeColor;
        rangeVisual.startColor = c;
        rangeVisual.endColor = c;

        if (!rangeVisual.gameObject.activeSelf)
        {
            rangeVisual.gameObject.SetActive(true);
        }
    }

    private void ShowLink(Transform target, Color color)
    {
        if (linkVisual == null || linkVisualDuration <= 0f || target == null) return;

        linkTarget = target;
        lastLinkEnd = target.position;
        activeLinkColor = color;
        linkTimer = linkVisualDuration;
        UpdateLinkVisual();
    }

    private void UpdateLinkVisual()
    {
        if (linkVisual == null) return;

        if (linkTimer <= 0f)
        {
            HideLinkVisual();
            return;
        }

        if (linkTarget != null)
        {
            lastLinkEnd = linkTarget.position;
        }

        Vector2 origin = GetOrigin();
        linkVisual.SetPosition(0, new Vector3(origin.x, origin.y, 0f));
        linkVisual.SetPosition(1, new Vector3(lastLinkEnd.x, lastLinkEnd.y, 0f));

        float alphaScale = Mathf.Clamp01(linkTimer / Mathf.Max(0.01f, linkVisualDuration));
        Color c = activeLinkColor;
        c.a *= alphaScale;
        linkVisual.startColor = c;
        linkVisual.endColor = c;

        if (!linkVisual.gameObject.activeSelf)
        {
            linkVisual.gameObject.SetActive(true);
        }
    }

    private void HideLinkVisual()
    {
        linkTimer = 0f;
        linkTarget = null;
        if (linkVisual != null && linkVisual.gameObject.activeSelf)
        {
            linkVisual.gameObject.SetActive(false);
        }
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

    void OnDrawGizmosSelected()
    {
        if (castRange <= 0f) return;

        Vector2 origin = GetOrigin();
        int segments = Mathf.Max(16, rangeSegments);
        float step = (Mathf.PI * 2f) / segments;
        Gizmos.color = rangeColor;

        Vector3 prev = new Vector3(origin.x + castRange, origin.y, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * step;
            Vector3 next = new Vector3(
                origin.x + Mathf.Cos(angle) * castRange,
                origin.y + Mathf.Sin(angle) * castRange,
                0f);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}