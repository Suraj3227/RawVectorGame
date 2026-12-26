using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Shangguan : EquipmentBase
{
    private const float ParallelEpsilon = 1e-6f;
    private const float CollinearEpsilon = 1e-5f;
    private const float SegmentBoundEpsilon = 1e-5f;

    [Header("Cast Range")]
    [SerializeField] private float castRadius = 15f;
    [SerializeField] private bool clampStartToCastRadius = false;
    [SerializeField] private LineRenderer castRadiusVisual;
    [SerializeField] private int castRadiusSegments = 64;
    [SerializeField] private float castRadiusWidth = 0.06f;
    [SerializeField] private Color castRadiusColor = new Color(0.95f, 0.85f, 0.45f, 0.35f);
    [SerializeField] private Color castRadiusCooldownColor = new Color(0.6f, 0.6f, 0.6f, 0.2f);

    [Header("Stacks & Line Casting")]
    [SerializeField] private int maxStacks = 2;
    [SerializeField] private int startingStacks = 2;
    [SerializeField] private float stackRegenDuration = 2.5f;
    [SerializeField] private float minLineLength = 0.15f;
    [SerializeField] private float maxLineLength = 0f;
    [SerializeField] private int maxActiveLines = 0;
    [SerializeField] private float lineLifetime = 3f;
    [SerializeField] private float lineWidth = 0.12f;
    [SerializeField] private float colliderThickness = 0.2f;
    [SerializeField] private bool clearLinesOnDeath = true;

    [Header("Reflection")]
    [SerializeField] private LayerMask projectileLayer;
    [SerializeField] private string reflectedLayerName = "";
    [SerializeField] private bool rotateReflectedTransform = true;
    [SerializeField] private float reflectCooldown = 0.1f;

    [Header("Intersection & Explosion")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private float lineExplosionDamage = 20f;
    [SerializeField] private float lineDamageThickness = 0.25f;
    [SerializeField] private float explosionRadius = 4f;
    [SerializeField] private float minIntersectionDamage = 25f;
    [SerializeField] private float maxIntersectionDamage = 40f;
    [SerializeField] private bool explodeAllIntersections = true;
    [SerializeField] private bool damageLineOncePerDetonation = true;
    [SerializeField] private GameObject explosionVfxPrefab;
    [SerializeField] private float explosionVfxLifetime = 1f;

    [Header("Visuals")]
    [SerializeField] private Material lineMaterial;
    [SerializeField] private Color lineColor = new Color(0.95f, 0.85f, 0.45f, 1f);
    [SerializeField] private LineRenderer aimGuide;
    [SerializeField] private float aimGuideWidth = 0.06f;
    [SerializeField] private Color aimGuideColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] private Color aimIntersectColor = new Color(1f, 0.4f, 0.2f, 0.85f);
    [SerializeField] private int sortingOrder = 5;

    private PlayerHealth playerHealth;
    private Material runtimeLineMaterial;
    private bool createdAimGuide;
    private bool createdCastRadiusVisual;
    private Vector3[] radiusPoints;

    private readonly List<ShangguanLine> activeLines = new List<ShangguanLine>();
    private readonly List<Collider2D> hitResults = new List<Collider2D>();
    private readonly HashSet<EnemyHealth> sharedLineHits = new HashSet<EnemyHealth>();
    private readonly Dictionary<EnemyHealth, float> blastDistances = new Dictionary<EnemyHealth, float>();
    private readonly List<ShangguanLine> matchedLines = new List<ShangguanLine>();
    private readonly List<Vector2> matchedPoints = new List<Vector2>();

    private ContactFilter2D enemyFilter;
    private bool isDrawing;
    private Vector2 drawStart;
    private int currentStacks;
    private float stackRegenProgress;
    private int lastReportedCharges = int.MinValue;

    public bool IsDrawing => isDrawing;
    public float CastRadius => castRadius;
    public int CurrentStacks => currentStacks;
    public int MaxStacks => maxStacks;
    public float NextStackRemaining => currentStacks < maxStacks ? Mathf.Max(0f, stackRegenDuration - stackRegenProgress) : 0f;
    public float NextStackNormalized =>
        (currentStacks < maxStacks && stackRegenDuration > 0f)
            ? Mathf.Clamp01(1f - (stackRegenProgress / stackRegenDuration))
            : 0f;

    public override bool ShowCharges => true;
    public override int CurrentCharges => currentStacks;

    void Awake()
    {
        enemyFilter = new ContactFilter2D();
        enemyFilter.useTriggers = Physics2D.queriesHitTriggers;
        enemyFilter.SetLayerMask(enemyLayer);
        currentStacks = Mathf.Clamp(startingStacks, 0, Mathf.Max(0, maxStacks));
        stackRegenProgress = 0f;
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
        UpdateCastRadiusVisual();
        RefreshUI(true);
    }

    public override void OnEquip()
    {
        base.OnEquip();
        EnsureVisuals();
        UpdateCastRadiusVisual();
        RefreshUI(true);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        CancelDrawing();
        UpdateCastRadiusVisual();
    }

    public override void OnStunned(float duration)
    {
        CancelDrawing();
    }

    public override void OnPrimaryDown()
    {
        if (!isEquipped || Time.timeScale <= 0f || currentStacks <= 0) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (Mouse.current == null) return;

        Vector2 rawStart = GetMouseWorldPosition();
        Vector2 origin = GetOrigin();

        if (castRadius > 0f)
        {
            Vector2 fromOrigin = rawStart - origin;
            if (fromOrigin.sqrMagnitude > castRadius * castRadius)
            {
                if (!clampStartToCastRadius) return;
                rawStart = origin + fromOrigin.normalized * castRadius;
            }
        }

        EnsureVisuals();
        isDrawing = true;
        drawStart = rawStart;
        UpdateAimGuide(drawStart);
    }

    public override void OnPrimaryHold()
    {
        if (!isEquipped || !isDrawing || Time.timeScale <= 0f) return;
        if (Mouse.current == null) return;

        Vector2 currentEnd = GetClampedEndPoint(drawStart, GetMouseWorldPosition());
        UpdateAimGuide(currentEnd);
    }

    public override void OnPrimaryUp()
    {
        if (!isDrawing) return;

        Vector2 finalEnd = Mouse.current != null
            ? GetClampedEndPoint(drawStart, GetMouseWorldPosition())
            : drawStart;

        CancelDrawing();

        if (!isEquipped || Time.timeScale <= 0f || currentStacks <= 0) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (Vector2.Distance(drawStart, finalEnd) < minLineLength) return;

        CastLine(drawStart, finalEnd);
    }

    public override void OnSecondaryDown()
    {
        if (isDrawing)
        {
            CancelDrawing();
        }
    }

    void Update()
    {
        if (playerHealth != null && playerHealth.IsDead) return;

        int cap = Mathf.Max(0, maxStacks);
        if (currentStacks < cap)
        {
            if (stackRegenDuration <= 0f)
            {
                currentStacks = cap;
                stackRegenProgress = 0f;
            }
            else
            {
                stackRegenProgress += Time.deltaTime;
                while (currentStacks < cap && stackRegenProgress >= stackRegenDuration)
                {
                    stackRegenProgress -= stackRegenDuration;
                    currentStacks++;
                }

                if (currentStacks >= cap)
                {
                    stackRegenProgress = 0f;
                }
            }

            RefreshUI(false);
        }
    }

    void LateUpdate()
    {
        UpdateCastRadiusVisual();
    }

    void OnDisable()
    {
        CancelDrawing();
        if (castRadiusVisual != null)
        {
            castRadiusVisual.gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        ClearAllLines();

        if (createdAimGuide && aimGuide != null)
        {
            Destroy(aimGuide.gameObject);
        }

        if (createdCastRadiusVisual && castRadiusVisual != null)
        {
            Destroy(castRadiusVisual.gameObject);
        }

        if (runtimeLineMaterial != null)
        {
            Destroy(runtimeLineMaterial);
        }
    }

    private void CastLine(Vector2 start, Vector2 end)
    {
        currentStacks = Mathf.Max(0, currentStacks - 1);
        RefreshUI(true);

        RemoveNullLines();
        matchedLines.Clear();
        matchedPoints.Clear();

        if (explodeAllIntersections)
        {
            for (int i = 0; i < activeLines.Count; i++)
            {
                ShangguanLine existing = activeLines[i];
                if (existing == null || existing.IsExploded) continue;

                if (TryGetSegmentIntersection(start, end, existing.StartPoint, existing.EndPoint, out Vector2 hitPoint))
                {
                    matchedLines.Add(existing);
                    matchedPoints.Add(hitPoint);
                }
            }
        }
        else
        {
            ShangguanLine closestLine = null;
            Vector2 closestPoint = Vector2.zero;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < activeLines.Count; i++)
            {
                ShangguanLine existing = activeLines[i];
                if (existing == null || existing.IsExploded) continue;

                if (TryGetSegmentIntersection(start, end, existing.StartPoint, existing.EndPoint, out Vector2 hitPoint))
                {
                    float sqrDist = (hitPoint - start).sqrMagnitude;
                    if (sqrDist < bestSqrDist)
                    {
                        bestSqrDist = sqrDist;
                        closestLine = existing;
                        closestPoint = hitPoint;
                    }
                }
            }

            if (closestLine != null)
            {
                matchedLines.Add(closestLine);
                matchedPoints.Add(closestPoint);
            }
        }

        if (matchedLines.Count > 0)
        {
            Detonate(start, end);
            return;
        }

        SpawnLine(start, end);
    }

    private void Detonate(Vector2 newStart, Vector2 newEnd)
    {
        enemyFilter.SetLayerMask(enemyLayer);
        sharedLineHits.Clear();

        ApplyLineExplosionDamage(newStart, newEnd, sharedLineHits);

        for (int i = 0; i < matchedLines.Count; i++)
        {
            ShangguanLine line = matchedLines[i];
            if (line == null) continue;

            ApplyLineExplosionDamage(line.StartPoint, line.EndPoint, sharedLineHits);
            activeLines.Remove(line);
            line.MarkExploded();
        }

        for (int i = 0; i < matchedPoints.Count; i++)
        {
            Vector2 point = matchedPoints[i];
            ApplyIntersectionBlastDamage(point);

            if (explosionVfxPrefab != null)
            {
                GameObject vfx = Instantiate(explosionVfxPrefab, new Vector3(point.x, point.y, 0f), Quaternion.identity);
                if (explosionVfxLifetime > 0f)
                {
                    Destroy(vfx, explosionVfxLifetime);
                }
            }
        }
    }

    private void ApplyLineExplosionDamage(Vector2 start, Vector2 end, HashSet<EnemyHealth> globalHits)
    {
        Vector2 delta = end - start;
        float length = delta.magnitude;
        if (length <= 1e-5f || lineExplosionDamage <= 0f) return;

        Vector2 mid = (start + end) * 0.5f;
        float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        Vector2 size = new Vector2(length, Mathf.Max(lineWidth, lineDamageThickness));

        HashSet<EnemyHealth> tracker = damageLineOncePerDetonation ? globalHits : new HashSet<EnemyHealth>();
        int count = Physics2D.OverlapBox(mid, size, angleDeg, enemyFilter, hitResults);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = hitResults[i];
            if (hit == null) continue;

            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead) continue;

            if (tracker.Add(enemy))
            {
                enemy.TakeDamage(lineExplosionDamage);
            }
        }
    }

    private void ApplyIntersectionBlastDamage(Vector2 center)
    {
        if (explosionRadius <= 0f) return;

        blastDistances.Clear();
        int count = Physics2D.OverlapCircle(center, explosionRadius, enemyFilter, hitResults);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = hitResults[i];
            if (hit == null) continue;

            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead) continue;

            float dist = Vector2.Distance(center, hit.ClosestPoint(center));
            if (dist > explosionRadius) continue;

            if (!blastDistances.TryGetValue(enemy, out float currentBest) || dist < currentBest)
            {
                blastDistances[enemy] = dist;
            }
        }

        foreach (KeyValuePair<EnemyHealth, float> entry in blastDistances)
        {
            EnemyHealth enemy = entry.Key;
            if (enemy == null || enemy.IsDead) continue;

            float t = Mathf.Clamp01(entry.Value / explosionRadius);
            float damage = Mathf.Lerp(maxIntersectionDamage, minIntersectionDamage, t);
            enemy.TakeDamage(damage);
        }
    }

    private void SpawnLine(Vector2 start, Vector2 end)
    {
        if (maxActiveLines > 0)
        {
            while (activeLines.Count >= maxActiveLines)
            {
                ShangguanLine oldest = activeLines[0];
                activeLines.RemoveAt(0);
                if (oldest != null)
                {
                    oldest.MarkExploded();
                }
            }
        }

        GameObject go = new GameObject("ShangguanLine");
        ShangguanLine line = go.AddComponent<ShangguanLine>();
        line.Setup(
            start,
            end,
            lineWidth,
            colliderThickness,
            lineColor,
            GetActiveMaterial(),
            sortingOrder,
            projectileLayer,
            reflectedLayerName,
            rotateReflectedTransform,
            reflectCooldown,
            lineLifetime,
            HandleLineExpired);

        activeLines.Add(line);
    }

    private void HandleLineExpired(ShangguanLine line)
    {
        activeLines.Remove(line);
    }

    private void HandlePlayerDeath()
    {
        CancelDrawing();
        currentStacks = Mathf.Clamp(startingStacks, 0, Mathf.Max(0, maxStacks));
        stackRegenProgress = 0f;

        if (clearLinesOnDeath)
        {
            ClearAllLines();
        }

        UpdateCastRadiusVisual();
        RefreshUI(true);
    }

    public void ClearAllLines()
    {
        for (int i = activeLines.Count - 1; i >= 0; i--)
        {
            if (activeLines[i] != null)
            {
                activeLines[i].MarkExploded();
            }
        }
        activeLines.Clear();
    }

    private void RemoveNullLines()
    {
        for (int i = activeLines.Count - 1; i >= 0; i--)
        {
            if (activeLines[i] == null || activeLines[i].IsExploded)
            {
                activeLines.RemoveAt(i);
            }
        }
    }

    private void EnsureVisuals()
    {
        Material mat = GetActiveMaterial();

        if (aimGuide == null)
        {
            GameObject guideObj = new GameObject("ShangguanAimGuide");
            guideObj.transform.SetParent(transform, false);
            aimGuide = guideObj.AddComponent<LineRenderer>();
            aimGuide.useWorldSpace = true;
            aimGuide.positionCount = 2;
            aimGuide.numCapVertices = 4;
            aimGuide.sortingOrder = sortingOrder + 1;
            createdAimGuide = true;
        }

        aimGuide.useWorldSpace = true;
        aimGuide.positionCount = 2;
        aimGuide.startWidth = aimGuideWidth;
        aimGuide.endWidth = aimGuideWidth;
        aimGuide.sortingOrder = sortingOrder + 1;

        if (mat != null)
        {
            aimGuide.sharedMaterial = mat;
        }

        if (!isDrawing)
        {
            aimGuide.gameObject.SetActive(false);
        }

        if (castRadiusVisual == null)
        {
            GameObject radiusObj = new GameObject("ShangguanCastRadius");
            radiusObj.transform.SetParent(transform, false);
            castRadiusVisual = radiusObj.AddComponent<LineRenderer>();
            castRadiusVisual.useWorldSpace = true;
            castRadiusVisual.loop = true;
            castRadiusVisual.sortingOrder = sortingOrder - 1;
            createdCastRadiusVisual = true;
        }

        castRadiusVisual.useWorldSpace = true;
        castRadiusVisual.loop = true;
        castRadiusVisual.startWidth = castRadiusWidth;
        castRadiusVisual.endWidth = castRadiusWidth;
        castRadiusVisual.sortingOrder = sortingOrder - 1;

        if (mat != null)
        {
            castRadiusVisual.sharedMaterial = mat;
        }

        if (!isEquipped || castRadius <= 0f)
        {
            castRadiusVisual.gameObject.SetActive(false);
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

    private void UpdateCastRadiusVisual()
    {
        if (castRadiusVisual == null) return;

        bool shouldShow = isEquipped && castRadius > 0f && (playerHealth == null || !playerHealth.IsDead);
        if (!shouldShow)
        {
            if (castRadiusVisual.gameObject.activeSelf)
            {
                castRadiusVisual.gameObject.SetActive(false);
            }
            return;
        }

        int segments = Mathf.Max(16, castRadiusSegments);
        if (radiusPoints == null || radiusPoints.Length != segments)
        {
            radiusPoints = new Vector3[segments];
            castRadiusVisual.positionCount = segments;
        }

        Vector2 origin = GetOrigin();
        float step = (Mathf.PI * 2f) / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * step;
            radiusPoints[i] = new Vector3(
                origin.x + Mathf.Cos(angle) * castRadius,
                origin.y + Mathf.Sin(angle) * castRadius,
                0f);
        }

        castRadiusVisual.loop = true;
        castRadiusVisual.startWidth = castRadiusWidth;
        castRadiusVisual.endWidth = castRadiusWidth;
        castRadiusVisual.SetPositions(radiusPoints);

        Color c = currentStacks <= 0 ? castRadiusCooldownColor : castRadiusColor;
        castRadiusVisual.startColor = c;
        castRadiusVisual.endColor = c;

        if (!castRadiusVisual.gameObject.activeSelf)
        {
            castRadiusVisual.gameObject.SetActive(true);
        }
    }

    private void UpdateAimGuide(Vector2 currentEnd)
    {
        if (aimGuide == null) return;

        aimGuide.gameObject.SetActive(true);
        aimGuide.SetPosition(0, new Vector3(drawStart.x, drawStart.y, 0f));
        aimGuide.SetPosition(1, new Vector3(currentEnd.x, currentEnd.y, 0f));

        Color previewColor = WillIntersectActiveLine(drawStart, currentEnd) ? aimIntersectColor : aimGuideColor;
        aimGuide.startColor = previewColor;
        aimGuide.endColor = previewColor;
    }

    private bool WillIntersectActiveLine(Vector2 start, Vector2 end)
    {
        if (Vector2.Distance(start, end) < minLineLength) return false;

        for (int i = 0; i < activeLines.Count; i++)
        {
            ShangguanLine existing = activeLines[i];
            if (existing == null || existing.IsExploded) continue;

            if (TryGetSegmentIntersection(start, end, existing.StartPoint, existing.EndPoint, out _))
            {
                return true;
            }
        }

        return false;
    }

    private void CancelDrawing()
    {
        isDrawing = false;
        if (aimGuide != null)
        {
            aimGuide.gameObject.SetActive(false);
        }
    }

    private Vector2 GetClampedEndPoint(Vector2 start, Vector2 rawEnd)
    {
        Vector2 end = rawEnd;

        if (maxLineLength > 0f)
        {
            Vector2 delta = end - start;
            if (delta.magnitude > maxLineLength)
            {
                end = start + delta.normalized * maxLineLength;
            }
        }

        if (castRadius > 0f)
        {
            Vector2 origin = GetOrigin();
            Vector2 fromOrigin = end - origin;
            if (fromOrigin.sqrMagnitude > castRadius * castRadius)
            {
                end = origin + fromOrigin.normalized * castRadius;
            }
        }

        return end;
    }

    private Vector2 GetOrigin()
    {
        return playerRb != null ? playerRb.position : (Vector2)transform.position;
    }

    private Vector2 GetMouseWorldPosition()
    {
        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        if (cam == null || Mouse.current == null) return Vector2.zero;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        float planeZ = playerRb != null ? playerRb.transform.position.z : 0f;
        float zDist = planeZ - cam.transform.position.z;
        Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
        return new Vector2(worldPos.x, worldPos.y);
    }

    private void RefreshUI(bool force)
    {
        int charges = CurrentCharges;
        if (!force && charges == lastReportedCharges) return;

        lastReportedCharges = charges;
        NotifyItemChanged();
    }

    private static bool TryGetSegmentIntersection(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, out Vector2 intersection)
    {
        intersection = Vector2.zero;
        Vector2 r = p2 - p1;
        Vector2 s = p4 - p3;
        float denom = Cross(r, s);
        Vector2 qp = p3 - p1;

        if (Mathf.Abs(denom) > ParallelEpsilon)
        {
            float t = Cross(qp, s) / denom;
            float u = Cross(qp, r) / denom;

            if (t >= -SegmentBoundEpsilon && t <= 1f + SegmentBoundEpsilon &&
                u >= -SegmentBoundEpsilon && u <= 1f + SegmentBoundEpsilon)
            {
                intersection = p1 + Mathf.Clamp01(t) * r;
                return true;
            }

            return false;
        }

        if (Mathf.Abs(Cross(qp, r)) <= CollinearEpsilon)
        {
            float rLenSq = r.sqrMagnitude;
            if (rLenSq <= 1e-8f) return false;

            float t0 = Vector2.Dot(p3 - p1, r) / rLenSq;
            float t1 = Vector2.Dot(p4 - p1, r) / rLenSq;
            float overlapStart = Mathf.Max(0f, Mathf.Min(t0, t1));
            float overlapEnd = Mathf.Min(1f, Mathf.Max(t0, t1));

            if (overlapStart <= overlapEnd + SegmentBoundEpsilon)
            {
                float midT = Mathf.Clamp01((overlapStart + overlapEnd) * 0.5f);
                intersection = p1 + midT * r;
                return true;
            }
        }

        return false;
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    void OnDrawGizmosSelected()
    {
        if (castRadius <= 0f) return;

        Vector2 origin = GetOrigin();
        int segments = Mathf.Max(16, castRadiusSegments);
        float step = (Mathf.PI * 2f) / segments;
        Gizmos.color = castRadiusColor;

        Vector3 prev = new Vector3(origin.x + castRadius, origin.y, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * step;
            Vector3 next = new Vector3(
                origin.x + Mathf.Cos(angle) * castRadius,
                origin.y + Mathf.Sin(angle) * castRadius,
                0f);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}