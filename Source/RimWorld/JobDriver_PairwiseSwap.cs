using System;
using System.Collections.Generic;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class JobDriver_PairwiseSwap : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        AddFinishAction(condition =>
        {
            if (job.targetA.Thing is Pawn partner
                && WeaponSwapJob.IsPartnerJob(partner, EquipJobDefOf.OptimalWeapons_WaitForWeaponSwap, pawn))
            {
                partner.jobs.EndCurrentJob(
                    condition == JobCondition.Succeeded ? JobCondition.Succeeded : JobCondition.Incompletable,
                    startNewJob: false);
            }
        });

        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
            .FailOn(() => GetReadyPartner() == null);
        yield return Toils_General.Do(ExchangeWeapons);
    }

    private Pawn? GetReadyPartner()
    {
        if (job.targetA.Thing is not Pawn partner || pawn.Map is not { } map
            || !WeaponSwapJob.CanContinue(pawn, map, startTick) || !WeaponSwapJob.CanContinue(partner, map, startTick)
            || !WeaponSwapJob.IsPartnerJob(partner, EquipJobDefOf.OptimalWeapons_WaitForWeaponSwap, pawn)
            || !WeaponSwapJob.HoldsPrimary(pawn, job.targetC.Thing)
            || !WeaponSwapJob.HoldsPrimary(partner, job.targetB.Thing)
            || partner.Position.IsForbidden(pawn))
        {
            return null;
        }

        return partner;
    }

    private void ExchangeWeapons()
    {
        var config = OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults;
        if (GetReadyPartner() is not { } partner || !GenAdj.AdjacentTo8WayOrInside(pawn, partner)
            || job.targetB.Thing is not ThingWithComps incoming || job.targetC.Thing is not ThingWithComps outgoing
            || !WeaponEquipExecutor.CanReceiveSwapWeapon(pawn, incoming, config)
            || !WeaponEquipExecutor.CanReceiveSwapWeapon(partner, outgoing, config)
            || !TryExchange(pawn.equipment, outgoing, partner.equipment, incoming))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        int tick = Find.TickManager.TicksGame;
        var store = OptimalWeaponsGameComponent.Current;
        store?.RecordSwap(pawn.thingIDNumber, tick);
        store?.RecordSwap(partner.thingIDNumber, tick);
        pawn.Map?.GetComponent<OptimalWeaponsMapComponent>()?.MarkDirty();
        WeaponEquipExecutor.MarkDispatchSucceeded(job.loadID);
        EndJobWith(JobCondition.Succeeded);
    }

    private static bool TryExchange(
        Pawn_EquipmentTracker first, ThingWithComps firstWeapon,
        Pawn_EquipmentTracker second, ThingWithComps secondWeapon)
    {
        var firstOwner = first.GetDirectlyHeldThings();
        var secondOwner = second.GetDirectlyHeldThings();
        if (!WeaponSwapJob.HoldsPrimary(first.pawn, firstWeapon)
            || !WeaponSwapJob.HoldsPrimary(second.pawn, secondWeapon))
        {
            return false;
        }

        bool exchanged = false;
        try
        {
            // The owner fires RimWorld's equipment notifications. Disable stack merging so both
            // original weapon instances remain available for rollback.
            exchanged = firstOwner.Remove(firstWeapon) && secondOwner.Remove(secondWeapon)
                && first.Primary == null && second.Primary == null
                && firstOwner.TryAdd(secondWeapon, canMergeWithExistingStacks: false)
                && secondOwner.TryAdd(firstWeapon, canMergeWithExistingStacks: false)
                && WeaponSwapJob.HoldsPrimary(first.pawn, secondWeapon)
                && WeaponSwapJob.HoldsPrimary(second.pawn, firstWeapon);

            if (exchanged)
            {
                // Match AddEquipment's successful primary-equip bookkeeping.
                first.pawn.mindState.droppedWeapon = null;
                second.pawn.mindState.droppedWeapon = null;
            }

            return exchanged;
        }
        finally
        {
            if (!exchanged)
            {
                // Callbacks can throw after the container has already changed ownership.
                UndoEquip(first, secondWeapon);
                UndoEquip(second, firstWeapon);
                RestorePrimary(first, firstWeapon);
                RestorePrimary(second, secondWeapon);
            }
        }
    }

    private static void UndoEquip(Pawn_EquipmentTracker equipment, ThingWithComps weapon)
    {
        try
        {
            if (weapon.ParentHolder == equipment)
                equipment.GetDirectlyHeldThings().Remove(weapon);
        }
        catch (Exception exception)
        {
            Log.Error($"[OptimalWeapons] Error removing {weapon} from {equipment.pawn} during swap rollback: {exception}");
        }
    }

    private static void RestorePrimary(Pawn_EquipmentTracker equipment, ThingWithComps weapon)
    {
        try
        {
            if (equipment.Primary == null && IsDetached(weapon))
                equipment.GetDirectlyHeldThings().TryAdd(weapon, canMergeWithExistingStacks: false);
        }
        catch (Exception exception)
        {
            Log.Error($"[OptimalWeapons] Error restoring {weapon} to {equipment.pawn} during swap rollback: {exception}");
        }

        if (!IsDetached(weapon))
            return;

        // If a callback filled the primary slot or rejected the restore, never leave the original weapon orphaned.
        bool secured = false;
        try
        {
            secured = equipment.pawn.inventory?.innerContainer.TryAdd(weapon, canMergeWithExistingStacks: false) == true;
        }
        catch (Exception exception)
        {
            Log.Error($"[OptimalWeapons] Error securing {weapon} in {equipment.pawn}'s inventory during swap rollback: {exception}");
        }

        if (!secured && IsDetached(weapon) && equipment.pawn.Map is { } map)
            secured = GenPlace.TryPlaceThing(weapon, equipment.pawn.Position, map, ThingPlaceMode.Near);

        if (!secured && IsDetached(weapon))
            Log.Error($"[OptimalWeapons] Could not restore or place {weapon} for {equipment.pawn} after a failed swap.");
    }

    private static bool IsDetached(ThingWithComps weapon) =>
        weapon is { Destroyed: false, Spawned: false, ParentHolder: null };
}

public sealed class JobDriver_WaitForWeaponSwap : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_General.Wait(2500).FailOn(() =>
            ticksLeftThisToil <= 0
            || job.targetA.Thing is not Pawn walker || pawn.Map is not { } map
            || !WeaponSwapJob.CanContinue(pawn, map, startTick) || !WeaponSwapJob.CanContinue(walker, map, startTick)
            || !WeaponSwapJob.HoldsPrimary(pawn, job.targetC.Thing)
            || !WeaponSwapJob.HoldsPrimary(walker, job.targetB.Thing)
            // StartJob initializes this toil before the executor starts the walker in the same tick.
            || (Find.TickManager.TicksGame != startTick
                && !WeaponSwapJob.IsPartnerJob(walker, EquipJobDefOf.OptimalWeapons_PairwiseSwap, pawn)));
    }
}

internal static class WeaponSwapJob
{
    internal static bool HoldsPrimary(Pawn pawn, Thing? weapon) =>
        weapon is ThingWithComps { Destroyed: false } && pawn.equipment is { } equipment
        && equipment.Primary == weapon && weapon.ParentHolder == equipment;

    internal static bool IsPartnerJob(Pawn pawn, JobDef def, Pawn target) =>
        pawn.CurJob is { } current && current.def == def && current.targetA.Thing == target;

    internal static bool CanContinue(Pawn pawn, Map map, int startTick) =>
        EquipGuard.IsAvailable(pawn) && pawn.Map == map && !pawn.Drafted && !pawn.InMentalState
        && pawn.mindState.lastHarmTick < startTick && pawn.mindState.lastMeleeThreatHarmTick < startTick
        && !EquipGuard.HasExternalPlayerOrder(pawn)
        && !EquipGuard.IsEmergencyOrCombat(pawn, walkingToBed: pawn.pather?.Moving == true, allowCurrentSwap: true);
}
