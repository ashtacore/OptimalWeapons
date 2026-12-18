using System;
using System.Collections.Generic;
using System.Linq;

namespace OptimalWeapons.Domain;

public static class WeaponMatcher
{
    public static float ComputeEffectiveShooterAccuracy(PawnSnapshot pawn) =>
        ComputeEffectiveShooterAccuracy(pawn, AssignmentConfig.Defaults);

    public static float ComputeEffectiveShooterAccuracy(PawnSnapshot pawn, AssignmentConfig config)
    {
        double skill = Math.Clamp(pawn.ShootingSkill, 0, 20) / 20.0;
        double sight = float.IsFinite(pawn.PermanentSightCapacity) ? Math.Clamp(pawn.PermanentSightCapacity, 0f, 1.5f) : 1f;
        double effectiveSight = Math.Clamp(1.0 + (sight - 1.0) * config.NormalizedPermanentSightWeight, 0.0, 1.5);
        double accuracyStat = float.IsFinite(pawn.ShootingAccuracyStat) && pawn.ShootingAccuracyStat > 0f
            ? pawn.ShootingAccuracyStat : 1f;
        double traitAdjustment = (pawn.IsCarefulShooter ? 0.2 : 0.0) - (pawn.IsTriggerHappy ? 0.2 : 0.0);
        return (float)Math.Clamp((skill + traitAdjustment) * effectiveSight * accuracyStat, 0.0, 1.0);
    }

    public static float ScoreWeaponForPawn(PawnSnapshot pawn, WeaponProfile profile, WeaponKind assignedRole) =>
        ScoreWeaponForPawn(pawn, profile, assignedRole, AssignmentConfig.Defaults);

    private static float ScoreWeaponForPawn(
        PawnSnapshot pawn, WeaponProfile profile, WeaponKind assignedRole, AssignmentConfig config)
    {
        double multiplier;
        if (profile.Kind == WeaponKind.Ranged)
        {
            double accuracy = ComputeEffectiveShooterAccuracy(pawn, config);
            double precisionWeight = accuracy * accuracy * (3.0 - 2.0 * accuracy);
            double affinity = (1.0 - precisionWeight) * profile.RateOfFireAffinity
                + precisionWeight * profile.PrecisionDamageAffinity;
            // Amplify specialization while retaining some value for any usable ranged profile.
            multiplier = 0.1 + 4.0 * affinity * affinity * affinity;
        }
        else
        {
            multiplier = 0.5 + Math.Clamp(pawn.MeleeSkill, 0, 20) / 20.0
                + (pawn.IsTough ? 0.2 : 0.0) + (pawn.IsNimble ? 0.15 : 0.0) + (pawn.IsBrawler ? 0.15 : 0.0);
        }

        if (profile.Kind != assignedRole)
            multiplier *= 0.15;

        return (float)Math.Min(profile.BaseCombatScore * multiplier, float.MaxValue);
    }

    public static IReadOnlyList<WeaponAssignment> MatchWeapons(
        IReadOnlyList<PawnSnapshot> pawns,
        IReadOnlyList<WeaponSnapshot> weapons,
        AssignmentConfig config,
        int currentTick)
    {
        var normalized = config.Normalized();
        var roles = RoleAssigner.AssignRoles(pawns, normalized);
        var weaponsById = weapons.ToDictionary(weapon => weapon.WeaponId, weapon => new Candidate(weapon, WeaponScorer.Profile(weapon)));
        var reserved = new HashSet<int>();
        var active = new List<MatchRow>();
        var coolingDown = new List<MatchRow>();
        var assignments = new WeaponAssignment[pawns.Count];

        for (int i = 0; i < pawns.Count; i++)
        {
            var pawn = pawns[i];
            var role = roles[i].AssignedRole;
            var current = pawn.EquippedWeaponId is int id ? weaponsById.GetValueOrDefault(id) : null;
            var currentKind = current?.Weapon.Kind ?? pawn.EquippedWeaponKind;
            float currentScore = current is not null && (role ?? currentKind) is WeaponKind scoringRole
                ? ScoreWeaponForPawn(pawn, current.Profile, scoringRole, normalized) : 0f;
            var status = roles[i].Reason switch
            {
                RoleAssignmentReason.Excluded => WeaponAssignmentStatus.Excluded,
                RoleAssignmentReason.Ignored => WeaponAssignmentStatus.Ignored,
                RoleAssignmentReason.LockedCurrent => WeaponAssignmentStatus.Locked,
                _ => WeaponAssignmentStatus.NoEligibleWeapon,
            };
            bool fixedAssignment = status != WeaponAssignmentStatus.NoEligibleWeapon;
            bool keepLockedWeapon = status == WeaponAssignmentStatus.Locked;
            assignments[i] = new(pawn.PawnId, role, keepLockedWeapon ? pawn.EquippedWeaponId : null,
                keepLockedWeapon ? currentScore : 0f, pawn.EquippedWeaponId, currentScore, status)
            {
                RoleReason = roles[i].Reason,
            };

            if (fixedAssignment)
            {
                if (pawn.EquippedWeaponId is int heldId)
                    reserved.Add(heldId);
                continue;
            }

            if (role is not WeaponKind assignedRole)
                continue;

            bool currentEligible = current is not null && WeaponEligibility.CanPawnUseWeapon(pawn, current.Weapon, normalized);
            bool currentMatches = currentEligible && currentKind == assignedRole;
            bool onCooldown = currentEligible && pawn.LastSwapTick != int.MinValue
                && (long)currentTick - pawn.LastSwapTick < normalized.SwapCooldownTicks;
            var row = new MatchRow(i, pawn, assignedRole, currentKind, currentScore, currentEligible, currentMatches, onCooldown);
            if (currentMatches && onCooldown)
            {
                reserved.Add(current!.Weapon.WeaponId);
                coolingDown.Add(row);
            }
            else
            {
                active.Add(row);
            }
        }

        var available = weaponsById.Values.Where(candidate => !reserved.Contains(candidate.Weapon.WeaponId))
            .OrderBy(candidate => candidate.Weapon.WeaponId).ToArray();
        foreach (var row in coolingDown)
        {
            bool betterWeaponExists = available.Any(candidate => candidate.Weapon.Kind == row.Role
                && WeaponEligibility.CanPawnUseWeapon(row.Pawn, candidate.Weapon, normalized)
                && ScoreWeaponForPawn(row.Pawn, candidate.Profile, row.Role, normalized) > row.CurrentScore);
            assignments[row.Index] = assignments[row.Index] with
            {
                TargetWeaponId = row.Pawn.EquippedWeaponId,
                TargetScore = row.CurrentScore,
                Status = betterWeaponExists ? WeaponAssignmentStatus.SuppressedByCooldown : WeaponAssignmentStatus.Unchanged,
            };
        }

        if (active.Count == 0 || available.Length == 0)
            return Array.AsReadOnly(assignments);

        // Column ordering breaks otherwise indistinguishable ties independently of snapshot enumeration.
        active.Sort((left, right) => left.Pawn.PawnId.CompareTo(right.Pawn.PawnId));
        var costs = new MatchCost[active.Count, available.Length];
        var suppressedUpgrade = new WeaponAssignmentStatus[active.Count];
        Array.Fill(suppressedUpgrade, WeaponAssignmentStatus.Unchanged);
        for (int i = 0; i < active.Count; i++)
        {
            var row = active[i];
            double margin = (double)row.CurrentScore * normalized.MinScoreImprovementRatio;
            for (int j = 0; j < available.Length; j++)
            {
                var candidate = available[j];
                var weapon = candidate.Weapon;
                costs[i, j] = MatchCost.Unavailable;
                if (!WeaponEligibility.CanPawnUseWeapon(row.Pawn, weapon, normalized))
                    continue;

                bool isCurrent = weapon.WeaponId == row.Pawn.EquippedWeaponId;
                bool matchesRole = weapon.Kind == row.Role;
                float score = ScoreWeaponForPawn(row.Pawn, candidate.Profile, row.Role, normalized);
                bool improvesRole = row.CurrentKind != row.Role && matchesRole;
                if (!isCurrent && row.CurrentEligible && !improvesRole)
                {
                    if (row.CurrentMatches && !matchesRole)
                        continue;

                    if (row.OnCooldown || score <= row.CurrentScore + margin)
                    {
                        if (score > row.CurrentScore)
                            suppressedUpgrade[i] = row.OnCooldown ? WeaponAssignmentStatus.SuppressedByCooldown
                                : WeaponAssignmentStatus.SuppressedByHysteresis;
                        continue;
                    }
                }

                // Preserve armed pawns first, then maximize the number of role matches.
                // Combat score and equipment preference break ties within those constraints.
                long priority = (row.CurrentEligible ? active.Count + 1L : 0L) + (matchesRole ? 1 : 0);
                double weightedScore = score + (isCurrent && row.CurrentEligible ? margin : 0.0);
                long preference = LocationPreference(weapon.Location, isCurrent) * (available.Length + 1L)
                    + available.Length - j;
                costs[i, j] = new(-priority, -weightedScore, -preference);
            }
        }

        var selected = FindMinimumCostAssignment(costs);
        for (int i = 0; i < active.Count; i++)
        {
            int column = selected[i];
            if (column >= available.Length)
                continue;

            var row = active[i];
            var target = available[column];
            var status = row.Pawn.EquippedWeaponId switch
            {
                null => WeaponAssignmentStatus.EquipUnarmed,
                int id when id == target.Weapon.WeaponId => suppressedUpgrade[i],
                _ when target.Weapon.Kind == row.Role && row.CurrentKind != row.Role => WeaponAssignmentStatus.RoleChange,
                _ => WeaponAssignmentStatus.Upgrade,
            };
            assignments[row.Index] = assignments[row.Index] with
            {
                TargetWeaponId = target.Weapon.WeaponId,
                TargetScore = ScoreWeaponForPawn(row.Pawn, target.Profile, row.Role, normalized),
                Status = status,
            };
        }

        return Array.AsReadOnly(assignments);
    }

    private static int LocationPreference(WeaponLocationKind location, bool isCurrent) => isCurrent ? 4 : location switch
    {
        WeaponLocationKind.ShelfOrStockpile => 3,
        WeaponLocationKind.Ground => 2,
        WeaponLocationKind.PawnInventory => 1,
        _ => 0,
    };

    // Rectangular Hungarian algorithm. One dummy column per pawn allows rows with no usable weapon
    // to remain unmatched. Runtime is O(rows² * (weapons + rows)).
    private static int[] FindMinimumCostAssignment(MatchCost[,] costs)
    {
        int rows = costs.GetLength(0);
        int weaponColumns = costs.GetLength(1);
        int columns = weaponColumns + rows;
        var rowPotential = new MatchCost[rows + 1];
        var columnPotential = new MatchCost[columns + 1];
        var rowAtColumn = new int[columns + 1];
        var predecessor = new int[columns + 1];
        var minReducedCost = new MatchCost[columns + 1];
        var visited = new bool[columns + 1];

        for (int row = 1; row <= rows; row++)
        {
            rowAtColumn[0] = row;
            Array.Clear(visited);
            Array.Fill(minReducedCost, MatchCost.Infinity);
            int column = 0;
            do
            {
                visited[column] = true;
                int currentRow = rowAtColumn[column];
                MatchCost delta = MatchCost.Infinity;
                int nextColumn = 0;
                for (int j = 1; j <= columns; j++)
                {
                    if (visited[j])
                        continue;

                    MatchCost cost = j <= weaponColumns ? costs[currentRow - 1, j - 1] : default;
                    var reducedCost = cost - rowPotential[currentRow] - columnPotential[j];
                    if (reducedCost.CompareTo(minReducedCost[j]) < 0)
                    {
                        minReducedCost[j] = reducedCost;
                        predecessor[j] = column;
                    }

                    if (minReducedCost[j].CompareTo(delta) < 0)
                    {
                        delta = minReducedCost[j];
                        nextColumn = j;
                    }
                }

                for (int j = 0; j <= columns; j++)
                {
                    if (visited[j])
                    {
                        rowPotential[rowAtColumn[j]] += delta;
                        columnPotential[j] -= delta;
                    }
                    else
                    {
                        minReducedCost[j] -= delta;
                    }
                }

                column = nextColumn;
            }
            while (rowAtColumn[column] != 0);

            do
            {
                int previous = predecessor[column];
                rowAtColumn[column] = rowAtColumn[previous];
                column = previous;
            }
            while (column != 0);
        }

        var selected = new int[rows];
        for (int j = 1; j <= columns; j++)
        {
            if (rowAtColumn[j] != 0)
                selected[rowAtColumn[j] - 1] = j - 1;
        }

        return selected;
    }

    private sealed record Candidate(WeaponSnapshot Weapon, WeaponProfile Profile);

    private readonly record struct MatchRow(int Index, PawnSnapshot Pawn, WeaponKind Role, WeaponKind? CurrentKind,
        float CurrentScore, bool CurrentEligible, bool CurrentMatches, bool OnCooldown);

    private readonly record struct MatchCost(long Priority, double Score, long Preference)
    {
        public static MatchCost Unavailable => new(1, 0, 0);
        public static MatchCost Infinity => new(long.MaxValue, 0, 0);

        public int CompareTo(MatchCost other) =>
            (Priority, Score, Preference).CompareTo((other.Priority, other.Score, other.Preference));

        public static MatchCost operator +(MatchCost left, MatchCost right) =>
            new(left.Priority + right.Priority, left.Score + right.Score, left.Preference + right.Preference);

        public static MatchCost operator -(MatchCost left, MatchCost right) =>
            new(left.Priority - right.Priority, left.Score - right.Score, left.Preference - right.Preference);
    }
}
