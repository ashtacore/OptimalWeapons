using System.Collections.Generic;
using System.Linq;

namespace OptimalWeapons.Domain;

public static class SwapPlanner
{
    public static SwapAction? PlanActionForPawn(
        IReadOnlyList<PawnSnapshot> pawns,
        IReadOnlyList<WeaponSnapshot> weapons,
        IReadOnlyList<WeaponAssignment> assignments,
        AssignmentConfig config,
        int pawnId) =>
        PlanActionsForPawns(pawns, weapons, assignments, config, pawnId).FirstOrDefault();

    // Each action is an independent option for its primary pawn.
    internal static IEnumerable<SwapAction> PlanActionsForPawns(
        IReadOnlyList<PawnSnapshot> pawns,
        IReadOnlyList<WeaponSnapshot> weapons,
        IReadOnlyList<WeaponAssignment> assignments,
        AssignmentConfig config,
        int? pawnId = null)
    {
        config = config.Normalized();
        var pawnsById = pawns.ToDictionary(pawn => pawn.PawnId);
        var weaponsById = weapons.ToDictionary(weapon => weapon.WeaponId);
        Dictionary<int, int>? holders = null;
        HashSet<int>? cyclePawns = null;

        foreach (var assignment in assignments)
        {
            if ((pawnId.HasValue && pawnId != assignment.PawnId) || !assignment.NeedsChange
                || assignment.TargetWeaponId is not int targetId
                || !pawnsById.TryGetValue(assignment.PawnId, out var pawn)
                || pawn.EquippedWeaponId == targetId || !weaponsById.TryGetValue(targetId, out var target))
            {
                continue;
            }

            if (PlanPickup(pawn, target, config) is { } pickup)
            {
                yield return pickup;
                continue;
            }

            if (target.Location != WeaponLocationKind.Equipped || target.OwnerPawnId is not int holderId
                || holderId == pawn.PawnId)
            {
                continue;
            }

            holders ??= BuildHolderGraph(assignments, pawnsById, weaponsById);
            cyclePawns ??= FindCycles(holders).SelectMany(cycle => cycle).ToHashSet();
            if (cyclePawns.Contains(pawn.PawnId) && holders[pawn.PawnId] == holderId
                && pawn.EquippedWeaponId is int currentId && weaponsById.TryGetValue(currentId, out var current)
                && pawnsById.TryGetValue(holderId, out var holder) && holder.EquippedWeaponId == targetId
                && PlanPairwiseSwap(pawn, current, holder, target, config) is { } swap)
            {
                yield return swap;
            }
        }
    }

    public static IReadOnlyList<SwapAction> PlanNextActions(
        IReadOnlyList<PawnSnapshot> pawns,
        IReadOnlyList<WeaponSnapshot> weapons,
        IReadOnlyList<WeaponAssignment> assignments,
        AssignmentConfig config,
        bool prioritizeUnarmedFirst = false)
    {
        config = config.Normalized();
        var pawnsById = pawns.ToDictionary(pawn => pawn.PawnId);
        var weaponsById = weapons.ToDictionary(weapon => weapon.WeaponId);
        var changes = assignments.Where(assignment => assignment.NeedsChange && assignment.TargetWeaponId.HasValue)
            .ToDictionary(assignment => assignment.PawnId);
        var actions = new List<SwapAction>();
        var reservedPawns = new HashSet<int>();
        var reservedWeapons = new HashSet<int>();
        var pickups = new List<SwapAction>();

        foreach (var change in changes.Values)
        {
            if (!pawnsById.TryGetValue(change.PawnId, out var pawn)
                || change.TargetWeaponId is not int targetId
                || !weaponsById.TryGetValue(targetId, out var target)
                || pawn.EquippedWeaponId == targetId)
            {
                continue;
            }

            if (PlanPickup(pawn, target, config) is { } pickup)
                pickups.Add(pickup);
        }

        IEnumerable<SwapAction> orderedPickups = prioritizeUnarmedFirst
            ? UrgentEquipPolicy.PrioritizeForUrgentRearm(pickups, pawnsById)
            : InActionOrder(pickups);
        foreach (var pickup in orderedPickups)
        {
            if (!reservedPawns.Contains(pickup.PrimaryPawnId)
                && !(pickup.SecondaryPawnId is int holderId && reservedPawns.Contains(holderId))
                && !reservedWeapons.Contains(pickup.TargetWeaponId)
                && !(pawnsById[pickup.PrimaryPawnId].EquippedWeaponId is int currentId
                    && reservedWeapons.Contains(currentId)))
            {
                AddAction(pickup);
            }
        }

        var holders = BuildHolderGraph(changes.Values, pawnsById, weaponsById, reservedPawns, reservedWeapons);
        var cycles = FindCycles(holders);
        if (cycles.Count > 0)
        {
            WeaponSnapshot[]? spares = null;
            if (!prioritizeUnarmedFirst)
            {
                var targetedWeapons = assignments.Where(assignment => assignment.TargetWeaponId.HasValue)
                    .Select(assignment => assignment.TargetWeaponId.GetValueOrDefault()).ToHashSet();
                spares = weapons.Where(weapon => weapon.Location == WeaponLocationKind.ShelfOrStockpile
                        && !reservedWeapons.Contains(weapon.WeaponId) && !targetedWeapons.Contains(weapon.WeaponId))
                    .OrderByDescending(weapon => WeaponScorer.Profile(weapon).BaseCombatScore)
                    .ThenBy(weapon => weapon.WeaponId)
                    .ToArray();
            }

            foreach (var cycle in cycles.OrderBy(cycle => cycle[0]))
            {
                if (spares is not null
                    && FindShelfBuffer(cycle, spares, reservedWeapons, pawnsById, changes, config) is { } buffer)
                {
                    AddAction(buffer);
                    continue;
                }

                foreach (int receiverId in cycle)
                {
                    int giverId = holders[receiverId];
                    var receiver = pawnsById[receiverId];
                    var giver = pawnsById[giverId];
                    var receiverWeapon = weaponsById[receiver.EquippedWeaponId.GetValueOrDefault()];
                    var giverWeapon = weaponsById[giver.EquippedWeaponId.GetValueOrDefault()];
                    if (PlanPairwiseSwap(receiver, receiverWeapon, giver, giverWeapon, config) is { } swap)
                    {
                        AddAction(swap);
                        break;
                    }
                }
            }
        }

        return prioritizeUnarmedFirst
            ? UrgentEquipPolicy.PrioritizeForUrgentRearm(actions, pawnsById)
            : System.Array.AsReadOnly(InActionOrder(actions).ToArray());

        void AddAction(SwapAction action)
        {
            actions.Add(action);
            reservedPawns.Add(action.PrimaryPawnId);
            reservedWeapons.Add(action.TargetWeaponId);
            if (action.SecondaryPawnId is int secondaryId)
                reservedPawns.Add(secondaryId);
            if (pawnsById[action.PrimaryPawnId].EquippedWeaponId is int currentId)
                reservedWeapons.Add(currentId);
        }
    }

    private static SwapAction? PlanPickup(PawnSnapshot pawn, WeaponSnapshot target, AssignmentConfig config)
    {
        SwapActionKind? kind = target.Location switch
        {
            WeaponLocationKind.ShelfOrStockpile => SwapActionKind.EquipFromShelf,
            WeaponLocationKind.Ground => SwapActionKind.EquipFromGround,
            WeaponLocationKind.PawnInventory => SwapActionKind.EquipFromInventory,
            _ => null,
        };
        return kind is SwapActionKind pickupKind && WeaponEligibility.CanPawnUseWeapon(pawn, target, config)
            ? new(pickupKind, pawn.PawnId, target.WeaponId,
                pickupKind == SwapActionKind.EquipFromInventory ? target.OwnerPawnId : null)
            : null;
    }

    private static SwapAction? PlanPairwiseSwap(
        PawnSnapshot receiver, WeaponSnapshot outgoing, PawnSnapshot giver, WeaponSnapshot incoming,
        AssignmentConfig config) =>
        WeaponEligibility.CanPawnUseWeapon(receiver, incoming, config)
        && WeaponEligibility.CanPawnUseWeapon(giver, outgoing, config)
            ? new(SwapActionKind.PairwiseSwap, receiver.PawnId, incoming.WeaponId, giver.PawnId, outgoing.WeaponId)
            : null;

    private static Dictionary<int, int> BuildHolderGraph(
        IEnumerable<WeaponAssignment> assignments,
        IReadOnlyDictionary<int, PawnSnapshot> pawnsById,
        IReadOnlyDictionary<int, WeaponSnapshot> weaponsById,
        HashSet<int>? reservedPawns = null,
        HashSet<int>? reservedWeapons = null)
    {
        // Each edge follows a requested weapon to the pawn currently wielding it.
        var holders = new Dictionary<int, int>();
        foreach (var change in assignments)
        {
            if (change.NeedsChange && reservedPawns?.Contains(change.PawnId) != true
                && pawnsById.TryGetValue(change.PawnId, out var pawn)
                && pawn.EquippedWeaponId is int currentId
                && reservedWeapons?.Contains(currentId) != true
                && weaponsById.TryGetValue(currentId, out var current)
                && current.Location == WeaponLocationKind.Equipped && current.OwnerPawnId == pawn.PawnId
                && change.TargetWeaponId is int targetId
                && weaponsById.TryGetValue(targetId, out var target)
                && target.Location == WeaponLocationKind.Equipped && target.OwnerPawnId is int holderId
                && holderId != pawn.PawnId
                && pawnsById.TryGetValue(holderId, out var holder) && holder.EquippedWeaponId == targetId)
            {
                holders.Add(pawn.PawnId, holderId);
            }
        }

        return holders;
    }

    private static List<List<int>> FindCycles(IReadOnlyDictionary<int, int> holders)
    {
        var cycles = new List<List<int>>();
        var visited = new HashSet<int>();
        var path = new List<int>();
        foreach (int start in holders.Keys)
        {
            path.Clear();
            int pawnId = start;
            while (holders.TryGetValue(pawnId, out int holderId) && visited.Add(pawnId))
            {
                path.Add(pawnId);
                pawnId = holderId;
            }

            // A path can end at a pawn outside this walk, or enter a cycle after an open tail.
            int cycleStart = path.IndexOf(pawnId);
            if (cycleStart >= 0)
            {
                var cycle = path.GetRange(cycleStart, path.Count - cycleStart);
                cycle.Sort();
                cycles.Add(cycle);
            }
        }

        return cycles;
    }

    private static SwapAction? FindShelfBuffer(
        List<int> cycle,
        IReadOnlyList<WeaponSnapshot> spares,
        HashSet<int> reservedWeapons,
        IReadOnlyDictionary<int, PawnSnapshot> pawns,
        IReadOnlyDictionary<int, WeaponAssignment> changes,
        AssignmentConfig config)
    {
        SwapAction? fallback = null;
        foreach (var spare in spares)
        {
            if (reservedWeapons.Contains(spare.WeaponId))
                continue;

            foreach (int pawnId in cycle)
            {
                if (!WeaponEligibility.CanPawnUseWeapon(pawns[pawnId], spare, config))
                    continue;

                if (changes[pawnId].AssignedRole == spare.Kind)
                    return new(SwapActionKind.EquipFromShelf, pawnId, spare.WeaponId, IsCycleBreakBuffer: true);

                fallback ??= new(SwapActionKind.EquipFromShelf, pawnId, spare.WeaponId, IsCycleBreakBuffer: true);
            }
        }

        return fallback;
    }

    private static IOrderedEnumerable<SwapAction> InActionOrder(IEnumerable<SwapAction> actions) =>
        actions.OrderBy(action => (int)action.Kind)
            .ThenBy(action => action.PrimaryPawnId)
            .ThenBy(action => action.TargetWeaponId);
}
