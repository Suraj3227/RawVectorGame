using UnityEngine;
using System;

public enum EquipmentType { Mobility, Damage, Utility, Regain }

public abstract class EquipmentBase : MonoBehaviour
{
    [Header("Equipment Info")]
    public string itemName;
    public Sprite icon;
    public EquipmentType type;

    protected Rigidbody2D playerRb;
    protected Camera mainCamera;
    protected bool isEquipped;

    public event Action<EquipmentBase> OnItemChanged;

    // Override these in consumable or ammo-based items
    public virtual bool ShowCharges => false;
    public virtual int CurrentCharges => 0;

    protected void NotifyItemChanged()
    {
        OnItemChanged?.Invoke(this);
    }

    public virtual void Initialize(Rigidbody2D rb, Camera cam)
    {
        playerRb = rb;
        mainCamera = cam;
    }

    public virtual void OnEquip()
    {
        isEquipped = true;
    }

    public virtual void OnUnequip()
    {
        isEquipped = false;
    }

    public virtual void OnPrimaryDown() { }
    public virtual void OnPrimaryHold() { }
    public virtual void OnPrimaryUp() { }
    public virtual void OnSecondaryDown() { }
}
