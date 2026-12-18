using OptimalWeapons.Domain;
using Verse;

namespace OptimalWeapons;

public sealed class OptimalWeaponsSettings : ModSettings
{
    private static readonly AssignmentConfig Defaults = AssignmentConfig.Defaults;

    public bool ZeroSightForcesMelee = Defaults.ZeroSightForcesMelee;
    public bool BrawlerForcesMelee = Defaults.BrawlerForcesMelee;
    public bool ShootingPassionForcesRanged = Defaults.ShootingPassionForcesRanged;
    public bool MajorMeleePassionForcesMelee = Defaults.MajorMeleePassionForcesMelee;
    public bool MajorMeleeBeatsShootingPassion = Defaults.MajorMeleeBeatsShootingPassion;
    public bool SingleColonistUsesBestCombat = Defaults.SingleColonistUsesBestCombat;
    public float TargetRangedRatio = Defaults.TargetRangedRatio;
    public int MinMeleeCount = Defaults.MinMeleeCount;
    public int SmallColonyMinMeleeCount = Defaults.SmallColonyMinMeleeCount;
    public float MinScoreImprovementRatio = Defaults.MinScoreImprovementRatio;
    public int SwapCooldownTicks = Defaults.SwapCooldownTicks;
    public int MaxDetourCells = Defaults.MaxDetourCells;
    public bool TriggerOnCleaning = Defaults.TriggerOnCleaning;
    public bool TriggerOnHauling = Defaults.TriggerOnHauling;
    public bool TriggerOnGoingToBed = Defaults.TriggerOnGoingToBed;
    public bool TriggerOnSocializingOrJoy = Defaults.TriggerOnSocializingOrJoy;
    public bool TriggerOnIdleOrWandering = Defaults.TriggerOnIdleOrWandering;
    public bool EnableBoundedDetour = Defaults.EnableBoundedDetour;
    public bool AllowUnbondedPersona = Defaults.AllowUnbondedPersona;
    public bool ExcludeExplosivesAndUtility = Defaults.ExcludeExplosivesAndUtility;
    public bool ExcludeImprovisedWeapons = Defaults.ExcludeImprovisedWeapons;
    public bool IncludeSlaves = Defaults.IncludeSlaves;
    public bool IncludeTemporaryColonists = Defaults.IncludeTemporaryColonists;
    public bool DebugLogging = false;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ZeroSightForcesMelee, nameof(ZeroSightForcesMelee), Defaults.ZeroSightForcesMelee);
        Scribe_Values.Look(ref BrawlerForcesMelee, nameof(BrawlerForcesMelee), Defaults.BrawlerForcesMelee);
        Scribe_Values.Look(ref ShootingPassionForcesRanged, nameof(ShootingPassionForcesRanged), Defaults.ShootingPassionForcesRanged);
        Scribe_Values.Look(ref MajorMeleePassionForcesMelee, nameof(MajorMeleePassionForcesMelee), Defaults.MajorMeleePassionForcesMelee);
        Scribe_Values.Look(ref MajorMeleeBeatsShootingPassion, nameof(MajorMeleeBeatsShootingPassion), Defaults.MajorMeleeBeatsShootingPassion);
        Scribe_Values.Look(ref SingleColonistUsesBestCombat, nameof(SingleColonistUsesBestCombat), Defaults.SingleColonistUsesBestCombat);
        Scribe_Values.Look(ref TargetRangedRatio, nameof(TargetRangedRatio), Defaults.TargetRangedRatio);
        Scribe_Values.Look(ref MinMeleeCount, nameof(MinMeleeCount), Defaults.MinMeleeCount);
        Scribe_Values.Look(ref SmallColonyMinMeleeCount, nameof(SmallColonyMinMeleeCount), Defaults.SmallColonyMinMeleeCount);
        Scribe_Values.Look(ref MinScoreImprovementRatio, nameof(MinScoreImprovementRatio), Defaults.MinScoreImprovementRatio);
        Scribe_Values.Look(ref SwapCooldownTicks, nameof(SwapCooldownTicks), Defaults.SwapCooldownTicks);
        Scribe_Values.Look(ref MaxDetourCells, nameof(MaxDetourCells), Defaults.MaxDetourCells);
        Scribe_Values.Look(ref TriggerOnCleaning, nameof(TriggerOnCleaning), Defaults.TriggerOnCleaning);
        Scribe_Values.Look(ref TriggerOnHauling, nameof(TriggerOnHauling), Defaults.TriggerOnHauling);
        Scribe_Values.Look(ref TriggerOnGoingToBed, nameof(TriggerOnGoingToBed), Defaults.TriggerOnGoingToBed);
        Scribe_Values.Look(ref TriggerOnSocializingOrJoy, nameof(TriggerOnSocializingOrJoy), Defaults.TriggerOnSocializingOrJoy);
        Scribe_Values.Look(ref TriggerOnIdleOrWandering, nameof(TriggerOnIdleOrWandering), Defaults.TriggerOnIdleOrWandering);
        Scribe_Values.Look(ref EnableBoundedDetour, nameof(EnableBoundedDetour), Defaults.EnableBoundedDetour);
        Scribe_Values.Look(ref AllowUnbondedPersona, nameof(AllowUnbondedPersona), Defaults.AllowUnbondedPersona);
        Scribe_Values.Look(ref ExcludeExplosivesAndUtility, nameof(ExcludeExplosivesAndUtility), Defaults.ExcludeExplosivesAndUtility);
        Scribe_Values.Look(ref ExcludeImprovisedWeapons, nameof(ExcludeImprovisedWeapons), Defaults.ExcludeImprovisedWeapons);
        Scribe_Values.Look(ref IncludeSlaves, nameof(IncludeSlaves), Defaults.IncludeSlaves);
        Scribe_Values.Look(ref IncludeTemporaryColonists, nameof(IncludeTemporaryColonists), Defaults.IncludeTemporaryColonists);
        Scribe_Values.Look(ref DebugLogging, nameof(DebugLogging), false);
    }

    public AssignmentConfig ToDomainConfig() => new AssignmentConfig
    {
        ZeroSightForcesMelee = ZeroSightForcesMelee,
        BrawlerForcesMelee = BrawlerForcesMelee,
        ShootingPassionForcesRanged = ShootingPassionForcesRanged,
        MajorMeleePassionForcesMelee = MajorMeleePassionForcesMelee,
        MajorMeleeBeatsShootingPassion = MajorMeleeBeatsShootingPassion,
        SingleColonistUsesBestCombat = SingleColonistUsesBestCombat,
        TargetRangedRatio = TargetRangedRatio,
        MinMeleeCount = MinMeleeCount,
        SmallColonyMinMeleeCount = SmallColonyMinMeleeCount,
        MinScoreImprovementRatio = MinScoreImprovementRatio,
        SwapCooldownTicks = SwapCooldownTicks,
        MaxDetourCells = MaxDetourCells,
        TriggerOnCleaning = TriggerOnCleaning,
        TriggerOnHauling = TriggerOnHauling,
        TriggerOnGoingToBed = TriggerOnGoingToBed,
        TriggerOnSocializingOrJoy = TriggerOnSocializingOrJoy,
        TriggerOnIdleOrWandering = TriggerOnIdleOrWandering,
        EnableBoundedDetour = EnableBoundedDetour,
        AllowUnbondedPersona = AllowUnbondedPersona,
        ExcludeExplosivesAndUtility = ExcludeExplosivesAndUtility,
        ExcludeImprovisedWeapons = ExcludeImprovisedWeapons,
        IncludeSlaves = IncludeSlaves,
        IncludeTemporaryColonists = IncludeTemporaryColonists,
    }.Normalized();
}
