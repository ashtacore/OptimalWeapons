using OptimalWeapons.Domain;
using RimWorld;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

public static class EquipGuard
{
    public static EquipTriggerDecision EvaluatePawn(Pawn pawn, AssignmentConfig config, IntVec3? targetWeaponCell)
    {
        if (!IsAvailable(pawn))
            return EquipTriggerDecision.Blocked;

        Job? job = pawn.CurJob;
        var pather = pawn.pather;
        bool moving = pather?.Moving == true;
        float? detourCells = null;
        // A detour requires a job that StartJob can suspend and subsequently resume.
        if (config.EnableBoundedDetour && job?.def.suspendable == true && pather?.Moving == true
            && targetWeaponCell is { IsValid: true } weaponCell && pather.Destination.IsValid)
        {
            IntVec3 start = pawn.Position;
            IntVec3 destination = pather.Destination.Cell;
            detourCells = EquipTriggerPolicy.ComputeDetourDistance(
                (start - weaponCell).LengthHorizontal,
                (weaponCell - destination).LengthHorizontal,
                (start - destination).LengthHorizontal);
        }

        return EquipTriggerPolicy.Evaluate(
            pawn.Drafted, HasPlayerOrder(pawn), pawn.InMentalState,
            IsEmergencyOrCombat(job, moving), IsProtectedWork(job?.def),
            pawn.carryTracker?.CarriedThing != null, Classify(job?.def, moving), detourCells, config);
    }

    internal static bool CanUseInventoryOf(Pawn holder) =>
        IsAvailable(holder) && !holder.Drafted && !holder.InMentalState && !HasPlayerOrder(holder)
        && !IsEmergencyOrCombat(holder.CurJob) && !IsProtectedWork(holder.CurJob?.def);

    internal static bool IsAvailable(Pawn pawn) =>
        pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.IsBurning() && pawn.Awake();

    internal static bool HasPlayerOrder(Pawn pawn) =>
        pawn.CurJob?.playerForced == true || pawn.jobs?.jobQueue.AnyPlayerForced == true;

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

    private static bool IsEmergencyOrCombat(Job? job, bool walkingToBed = false)
    {
        if (job == null)
            return false;

        var work = job.workGiverDef;
        if (work?.emergency == true || work?.workType == WorkTypeDefOf.Doctor
            || work?.workType == WorkTypeDefOf.Firefighter)
        {
            return true;
        }

        var def = job.def;
        // Vanilla LayDown is marked casualInterruptible=false even on the walk to the bed.
        return !def.playerInterruptible || (!def.casualInterruptible && !(walkingToBed && def == JobDefOf.LayDown))
            || job.bill is Bill_Medical || job.verbToUse != null
            || def == JobDefOf.Equip || def == JobDefOf.AttackMelee || def == JobDefOf.AttackStatic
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
