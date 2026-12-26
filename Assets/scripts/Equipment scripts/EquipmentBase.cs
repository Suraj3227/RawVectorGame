using System;
using UnityEngine;

public enum EquipmentType { Mobility, Damage, Utility, Regain }

public abstract class EquipmentBase : MonoBehaviour
{
    [Header("Equipment Data")]
    public EquipmentData data;

    public string ItemName => data != null ? data.itemName : name;
    public Sprite Icon => data != null ? data.icon : null;
    public EquipmentType Type => data != null ? data.type : EquipmentType.Utility;
    public string Description => data != null ? data.description : string.Empty;
    public virtual bool IsPassive => data != null && data.isPassive;

    protected Rigidbody2D playerRb;
    protected Camera mainCamera;
    protected bool isEquipped;

    public event Action<EquipmentBase> OnItemChanged;

    public virtual bool ShowCharges => false;
    public virtual int CurrentCharges => 0;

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
    public virtual void OnStunned(float duration) { }

    protected void NotifyItemChanged()
    {
        OnItemChanged?.Invoke(this);
    }
}