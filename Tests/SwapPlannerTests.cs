using System.Linq;
using OptimalWeapons.Domain;
using static OptimalWeapons.Tests.TestRunner;

namespace OptimalWeapons.Tests;

internal static class SwapPlannerTests
{
    internal static void OrdersActionsBySourcePriority()
    {
        PawnSnapshot[] pawns = [Pawn(1, 11), Pawn(2, 12), Pawn(3), Pawn(4), Pawn(5)];
        WeaponSnapshot[] weapons =
        [
            Equipped(11, 1), Equipped(12, 2),
            Weapon(13, WeaponLocationKind.PawnInventory) with { OwnerPawnId = 3 },
            Weapon(14, WeaponLocationKind.Ground), Weapon(15, WeaponLocationKind.ShelfOrStockpile),
        ];
        WeaponAssignment[] assignments =
        [
            Wants(1, 12), Wants(2, 11), Wants(3, 13), Wants(4, 14), Wants(5, 15),
        ];

        var actions = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults);

        Equal(4, actions.Count, "Action count");
        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 5, 15), actions[0], "Shelf first");
        Equal(new SwapAction(SwapActionKind.EquipFromGround, 4, 14), actions[1], "Ground second");
        Equal(new SwapAction(SwapActionKind.EquipFromInventory, 3, 13, 3), actions[2], "Own inventory third");
        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 1, 12, 2, 11), actions[3], "Swap last");
    }

    internal static void OpenChainWaitsForCurrentWeaponToBeReleased()
    {
        var actions = SwapPlanner.PlanNextActions(
            [Pawn(1, 11), Pawn(2, 12)],
            [Equipped(11, 1), Equipped(12, 2), Weapon(13, WeaponLocationKind.ShelfOrStockpile)],
            [Wants(2, 11), Wants(1, 13)], AssignmentConfig.Defaults);

        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 1, 13), actions.Single(), "Only the direct pickup");
    }

    internal static void ExchangesTwoEquippedWeaponsAtomically()
    {
        var actions = SwapPlanner.PlanNextActions(
            [Pawn(2, 12), Pawn(1, 11)], [Equipped(12, 2), Equipped(11, 1)],
            [Wants(2, 11), Wants(1, 12)], AssignmentConfig.Defaults);

        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 1, 12, 2, 11), actions.Single(),
            "Both exchange targets with the lower pawn ID first");
    }

    internal static void PrefersAnEligibleUnassignedShelfBuffer()
    {
        var actions = SwapPlanner.PlanNextActions(
            [Pawn(1, 11), Pawn(2, 12), Pawn(3)],
            [
                Equipped(11, 1), Equipped(12, 2),
                Weapon(13, WeaponLocationKind.ShelfOrStockpile) with { MeleeDps = 100 },
                Weapon(14, WeaponLocationKind.ShelfOrStockpile) with { MeleeDps = 90, BiocodedPawnId = 3 },
                Weapon(15, WeaponLocationKind.ShelfOrStockpile) with { MeleeDps = 2 },
                Weapon(17, WeaponLocationKind.ShelfOrStockpile) with { MeleeDps = 8 },
                Weapon(16, WeaponLocationKind.ShelfOrStockpile) with { MeleeDps = 8 },
                Weapon(18, WeaponLocationKind.Ground) with
                {
                    Kind = WeaponKind.Ranged, ProjectileDamage = 500, BurstShotCount = 1,
                    CooldownSeconds = 1, AccuracyShort = 1, AccuracyMedium = 1, Range = 30,
                },
                Weapon(19, WeaponLocationKind.ShelfOrStockpile) with
                {
                    Kind = WeaponKind.Ranged, ProjectileDamage = 500, BurstShotCount = 1,
                    CooldownSeconds = 1, AccuracyShort = 1, AccuracyMedium = 1, Range = 30,
                    IsExplosiveOrUtility = true,
                },
            ],
            [
                Wants(2, 11), Wants(1, 12) with { AssignedRole = WeaponKind.Ranged },
                Wants(3, 13) with { Status = WeaponAssignmentStatus.SuppressedByCooldown },
            ], AssignmentConfig.Defaults);

        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 2, 16, IsCycleBreakBuffer: true),
            actions.Single(), "Buffer ranks eligible role matches by score and then weapon ID");
    }

    internal static void ThreePawnCycleConvergesInTwoArmedExchanges()
    {
        PawnSnapshot[] pawns = [Pawn(1, 11), Pawn(2, 12), Pawn(3, 13)];
        WeaponSnapshot[] weapons = [Equipped(11, 1), Equipped(12, 2), Equipped(13, 3)];
        WeaponAssignment[] assignments = [Wants(1, 12), Wants(2, 13), Wants(3, 11)];

        for (int step = 0; step < 2; step++)
        {
            var swap = SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults).Single();
            Equal(SwapActionKind.PairwiseSwap, swap.Kind, $"Action kind at step {step + 1}");
            var primary = pawns.Single(pawn => pawn.PawnId == swap.PrimaryPawnId);
            var secondary = pawns.Single(pawn => pawn.PawnId == swap.SecondaryPawnId);
            Equal(secondary.EquippedWeaponId, (int?)swap.TargetWeaponId, "Primary receives partner's current weapon");
            Equal(primary.EquippedWeaponId, swap.SecondaryTargetWeaponId, "Partner receives primary's current weapon");

            pawns = pawns.Select(pawn => pawn.PawnId == primary.PawnId
                ? pawn with { EquippedWeaponId = swap.TargetWeaponId }
                : pawn.PawnId == secondary.PawnId
                    ? pawn with { EquippedWeaponId = swap.SecondaryTargetWeaponId }
                    : pawn).ToArray();
            Equal(3, pawns.Where(pawn => pawn.EquippedWeaponId.HasValue)
                .Select(pawn => pawn.EquippedWeaponId).Distinct().Count(), "All three pawns still hold distinct weapons");

            weapons = weapons.Select(weapon => weapon with
            {
                OwnerPawnId = pawns.Single(pawn => pawn.EquippedWeaponId == weapon.WeaponId).PawnId,
            }).ToArray();
            assignments = assignments.Select(assignment =>
            {
                int? current = pawns.Single(pawn => pawn.PawnId == assignment.PawnId).EquippedWeaponId;
                return assignment with
                {
                    CurrentWeaponId = current,
                    Status = current == assignment.TargetWeaponId
                        ? WeaponAssignmentStatus.Unchanged : WeaponAssignmentStatus.Upgrade,
                };
            }).ToArray();
            Equal(step == 0 ? 2 : 0, assignments.Count(assignment => assignment.NeedsChange),
                $"Remaining changes after step {step + 1}");
        }

        Equal(0, SwapPlanner.PlanNextActions(pawns, weapons, assignments, AssignmentConfig.Defaults).Count,
            "No further actions after convergence");
    }

    internal static void SkipsAnExchangeThatWouldLendARangedWeaponToAZeroSightPawn()
    {
        var actions = SwapPlanner.PlanNextActions(
            [Pawn(1, 11), Pawn(2, 12) with { PermanentSightCapacity = 0 }, Pawn(3, 13)],
            [Equipped(11, 1) with { Kind = WeaponKind.Ranged }, Equipped(12, 2), Equipped(13, 3)],
            [Wants(1, 12), Wants(2, 13), Wants(3, 11)], AssignmentConfig.Defaults);

        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 2, 13, 3, 12), actions.Single(),
            "The zero-sight pawn receives melee and the ranged weapon stays equipped");
    }

    internal static void AnUnarmedPawnCannotDisarmAHolder()
    {
        var actions = SwapPlanner.PlanNextActions(
            [Pawn(1), Pawn(2, 12)], [Equipped(12, 2)],
            [Wants(1, 12) with { Status = WeaponAssignmentStatus.EquipUnarmed }],
            AssignmentConfig.Defaults);

        Equal(0, actions.Count, "An unarmed pawn has no weapon to exchange for the holder's weapon");
    }

    internal static void ReservesWeaponsAndAllParticipatingPawnsAcrossThePass()
    {
        PawnSnapshot[] pawns =
        [
            Pawn(5, 15), Pawn(4, 14), Pawn(3), Pawn(2), Pawn(1, 11), Pawn(6), Pawn(7), Pawn(9, 19), Pawn(8, 18),
        ];
        WeaponSnapshot[] weapons =
        [
            Equipped(11, 1), Equipped(14, 4), Equipped(15, 5), Equipped(18, 8), Equipped(19, 9),
            Weapon(20, WeaponLocationKind.ShelfOrStockpile),
            Weapon(21, WeaponLocationKind.PawnInventory) with { OwnerPawnId = 5 },
            Weapon(22, WeaponLocationKind.PawnInventory) with { OwnerPawnId = 1 },
            Weapon(23, WeaponLocationKind.PawnInventory) with { OwnerPawnId = 5 },
        ];
        var actions = SwapPlanner.PlanNextActions(pawns, weapons,
            [
                Wants(7, 23), Wants(6, 22), Wants(5, 14), Wants(4, 15), Wants(3, 21), Wants(2, 20), Wants(1, 20),
                Wants(9, 18), Wants(8, 19),
            ],
            AssignmentConfig.Defaults);

        Equal(3, actions.Count, "Contested pickups and the inventory holder leave room for one independent swap");
        Equal(new SwapAction(SwapActionKind.EquipFromShelf, 1, 20), actions[0], "Lower pawn ID claims the shelf weapon");
        Equal(new SwapAction(SwapActionKind.EquipFromInventory, 3, 21, 5), actions[1], "The holder serves one action");
        Equal(new SwapAction(SwapActionKind.PairwiseSwap, 8, 19, 9, 18), actions[2], "The independent cycle can swap");
        var participants = actions.SelectMany(action => new int?[] { action.PrimaryPawnId, action.SecondaryPawnId }
            .Distinct()).OfType<int>().ToArray();
        var involvedWeapons = actions.SelectMany(action => new int?[]
        {
            action.TargetWeaponId, action.SecondaryTargetWeaponId,
            pawns.Single(pawn => pawn.PawnId == action.PrimaryPawnId).EquippedWeaponId,
        }.Distinct()).OfType<int>().ToArray();
        Equal(participants.Length, participants.Distinct().Count(), "Pawns appear in at most one action");
        Equal(involvedWeapons.Length, involvedWeapons.Distinct().Count(), "Weapons appear in at most one action");
    }

    private static PawnSnapshot Pawn(int id, int? equipped = null) => new(id, $"Pawn {id}", EquippedWeaponId: equipped);

    private static WeaponSnapshot Weapon(int id, WeaponLocationKind location) =>
        new() { WeaponId = id, Location = location, Kind = WeaponKind.Melee, MeleeDps = 5 };

    private static WeaponSnapshot Equipped(int id, int owner) =>
        Weapon(id, WeaponLocationKind.Equipped) with { OwnerPawnId = owner };

    private static WeaponAssignment Wants(int pawnId, int weaponId) =>
        new(pawnId, WeaponKind.Melee, weaponId, 0f, null, 0f, WeaponAssignmentStatus.Upgrade);
}
