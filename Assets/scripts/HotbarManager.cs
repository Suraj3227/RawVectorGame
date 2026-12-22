using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class HotbarManager : MonoBehaviour
{
    public EquipmentBase[] slots = new EquipmentBase[5];
    public int activeIndex = 0;

    private Rigidbody2D rb;
    private Camera mainCamera;

    private readonly Key[] slotKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5
    };

    public EquipmentBase ActiveItem =>
        (activeIndex >= 0 && activeIndex < slots.Length) ? slots[activeIndex] : null;
    
    public event Action<int> OnActiveSlotChanged;
    public event Action<int, EquipmentBase> OnSlotUpdated;

    private Action<EquipmentBase>[] itemChangedHandlers;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        itemChangedHandlers = new Action<EquipmentBase>[slots.Length];
    }

    void Start()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].Initialize(rb, mainCamera);
                slots[i].OnUnequip();
                SubscribeToSlot(i, slots[i]);
            }
        }

        SelectSlot(activeIndex);
    }

    void Update()
    {
        HandleSlotSwitching();
        ForwardItemInput();
    }

    private void HandleSlotSwitching()
    {
        if (slots.Length == 0) return;

        if (Keyboard.current != null)
        {
            int count = Mathf.Min(slots.Length, slotKeys.Length);
            for (int i = 0; i < count; i++)
            {
                if (Keyboard.current[slotKeys[i]].wasPressedThisFrame)
                {
                    SelectSlot(i);
                    return;
                }
            }
        }

        if (Mouse.current != null)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.05f)
            {
                // Scroll up moves left, scroll down moves right (Minecraft-style)
                int step = scrollY > 0f ? -1 : 1;
                int nextIndex = ((activeIndex + step) % slots.Length + slots.Length) % slots.Length;
                SelectSlot(nextIndex);
            }
        }
    }

    private void ForwardItemInput()
    {
        EquipmentBase item = ActiveItem;
        if (item == null || Mouse.current == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame) item.OnPrimaryDown();
        if (Mouse.current.leftButton.isPressed) item.OnPrimaryHold();
        if (Mouse.current.leftButton.wasReleasedThisFrame) item.OnPrimaryUp();
        if (Mouse.current.rightButton.wasPressedThisFrame) item.OnSecondaryDown();
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= slots.Length) return;

        ActiveItem?.OnUnequip();
        activeIndex = index;
        ActiveItem?.OnEquip();

        OnActiveSlotChanged?.Invoke(activeIndex);
    }

    public void SetSlot(int index, EquipmentBase newItem)
    {
        if (index < 0 || index >= slots.Length) return;

        if (slots[index] != null)
        {
            UnsubscribeFromSlot(index);
            if (index == activeIndex) slots[index].OnUnequip();
        }

        slots[index] = newItem;

        if (newItem != null)
        {
            newItem.Initialize(rb, mainCamera);
            SubscribeToSlot(index, newItem);
            if (index == activeIndex) newItem.OnEquip();
            else newItem.OnUnequip();
        }

        OnSlotUpdated?.Invoke(index, newItem);
    }

    private void SubscribeToSlot(int index, EquipmentBase item)
    {
        if (item == null || itemChangedHandlers == null || index < 0 || index >= itemChangedHandlers.Length)
            return;

        UnsubscribeFromSlot(index);

        Action<EquipmentBase> handler = _ => OnSlotUpdated?.Invoke(index, item);
        itemChangedHandlers[index] = handler;
        item.OnItemChanged += handler;
    }

    private void UnsubscribeFromSlot(int index)
    {
        if (itemChangedHandlers == null || index < 0 || index >= itemChangedHandlers.Length)
            return;

        Action<EquipmentBase> handler = itemChangedHandlers[index];
        if (handler != null && slots[index] != null)
        {
            slots[index].OnItemChanged -= handler;
        }
        itemChangedHandlers[index] = null;
    }

    void OnDestroy()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            UnsubscribeFromSlot(i);
        }
    }
}
