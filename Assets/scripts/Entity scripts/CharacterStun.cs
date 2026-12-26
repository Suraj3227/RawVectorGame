using System;
using UnityEngine;

public class CharacterStun : MonoBehaviour
{
    [field: SerializeField] public bool IsStunned { get; private set; }

    public float RemainingStun => stunTimer;

    public event Action<float> OnStunned;
    public event Action OnStunEnded;

    private float stunTimer;

    void Update()
    {
        if (!IsStunned) return;

        stunTimer -= Time.deltaTime;
        if (stunTimer <= 0f)
        {
            stunTimer = 0f;
            IsStunned = false;
            OnStunEnded?.Invoke();
        }
    }

    public void ApplyStun(float duration)
    {
        if (duration <= 0f) return;

        stunTimer = Mathf.Max(stunTimer, duration);
        IsStunned = true;
        OnStunned?.Invoke(stunTimer);
    }

    public void ClearStun()
    {
        if (!IsStunned && stunTimer <= 0f) return;

        stunTimer = 0f;
        IsStunned = false;
        OnStunEnded?.Invoke();
    }

    [ContextMenu("Test Stun (1s)")]
    private void TestStun() => ApplyStun(1f);
}