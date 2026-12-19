using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class OptimalWeaponsMapComponent : MapComponent
{
    public const int EvalIntervalTicks = 250;
    private const int DirtyMinIntervalTicks = 30;
    private const int EquipIntervalTicks = 60;

    private int lastEvaluationTick = int.MinValue;
    private int lastEquipTick = int.MinValue;
    private bool dirty;
    private readonly WeaponEquipExecutor equipExecutor = new();
    private Dictionary<int, WeaponAssignment> assignmentsByPawn = new();
    private Dictionary<int, WeaponAssignment> urgentAssignmentsByPawn = new();
    private Dictionary<int, Pawn> scannedPawns = new();

    public OptimalWeaponsMapComponent(Map map) : base(map)
    {
    }

    public IReadOnlyList<PawnSnapshot> LatestPawns { get; private set; } = Array.Empty<PawnSnapshot>();
    public IReadOnlyList<WeaponSnapshot> LatestWeapons { get; private set; } = Array.Empty<WeaponSnapshot>();
    public IReadOnlyList<WeaponAssignment> LatestAssignments { get; private set; } = Array.Empty<WeaponAssignment>();
    // These are plans from the last scan. Executors must validate live pawns and weapons before acting.
    public IReadOnlyList<SwapAction> LatestActions { get; private set; } = Array.Empty<SwapAction>();
    public IReadOnlyDictionary<int, ThingWithComps> WeaponLookup { get; private set; } =
        new Dictionary<int, ThingWithComps>();

    public void MarkDirty() => dirty = true;

    internal static void OnSettingsChanged(AssignmentConfig config)
    {
        if (Verse.Current.Game == null)
            return;

        var store = OptimalWeaponsGameComponent.Current;
        foreach (var loadedMap in Find.Maps)
        {
            if (loadedMap.GetComponent<OptimalWeaponsMapComponent>() is { } component)
            {
                component.MarkDirty();
                component.LatestActions = Array.Empty<SwapAction>();
            }

            if (store == null)
                continue;

            foreach (var pawn in loadedMap.mapPawns.FreeColonistsSpawned)
                store.CancelDisallowedJobs(pawn, config);
            foreach (var pawn in loadedMap.mapPawns.SlavesOfColonySpawned)
                store.CancelDisallowedJobs(pawn, config);
        }
    }

    internal void Recalculate()
    {
        int tick = Find.TickManager.TicksGame;
        Evaluate(tick);
        lastEvaluationTick = tick;
        dirty = false;
    }

    internal bool PrioritizeEquipPawn(Pawn pawn)
    {
        int pawnId = pawn.thingIDNumber;
        var urgentPlan = EvaluateUrgentPlan(Find.TickManager.TicksGame, prioritizedPawnId: pawnId);
        foreach (var action in urgentPlan.Actions)
        {
            if (action.PrimaryPawnId == pawnId
                || (action.Kind == SwapActionKind.PairwiseSwap && action.SecondaryPawnId == pawnId))
            {
                bool dispatched = equipExecutor.TryExecuteUrgentAction(map, urgentPlan.Config, action,
                    urgentPlan.Scan.PawnsById, urgentPlan.Scan.WeaponLookup, urgentPlan.Assignments);
                if (dispatched)
                    Recalculate();
                return dispatched;
            }
        }
        return false;
    }

    internal UrgentRearmResult PrioritizeEquipAll()
    {
        var urgentPlan = EvaluateUrgentPlan(Find.TickManager.TicksGame);
        var needingChangePawnIds = new HashSet<int>();
        foreach (var assignment in urgentPlan.Assignments.Values)
        {
            if (assignment is { NeedsChange: true, TargetWeaponId: not null })
                needingChangePawnIds.Add(assignment.PawnId);
        }

        var orderedPawnIds = new HashSet<int>();
        foreach (var action in urgentPlan.Actions)
        {
            if (equipExecutor.TryExecuteUrgentAction(map, urgentPlan.Config, action,
                urgentPlan.Scan.PawnsById, urgentPlan.Scan.WeaponLookup, urgentPlan.Assignments))
            {
                orderedPawnIds.Add(action.PrimaryPawnId);
                if (action.Kind == SwapActionKind.PairwiseSwap && action.SecondaryPawnId is int partnerId)
                    orderedPawnIds.Add(partnerId);
            }
        }

        int ordered = orderedPawnIds.Count;
        int skipped = 0;
        foreach (int id in needingChangePawnIds)
        {
            if (!orderedPawnIds.Contains(id))
                skipped++;
        }
        if (ordered > 0)
            Recalculate();

        return new UrgentRearmResult(ordered, skipped);
    }

    internal Pawn? GetScannedPawn(int pawnId) => scannedPawns.GetValueOrDefault(pawnId);

    public void NotifyWeaponEquipped(Pawn pawn, ThingWithComps eq)
    {
        OptimalWeaponsGameComponent.Current?.NotifyWeaponEquipped(pawn, eq);
        MarkDirty();
    }

    internal bool TryFinishInventoryPickup(Pawn pawn, Pawn holder, ThingWithComps weapon) =>
        equipExecutor.TryFinishInventoryPickup(
            pawn, holder, weapon, OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults);

    public WeaponAssignment? GetAssignmentForPawn(int pawnId) => assignmentsByPawn.GetValueOrDefault(pawnId);

    public WeaponAssignment? GetUrgentAssignmentForPawn(int pawnId) => urgentAssignmentsByPawn.GetValueOrDefault(pawnId);

    public bool TryGetWeapon(int weaponId, [NotNullWhen(true)] out ThingWithComps? weapon)
    {
        if (WeaponLookup.TryGetValue(weaponId, out var candidate) && !candidate.Destroyed && candidate.MapHeld == map)
        {
            weapon = candidate;
            return true;
        }

        weapon = null;
        return false;
    }

    public override void MapComponentTick()
    {
        int tick = Find.TickManager.TicksGame;
        long elapsed = (long)tick - lastEvaluationTick;
        if (elapsed >= (dirty ? DirtyMinIntervalTicks : EvalIntervalTicks))
            Recalculate();

        if ((long)tick - lastEquipTick >= EquipIntervalTicks)
        {
            lastEquipTick = tick;
            var config = OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults;
            equipExecutor.TryExecuteActions(map, config, LatestActions, scannedPawns, WeaponLookup, assignmentsByPawn);
        }
    }

    private void Evaluate(int tick)
    {
        var settings = OptimalWeaponsMod.Settings;
        var config = settings?.ToDomainConfig() ?? AssignmentConfig.Defaults;
        var scan = ScanMap(config, tick);
        var assignments = WeaponMatcher.MatchWeapons(scan.Pawns, scan.Weapons, config, tick);
        var actions = SwapPlanner.PlanNextActions(scan.Pawns, scan.Weapons, assignments, config, prioritizeUnarmedFirst: false);
        var urgentConfig = config with { SwapCooldownTicks = 0 };
        var urgentAssignments = WeaponMatcher.MatchWeapons(scan.Pawns, scan.Weapons, urgentConfig, tick);

        if (scan.ExcludedLodgers != null)
            scan.Pawns.AddRange(scan.ExcludedLodgers);
        LatestPawns = scan.Pawns.AsReadOnly();
        LatestWeapons = scan.Weapons.AsReadOnly();
        LatestAssignments = assignments;
        LatestActions = actions;
        WeaponLookup = new ReadOnlyDictionary<int, ThingWithComps>(scan.WeaponLookup);
        assignmentsByPawn = assignments.ToDictionary(assignment => assignment.PawnId);
        urgentAssignmentsByPawn = urgentAssignments.ToDictionary(assignment => assignment.PawnId);
        scannedPawns = scan.PawnsById;
        if (settings?.DebugLogging == true)
            Log.Message($"[OptimalWeapons] Scanned {scan.Pawns.Count} pawns and {scan.Weapons.Count} weapons on map {map.uniqueID}. Planned {actions.Count} actions.");
    }

    private UrgentPlan EvaluateUrgentPlan(int tick, int? prioritizedPawnId = null)
    {
        var config = OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults;
        var urgentConfig = config with { SwapCooldownTicks = 0 };
        var scan = ScanMap(urgentConfig, tick);
        var assignments = WeaponMatcher.MatchWeapons(scan.Pawns, scan.Weapons, urgentConfig, tick);
        var actions = SwapPlanner.PlanNextActions(scan.Pawns, scan.Weapons, assignments, urgentConfig,
            prioritizeUnarmedFirst: true, prioritizedPawnId: prioritizedPawnId);
        return new(urgentConfig, scan, assignments.ToDictionary(assignment => assignment.PawnId), actions);
    }

    private MapScan ScanMap(AssignmentConfig config, int tick)
    {
        var store = OptimalWeaponsGameComponent.Current;
        var pawns = new List<PawnSnapshot>();
        List<PawnSnapshot>? excludedLodgers = null;
        var pawnsById = new Dictionary<int, Pawn>();
        var eligiblePickupPawns = new List<(Pawn Pawn, int SnapshotIndex)>();
        var weapons = new List<WeaponSnapshot>();
        var weaponLookup = new Dictionary<int, ThingWithComps>();

        foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
            ScanPawn(pawn);
        // Slaves hosted by the colony can be absent from FreeColonistsSpawned.
        if (config.IncludeSlaves)
        {
            foreach (var pawn in map.mapPawns.SlavesOfColonySpawned)
                ScanPawn(pawn);
        }
        ScanSpawnedWeapons();

        return new(pawns, weapons, excludedLodgers, pawnsById, weaponLookup);

        void ScanPawn(Pawn pawn)
        {
            if (pawn.Dead || !pawn.IsColonist || (!config.IncludeSlaves && pawn.IsSlave)
                || !pawnsById.TryAdd(pawn.thingIDNumber, pawn))
            {
                return;
            }

            var snapshot = SnapshotMapper.MapPawn(pawn, store);
            if (!config.IncludeTemporaryColonists && pawn.IsQuestLodger())
            {
                (excludedLodgers ??= new()).Add(snapshot);
                return;
            }
            store?.HasPendingEquip(pawn, tick);
            if (snapshot.IsCapableOfViolence && snapshot.CanEquipWeapons
                && snapshot.RoleOverride is not (PawnRoleOverride.Ignore or PawnRoleOverride.LockCurrent))
            {
                eligiblePickupPawns.Add((pawn, pawns.Count));
            }
            pawns.Add(snapshot);
            if (pawn.equipment?.Primary is ThingWithComps primary && WeaponFilter.IsCandidateWeapon(primary))
                ScanWeapon(primary);
            if (pawn.inventory is { } inventory)
            {
                foreach (var thing in inventory.innerContainer)
                {
                    if (thing is ThingWithComps weapon && IsUnequippedCandidate(weapon)
                        && !weapon.IsForbidden(Faction.OfPlayer))
                        ScanWeapon(weapon);
                }
            }
        }

        bool IsUnequippedCandidate(ThingWithComps weapon) =>
            WeaponFilter.IsCandidateWeapon(weapon)
            && !WeaponEligibility.IsBlacklisted(weapon.def.defName, config)
            && (WeaponEligibility.IsWhitelisted(weapon.def.defName, config)
                || (!(config.ExcludeImprovisedWeapons && WeaponFilter.IsImprovisedWeapon(weapon))
                    && !(config.ExcludeExplosivesAndUtility && WeaponFilter.IsExplosiveOrUtility(weapon))));

        void ScanSpawnedWeapons()
        {
            int pickupPawnCount = eligiblePickupPawns.Count;
            if (pickupPawnCount == 0)
                return;

            var unreachableByPawn = new HashSet<int>?[pickupPawnCount];
            // The lookup currently contains only equipped and inventory weapons.
            foreach (var weapon in weaponLookup.Values)
            {
                if (weapon.ParentHolder is Pawn_InventoryTracker inventory)
                    CheckPickupReachability(weapon, inventory.pawn, inventory.pawn);
            }

            foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Weapon))
            {
                if (thing is not ThingWithComps weapon || !IsUnequippedCandidate(weapon)
                    || !WeaponFilter.IsSpawnedAndAllowed(weapon, map))
                {
                    continue;
                }

                if (CheckPickupReachability(weapon, weapon))
                    ScanWeapon(weapon);
            }

            for (int i = 0; i < pickupPawnCount; i++)
            {
                if (unreachableByPawn[i] is not { } unreachable)
                    continue;

                int snapshotIndex = eligiblePickupPawns[i].SnapshotIndex;
                pawns[snapshotIndex] = pawns[snapshotIndex] with
                {
                    UnreachableWeaponIds = new ReadOnlySet<int>(unreachable),
                };
            }

            bool CheckPickupReachability(ThingWithComps weapon, Thing target, Pawn? holder = null)
            {
                bool reachableByAnyPawn = false;
                for (int i = 0; i < pickupPawnCount; i++)
                {
                    var pawn = eligiblePickupPawns[i].Pawn;
                    // Equipping from one's own inventory requires no travel.
                    if (pawn == holder || (!target.Position.IsForbidden(pawn)
                        && pawn.CanReach(target, PathEndMode.ClosestTouch, Danger.Some)))
                    {
                        reachableByAnyPawn = true;
                    }
                    else
                    {
                        (unreachableByPawn[i] ??= new HashSet<int>()).Add(weapon.thingIDNumber);
                    }
                }
                return reachableByAnyPawn;
            }
        }

        void ScanWeapon(ThingWithComps weapon)
        {
            if (weaponLookup.TryAdd(weapon.thingIDNumber, weapon))
                weapons.Add(SnapshotMapper.MapWeapon(weapon));
        }
    }

    private readonly record struct MapScan(
        List<PawnSnapshot> Pawns, List<WeaponSnapshot> Weapons, List<PawnSnapshot>? ExcludedLodgers,
        Dictionary<int, Pawn> PawnsById, Dictionary<int, ThingWithComps> WeaponLookup);

    private readonly record struct UrgentPlan(
        AssignmentConfig Config, MapScan Scan, IReadOnlyDictionary<int, WeaponAssignment> Assignments,
        IReadOnlyList<SwapAction> Actions);
}

internal readonly record struct UrgentRearmResult(int OrderedCount, int SkippedCount);
