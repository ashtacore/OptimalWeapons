using System;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

public static class EquipGuard
{
    public static EquipTriggerDecision EvaluatePawn(Pawn pawn, AssignmentConfig config, LocalTargetInfo pickupTarget)
    {
        if (!IsAvailable(pawn))
            return EquipTriggerDecision.Blocked;

        Job? job = pawn.CurJob;
        var pather = pawn.pather;
        bool moving = pather?.Moving == true;
        var activity = Classify(job?.def, moving);
        // A detour requires a job that StartJob can suspend and subsequently resume.
        bool canCheckDetour = activity == LowImportanceActivity.None && job?.def.suspendable == true
            && moving && pickupTarget.IsValid && pather!.Destination.IsValid;
        var decision = EquipTriggerPolicy.Evaluate(
            pawn.Drafted, HasPlayerOrder(pawn), pawn.InMentalState,
            IsEmergencyOrCombat(pawn, moving), IsProtectedWork(job?.def),
            pawn.carryTracker?.CarriedThing != null, activity, canCheckDetour ? 0f : null, config);
        if (decision != EquipTriggerDecision.BoundedDetour)
            return decision;

        IntVec3 start = pawn.Position;
        var destination = pather!.Destination;
        var destinationMode = destination.HasThing ? PathEndMode.ClosestTouch : PathEndMode.OnCell;
        if (pather.curPath is { Found: true } currentPath)
        {
            destination = currentPath.LastNode;
            destinationMode = PathEndMode.OnCell;
        }

        int maxDetour = Math.Max(0, config.MaxDetourCells);
        float straightLine = EquipTriggerPolicy.ComputeDetourDistance(
            (start - pickupTarget.Cell).LengthHorizontal,
            (pickupTarget.Cell - destination.Cell).LengthHorizontal,
            (start - destination.Cell).LengthHorizontal);
        if (straightLine > maxDetour)
            return EquipTriggerDecision.Blocked;

        float detour = ComputePathDetour(pawn, pickupTarget, destination, destinationMode);
        return detour <= maxDetour ? EquipTriggerDecision.BoundedDetour : EquipTriggerDecision.Blocked;
    }

    private static float ComputePathDetour(
        Pawn pawn, LocalTargetInfo pickupTarget, LocalTargetInfo destination, PathEndMode destinationMode)
    {
        var pathFinder = pawn.Map.pathFinder;
        var traversal = TraverseParms.For(pawn, Danger.Some);
        IntVec3 start = pawn.Position;
        using var toPickup = pathFinder.FindPathNow(start, pickupTarget, traversal,
            peMode: pickupTarget.HasThing ? PathEndMode.ClosestTouch : PathEndMode.OnCell);
        if (!toPickup.Found)
            return float.PositiveInfinity;

        // Touch pickups can finish beside an occupied shelf or inventory holder.
        return EquipTriggerPolicy.ComputeDetourDistance(
            StepCount(toPickup),
            DistanceFrom(toPickup.LastNode),
            DistanceFrom(start));

        float DistanceFrom(IntVec3 from)
        {
            using var path = pathFinder.FindPathNow(from, destination, traversal, peMode: destinationMode);
            return path.Found ? StepCount(path) : float.PositiveInfinity;
        }
    }

    private static int StepCount(PawnPath path) => Math.Max(0, path.NodesReversed.Count - 1);

    internal static bool CanUseInventoryOf(Pawn holder) =>
        IsAvailable(holder) && !holder.Drafted && !holder.InMentalState && !HasPlayerOrder(holder)
        && !IsEmergencyOrCombat(holder) && !IsProtectedWork(holder.CurJob?.def);

    internal static bool IsAvailable(Pawn pawn) =>
        pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.IsBurning() && pawn.Awake();

    internal static bool HasPlayerOrder(Pawn pawn) =>
        pawn.CurJob?.playerForced == true || pawn.jobs?.jobQueue.AnyPlayerForced == true;

    internal static bool HasExternalPlayerOrder(Pawn pawn) =>
        (pawn.CurJob is { playerForced: true } cur && !IsModWeaponJob(cur.def))
        || pawn.jobs?.jobQueue.AnyPlayerForced == true;

    internal static bool IsModWeaponJob(JobDef? def) =>
        def != null && (IsSwapJob(def) || def == EquipJobDefOf.OptimalWeapons_EquipFromInventory
            || def == EquipJobDefOf.OptimalWeapons_BoundedEquip || def == EquipJobDefOf.OptimalWeapons_UrgentEquip);

    internal static bool CanUrgentlyEquipPawn(Pawn pawn) =>
        UrgentEquipPolicy.CanUrgentlyEquip(
            IsAvailable(pawn),
            pawn.Drafted,
            pawn.InMentalState,
            IsEmergencyOrCombat(pawn, walkingToBed: pawn.pather?.Moving == true),
            IsProtectedWork(pawn.CurJob?.def),
            HasPlayerOrder(pawn));

    private static LowImportanceActivity Classify(JobDef? def, bool moving)
    {
        if (def == JobDefOf.Clean)
            return LowImportanceActivity.Cleaning;
        if (def == JobDefOf.HaulToCell || def == JobDefOf.HaulToContainer)
            return LowImportanceActivity.Hauling;
        if (def == JobDefOf.LayDown && moving)
            return LowImportanceActivity.GoingToBed;
        if (def == null || def == JobDefOf.Wait_Wander || def == JobDefOf.GotoWander || def == JobDefOf.Wait)
            return LowImportanceActivity.IdleOrWandering;
        if (def.joyKind != null || def.defName == "SocialRelax")
            return LowImportanceActivity.SocializingOrJoy;
        return LowImportanceActivity.None;
    }

    private static bool IsProtectedWork(JobDef? def) =>
        def == JobDefOf.Refuel || def == JobDefOf.RefuelAtomic || def == JobDefOf.TendPatient;

    internal static bool IsSwapJob(JobDef? def) =>
        def != null && (def == EquipJobDefOf.OptimalWeapons_PairwiseSwap
            || def == EquipJobDefOf.OptimalWeapons_WaitForWeaponSwap);

    internal static bool IsEmergencyOrCombat(Pawn pawn, bool walkingToBed = false, bool allowCurrentSwap = false)
    {
        // ShouldSeekMedicalRest includes ShouldSeekMedicalRestUrgent in RimWorld 1.7.
        if (HealthAIUtility.ShouldSeekMedicalRest(pawn))
            return true;

        Job? job = pawn.CurJob;
        if (job == null)
            return false;

        var work = job.workGiverDef;
        if (job.locomotionUrgency >= LocomotionUrgency.Sprint || job.exitMapOnArrival || job.restUntilHealed
            || (job.def == JobDefOf.LayDown && job.targetA.Thing is Building_Bed { Medical: true })
            || work?.emergency == true || work?.workType == WorkTypeDefOf.Doctor
            || work?.workType == WorkTypeDefOf.Firefighter)
        {
            return true;
        }

        var def = job.def;
        bool isSwap = IsSwapJob(def);
        // Vanilla LayDown is marked casualInterruptible=false even on the walk to the bed.
        bool allowCasualInterruption = def.casualInterruptible || (walkingToBed && def == JobDefOf.LayDown)
            || (allowCurrentSwap && isSwap);
        return !def.playerInterruptible || !allowCasualInterruption || (isSwap && !allowCurrentSwap)
            || job.bill is Bill_Medical || job.verbToUse != null
            || def == JobDefOf.Equip || def == EquipJobDefOf.OptimalWeapons_BoundedEquip
            || def == EquipJobDefOf.OptimalWeapons_EquipFromInventory || def == EquipJobDefOf.OptimalWeapons_UrgentEquip
            || def == JobDefOf.AttackMelee || def == JobDefOf.AttackStatic
            || def == JobDefOf.UseVerbOnThing || def == JobDefOf.UseVerbOnThingStatic
            || def == JobDefOf.UseVerbOnThingStaticReserve || def == JobDefOf.SocialFight
            || def == JobDefOf.Wait_Combat || def == JobDefOf.ManTurret
            || def == JobDefOf.Flee || def == JobDefOf.FleeAndCower || def == JobDefOf.FleeAndCowerShort
            || def == JobDefOf.Hunt || def == JobDefOf.PredatorHunt
            || def == JobDefOf.BeatFire || def == JobDefOf.ExtinguishSelf || def == JobDefOf.ExtinguishFiresNearby
            || def == JobDefOf.Rescue || def == JobDefOf.Arrest || def == JobDefOf.Capture
            || def == JobDefOf.FeedPatient || def == JobDefOf.DeliverFood || def == JobDefOf.TakeToBedToOperate
            || def == JobDefOf.TakeWoundedPrisonerToBed || def == JobDefOf.TakeDownedPawnToBedDrafted
            || def == JobDefOf.CarryDownedPawnDrafted || def == JobDefOf.CarryDownedPawnToExit
            || def == JobDefOf.CarryDownedPawnToPortal || def == JobDefOf.CarryToPrisonerBedDrafted
            || def == JobDefOf.GotoSafeTemperature || def == JobDefOf.GotoOxygenatedArea
            || def == JobDefOf.BringBabyToSafety || def == JobDefOf.BringBabyToSafetyUnforced
            || def == JobDefOf.RearmTurret || def == JobDefOf.RearmTurretAtomic;
    }
}
