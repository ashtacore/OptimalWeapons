using System;
using System.Collections.Generic;

namespace OptimalWeapons.Domain;

public sealed record AssignmentConfig
{
    public static AssignmentConfig Defaults { get; } = new();

    public bool ZeroSightForcesMelee { get; init; } = true;
    public bool BrawlerForcesMelee { get; init; } = true;
    public bool ShootingPassionForcesRanged { get; init; } = true;
    public bool MajorMeleePassionForcesMelee { get; init; } = true;
    public bool MajorMeleeBeatsShootingPassion { get; init; } = false;
    public bool SingleColonistUsesBestCombat { get; init; } = true;
    public float TargetRangedRatio { get; init; } = 0.75f;
    public int MinMeleeCount { get; init; } = 2;
    public int SmallColonyMinMeleeCount { get; init; } = 1;
    public float MinScoreImprovementRatio { get; init; } = 0.10f;
    public float PermanentSightWeight { get; init; } = 1f;
    public int SwapCooldownTicks { get; init; } = 15000;
    public int MaxDetourCells { get; init; } = 12;
    public bool TriggerOnCleaning { get; init; } = true;
    public bool TriggerOnHauling { get; init; } = true;
    public bool TriggerOnGoingToBed { get; init; } = true;
    public bool TriggerOnSocializingOrJoy { get; init; } = true;
    public bool TriggerOnIdleOrWandering { get; init; } = true;
    public bool EnableBoundedDetour { get; init; } = true;
    public bool AllowUnbondedPersona { get; init; } = false;
    public bool ExcludeExplosivesAndUtility { get; init; } = true;
    public bool ExcludeImprovisedWeapons { get; init; } = true;
    public bool IncludeSlaves { get; init; } = false;
    public bool IncludeTemporaryColonists { get; init; } = false;
    public IReadOnlySet<string>? BlacklistedWeaponDefs { get; init; }
    public IReadOnlySet<string>? WhitelistedWeaponDefs { get; init; }

    internal float NormalizedPermanentSightWeight => float.IsFinite(PermanentSightWeight)
        ? Math.Clamp(PermanentSightWeight, 0f, 2f)
        : Defaults.PermanentSightWeight;

    public AssignmentConfig Normalized() => this with
    {
        TargetRangedRatio = float.IsFinite(TargetRangedRatio)
            ? Math.Clamp(TargetRangedRatio, 0f, 1f)
            : Defaults.TargetRangedRatio,
        MinMeleeCount = Math.Max(MinMeleeCount, 0),
        SmallColonyMinMeleeCount = Math.Max(SmallColonyMinMeleeCount, 0),
        MinScoreImprovementRatio = float.IsFinite(MinScoreImprovementRatio)
            ? Math.Clamp(MinScoreImprovementRatio, 0f, 10f)
            : Defaults.MinScoreImprovementRatio,
        PermanentSightWeight = NormalizedPermanentSightWeight,
        SwapCooldownTicks = Math.Max(SwapCooldownTicks, 0),
        MaxDetourCells = Math.Max(MaxDetourCells, 0),
    };
}
