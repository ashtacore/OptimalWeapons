using System.Collections.Generic;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

internal sealed class WeaponEquipExecutor
{
    private readonly record struct PendingEquip(Pawn Pawn, ThingWithComps Weapon, int? JobId);

    private readonly Dictionary<int, PendingEquip> pending = new();

    public void TryExecuteActions(
        Map map, AssignmentConfig config, IReadOnlyList<SwapAction> actions,
        IReadOnlyDictionary<int, Pawn> pawns, IReadOnlyDictionary<int, ThingWithComps> weapons,
        IReadOnlyDictionary<int, WeaponAssignment> assignments)
    {
        // Discard cancelled pickups when their job is no longer current.
        foreach (var (pawnId, equip) in pending)
        {
            if (equip.Pawn.Map != map || equip.Pawn.CurJob?.loadID != equip.JobId)
                pending.Remove(pawnId);
        }

        for (int i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            if (action.Kind == SwapActionKind.PairwiseSwap
                || !pawns.TryGetValue(action.PrimaryPawnId, out var pawn) || pawn.Map != map
                || pawn.jobs == null || pending.ContainsKey(action.PrimaryPawnId)
                || !weapons.TryGetValue(action.TargetWeaponId, out var weapon) || weapon.Destroyed
                || !assignments.TryGetValue(action.PrimaryPawnId, out var assignment)
                || pawn.equipment?.Primary?.thingIDNumber != assignment.CurrentWeaponId)
            {
                continue;
            }

            if (action.Kind == SwapActionKind.EquipFromInventory)
            {
                if (weapon.ParentHolder is Pawn_InventoryTracker inventory
                    && inventory.pawn.thingIDNumber == action.SecondaryPawnId)
                {
                    TryEquipFromInventory(pawn, weapon, inventory, config);
                }
                continue;
            }

            if (action.Kind is not (SwapActionKind.EquipFromShelf or SwapActionKind.EquipFromGround))
                continue;

            var decision = EquipGuard.EvaluatePawn(pawn, config, weapon.Position);
            if (decision == EquipTriggerDecision.Blocked || !WeaponFilter.IsSpawnedAndAllowed(weapon, map)
                || !CanEquip(pawn, weapon, config) || !pawn.CanReach(weapon, PathEndMode.ClosestTouch, Danger.Some)
                || !pawn.CanReserve(weapon))
            {
                continue;
            }

            var job = JobMaker.MakeJob(JobDefOf.Equip, weapon);
            pending.Add(pawn.thingIDNumber, new PendingEquip(pawn, weapon, job.loadID));
            StartEquipJob(pawn, job, decision);
        }
    }

    public void NotifyWeaponEquipped(Pawn pawn, ThingWithComps equipment)
    {
        int pawnId = pawn.thingIDNumber;
        if (!pending.TryGetValue(pawnId, out var equip) || pawn.equipment?.Primary != equipment)
            return;

        var job = pawn.CurJob;
        if (equip.JobId is int jobId && job?.loadID != jobId)
            return;

        // JobDriver_Equip can split a single item off its target stack immediately before AddEquipment.
        if (equipment != equip.Weapon && !(job != null && job.def == JobDefOf.Equip && job.targetA.Thing == equip.Weapon
            && equip.Weapon.Spawned && equip.Weapon.def == equipment.def && equip.Weapon.def.stackLimit > 1))
        {
            return;
        }

        pending.Remove(pawnId);
        OptimalWeaponsGameComponent.Current?.RecordSwap(pawnId, Find.TickManager.TicksGame);
    }

    private static void StartEquipJob(Pawn pawn, Job job, EquipTriggerDecision decision) =>
        pawn.jobs.StartJob(job, JobCondition.InterruptForced,
            resumeCurJobAfterwards: decision == EquipTriggerDecision.BoundedDetour,
            preToilReservationsCanFail: true);

    private void TryEquipFromInventory(
        Pawn pawn, ThingWithComps weapon, Pawn_InventoryTracker inventory, AssignmentConfig config)
    {
        Pawn holder = inventory.pawn;
        bool ownInventory = holder == pawn;
        var decision = EquipGuard.EvaluatePawn(pawn, config, holder.Position);
        if (decision == EquipTriggerDecision.Blocked || !CanEquip(pawn, weapon, config)
            || weapon.IsForbidden(Faction.OfPlayer))
        {
            return;
        }

        if (ownInventory)
        {
            EquipHeldWeapon(pawn, weapon, inventory);
        }
        else if (CanAccessHolder(pawn, holder)
            && pawn.CanReach(holder, PathEndMode.ClosestTouch, Danger.Some) && pawn.CanReserve(holder))
        {
            // A moving inventory holder must not turn a bounded detour into a chase.
            var job = decision == EquipTriggerDecision.BoundedDetour
                ? JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_EquipFromInventory, weapon, holder, holder.Position)
                : JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_EquipFromInventory, weapon, holder);
            StartEquipJob(pawn, job, decision);
        }
    }

    internal static bool CanAccessHolder(Pawn pawn, Pawn holder) =>
        holder != pawn && holder.IsColonist && holder.Map == pawn.Map && EquipGuard.CanUseInventoryOf(holder);

    public bool TryFinishInventoryPickup(Pawn pawn, Pawn holder, ThingWithComps weapon, AssignmentConfig config)
    {
        return CanAccessHolder(pawn, holder) && GenAdj.AdjacentTo8WayOrInside(pawn, holder)
            && EquipGuard.IsAvailable(pawn) && !pawn.Drafted && !pawn.InMentalState && !EquipGuard.HasPlayerOrder(pawn)
            && pawn.carryTracker?.CarriedThing == null
            && weapon.ParentHolder is Pawn_InventoryTracker inventory && inventory.pawn == holder
            && !weapon.IsForbidden(Faction.OfPlayer) && CanEquip(pawn, weapon, config)
            && EquipHeldWeapon(pawn, weapon, inventory);
    }

    private static bool CanEquip(Pawn pawn, ThingWithComps weapon, AssignmentConfig config)
    {
        if (pawn.equipment == null || !pawn.IsColonist || (!config.IncludeSlaves && pawn.IsSlave)
            || (!config.IncludeTemporaryColonists && pawn.IsQuestLodger())
            || !WeaponFilter.IsCandidateWeapon(weapon) || weapon.def.equipmentType != EquipmentType.Primary
            || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
            || !EquipmentUtility.CanEquip(weapon, pawn)
            || (pawn.IsQuestLodger() && !EquipmentUtility.QuestLodgerCanEquip(weapon, pawn)))
        {
            return false;
        }

        var snapshot = SnapshotMapper.MapPawn(pawn, OptimalWeaponsGameComponent.Current);
        return snapshot.RoleOverride is not (PawnRoleOverride.Ignore or PawnRoleOverride.LockCurrent)
            && WeaponEligibility.CanPawnUseWeapon(snapshot, SnapshotMapper.MapWeapon(weapon), config);
    }

    private bool EquipHeldWeapon(Pawn pawn, ThingWithComps weapon, Pawn_InventoryTracker source)
    {
        // Detach the replacement first so an old weapon cannot merge into its source stack.
        if (source.innerContainer.Take(weapon, 1) is not ThingWithComps replacement)
            return false;

        var equipment = pawn.equipment;
        if (equipment.Primary is { } old
            && (pawn.inventory == null || !equipment.TryTransferEquipmentToContainer(old, pawn.inventory.innerContainer))
            && !equipment.TryDropEquipment(old, out _, pawn.Position, forbid: false))
        {
            if (!source.innerContainer.TryAdd(replacement)
                && !GenPlace.TryPlaceThing(replacement, source.pawn.Position, source.pawn.Map, ThingPlaceMode.Near))
            {
                Log.Error($"[OptimalWeapons] Could not return {replacement} to {source.pawn}'s inventory or place it nearby.");
            }
            return false;
        }

        int pawnId = pawn.thingIDNumber;
        pending.Add(pawnId, new PendingEquip(pawn, replacement, null));
        equipment.AddEquipment(replacement);
        pending.Remove(pawnId);
        return equipment.Primary == replacement;
    }
}

[DefOf]
internal static class EquipJobDefOf
{
    public static JobDef OptimalWeapons_EquipFromInventory = null!;

    static EquipJobDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(EquipJobDefOf));
}

public sealed class JobDriver_EquipFromInventory : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetB, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
            .FailOn(() => job.targetA.Thing is not ThingWithComps { Destroyed: false, ParentHolder: Pawn_InventoryTracker inventory }
                || inventory.pawn != job.targetB.Thing || !WeaponEquipExecutor.CanAccessHolder(pawn, inventory.pawn)
                || (job.targetC.IsValid && inventory.pawn.Position != job.targetC.Cell));

        yield return Toils_General.Do(() =>
        {
            if (job.targetA.Thing is not ThingWithComps weapon || job.targetB.Thing is not Pawn holder
                || pawn.Map?.GetComponent<OptimalWeaponsMapComponent>()?.TryFinishInventoryPickup(pawn, holder, weapon) != true)
            {
                EndJobWith(JobCondition.Incompletable);
            }
        });
    }
}
