using System.Collections.Generic;
using System.Linq;

namespace OptimalWeapons.Domain;

/// <summary>
/// Pure domain rules for player-triggered urgent weapon rearming (per-pawn Equip and colony-wide Equip All).
/// </summary>
public static class UrgentEquipPolicy
{
    public static bool CanUrgentlyEquip(
        bool isAvailable,
        bool isDrafted,
        bool isInMentalState,
        bool isEmergencyOrCombat,
        bool isProtectedWork,
        bool isPlayerForced)
    {
        return isAvailable && !isDrafted && !isInMentalState
            && !isEmergencyOrCombat && !isProtectedWork && !isPlayerForced;
    }

    public static IReadOnlyList<SwapAction> PrioritizeForUrgentRearm(
        IReadOnlyList<SwapAction> actions,
        IReadOnlyDictionary<int, PawnSnapshot> pawnsById,
        int? prioritizedPawnId = null)
    {
        return actions
            .OrderByDescending(action => action.PrimaryPawnId == prioritizedPawnId)
            .ThenByDescending(action => pawnsById.TryGetValue(action.PrimaryPawnId, out var pawn) && pawn.EquippedWeaponId == null)
            .ThenBy(action => (int)action.Kind)
            .ThenBy(action => action.PrimaryPawnId)
            .ThenBy(action => action.TargetWeaponId)
            .ToArray();
    }
}
