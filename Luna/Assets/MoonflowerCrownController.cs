using UnityEngine;

[DisallowMultipleComponent]
public class MoonflowerCrownController : MonoBehaviour
{
    public LunaEquipmentController equipmentController;

    [Header("Legacy Crown Settings")]
    public string defaultCrownID = "FoxfireCrown";
    public string crownSlot = "Head";

    private void Awake()
    {
        if (equipmentController == null)
        {
            equipmentController =
                GetComponent<LunaEquipmentController>();
        }

        if (equipmentController == null)
        {
            equipmentController =
                GetComponentInParent<LunaEquipmentController>(true);
        }
    }

    public float CurrentSlumberdustReductionPercent
    {
        get
        {
            if (equipmentController == null)
                return 0f;

            return equipmentController
                .CurrentSlumberdustReductionPercent;
        }
    }

    public void EnableCrown()
    {
        if (equipmentController != null)
            equipmentController.EquipItem(defaultCrownID);
    }

    public void DisableCrown()
    {
        if (equipmentController != null)
            equipmentController.UnequipSlot(crownSlot);
    }

    public void SetCrownEquipped(bool equipped)
    {
        if (equipped)
            EnableCrown();
        else
            DisableCrown();
    }
}