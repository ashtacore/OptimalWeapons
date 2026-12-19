using System;
using System.Collections.Generic;
using OptimalWeapons.Domain;

namespace OptimalWeapons.Tests;

internal static class TestRunner
{
    public static int Main()
    {
        (string Name, Action Run)[] tests =
        [
            (nameof(ClampsRangedRatio), ClampsRangedRatio),
            (nameof(ReplacesNonFiniteRatios), ReplacesNonFiniteRatios),
            (nameof(ClampsAssignmentLimits), ClampsAssignmentLimits),
            (nameof(PreservesValidOverrides), PreservesValidOverrides),
            (nameof(EquipTriggerPolicyTests.HardBlocksTakePrecedence), EquipTriggerPolicyTests.HardBlocksTakePrecedence),
            (nameof(EquipTriggerPolicyTests.ActivityTogglesControlInterruption), EquipTriggerPolicyTests.ActivityTogglesControlInterruption),
            (nameof(EquipTriggerPolicyTests.DetourRespectsLimitsAndToggle), EquipTriggerPolicyTests.DetourRespectsLimitsAndToggle),
            (nameof(EquipTriggerPolicyTests.DetourDistanceRejectsInvalidInputs), EquipTriggerPolicyTests.DetourDistanceRejectsInvalidInputs),
            (nameof(UrgentEquipPolicyTests.HardBlocksPreventBothSingleAndColonyUrgentRearm), UrgentEquipPolicyTests.HardBlocksPreventBothSingleAndColonyUrgentRearm),
            (nameof(UrgentEquipPolicyTests.UrgentRearmPreservesEmergenciesProtectedWorkAndManualOrders), UrgentEquipPolicyTests.UrgentRearmPreservesEmergenciesProtectedWorkAndManualOrders),
            (nameof(UrgentEquipPolicyTests.UrgentRearmPrioritizesUnarmedColonistsBeforeArmedUpgrades), UrgentEquipPolicyTests.UrgentRearmPrioritizesUnarmedColonistsBeforeArmedUpgrades),
            (nameof(UrgentEquipPolicyTests.UrgentPlannerReservesSharedHolderAccordingToEquipMode), UrgentEquipPolicyTests.UrgentPlannerReservesSharedHolderAccordingToEquipMode),
            (nameof(UrgentEquipPolicyTests.SinglePawnUrgentPlannerStartsUnbufferedCycleWithSelectedReceiver), UrgentEquipPolicyTests.SinglePawnUrgentPlannerStartsUnbufferedCycleWithSelectedReceiver),
            (nameof(UrgentEquipPolicyTests.CooldownFreeMatchingRevealsMutualSwapForCoolingShooters), UrgentEquipPolicyTests.CooldownFreeMatchingRevealsMutualSwapForCoolingShooters),
            (nameof(UrgentEquipPolicyTests.SinglePawnUrgentSwapSurvivesUnrelatedInventoryPickup), UrgentEquipPolicyTests.SinglePawnUrgentSwapSurvivesUnrelatedInventoryPickup),
            (nameof(UrgentEquipPolicyTests.SinglePawnUrgentSwapIgnoresWeakShelfBufferForBothShooters), UrgentEquipPolicyTests.SinglePawnUrgentSwapIgnoresWeakShelfBufferForBothShooters),
            (nameof(UrgentEquipPolicyTests.SinglePawnUrgentSwapWaitsForShelfPickupInOpenChain), UrgentEquipPolicyTests.SinglePawnUrgentSwapWaitsForShelfPickupInOpenChain),
            (nameof(RoleAssignerTests.ZeroSightPrecedesShootingPassion), RoleAssignerTests.ZeroSightPrecedesShootingPassion),
            (nameof(RoleAssignerTests.BrawlerPrecedesShootingPassion), RoleAssignerTests.BrawlerPrecedesShootingPassion),
            (nameof(RoleAssignerTests.PassionPrecedenceRespectsSettings), RoleAssignerTests.PassionPrecedenceRespectsSettings),
            (nameof(RoleAssignerTests.SingleColonistUsesSkillsThenPassionsThenTraits), RoleAssignerTests.SingleColonistUsesSkillsThenPassionsThenTraits),
            (nameof(RoleAssignerTests.SingleColonistUsesRatioRulesWhenBestCombatIsDisabled), RoleAssignerTests.SingleColonistUsesRatioRulesWhenBestCombatIsDisabled),
            (nameof(RoleAssignerTests.SmallColoniesReserveOneMeleeSlotForTheBestCandidate), RoleAssignerTests.SmallColoniesReserveOneMeleeSlotForTheBestCandidate),
            (nameof(RoleAssignerTests.LargeColoniesRoundUpRangedTargetAndCountExistingMelee), RoleAssignerTests.LargeColoniesRoundUpRangedTargetAndCountExistingMelee),
            (nameof(RoleAssignerTests.RangedTargetRoundsUpOnlyForFractionalSlots), RoleAssignerTests.RangedTargetRoundsUpOnlyForFractionalSlots),
            (nameof(RoleAssignerTests.PacifistsAndChildrenAreExcludedBeforeOverridesAndRatios), RoleAssignerTests.PacifistsAndChildrenAreExcludedBeforeOverridesAndRatios),
            (nameof(RoleAssignerTests.OverridesTakePrecedenceAndArmedLocksFillRatioSlots), RoleAssignerTests.OverridesTakePrecedenceAndArmedLocksFillRatioSlots),
            (nameof(RoleAssignerTests.UnarmedLocksCountAsEligibleAndRemainUnarmed), RoleAssignerTests.UnarmedLocksCountAsEligibleAndRemainUnarmed),
            (nameof(RoleAssignerTests.PawnIdBreaksTiesRegardlessOfInputOrder), RoleAssignerTests.PawnIdBreaksTiesRegardlessOfInputOrder),
            (nameof(WeaponScorerTests.DistinguishesBurstWeaponsFromPrecisionWeapons), WeaponScorerTests.DistinguishesBurstWeaponsFromPrecisionWeapons),
            (nameof(WeaponScorerTests.UsesInterShotTimingAndWeightedAccuracy), WeaponScorerTests.UsesInterShotTimingAndWeightedAccuracy),
            (nameof(WeaponScorerTests.ArmorPenetrationIncreasesCombatScore), WeaponScorerTests.ArmorPenetrationIncreasesCombatScore),
            (nameof(WeaponScorerTests.ConditionPenalizesOnlyWeaponsBelowHalfHealth), WeaponScorerTests.ConditionPenalizesOnlyWeaponsBelowHalfHealth),
            (nameof(WeaponScorerTests.HigherMeleeDpsAndQualityIncreaseCombatScore), WeaponScorerTests.HigherMeleeDpsAndQualityIncreaseCombatScore),
            (nameof(WeaponScorerTests.ExplicitMaterialMultiplierScalesCombatScore), WeaponScorerTests.ExplicitMaterialMultiplierScalesCombatScore),
            (nameof(WeaponScorerTests.NeutralMultipliersPreserveScoresFromEvaluatedStats), WeaponScorerTests.NeutralMultipliersPreserveScoresFromEvaluatedStats),
            (nameof(WeaponScorerTests.InvalidMaterialMultipliersUseNeutralScore), WeaponScorerTests.InvalidMaterialMultipliersUseNeutralScore),
            (nameof(WeaponScorerTests.MalformedInputsProduceFiniteNonNegativeMetrics), WeaponScorerTests.MalformedInputsProduceFiniteNonNegativeMetrics),
            (nameof(WeaponScorerTests.DisplayNamesDoNotChangeTheProfile), WeaponScorerTests.DisplayNamesDoNotChangeTheProfile),
            (nameof(WeaponMatcherTests.PairsShootersBySkill), WeaponMatcherTests.PairsShootersBySkill),
            (nameof(WeaponMatcherTests.PermanentSightChangesPairing), WeaponMatcherTests.PermanentSightChangesPairing),
            (nameof(WeaponMatcherTests.PermanentSightWeightChangesAccuracyAndPairing), WeaponMatcherTests.PermanentSightWeightChangesAccuracyAndPairing),
            (nameof(WeaponMatcherTests.ShooterTraitsChangePairing), WeaponMatcherTests.ShooterTraitsChangePairing),
            (nameof(WeaponMatcherTests.BestMeleeWeaponGoesToStrongerFighter), WeaponMatcherTests.BestMeleeWeaponGoesToStrongerFighter),
            (nameof(WeaponMatcherTests.HysteresisSuppressesOnlyMarginalUpgrades), WeaponMatcherTests.HysteresisSuppressesOnlyMarginalUpgrades),
            (nameof(WeaponMatcherTests.HysteresisDoesNotBlockArmingOrRoleCorrection), WeaponMatcherTests.HysteresisDoesNotBlockArmingOrRoleCorrection),
            (nameof(WeaponMatcherTests.CooldownReservesWeaponUntilExpiry), WeaponMatcherTests.CooldownReservesWeaponUntilExpiry),
            (nameof(WeaponMatcherTests.AppliesWeaponUseRestrictions), WeaponMatcherTests.AppliesWeaponUseRestrictions),
            (nameof(WeaponMatcherTests.BlacklistBlocksAssignmentButPreservesLockedEquipment), WeaponMatcherTests.BlacklistBlocksAssignmentButPreservesLockedEquipment),
            (nameof(WeaponMatcherTests.WhitelistBypassesCategoryFiltersButPreservesSafety), WeaponMatcherTests.WhitelistBypassesCategoryFiltersButPreservesSafety),
            (nameof(WeaponMatcherTests.AssignsWeaponToPawnWhoCanReachIt), WeaponMatcherTests.AssignsWeaponToPawnWhoCanReachIt),
            (nameof(WeaponMatcherTests.ExistingPersonaBondBlocksSecondUnbondedPersona), WeaponMatcherTests.ExistingPersonaBondBlocksSecondUnbondedPersona),
            (nameof(WeaponMatcherTests.ZeroSightBlocksRangedFallbackUnlessForced), WeaponMatcherTests.ZeroSightBlocksRangedFallbackUnlessForced),
            (nameof(WeaponMatcherTests.FallbackUpgradesRespectCooldownAndHysteresis), WeaponMatcherTests.FallbackUpgradesRespectCooldownAndHysteresis),
            (nameof(WeaponMatcherTests.ProtectsLockedPawnsEquipment), WeaponMatcherTests.ProtectsLockedPawnsEquipment),
            (nameof(WeaponMatcherTests.UsesFallbacksOnlyWhenRoleWeaponsAreScarce), WeaponMatcherTests.UsesFallbacksOnlyWhenRoleWeaponsAreScarce),
            (nameof(WeaponMatcherTests.FindsBothRoleMatchesWhenOnePawnHasFewerOptions), WeaponMatcherTests.FindsBothRoleMatchesWhenOnePawnHasFewerOptions),
            (nameof(WeaponMatcherTests.BreaksEqualScoreTiesByLocationAndId), WeaponMatcherTests.BreaksEqualScoreTiesByLocationAndId),
            (nameof(SwapPlannerTests.OrdersActionsBySourcePriority), SwapPlannerTests.OrdersActionsBySourcePriority),
            (nameof(SwapPlannerTests.OpenChainWaitsForCurrentWeaponToBeReleased), SwapPlannerTests.OpenChainWaitsForCurrentWeaponToBeReleased),
            (nameof(SwapPlannerTests.ExchangesTwoEquippedWeaponsAtomically), SwapPlannerTests.ExchangesTwoEquippedWeaponsAtomically),
            (nameof(SwapPlannerTests.PrefersAnEligibleUnassignedShelfBuffer), SwapPlannerTests.PrefersAnEligibleUnassignedShelfBuffer),
            (nameof(SwapPlannerTests.ThreePawnCycleConvergesInTwoArmedExchanges), SwapPlannerTests.ThreePawnCycleConvergesInTwoArmedExchanges),
            (nameof(SwapPlannerTests.SkipsAnExchangeThatWouldLendARangedWeaponToAZeroSightPawn), SwapPlannerTests.SkipsAnExchangeThatWouldLendARangedWeaponToAZeroSightPawn),
            (nameof(SwapPlannerTests.AnUnarmedPawnCannotDisarmAHolder), SwapPlannerTests.AnUnarmedPawnCannotDisarmAHolder),
            (nameof(SwapPlannerTests.ReservesWeaponsAndAllParticipatingPawnsAcrossThePass), SwapPlannerTests.ReservesWeaponsAndAllParticipatingPawnsAcrossThePass),
        ];

        int failed = 0;
        foreach (var (name, run) in tests)
        {
            try
            {
                run();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {name}: {exception}");
            }
        }

        Console.WriteLine($"{tests.Length - failed}/{tests.Length} tests passed.");
        return failed == 0 ? 0 : 1;
    }

    private static void ClampsRangedRatio()
    {
        var belowRange = new AssignmentConfig { TargetRangedRatio = -0.5f };
        var aboveRange = new AssignmentConfig { TargetRangedRatio = 1.5f };

        Equal(0f, belowRange.Normalized().TargetRangedRatio, "Ranged ratio below zero");
        Equal(1f, aboveRange.Normalized().TargetRangedRatio, "Ranged ratio above one");
        Equal(-0.5f, belowRange.TargetRangedRatio, "Original ranged ratio");
    }

    private static void ReplacesNonFiniteRatios()
    {
        foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var normalized = new AssignmentConfig
            {
                TargetRangedRatio = value,
                MinScoreImprovementRatio = value,
            }.Normalized();

            Equal(0.75f, normalized.TargetRangedRatio, $"Ranged ratio for {value}");
            Equal(0.10f, normalized.MinScoreImprovementRatio, $"Hysteresis for {value}");
        }
    }

    private static void ClampsAssignmentLimits()
    {
        var normalized = new AssignmentConfig
        {
            MinMeleeCount = -1,
            SmallColonyMinMeleeCount = -2,
            MinScoreImprovementRatio = -0.1f,
            SwapCooldownTicks = -3,
            MaxDetourCells = -4,
        }.Normalized();
        var excessiveHysteresis = new AssignmentConfig { MinScoreImprovementRatio = 11f };

        Equal(0, normalized.MinMeleeCount, nameof(AssignmentConfig.MinMeleeCount));
        Equal(0, normalized.SmallColonyMinMeleeCount, nameof(AssignmentConfig.SmallColonyMinMeleeCount));
        Equal(0f, normalized.MinScoreImprovementRatio, "Negative hysteresis");
        Equal(10f, excessiveHysteresis.Normalized().MinScoreImprovementRatio, "Hysteresis above ten");
        Equal(0, normalized.SwapCooldownTicks, nameof(AssignmentConfig.SwapCooldownTicks));
        Equal(0, normalized.MaxDetourCells, nameof(AssignmentConfig.MaxDetourCells));
    }

    private static void PreservesValidOverrides()
    {
        var custom = new AssignmentConfig
        {
            ZeroSightForcesMelee = false,
            BrawlerForcesMelee = false,
            ShootingPassionForcesRanged = false,
            MajorMeleePassionForcesMelee = false,
            MajorMeleeBeatsShootingPassion = true,
            TargetRangedRatio = 0.6f,
            MinMeleeCount = 3,
            SmallColonyMinMeleeCount = 2,
            MinScoreImprovementRatio = 0.2f,
            SwapCooldownTicks = 6000,
            MaxDetourCells = 8,
            AllowUnbondedPersona = true,
            ExcludeExplosivesAndUtility = false,
            ExcludeImprovisedWeapons = false,
            IncludeSlaves = true,
            IncludeTemporaryColonists = true,
        };

        Equal(custom, custom.Normalized(), "Valid custom assignment rules");
    }

    internal static void Equal<T>(T expected, T actual, string description)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{description}: expected {expected}, got {actual}.");
        }
    }
}
