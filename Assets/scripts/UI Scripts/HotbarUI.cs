using UnityEngine;

public class HotbarUI : MonoBehaviour
{
    [SerializeField] private HotbarManager hotbar;
    [SerializeField] private HotbarSlotUI[] slotUIs = new HotbarSlotUI[5];

    void OnEnable()
    {
        if (hotbar == null) return;

        hotbar.OnActiveSlotChanged += RefreshSelection;
        hotbar.OnSlotUpdated += RefreshSlot;
    }

    void OnDisable()
    {
        if (hotbar == null) return;

        hotbar.OnActiveSlotChanged -= RefreshSelection;
        hotbar.OnSlotUpdated -= RefreshSlot;
    }

    void Start()
    {
        RefreshAll();
    }

    public void RefreshAll()
    {
        if (hotbar == null) return;

        for (int i = 0; i < slotUIs.Length; i++)
        {
            HotbarSlotUI slotUI = slotUIs[i];
            if (slotUI == null) continue;

            slotUI.SetSlotNumber(i + 1);
            EquipmentBase item = i < hotbar.slots.Length ? hotbar.slots[i] : null;
            slotUI.SetItem(item);
            slotUI.SetSelected(i == hotbar.activeIndex);
        }
    }

    private void RefreshSlot(int index, EquipmentBase item)
    {
        if (index < 0 || index >= slotUIs.Length || slotUIs[index] == null) return;
        slotUIs[index].SetItem(item);
    }

    private void RefreshSelection(int activeIndex)
    {
        for (int i = 0; i < slotUIs.Length; i++)
        {
            if (slotUIs[i] == null) continue;
            slotUIs[i].SetSelected(i == activeIndex);
        }
    }
}
