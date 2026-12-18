using System;
using System.Collections.Generic;
using System.Linq;

namespace OptimalWeapons.Domain;

public static class RoleAssigner
{
    public static IReadOnlyList<PawnRoleAssignment> AssignRoles(
        IReadOnlyList<PawnSnapshot> pawns,
        AssignmentConfig config)
    {
        config = config.Normalized();

        var assignments = new PawnRoleAssignment[pawns.Count];
        var unassigned = new List<(PawnSnapshot Pawn, int Index)>();
        int eligibleCount = 0;
        int assignedMelee = 0;
        int assignedRanged = 0;

        for (int index = 0; index < pawns.Count; index++)
        {
            var pawn = pawns[index];
            var assignment = AssignByRule(pawn, config);
            if (assignment is null)
            {
                unassigned.Add((pawn, index));
                eligibleCount++;
                continue;
            }

            assignments[index] = assignment;
            if (!assignment.IsEligibleForAssignment)
                continue;

            eligibleCount++;
            if (assignment.AssignedRole == WeaponKind.Melee)
                assignedMelee++;
            else if (assignment.AssignedRole == WeaponKind.Ranged)
                assignedRanged++;
        }

        if (unassigned.Count == 0)
            return assignments;

        if (eligibleCount == 1 && config.SingleColonistUsesBestCombat)
        {
            var (pawn, index) = unassigned[0];
            assignments[index] = new(pawn.PawnId, BestCombatRole(pawn), RoleAssignmentReason.SingleColonistBestCombat, true);
            return assignments;
        }

        int minMelee = Math.Min(eligibleCount, eligibleCount <= 3 ? config.SmallColonyMinMeleeCount : config.MinMeleeCount);
        int maxRanged = eligibleCount - minMelee;
        // Convert the normalized float ratio to decimal so exact decimal targets (e.g., 0.6f) never over-round.
        int roundedRanged = (int)Math.Ceiling(eligibleCount * (decimal)config.TargetRangedRatio);
        int targetRanged = Math.Clamp(roundedRanged, 0, maxRanged);
        int meleeDeficit = Math.Max(0, minMelee - assignedMelee);
        int rangedDeficit = Math.Max(0, targetRanged - assignedRanged);

        var meleeCandidates = unassigned
            .OrderByDescending(candidate => (long)candidate.Pawn.MeleeSkill - candidate.Pawn.ShootingSkill)
            .ThenByDescending(candidate => candidate.Pawn.MeleeSkill)
            .ThenByDescending(candidate => candidate.Pawn.MeleePassion)
            .ThenByDescending(candidate => MeleeTraitBonus(candidate.Pawn))
            .ThenBy(candidate => candidate.Pawn.PawnId);

        foreach (var (pawn, index) in meleeCandidates.Take(meleeDeficit))
            assignments[index] = new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.RatioMinMelee, true);

        var rangedCandidates = unassigned
            .Where(candidate => assignments[candidate.Index] is null)
            .OrderByDescending(candidate => (long)candidate.Pawn.ShootingSkill - candidate.Pawn.MeleeSkill)
            .ThenByDescending(candidate => candidate.Pawn.ShootingSkill)
            .ThenByDescending(candidate => candidate.Pawn.PermanentSightCapacity)
            .ThenBy(candidate => candidate.Pawn.PawnId);

        foreach (var (pawn, index) in rangedCandidates.Take(rangedDeficit))
            assignments[index] = new(pawn.PawnId, WeaponKind.Ranged, RoleAssignmentReason.RatioRanged, true);

        foreach (var (pawn, index) in unassigned)
            assignments[index] ??= new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.RatioMeleeFallback, true);

        return assignments;
    }

    private static PawnRoleAssignment? AssignByRule(PawnSnapshot pawn, AssignmentConfig config)
    {
        if (!pawn.IsCapableOfViolence || !pawn.CanEquipWeapons)
            return new(pawn.PawnId, null, RoleAssignmentReason.Excluded, false);

        switch (pawn.RoleOverride)
        {
            case PawnRoleOverride.Ignore:
                return new(pawn.PawnId, null, RoleAssignmentReason.Ignored, false);
            case PawnRoleOverride.LockCurrent:
                return new(pawn.PawnId, pawn.EquippedWeaponKind, RoleAssignmentReason.LockedCurrent, true);
            case PawnRoleOverride.ForceRanged:
                return new(pawn.PawnId, WeaponKind.Ranged, RoleAssignmentReason.ForcedRanged, true);
            case PawnRoleOverride.ForceMelee:
                return new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.ForcedMelee, true);
        }

        if (config.ZeroSightForcesMelee && pawn.PermanentSightCapacity <= 0.001f)
            return new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.ZeroSight, true);

        if (config.BrawlerForcesMelee && pawn.IsBrawler)
            return new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.Brawler, true);

        bool shootingPassionApplies = config.ShootingPassionForcesRanged && pawn.ShootingPassion >= PassionLevel.Minor;
        bool meleePassionApplies = config.MajorMeleePassionForcesMelee && pawn.MeleePassion == PassionLevel.Major;

        if (meleePassionApplies && (!shootingPassionApplies || config.MajorMeleeBeatsShootingPassion))
            return new(pawn.PawnId, WeaponKind.Melee, RoleAssignmentReason.MajorMeleePassion, true);

        if (shootingPassionApplies)
            return new(pawn.PawnId, WeaponKind.Ranged, RoleAssignmentReason.ShootingPassion, true);

        return null;
    }

    private static WeaponKind BestCombatRole(PawnSnapshot pawn)
    {
        if (pawn.MeleeSkill != pawn.ShootingSkill)
            return pawn.MeleeSkill > pawn.ShootingSkill ? WeaponKind.Melee : WeaponKind.Ranged;

        if (pawn.MeleePassion != pawn.ShootingPassion)
            return pawn.MeleePassion > pawn.ShootingPassion ? WeaponKind.Melee : WeaponKind.Ranged;

        return pawn.IsTough || pawn.IsNimble ? WeaponKind.Melee : WeaponKind.Ranged;
    }

    private static int MeleeTraitBonus(PawnSnapshot pawn) =>
        (pawn.IsTough ? 1 : 0) + (pawn.IsNimble ? 1 : 0) + (pawn.IsJogger ? 1 : 0);
}
