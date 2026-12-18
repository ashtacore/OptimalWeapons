using System.Collections.Generic;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

internal sealed class WeaponEquipExecutor
{
    public void TryExecuteActions(
        Map map, AssignmentConfig config, IReadOnlyList<SwapAction> actions,
        IReadOnlyDictionary<int, Pawn> pawns, IReadOnlyDictionary<int, ThingWithComps> weapons,
        IReadOnlyDictionary<int, WeaponAssignment> assignments)
    {
        var store = OptimalWeaponsGameComponent.Current;
        int tick = Find.TickManager.TicksGame;
        for (int i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            if (!pawns.TryGetValue(action.PrimaryPawnId, out var pawn) || pawn.Map != map
                || pawn.jobs == null || store?.HasPendingEquip(pawn, tick) == true
                || !weapons.TryGetValue(action.TargetWeaponId, out var weapon) || weapon.Destroyed
                || !assignments.TryGetValue(action.PrimaryPawnId, out var assignment)
                || pawn.equipment?.Primary?.thingIDNumber != assignment.CurrentWeaponId)
            {
                continue;
            }

            if (action.Kind == SwapActionKind.PairwiseSwap)
            {
                if (action.SecondaryPawnId is int partnerId && pawns.TryGetValue(partnerId, out var partner)
                    && partner != pawn && partner.Map == map && partner.jobs != null
                    && store?.HasPendingEquip(partner, tick) != true
                    && action.SecondaryTargetWeaponId is int outgoingId
                    && weapons.TryGetValue(outgoingId, out var outgoing))
                {
                    TryStartPairwiseSwap(pawn, outgoing, partner, weapon, config);
                }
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

            if (!WeaponFilter.IsSpawnedAndAllowed(weapon, map)
                || weapon.Position.IsForbidden(pawn) || weapon.IsForbidden(pawn)
                || !CanEquip(pawn, weapon, config) || !pawn.CanReach(weapon, PathEndMode.ClosestTouch, Danger.Some)
                || !pawn.CanReserve(weapon))
            {
                continue;
            }

            var decision = EquipGuard.EvaluatePawn(pawn, config, weapon);
            if (decision == EquipTriggerDecision.Blocked)
                continue;

            var jobDef = decision == EquipTriggerDecision.BoundedDetour
                ? EquipJobDefOf.OptimalWeapons_BoundedEquip
                : JobDefOf.Equip;
            var job = JobMaker.MakeJob(jobDef, weapon);
            StartEquipJob(pawn, job, weapon, decision);
        }
    }

    private static void TryStartPairwiseSwap(
        Pawn pawn, ThingWithComps outgoing, Pawn partner, ThingWithComps incoming, AssignmentConfig config)
    {
        if (!CanStartSwap(pawn, config) || !CanStartSwap(partner, config)
            || !WeaponSwapJob.HoldsPrimary(pawn, outgoing) || !WeaponSwapJob.HoldsPrimary(partner, incoming)
            || !CanReceiveSwapWeapon(pawn, incoming, config) || !CanReceiveSwapWeapon(partner, outgoing, config))
        {
            return;
        }

        if (!CanWalkToPartner(pawn, partner))
        {
            if (!CanWalkToPartner(partner, pawn))
                return;

            (pawn, partner) = (partner, pawn);
            (outgoing, incoming) = (incoming, outgoing);
        }

        var waitJob = JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_WaitForWeaponSwap, pawn, outgoing, incoming);
        int waitJobId = waitJob.loadID;
        bool walkerStarted = false;
        try
        {
            partner.jobs.StartJob(waitJob, JobCondition.InterruptForced, preToilReservationsCanFail: true);
            if (partner.CurJob?.loadID != waitJobId || !CanStartSwap(pawn, config))
                return;

            var walkJob = JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_PairwiseSwap, partner, incoming, outgoing);
            int walkJobId = walkJob.loadID;
            pawn.jobs.StartJob(walkJob, JobCondition.InterruptForced, preToilReservationsCanFail: true);
            walkerStarted = pawn.CurJob?.loadID == walkJobId;
        }
        finally
        {
            // Reservation failure can end the walker job before its toils and finish action are set up.
            if (!walkerStarted && partner.CurJob?.loadID == waitJobId)
                partner.jobs.EndCurrentJob(JobCondition.Incompletable, startNewJob: false);
        }
    }

    private static bool CanStartSwap(Pawn pawn, AssignmentConfig config) =>
        !EquipGuard.IsSwapJob(pawn.CurJob?.def)
        && !pawn.mindState.MeleeThreatStillThreat
        && EquipGuard.EvaluatePawn(pawn, config, LocalTargetInfo.Invalid) == EquipTriggerDecision.LowImportanceJob;

    private static bool CanWalkToPartner(Pawn walker, Pawn partner) =>
        !partner.Position.IsForbidden(walker)
        && walker.CanReach(partner, PathEndMode.ClosestTouch, Danger.Some) && walker.CanReserve(partner);

    internal static bool CanReceiveSwapWeapon(Pawn pawn, ThingWithComps weapon, AssignmentConfig config) =>
        !weapon.IsForbidden(Faction.OfPlayer) && CanEquip(pawn, weapon, config);

    private static void StartEquipJob(Pawn pawn, Job job, ThingWithComps weapon, EquipTriggerDecision decision)
    {
        OptimalWeaponsGameComponent.Current?.TrackEquip(pawn, weapon, job.loadID);
        pawn.jobs.StartJob(job, JobCondition.InterruptForced,
            resumeCurJobAfterwards: decision == EquipTriggerDecision.BoundedDetour,
            preToilReservationsCanFail: true);
    }

    private void TryEquipFromInventory(
        Pawn pawn, ThingWithComps weapon, Pawn_InventoryTracker inventory, AssignmentConfig config)
    {
        Pawn holder = inventory.pawn;
        bool ownInventory = holder == pawn;
        if ((!ownInventory && (!CanAccessHolder(pawn, holder)
                || !pawn.CanReach(holder, PathEndMode.ClosestTouch, Danger.Some) || !pawn.CanReserve(holder)))
            || !CanEquip(pawn, weapon, config) || weapon.IsForbidden(Faction.OfPlayer))
        {
            return;
        }

        LocalTargetInfo pickupTarget = ownInventory ? new LocalTargetInfo(pawn.Position) : new LocalTargetInfo(holder);
        var decision = EquipGuard.EvaluatePawn(pawn, config, pickupTarget);
        if (decision == EquipTriggerDecision.Blocked)
            return;

        if (ownInventory)
        {
            if (EquipHeldWeapon(pawn, weapon, inventory))
                OptimalWeaponsGameComponent.Current?.RecordSwap(pawn.thingIDNumber, Find.TickManager.TicksGame);
        }
        else
        {
            // A moving inventory holder must not turn a bounded detour into a chase.
            var job = decision == EquipTriggerDecision.BoundedDetour
                ? JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_EquipFromInventory, weapon, holder, holder.Position)
                : JobMaker.MakeJob(EquipJobDefOf.OptimalWeapons_EquipFromInventory, weapon, holder);
            StartEquipJob(pawn, job, weapon, decision);
        }
    }

    internal static bool CanAccessHolder(Pawn pawn, Pawn holder) =>
        holder != pawn && holder.IsColonist && holder.Map == pawn.Map && EquipGuard.CanUseInventoryOf(holder)
        && !holder.Position.IsForbidden(pawn);

    public bool TryFinishInventoryPickup(Pawn pawn, Pawn holder, ThingWithComps weapon, AssignmentConfig config)
    {
        return CanAccessHolder(pawn, holder) && GenAdj.AdjacentTo8WayOrInside(pawn, holder)
            && EquipGuard.IsAvailable(pawn) && !pawn.Drafted && !pawn.InMentalState && !EquipGuard.HasPlayerOrder(pawn)
            && pawn.carryTracker?.CarriedThing == null
            && weapon.ParentHolder is Pawn_InventoryTracker inventory && inventory.pawn == holder
            && !weapon.IsForbidden(Faction.OfPlayer) && CanEquip(pawn, weapon, config)
            && EquipHeldWeapon(pawn, weapon, inventory);
    }

    internal static bool CanEquip(Pawn pawn, ThingWithComps weapon, AssignmentConfig config)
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

    private static bool EquipHeldWeapon(Pawn pawn, ThingWithComps weapon, Pawn_InventoryTracker source)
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

        equipment.AddEquipment(replacement);
        return equipment.Primary == replacement;
    }
}

[DefOf]
internal static class EquipJobDefOf
{
    public static JobDef OptimalWeapons_BoundedEquip = null!;
    public static JobDef OptimalWeapons_EquipFromInventory = null!;
    public static JobDef OptimalWeapons_PairwiseSwap = null!;
    public static JobDef OptimalWeapons_WaitForWeaponSwap = null!;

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
