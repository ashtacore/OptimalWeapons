using System;
using System.Linq;
using OptimalWeapons.Domain;
using static OptimalWeapons.Domain.RoleAssignmentReason;

namespace OptimalWeapons.Tests;

internal static class RoleAssignerTests
{
    public static void ZeroSightPrecedesShootingPassion()
    {
        foreach (float sight in new[] { 0f, 0.001f })
        {
            PawnSnapshot[] pawns = [new(1, "Colonist", PermanentSightCapacity: sight, ShootingPassion: PassionLevel.Major)];

            Expect(RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults)[0], 1, WeaponKind.Melee, ZeroSight);
            Expect(RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults with { ZeroSightForcesMelee = false })[0],
                1, WeaponKind.Ranged, ShootingPassion);
        }
    }

    public static void BrawlerPrecedesShootingPassion()
    {
        PawnSnapshot[] pawns = [new(1, "Colonist", IsBrawler: true, ShootingPassion: PassionLevel.Minor)];

        Expect(RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults)[0], 1, WeaponKind.Melee, Brawler);
        Expect(RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults with { BrawlerForcesMelee = false })[0],
            1, WeaponKind.Ranged, ShootingPassion);
    }

    public static void PassionPrecedenceRespectsSettings()
    {
        PawnSnapshot[] pawns = [new(1, "Colonist", ShootingPassion: PassionLevel.Minor, MeleePassion: PassionLevel.Major)];
        var defaults = AssignmentConfig.Defaults;
        var meleeFirst = defaults with { MajorMeleeBeatsShootingPassion = true };

        Expect(RoleAssigner.AssignRoles(pawns, defaults)[0], 1, WeaponKind.Ranged, ShootingPassion);
        Expect(RoleAssigner.AssignRoles(pawns, meleeFirst)[0], 1, WeaponKind.Melee, MajorMeleePassion);
        Expect(RoleAssigner.AssignRoles(pawns, defaults with { ShootingPassionForcesRanged = false })[0],
            1, WeaponKind.Melee, MajorMeleePassion);
        Expect(RoleAssigner.AssignRoles(pawns, meleeFirst with { MajorMeleePassionForcesMelee = false })[0],
            1, WeaponKind.Ranged, ShootingPassion);
    }

    public static void SingleColonistUsesSkillsThenPassionsThenTraits()
    {
        var config = AssignmentConfig.Defaults with { ShootingPassionForcesRanged = false };
        var pawn = new PawnSnapshot(1, "Colonist");
        (PawnSnapshot Pawn, WeaponKind Role)[] cases =
        [
            (pawn with { MeleeSkill = 9, ShootingSkill = 5 }, WeaponKind.Melee),
            (pawn with { ShootingSkill = 9, MeleeSkill = 5, IsTough = true }, WeaponKind.Ranged),
            (pawn with { MeleePassion = PassionLevel.Minor }, WeaponKind.Melee),
            (pawn with { ShootingPassion = PassionLevel.Minor, IsNimble = true }, WeaponKind.Ranged),
            (pawn with { IsNimble = true }, WeaponKind.Melee),
            (pawn with { IsJogger = true }, WeaponKind.Ranged),
        ];

        foreach (var (candidate, role) in cases)
            Expect(RoleAssigner.AssignRoles([candidate], config)[0], 1, role, SingleColonistBestCombat);
    }

    public static void SingleColonistUsesRatioRulesWhenBestCombatIsDisabled()
    {
        PawnSnapshot[] pawns = [new(1, "Shooter", ShootingSkill: 12, MeleeSkill: 2)];
        var config = AssignmentConfig.Defaults with
        {
            SingleColonistUsesBestCombat = false,
            SmallColonyMinMeleeCount = 0,
        };

        Expect(RoleAssigner.AssignRoles(pawns, config)[0], 1, WeaponKind.Ranged, RatioRanged);
        Expect(RoleAssigner.AssignRoles(pawns, config with { SmallColonyMinMeleeCount = 2 })[0],
            1, WeaponKind.Melee, RatioMinMelee);
        Expect(RoleAssigner.AssignRoles(pawns, config with { TargetRangedRatio = 0f })[0],
            1, WeaponKind.Melee, RatioMeleeFallback);
    }

    public static void SmallColoniesReserveOneMeleeSlotForTheBestCandidate()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Shooter", ShootingSkill: 12, MeleeSkill: 11),
            new(2, "Melee fighter", ShootingSkill: 2, MeleeSkill: 10),
            new(3, "Generalist", ShootingSkill: 6, MeleeSkill: 8),
        ];

        foreach (int size in new[] { 2, 3 })
        {
            var assignments = RoleAssigner.AssignRoles(pawns[..size], AssignmentConfig.Defaults);
            Expect(assignments[0], 1, WeaponKind.Ranged, RatioRanged);
            Expect(assignments[1], 2, WeaponKind.Melee, RatioMinMelee);
            if (size == 3)
                Expect(assignments[2], 3, WeaponKind.Ranged, RatioRanged);
        }
    }

    public static void LargeColoniesRoundUpRangedTargetAndCountExistingMelee()
    {
        foreach (var (size, rangedCount) in new[] { (4, 2), (5, 3), (8, 6), (9, 7) })
        {
            var pawns = Enumerable.Range(1, size).Select(id => new PawnSnapshot(id, $"Colonist {id}")).ToArray();
            pawns[0] = pawns[0] with { IsBrawler = true };
            var assignments = RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults);

            Expect(assignments[0], 1, WeaponKind.Melee, Brawler);
            Expect(assignments[1], 2, WeaponKind.Melee, RatioMinMelee);
            TestRunner.Equal(rangedCount, assignments.Count(assignment => assignment.Reason == RatioRanged),
                $"Ranged slots in a colony of {size}");
        }
    }

    public static void RangedTargetRoundsUpOnlyForFractionalSlots()
    {
        var config = AssignmentConfig.Defaults with { MinMeleeCount = 1 };
        foreach (var (size, ratio, rangedCount) in new[] { (25, 0.6f, 15), (50, 0.6f, 30), (100, 0.7f, 70), (10, 0.7f, 7), (10, 0.3f, 3), (5, 0.75f, 4) })
        {
            var pawns = Enumerable.Range(1, size).Select(id => new PawnSnapshot(id, $"Colonist {id}")).ToArray();
            var assignments = RoleAssigner.AssignRoles(pawns, config with { TargetRangedRatio = ratio });

            TestRunner.Equal(rangedCount, assignments.Count(assignment => assignment.AssignedRole == WeaponKind.Ranged),
                $"Ranged colonists at ratio {ratio} in a colony of {size}");
        }
    }

    public static void PacifistsAndChildrenAreExcludedBeforeOverridesAndRatios()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Pacifist", IsCapableOfViolence: false, RoleOverride: PawnRoleOverride.ForceRanged),
            new(2, "Child", CanEquipWeapons: false, RoleOverride: PawnRoleOverride.Ignore),
            new(3, "Melee fighter", MeleeSkill: 10),
            new(4, "First shooter"),
            new(5, "Second shooter"),
        ];

        var assignments = RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults);
        Expect(assignments[0], 1, null, Excluded, false);
        Expect(assignments[1], 2, null, Excluded, false);
        Expect(assignments[2], 3, WeaponKind.Melee, RatioMinMelee);
        Expect(assignments[3], 4, WeaponKind.Ranged, RatioRanged);
        Expect(assignments[4], 5, WeaponKind.Ranged, RatioRanged);
    }

    public static void OverridesTakePrecedenceAndArmedLocksFillRatioSlots()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Forced ranged", PermanentSightCapacity: 0f, RoleOverride: PawnRoleOverride.ForceRanged),
            new(2, "Forced melee", ShootingPassion: PassionLevel.Major, RoleOverride: PawnRoleOverride.ForceMelee),
            new(3, "Locked ranged", IsBrawler: true, RoleOverride: PawnRoleOverride.LockCurrent, EquippedWeaponKind: WeaponKind.Ranged),
            new(4, "Locked melee", ShootingPassion: PassionLevel.Major, RoleOverride: PawnRoleOverride.LockCurrent, EquippedWeaponKind: WeaponKind.Melee),
            new(5, "Ignored", RoleOverride: PawnRoleOverride.Ignore, EquippedWeaponKind: WeaponKind.Ranged),
            new(6, "First shooter", ShootingSkill: 8),
            new(7, "Second shooter", ShootingSkill: 8, PermanentSightCapacity: 0.8f),
            new(8, "First fallback", ShootingSkill: 8, PermanentSightCapacity: 0.5f),
            new(9, "Second fallback"),
        ];

        var assignments = RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults with { TargetRangedRatio = 0.5f });
        Expect(assignments[0], 1, WeaponKind.Ranged, ForcedRanged);
        Expect(assignments[1], 2, WeaponKind.Melee, ForcedMelee);
        Expect(assignments[2], 3, WeaponKind.Ranged, LockedCurrent);
        Expect(assignments[3], 4, WeaponKind.Melee, LockedCurrent);
        Expect(assignments[4], 5, null, Ignored, false);
        Expect(assignments[5], 6, WeaponKind.Ranged, RatioRanged);
        Expect(assignments[6], 7, WeaponKind.Ranged, RatioRanged);
        Expect(assignments[7], 8, WeaponKind.Melee, RatioMeleeFallback);
        Expect(assignments[8], 9, WeaponKind.Melee, RatioMeleeFallback);
    }

    public static void UnarmedLocksCountAsEligibleAndRemainUnarmed()
    {
        PawnSnapshot[] pawns =
        [
            new(1, "Locked unarmed", RoleOverride: PawnRoleOverride.LockCurrent, MeleeSkill: 20),
            new(2, "First melee"),
            new(3, "Second melee"),
            new(4, "Shooter"),
        ];

        var assignments = RoleAssigner.AssignRoles(pawns, AssignmentConfig.Defaults);
        Expect(assignments[0], 1, null, LockedCurrent);
        Expect(assignments[1], 2, WeaponKind.Melee, RatioMinMelee);
        Expect(assignments[2], 3, WeaponKind.Melee, RatioMinMelee);
        Expect(assignments[3], 4, WeaponKind.Ranged, RatioRanged);
    }

    public static void PawnIdBreaksTiesRegardlessOfInputOrder()
    {
        PawnSnapshot[] pawns = [new(1, "One"), new(2, "Two"), new(3, "Three"), new(4, "Four"), new(5, "Five")];
        PawnSnapshot[] shuffled = [pawns[3], pawns[1], pawns[4], pawns[0], pawns[2]];
        var config = AssignmentConfig.Defaults with { TargetRangedRatio = 0.4f };

        var baseline = RoleAssigner.AssignRoles(pawns, config);
        var reordered = RoleAssigner.AssignRoles(shuffled, config);
        Expect(baseline[0], 1, WeaponKind.Melee, RatioMinMelee);
        Expect(baseline[1], 2, WeaponKind.Melee, RatioMinMelee);
        Expect(baseline[2], 3, WeaponKind.Ranged, RatioRanged);
        Expect(baseline[3], 4, WeaponKind.Ranged, RatioRanged);
        Expect(baseline[4], 5, WeaponKind.Melee, RatioMeleeFallback);

        for (int index = 0; index < shuffled.Length; index++)
        {
            int pawnId = shuffled[index].PawnId;
            TestRunner.Equal(baseline.Single(assignment => assignment.PawnId == pawnId), reordered[index],
                $"Assignment for pawn {pawnId} after shuffling input");
        }
    }

    private static void Expect(
        PawnRoleAssignment actual, int pawnId, WeaponKind? role, RoleAssignmentReason reason, bool eligible = true) =>
        TestRunner.Equal(new PawnRoleAssignment(pawnId, role, reason, eligible), actual, $"Assignment for pawn {pawnId}");
}
