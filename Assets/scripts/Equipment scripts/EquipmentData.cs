using UnityEngine;

[CreateAssetMenu(fileName = "NewEquipmentData", menuName = "RawVector/Equipment Data")]
public class EquipmentData : ScriptableObject
{
    public string id;
    public string itemName;
    public Sprite icon;
    [TextArea(2, 4)]
    public string description;
    public EquipmentType type;
    public bool isPassive;
    public EquipmentBase equipmentPrefab;
}