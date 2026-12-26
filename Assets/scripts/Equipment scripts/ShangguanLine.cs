using System;
using System.Collections.Generic;
using UnityEngine;

public interface IReflectableProjectile
{
    void Reflect(Vector2 normal, Vector2 hitPoint);
}

[RequireComponent(typeof(LineRenderer), typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class ShangguanLine : MonoBehaviour
{
    public Vector2 StartPoint { get; private set; }
    public Vector2 EndPoint { get; private set; }
    public bool IsExploded { get; private set; }

    private LineRenderer lineRenderer;
    private BoxCollider2D boxCollider;
    private Rigidbody2D rb;

    private LayerMask projectileLayer;
    private int reflectedLayerIndex = -1;
    private bool rotateReflectedTransform = true;
    private float reflectCooldown = 0.1f;
    private float remainingLifetime;
    private bool hasLifetime;
    private Action<ShangguanLine> onExpired;

    private readonly Dictionary<Collider2D, float> reflectedCooldowns = new Dictionary<Collider2D, float>();
    private readonly List<Collider2D> staleColliders = new List<Collider2D>();

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        boxCollider = GetComponent<BoxCollider2D>();
        rb = GetComponent<Rigidbody2D>();
    }

    public void Setup(
        Vector2 start,
        Vector2 end,
        float width,
        float colliderThickness,
        Color color,
        Material material,
        int sortingOrder,
        LayerMask projLayer,
        string reflectedLayerName,
        bool rotateReflected,
        float cooldownPerHit,
        float lifetime,
        Action<ShangguanLine> expiredCallback)
    {
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
        if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        StartPoint = start;
        EndPoint = end;
        projectileLayer = projLayer;
        reflectedLayerIndex = string.IsNullOrEmpty(reflectedLayerName) ? -1 : LayerMask.NameToLayer(reflectedLayerName);
        rotateReflectedTransform = rotateReflected;
        reflectCooldown = Mathf.Max(0.01f, cooldownPerHit);
        hasLifetime = lifetime > 0f;
        remainingLifetime = lifetime;
        onExpired = expiredCallback;

        Vector2 delta = end - start;
        float length = delta.magnitude;
        Vector2 mid = (start + end) * 0.5f;
        float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        transform.SetPositionAndRotation(new Vector3(mid.x, mid.y, 0f), Quaternion.Euler(0f, 0f, angleDeg));

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.simulated = true;

        boxCollider.isTrigger = true;
        boxCollider.offset = Vector2.zero;
        boxCollider.size = new Vector2(length, Mathf.Max(0.02f, colliderThickness));

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, new Vector3(start.x, start.y, 0f));
        lineRenderer.SetPosition(1, new Vector3(end.x, end.y, 0f));
        lineRenderer.startWidth = width;
        lineRenderer.endWidth = width;
        lineRenderer.startColor = color;
        lineRenderer.endColor = color;
        lineRenderer.numCapVertices = 4;
        lineRenderer.sortingOrder = sortingOrder;

        if (material != null)
        {
            lineRenderer.sharedMaterial = material;
        }
    }

    void Update()
    {
        if (IsExploded || !hasLifetime) return;

        remainingLifetime -= Time.deltaTime;
        if (remainingLifetime <= 0f)
        {
            IsExploded = true;
            Action<ShangguanLine> callback = onExpired;
            onExpired = null;
            callback?.Invoke(this);
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryReflect(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryReflect(other);
    }

    private void TryReflect(Collider2D other)
    {
        if (IsExploded || other == null) return;
        if (((1 << other.gameObject.layer) & projectileLayer.value) == 0) return;

        if (reflectedCooldowns.TryGetValue(other, out float readyTime) && Time.time < readyTime)
        {
            return;
        }

        if (reflectedCooldowns.Count > 16)
        {
            PruneCooldowns();
        }

        Vector2 delta = EndPoint - StartPoint;
        if (delta.sqrMagnitude <= 1e-8f) return;

        Vector2 lineDir = delta.normalized;
        Vector2 baseNormal = new Vector2(-lineDir.y, lineDir.x);
        Vector2 projectileCenter = other.bounds.center;
        Vector2 hitPoint = GetClosestPointOnSegment(projectileCenter);

        Rigidbody2D projRb = other.attachedRigidbody != null
            ? other.attachedRigidbody
            : other.GetComponentInParent<Rigidbody2D>();

        Vector2 normal;
        if (projRb != null && projRb.linearVelocity.sqrMagnitude > 0.0001f)
        {
            normal = Vector2.Dot(projRb.linearVelocity, baseNormal) > 0f ? -baseNormal : baseNormal;
        }
        else
        {
            Vector2 offset = projectileCenter - hitPoint;
            normal = Vector2.Dot(offset, baseNormal) < 0f ? -baseNormal : baseNormal;
        }

        IReflectableProjectile reflectable = other.GetComponentInParent<IReflectableProjectile>();
        if (reflectable != null)
        {
            reflectable.Reflect(normal, hitPoint);
        }
        else if (projRb != null)
        {
            Vector2 incoming = projRb.linearVelocity;
            if (incoming.sqrMagnitude <= 0.0001f) return;

            Vector2 reflected = Vector2.Reflect(incoming, normal);
            projRb.linearVelocity = reflected;

            if (rotateReflectedTransform && reflected.sqrMagnitude > 0.0001f)
            {
                projRb.transform.right = reflected.normalized;
            }
        }
        else
        {
            return;
        }

        if (reflectedLayerIndex >= 0)
        {
            other.gameObject.layer = reflectedLayerIndex;
            if (projRb != null)
            {
                projRb.gameObject.layer = reflectedLayerIndex;
            }
        }

        reflectedCooldowns[other] = Time.time + reflectCooldown;
    }

    public void MarkExploded()
    {
        if (IsExploded) return;

        IsExploded = true;
        onExpired = null;

        if (boxCollider != null)
        {
            boxCollider.enabled = false;
        }

        Destroy(gameObject);
    }

    private Vector2 GetClosestPointOnSegment(Vector2 point)
    {
        Vector2 ab = EndPoint - StartPoint;
        float lenSq = ab.sqrMagnitude;
        if (lenSq <= 1e-8f) return StartPoint;

        float t = Mathf.Clamp01(Vector2.Dot(point - StartPoint, ab) / lenSq);
        return StartPoint + ab * t;
    }

    private void PruneCooldowns()
    {
        staleColliders.Clear();
        foreach (KeyValuePair<Collider2D, float> entry in reflectedCooldowns)
        {
            if (entry.Key == null || Time.time >= entry.Value)
            {
                staleColliders.Add(entry.Key);
            }
        }

        for (int i = 0; i < staleColliders.Count; i++)
        {
            reflectedCooldowns.Remove(staleColliders[i]);
        }
    }
}