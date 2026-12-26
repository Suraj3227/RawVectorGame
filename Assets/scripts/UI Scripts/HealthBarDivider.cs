using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarDividers : MonoBehaviour
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private RectTransform dividerContainer;
    [SerializeField] private float divisionSize = 0f;
    [SerializeField] private float dividerWidth = 2f;
    [SerializeField] private Color dividerColor = Color.black;

    private readonly List<Image> dividers = new List<Image>();

    void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandleHealthChanged;
            Rebuild(playerHealth.MaxHealth);
        }
    }

    void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
        }
    }

    public void SetDivisionSize(float newSize)
    {
        divisionSize = Mathf.Max(0f, newSize);

        if (playerHealth != null)
        {
            Rebuild(playerHealth.MaxHealth);
        }
    }

    public void ClearDivisions()
    {
        SetDivisionSize(0f);
    }

    private void HandleHealthChanged(float current, float max)
    {
        Rebuild(max);
    }

    private void Rebuild(float maxHealth)
    {
        RectTransform parent = dividerContainer != null ? dividerContainer : transform as RectTransform;
        if (parent == null) return;

        int count = (divisionSize > 0f && maxHealth > divisionSize)
            ? Mathf.FloorToInt((maxHealth - 0.001f) / divisionSize)
            : 0;

        while (dividers.Count < count)
        {
            GameObject go = new GameObject($"Divider_{dividers.Count + 1}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            dividers.Add(img);
        }

        for (int i = 0; i < dividers.Count; i++)
        {
            bool active = i < count;
            dividers[i].gameObject.SetActive(active);

            if (!active) continue;

            float ratio = ((i + 1) * divisionSize) / maxHealth;
            RectTransform rt = dividers[i].rectTransform;
            rt.anchorMin = new Vector2(ratio, 0f);
            rt.anchorMax = new Vector2(ratio, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(dividerWidth, 0f);
            rt.anchoredPosition = Vector2.zero;
            dividers[i].color = dividerColor;
        }
    }
}