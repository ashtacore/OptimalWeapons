using System;

namespace OptimalWeapons.Domain;

public enum LowImportanceActivity
{
    None = 0,
    Cleaning = 1,
    Hauling = 2,
    GoingToBed = 3,
    SocializingOrJoy = 4,
    IdleOrWandering = 5,
}

public enum EquipTriggerDecision
{
    Blocked = 0,
    LowImportanceJob = 1,
    BoundedDetour = 2,
}

public static class EquipTriggerPolicy
{
    public static EquipTriggerDecision Evaluate(
        bool isDrafted, bool isPlayerForced, bool isInMentalState, bool isEmergencyOrCombat,
        bool isPutInTheWorkProtected, bool isCarryingThing, LowImportanceActivity activity,
        float? detourCells, AssignmentConfig config)
    {
        if (isDrafted || isPlayerForced || isInMentalState || isEmergencyOrCombat
            || isPutInTheWorkProtected || isCarryingThing)
        {
            return EquipTriggerDecision.Blocked;
        }

        config = config.Normalized();
        bool isEnabled = activity switch
        {
            LowImportanceActivity.Cleaning => config.TriggerOnCleaning,
            LowImportanceActivity.Hauling => config.TriggerOnHauling,
            LowImportanceActivity.GoingToBed => config.TriggerOnGoingToBed,
            LowImportanceActivity.SocializingOrJoy => config.TriggerOnSocializingOrJoy,
            LowImportanceActivity.IdleOrWandering => config.TriggerOnIdleOrWandering,
            _ => false,
        };
        if (isEnabled)
            return EquipTriggerDecision.LowImportanceJob;

        return config.EnableBoundedDetour && detourCells is float cells
            && float.IsFinite(cells) && cells >= 0f && cells <= config.MaxDetourCells
            ? EquipTriggerDecision.BoundedDetour
            : EquipTriggerDecision.Blocked;
    }

    public static float ComputeDetourDistance(float distToWeapon, float distWeaponToDestination, float directDistance)
    {
        if (!float.IsFinite(distToWeapon) || distToWeapon < 0f
            || !float.IsFinite(distWeaponToDestination) || distWeaponToDestination < 0f
            || !float.IsFinite(directDistance) || directDistance < 0f)
        {
            return float.PositiveInfinity;
        }

        return MathF.Max(0f, distToWeapon + distWeaponToDestination - directDistance);
    }
}
