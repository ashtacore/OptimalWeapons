using System.Collections.Generic;
using System.Linq;
using OptimalWeapons.Domain;
using static OptimalWeapons.Tests.TestRunner;

namespace OptimalWeapons.Tests;

internal static class UrgentEquipPolicyTests
{
    internal static void HardBlocksPreventBothSingleAndColonyUrgentRearm()
    {
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(false, false, false, false, false, false),
            "Urgent rearm skips unavailable pawns");
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, true, false, false, false, false),
            "Urgent rearm skips drafted pawns");
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, true, false, false, false),
            "Urgent rearm skips pawns in a mental state");
    }

    internal static void UrgentRearmPreservesEmergenciesProtectedWorkAndManualOrders()
    {
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false,
            isEmergencyOrCombat: true, isProtectedWork: false, isPlayerForced: false),
            "Urgent rearm preserves emergency and combat jobs");
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false,
            isEmergencyOrCombat: false, isProtectedWork: true, isPlayerForced: false),
            "Urgent rearm preserves protected work such as refueling");
        Equal(false, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false,
            isEmergencyOrCombat: false, isProtectedWork: false, isPlayerForced: true),
            "Urgent rearm preserves current and queued manual orders");
        Equal(true, UrgentEquipPolicy.CanUrgentlyEquip(true, false, false,
            isEmergencyOrCombat: false, isProtectedWork: false, isPlayerForced: false),
            "Urgent rearm can interrupt ordinary work");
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

    internal static void UrgentPlannerReservesSharedHolderAccordingToEquipMode()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Armed holder", EquippedWeaponId: 100, EquippedWeaponKind: WeaponKind.Melee),
            new(2, "Unarmed recipient"),
        ];
        WeaponSnapshot[] weapons =
        [
            new() { WeaponId = 100, Kind = WeaponKind.Melee, Location = WeaponLocationKind.Equipped, OwnerPawnId = 1, MeleeDps = 5 },
            new() { WeaponId = 101, Kind = WeaponKind.Melee, Location = WeaponLocationKind.ShelfOrStockpile, MeleeDps = 10 },
            new() { WeaponId = 102, Kind = WeaponKind.Melee, Location = WeaponLocationKind.PawnInventory, OwnerPawnId = 1, MeleeDps = 5 },
        ];
        WeaponAssignment[] assignments =
        [
            new(1, WeaponKind.Melee, 101, 10f, 100, 5f, WeaponAssignmentStatus.Upgrade),
            new(2, WeaponKind.Melee, 102, 5f, null, 0f, WeaponAssignmentStatus.EquipUnarmed),
        ];

        var equipAll = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults,
            prioritizeUnarmedFirst: true, prioritizedPawnId: null);
        var equipHolder = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults,
            prioritizeUnarmedFirst: true, prioritizedPawnId: 1);
        var ordinary = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults, prioritizeUnarmedFirst: false);

        Equal(new SwapAction(SwapActionKind.EquipFromInventory, 2, 102, 1), equipAll.Single(),
            "Equip All reserves the holder for the unarmed pawn's pickup");
        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 1, 101), equipHolder.Single(),
            "Single-pawn Equip reserves the selected holder for their own shelf upgrade");
        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 1, 101), ordinary.Single(),
            "The normal plan reserves the holder for the shelf upgrade");
    }

    internal static void SinglePawnUrgentPlannerStartsUnbufferedCycleWithSelectedReceiver()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "First pawn", EquippedWeaponId: 101, EquippedWeaponKind: WeaponKind.Melee),
            new(2, "Second pawn", EquippedWeaponId: 102, EquippedWeaponKind: WeaponKind.Melee),
            new(3, "Selected pawn", EquippedWeaponId: 103, EquippedWeaponKind: WeaponKind.Melee),
        ];
        WeaponSnapshot[] weapons =
        [
            new() { WeaponId = 101, Kind = WeaponKind.Melee, Location = WeaponLocationKind.Equipped, OwnerPawnId = 1, MeleeDps = 5 },
            new() { WeaponId = 102, Kind = WeaponKind.Melee, Location = WeaponLocationKind.Equipped, OwnerPawnId = 2, MeleeDps = 5 },
            new() { WeaponId = 103, Kind = WeaponKind.Melee, Location = WeaponLocationKind.Equipped, OwnerPawnId = 3, MeleeDps = 5 },
        ];
        WeaponAssignment[] assignments =
        [
            new(1, WeaponKind.Melee, 102, 10f, 101, 5f, WeaponAssignmentStatus.Upgrade),
            new(2, WeaponKind.Melee, 103, 10f, 102, 5f, WeaponAssignmentStatus.Upgrade),
            new(3, WeaponKind.Melee, 101, 10f, 103, 5f, WeaponAssignmentStatus.Upgrade),
        ];

        var equipSelected = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults,
            prioritizeUnarmedFirst: true, prioritizedPawnId: 3);

        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 3, 101, 1, 103), equipSelected.Single(),
            "The selected pawn receives their target weapon in the first pairwise exchange");
    }

    internal static void CooldownFreeMatchingRevealsMutualSwapForCoolingShooters()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Low-skill shooter", ShootingSkill: 3, RoleOverride: PawnRoleOverride.ForceRanged,
                EquippedWeaponId: 102, EquippedWeaponKind: WeaponKind.Ranged, LastSwapTick: 100),
            new(2, "High-skill shooter", ShootingSkill: 18, RoleOverride: PawnRoleOverride.ForceRanged,
                EquippedWeaponId: 101, EquippedWeaponKind: WeaponKind.Ranged, LastSwapTick: 100),
        ];
        WeaponSnapshot[] weapons =
        [
            new()
            {
                WeaponId = 101, Kind = WeaponKind.Ranged, Location = WeaponLocationKind.Equipped, OwnerPawnId = 2,
                BurstShotCount = 4, TicksBetweenBurstShots = 10, WarmupSeconds = 0.5f, CooldownSeconds = 1f,
                ProjectileDamage = 10f, AccuracyTouch = 0.8f, AccuracyShort = 0.7f,
                AccuracyMedium = 0.45f, AccuracyLong = 0.2f, Range = 20f,
            },
            new()
            {
                WeaponId = 102, Kind = WeaponKind.Ranged, Location = WeaponLocationKind.Equipped, OwnerPawnId = 1,
                WarmupSeconds = 3.5f, CooldownSeconds = 2f, ProjectileDamage = 45f, AccuracyTouch = 0.6f,
                AccuracyShort = 0.8f, AccuracyMedium = 0.9f, AccuracyLong = 0.9f, Range = 45f,
            },
        ];
        var config = AssignmentConfig.Defaults with { SwapCooldownTicks = 50 };
        const int tick = 101;
        var normal = WeaponMatcher.MatchWeapons(pawns, weapons, config, tick);
        foreach (var assignment in normal)
            Equal(WeaponAssignmentStatus.Unchanged, assignment.Status, "Cooldown hides the mutual upgrade");
        Equal(0, SwapPlanner.PlanNextActions(pawns, weapons, normal, config).Count,
            "The automatic plan leaves both cooling shooters equipped as they are");

        var urgentConfig = config with { SwapCooldownTicks = 0 };
        var urgent = WeaponMatcher.MatchWeapons(pawns, weapons, urgentConfig, tick);
        foreach (var assignment in urgent)
            Equal(true, assignment.NeedsChange, "The urgent assignment reveals the upgrade for each shooter");
        var actions = SwapPlanner.PlanNextActions(pawns, weapons, urgent, urgentConfig, prioritizeUnarmedFirst: true);
        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 1, 101, 2, 102), actions.Single(),
            "The urgent plan exchanges the two equipped weapons");
    }
}
