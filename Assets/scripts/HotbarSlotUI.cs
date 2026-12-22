using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HotbarSlotUI : MonoBehaviour
{
    [Header("Slot References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private Image selectionHighlight;
    [SerializeField] private TMP_Text chargesText;
    [SerializeField] private TMP_Text slotNumberText;

    [Header("Selection Polish")]
    [SerializeField] private float selectedScale = 1.08f;
    [SerializeField] private Color normalChargeColor = Color.white;
    [SerializeField] private Color emptyChargeColor = new Color(1f, 0.35f, 0.35f, 0.9f);

    private int lastDisplayedCharges = int.MinValue;
    private bool wasShowingCharges;

    public void SetSlotNumber(int displayNumber)
    {
        if (slotNumberText != null)
        {
            slotNumberText.text = displayNumber.ToString();
        }
    }

    public void SetSelected(bool isSelected)
    {
        if (selectionHighlight != null)
        {
            selectionHighlight.enabled = isSelected;
        }

        transform.localScale = isSelected ? Vector3.one * selectedScale : Vector3.one;
    }

    public void SetItem(EquipmentBase item)
    {
        if (iconImage != null)
        {
            bool hasIcon = item != null && item.icon != null;
            iconImage.enabled = hasIcon;

            if (hasIcon)
            {
                iconImage.sprite = item.icon;
                iconImage.preserveAspect = true;
            }
        }

        if (chargesText != null)
        {
            if (item != null && item.ShowCharges)
            {
                int charges = item.CurrentCharges;
                chargesText.enabled = true;

                if (!wasShowingCharges || charges != lastDisplayedCharges)
                {
                    chargesText.text = charges.ToString();
                    chargesText.color = charges > 0 ? normalChargeColor : emptyChargeColor;
                    lastDisplayedCharges = charges;
                    wasShowingCharges = true;
                }
            }
            else
            {
                chargesText.enabled = false;
                wasShowingCharges = false;
                lastDisplayedCharges = int.MinValue;
            }
        }
    }
}