using UnityEngine;

public class PassiveSlotUI : MonoBehaviour
{
    [SerializeField] private HotbarManager hotbar;
    [SerializeField] private HotbarSlotUI slotUI;
    [SerializeField] private bool highlightWhenFilled = false;

    void Awake()
    {
        if (slotUI == null)
        {
            slotUI = GetComponent<HotbarSlotUI>();
        }

        if (hotbar == null)
        {
            hotbar = FindFirstObjectByType<HotbarManager>();
        }
    }

    void OnEnable()
    {
        if (hotbar != null)
        {
            hotbar.OnPassiveSlotChanged += HandlePassiveSlotChanged;
        }
    }

    void Start()
    {
        if (hotbar != null)
        {
            HandlePassiveSlotChanged(hotbar.PassiveItem);
        }
    }

    void OnDisable()
    {
        if (hotbar != null)
        {
            hotbar.OnPassiveSlotChanged -= HandlePassiveSlotChanged;
        }
    }

    private void HandlePassiveSlotChanged(EquipmentBase item)
    {
        if (slotUI == null) return;

        slotUI.SetItem(item);
        slotUI.SetSelected(highlightWhenFilled && item != null);
    }
}
