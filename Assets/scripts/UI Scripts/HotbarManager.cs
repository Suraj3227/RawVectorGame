using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class HotbarManager : MonoBehaviour
{
    public EquipmentBase[] slots = new EquipmentBase[5];
    public EquipmentBase passiveSlot;
    public int activeIndex = 0;

    [Header("Input")]
    [SerializeField] private Key swapPassiveKey = Key.F;

    private Rigidbody2D rb;
    private Camera mainCamera;

    private readonly Key[] slotKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5
    };

    public EquipmentBase ActiveItem =>
        (activeIndex >= 0 && activeIndex < slots.Length) ? slots[activeIndex] : null;

    public EquipmentBase PassiveItem => passiveSlot;

    public event Action<int> OnActiveSlotChanged;
    public event Action<int, EquipmentBase> OnSlotUpdated;
    public event Action<EquipmentBase> OnPassiveSlotChanged;

    private Action<EquipmentBase>[] itemChangedHandlers;
    private Action<EquipmentBase> passiveChangedHandler;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        itemChangedHandlers = new Action<EquipmentBase>[slots.Length];
    }

    void Start()
    {
        if (passiveSlot != null)
        {
            if (passiveSlot.IsPassive)
            {
                passiveSlot.Initialize(rb, mainCamera);
                SubscribeToPassiveSlot(passiveSlot);
                passiveSlot.OnEquip();
            }
            else
            {
                Debug.LogWarning($"Active item '{passiveSlot.ItemName}' cannot be placed in the passive slot. Clearing passive slot.");
                passiveSlot = null;
            }
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            if (slots[i] == passiveSlot)
            {
                Debug.LogWarning($"Item '{slots[i].ItemName}' is assigned to both slot {i + 1} and the passive slot. Clearing slot {i + 1}.");
                slots[i] = null;
                continue;
            }

            slots[i].Initialize(rb, mainCamera);
            slots[i].OnUnequip();
            SubscribeToSlot(i, slots[i]);
        }

        SelectSlot(activeIndex);
        OnPassiveSlotChanged?.Invoke(passiveSlot);
    }

    void Update()
    {
        HandleSlotSwitching();
        HandlePassiveSwap();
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
                int step = scrollY > 0f ? -1 : 1;
                int nextIndex = ((activeIndex + step) % slots.Length + slots.Length) % slots.Length;
                SelectSlot(nextIndex);
            }
        }
    }

    private void HandlePassiveSwap()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current[swapPassiveKey].wasPressedThisFrame)
        {
            TrySwapActiveWithPassive();
        }
    }

    private void ForwardItemInput()
    {
        EquipmentBase item = ActiveItem;
        if (item == null || item.IsPassive || Mouse.current == null) return;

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

    public bool TrySwapActiveWithPassive()
    {
        if (activeIndex < 0 || activeIndex >= slots.Length) return false;

        EquipmentBase selected = slots[activeIndex];
        if (selected != null && !selected.IsPassive)
        {
            return false;
        }

        EquipmentBase currentPassive = passiveSlot;
        if (selected == null && currentPassive == null)
        {
            return false;
        }

        UnsubscribeFromSlot(activeIndex);
        UnsubscribeFromPassiveSlot();

        slots[activeIndex] = currentPassive;
        passiveSlot = selected;

        if (slots[activeIndex] != null)
        {
            SubscribeToSlot(activeIndex, slots[activeIndex]);
        }

        if (passiveSlot != null)
        {
            SubscribeToPassiveSlot(passiveSlot);
        }

        OnSlotUpdated?.Invoke(activeIndex, slots[activeIndex]);
        OnPassiveSlotChanged?.Invoke(passiveSlot);
        return true;
    }

    public void SetSlot(int index, EquipmentBase newItem)
    {
        if (index < 0 || index >= slots.Length) return;

        if (newItem != null && newItem == passiveSlot)
        {
            Debug.LogWarning($"Item '{newItem.ItemName}' is already in the passive slot.");
            return;
        }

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

    public bool SetPassiveSlot(EquipmentBase newItem)
    {
        if (newItem != null && !newItem.IsPassive)
        {
            Debug.LogWarning($"Active item '{newItem.ItemName}' cannot be placed in the passive slot.");
            return false;
        }

        if (newItem != null && ContainsInActiveSlots(newItem))
        {
            Debug.LogWarning($"Item '{newItem.ItemName}' is already in an active slot. Use TrySwapActiveWithPassive instead.");
            return false;
        }

        if (passiveSlot == newItem) return true;

        if (passiveSlot != null)
        {
            UnsubscribeFromPassiveSlot();
            passiveSlot.OnUnequip();
        }

        passiveSlot = newItem;

        if (passiveSlot != null)
        {
            passiveSlot.Initialize(rb, mainCamera);
            SubscribeToPassiveSlot(passiveSlot);
            passiveSlot.OnEquip();
        }

        OnPassiveSlotChanged?.Invoke(passiveSlot);
        return true;
    }

    private bool ContainsInActiveSlots(EquipmentBase item)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == item) return true;
        }
        return false;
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

    private void SubscribeToPassiveSlot(EquipmentBase item)
    {
        if (item == null) return;

        UnsubscribeFromPassiveSlot();

        passiveChangedHandler = _ => OnPassiveSlotChanged?.Invoke(item);
        item.OnItemChanged += passiveChangedHandler;
    }

    private void UnsubscribeFromPassiveSlot()
    {
        if (passiveChangedHandler != null && passiveSlot != null)
        {
            passiveSlot.OnItemChanged -= passiveChangedHandler;
        }
        passiveChangedHandler = null;
    }

    void OnDestroy()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            UnsubscribeFromSlot(i);
        }

        UnsubscribeFromPassiveSlot();
    }
}