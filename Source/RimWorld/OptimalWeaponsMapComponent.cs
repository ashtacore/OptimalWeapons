using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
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

    internal void Recalculate(bool ignoreCooldown = false)
    {
        int tick = Find.TickManager.TicksGame;
        Evaluate(tick, ignoreCooldown);
        lastEvaluationTick = tick;
        dirty = false;
    }

    internal bool PrioritizeEquipPawn(Pawn pawn)
    {
        Recalculate(ignoreCooldown: true);
        var config = (OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults) with { SwapCooldownTicks = 0 };
        int pawnId = pawn.thingIDNumber;
        for (int i = 0; i < LatestActions.Count; i++)
        {
            var action = LatestActions[i];
            if (action.PrimaryPawnId == pawnId
                || (action.Kind == SwapActionKind.PairwiseSwap && action.SecondaryPawnId == pawnId))
            {
                return equipExecutor.TryExecuteUrgentAction(
                    map, config, action, scannedPawns, WeaponLookup, assignmentsByPawn, isSinglePawnCommand: true);
            }
        }
        return false;
    }

    internal UrgentRearmResult PrioritizeEquipAll()
    {
        Recalculate(ignoreCooldown: true);
        var config = (OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults) with { SwapCooldownTicks = 0 };
        var snapshotsById = new Dictionary<int, PawnSnapshot>(LatestPawns.Count);
        for (int i = 0; i < LatestPawns.Count; i++)
            snapshotsById[LatestPawns[i].PawnId] = LatestPawns[i];

        var prioritized = UrgentEquipPolicy.PrioritizeForUrgentRearm(LatestActions, snapshotsById);
        int ordered = 0;
        int skipped = 0;
        for (int i = 0; i < prioritized.Count; i++)
        {
            var action = prioritized[i];
            if (equipExecutor.TryExecuteUrgentAction(
                map, config, action, scannedPawns, WeaponLookup, assignmentsByPawn, isSinglePawnCommand: false))
            {
                ordered += action.Kind == SwapActionKind.PairwiseSwap ? 2 : 1;
            }
            else
            {
                skipped += action.Kind == SwapActionKind.PairwiseSwap ? 2 : 1;
            }
        }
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

    private void Evaluate(int tick, bool ignoreCooldown = false)
    {
        var settings = OptimalWeaponsMod.Settings;
        var config = settings?.ToDomainConfig() ?? AssignmentConfig.Defaults;
        if (ignoreCooldown)
            config = config with { SwapCooldownTicks = 0 };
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

        var assignments = WeaponMatcher.MatchWeapons(pawns, weapons, config, tick);
        var actions = SwapPlanner.PlanNextActions(pawns, weapons, assignments, config);
        var byPawn = new Dictionary<int, WeaponAssignment>(assignments.Count);
        foreach (var assignment in assignments)
            byPawn.Add(assignment.PawnId, assignment);

        if (excludedLodgers != null)
            pawns.AddRange(excludedLodgers);
        LatestPawns = pawns.AsReadOnly();
        LatestWeapons = weapons.AsReadOnly();
        LatestAssignments = assignments;
        LatestActions = actions;
        WeaponLookup = new ReadOnlyDictionary<int, ThingWithComps>(weaponLookup);
        assignmentsByPawn = byPawn;
        scannedPawns = pawnsById;
        if (settings?.DebugLogging == true)
            Log.Message($"[OptimalWeapons] Scanned {pawns.Count} pawns and {weapons.Count} weapons on map {map.uniqueID}. Planned {actions.Count} actions.");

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
}

internal readonly record struct UrgentRearmResult(int OrderedCount, int SkippedCount);
