using System.Collections.Generic;
using OptimalWeapons.Domain;
using static OptimalWeapons.Tests.TestRunner;

namespace OptimalWeapons.Tests;

internal static class UrgentEquipPolicyTests
{
    internal static void HardBlocksPreventBothSingleAndColonyUrgentRearm()
    {
        foreach (bool single in new[] { false, true })
        {
            Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(false, false, false, false, false, single),
                $"Unavailable pawn blocked (single={single})");
            Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, true, false, false, false, single),
                $"Drafted pawn blocked (single={single})");
            Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, true, false, false, single),
                $"Mental state pawn blocked (single={single})");
        }
    }

    internal static void ColonyEquipAllSkipsEmergenciesAndManualOrdersWhileSinglePawnOverrides()
    {
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false, isEmergencyOrCombat: true, isPlayerForced: false, isSinglePawnCommand: false),
            "Equip All skips colonists tending, rescuing, or firefighting");
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false, isEmergencyOrCombat: false, isPlayerForced: true, isSinglePawnCommand: false),
            "Equip All preserves existing manual player orders");
        Equal(true, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false, isEmergencyOrCombat: false, isPlayerForced: false, isSinglePawnCommand: false),
            "Equip All orders ordinary working colonists");

        Equal(true, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false, isEmergencyOrCombat: true, isPlayerForced: false, isSinglePawnCommand: true),
            "Single-pawn Equip overrides current non-drafted task when explicitly clicked");
        Equal(true, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false, isEmergencyOrCombat: false, isPlayerForced: true, isSinglePawnCommand: true),
            "Single-pawn Equip replaces prior manual task when explicitly clicked");
    }

    internal static void UrgentRearmPrioritizesUnarmedColonistsBeforeArmedUpgrades()
    {
        var pawns = new Dictionary<int, PawnSnapshot>
        {
            [1] = new(1, "Armed Upgrade", EquippedWeaponId: 100),
            [2] = new(2, "Downed Unarmed Ground", EquippedWeaponId: null),
            [3] = new(3, "Downed Unarmed Shelf", EquippedWeaponId: null),
            [4] = new(4, "Armed Swap", EquippedWeaponId: 104),
        };
        SwapAction[] actions =
        [
            new(SwapActionKind.EquipFromShelf, 1, 201),
            new(SwapActionKind.PairwiseSwap, 4, 204, SecondaryPawnId: 5, SecondaryTargetWeaponId: 104),
            new(SwapActionKind.EquipFromGround, 2, 202),
            new(SwapActionKind.EquipFromShelf, 3, 203),
        ];

        var ordered = UrgentEquipPolicy.PrioritizeForUrgentRearm(actions, pawns);
        Equal(3, ordered[0].PrimaryPawnId, "Unarmed shelf pickup runs first");
        Equal(2, ordered[1].PrimaryPawnId, "Unarmed ground pickup runs before armed shelf upgrade");
        Equal(1, ordered[2].PrimaryPawnId, "Armed shelf upgrade runs before pairwise swap");
        Equal(4, ordered[3].PrimaryPawnId, "Armed pairwise swap runs last");
    }
}
