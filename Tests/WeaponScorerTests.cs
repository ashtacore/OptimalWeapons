using System;
using OptimalWeapons.Domain;

namespace OptimalWeapons.Tests;

internal static class WeaponScorerTests
{
    private static WeaponSnapshot BurstWeapon { get; } = new()
    {
        WeaponId = 1,
        Kind = WeaponKind.Ranged,
        BurstShotCount = 4,
        TicksBetweenBurstShots = 10,
        WarmupSeconds = 0.5f,
        CooldownSeconds = 1f,
        ProjectileDamage = 10f,
        AccuracyTouch = 0.8f,
        AccuracyShort = 0.7f,
        AccuracyMedium = 0.45f,
        AccuracyLong = 0.2f,
        Range = 20f,
    };

    private static WeaponSnapshot MeleeWeapon { get; } = new()
    {
        WeaponId = 2,
        Kind = WeaponKind.Melee,
        MeleeDps = 8f,
        MeleeAttackCooldownSeconds = 1.5f,
    };

    public static void DistinguishesBurstWeaponsFromPrecisionWeapons()
    {
        var sniper = new WeaponSnapshot
        {
            Kind = WeaponKind.Ranged,
            BurstShotCount = 1,
            WarmupSeconds = 3.5f,
            CooldownSeconds = 2f,
            ProjectileDamage = 45f,
            AccuracyTouch = 0.6f,
            AccuracyShort = 0.8f,
            AccuracyMedium = 0.9f,
            AccuracyLong = 0.9f,
            Range = 45f,
        };

        var burstProfile = WeaponScorer.Profile(BurstWeapon);
        var sniperProfile = WeaponScorer.Profile(sniper);

        Require(burstProfile.ShotsPerSecond > sniperProfile.ShotsPerSecond, "The burst weapon should fire more shots per second.");
        Require(burstProfile.RateOfFireAffinity > sniperProfile.RateOfFireAffinity, "The burst weapon should have higher rate-of-fire affinity.");
        Require(sniperProfile.SingleShotDamage > burstProfile.SingleShotDamage, "The sniper should deal more damage per shot.");
        Require(sniperProfile.PrecisionDamageAffinity > burstProfile.PrecisionDamageAffinity, "The sniper should have higher precision affinity.");
    }

    public static void UsesInterShotTimingAndWeightedAccuracy()
    {
        var profile = WeaponScorer.Profile(BurstWeapon with
        {
            AccuracyTouch = 2f,
            AccuracyShort = 1f,
            AccuracyMedium = 0.5f,
            AccuracyLong = -1f,
        });

        Require(profile.CycleSeconds == 2f, "A four-shot burst should add three inter-shot delays to the cycle.");
        Require(profile.ShotsPerSecond == 2f && profile.RawDps == 20f, "A two-second burst cycle should yield two shots and 20 damage per second.");
        Require(Math.Abs(profile.EffectiveAccuracy - 0.675f) < 0.00001f, "Accuracy should use all four distance weights after clamping each input.");
        var zeroAccuracy = WeaponScorer.Profile(BurstWeapon with
        {
            AccuracyTouch = 0f,
            AccuracyShort = 0f,
            AccuracyMedium = 0f,
            AccuracyLong = 0f,
        });
        Require(zeroAccuracy.BaseCombatScore > 0f, "The ranged score should retain some value at zero accuracy.");
    }

    public static void ArmorPenetrationIncreasesCombatScore()
    {
        Require(Score(BurstWeapon with { ArmorPenetration = 0.6f }) > Score(BurstWeapon),
            "Ranged armor penetration should increase the combat score.");
        Require(Score(MeleeWeapon with { MeleeArmorPenetration = 0.6f }) > Score(MeleeWeapon),
            "Melee armor penetration should increase the combat score.");
    }

    public static void ConditionPenalizesOnlyWeaponsBelowHalfHealth()
    {
        foreach (var weapon in new[] { BurstWeapon, MeleeWeapon })
        {
            float fullScore = Score(weapon with { HitPointsRatio = 1f });
            Require(Score(weapon with { HitPointsRatio = 0.05f }) < fullScore * 0.5f,
                $"A {weapon.Kind} weapon at 5% HP should lose more than half its combat score.");
            Require(Score(weapon with { HitPointsRatio = 0.6f }) == fullScore,
                $"A {weapon.Kind} weapon at 60% HP should keep its full combat score.");
        }
    }

    public static void HigherMeleeDpsAndQualityIncreaseCombatScore()
    {
        float baseline = Score(MeleeWeapon);
        Require(Score(MeleeWeapon with { MeleeDps = 12f }) > baseline, "Higher melee DPS should increase the combat score.");
        Require(Score(MeleeWeapon with { QualityMultiplier = 1.25f }) > baseline, "Higher melee quality should increase the combat score.");

        var meleeProfile = WeaponScorer.Profile(MeleeWeapon);
        Require(meleeProfile.RateOfFireAffinity == 0f && meleeProfile.PrecisionDamageAffinity == 0f,
            "Melee weapons should receive neither ranged affinity.");
    }

    public static void ExplicitMaterialMultiplierScalesCombatScore()
    {
        foreach (var weapon in new[] { BurstWeapon, MeleeWeapon })
        {
            float plasteel = Score(weapon with { MaterialMultiplier = 1.25f });
            float steel = Score(weapon with { MaterialMultiplier = 1f });
            float wood = Score(weapon with { MaterialMultiplier = 0.7f });

            Require(MathF.Abs(plasteel - steel * 1.25f) < 1e-4f
                && MathF.Abs(wood - steel * 0.7f) < 1e-4f,
                $"The {weapon.Kind} combat score should scale linearly (applied once) with MaterialMultiplier.");
        }
    }

    public static void NeutralMultipliersPreserveScoresFromEvaluatedStats()
    {
        var evaluatedRanged = BurstWeapon with
        {
            CooldownSeconds = 0.5f,
            AccuracyTouch = 0.5f,
            AccuracyShort = 0.5f,
            AccuracyMedium = 0.5f,
            AccuracyLong = 0.5f,
        };
        var evaluatedMelee = MeleeWeapon with { MeleeDps = 10f };

        // The evaluated ranged stats yield 40 damage per 1.5 seconds at 50% accuracy.
        foreach (var (weapon, expectedScore) in new[] { (evaluatedRanged, 20f / 1.5f), (evaluatedMelee, 10f) })
        {
            Require(Score(weapon) == expectedScore
                && Score(weapon with { QualityMultiplier = 1f, MaterialMultiplier = 1f }) == expectedScore,
                $"The {weapon.Kind} combat score should use the evaluated stats exactly once with neutral multipliers.");
        }
    }

    public static void InvalidMaterialMultipliersUseNeutralScore()
    {
        float[] invalidMultipliers = [float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1f];
        foreach (var weapon in new[] { BurstWeapon, MeleeWeapon })
        {
            float neutralScore = Score(weapon with { MaterialMultiplier = 1f });
            foreach (float multiplier in invalidMultipliers)
            {
                Require(Score(weapon with { MaterialMultiplier = multiplier }) == neutralScore,
                    $"The {weapon.Kind} combat score should treat material multiplier {multiplier} as neutral.");
            }
        }
    }

    public static void MalformedInputsProduceFiniteNonNegativeMetrics()
    {
        var malformedRanged = WeaponScorer.Profile(BurstWeapon with
        {
            BurstShotCount = 0,
            TicksBetweenBurstShots = -10,
            WarmupSeconds = float.NaN,
            CooldownSeconds = -1f,
            ProjectileDamage = -5f,
            ArmorPenetration = float.PositiveInfinity,
            AccuracyTouch = float.NaN,
            AccuracyLong = float.NegativeInfinity,
            Range = float.PositiveInfinity,
            HitPointsRatio = float.NaN,
            QualityMultiplier = float.PositiveInfinity,
        });
        Require(malformedRanged.CycleSeconds == 0.1f && malformedRanged.ShotsPerSecond == 10f,
            "Invalid ranged timing should use a single shot and the minimum cycle.");
        Require(malformedRanged.BaseCombatScore == 0f && malformedRanged.ConditionFactor == 1f,
            "Negative damage should score zero and non-finite HP should use full condition.");

        var malformedMelee = WeaponScorer.Profile(MeleeWeapon with
        {
            MeleeAttackCooldownSeconds = float.PositiveInfinity,
            MeleeDps = float.NaN,
            MeleeArmorPenetration = -1f,
            QualityMultiplier = -1f,
        });
        var extremeRanged = WeaponScorer.Profile(BurstWeapon with
        {
            BurstShotCount = int.MaxValue,
            WarmupSeconds = float.MaxValue,
            CooldownSeconds = float.MaxValue,
            ProjectileDamage = float.MaxValue,
            QualityMultiplier = float.MaxValue,
        });
        var extremeMelee = WeaponScorer.Profile(MeleeWeapon with
        {
            MeleeDps = float.MaxValue,
            QualityMultiplier = float.MaxValue,
        });

        foreach (var profile in new[] { malformedRanged, malformedMelee, extremeRanged, extremeMelee })
        {
            (string Name, float Value)[] metrics =
            [
                (nameof(profile.CycleSeconds), profile.CycleSeconds),
                (nameof(profile.ShotsPerSecond), profile.ShotsPerSecond),
                (nameof(profile.SingleShotDamage), profile.SingleShotDamage),
                (nameof(profile.RawDps), profile.RawDps),
                (nameof(profile.EffectiveAccuracy), profile.EffectiveAccuracy),
                (nameof(profile.ArmorPenetrationFactor), profile.ArmorPenetrationFactor),
                (nameof(profile.ConditionFactor), profile.ConditionFactor),
                (nameof(profile.RateOfFireAffinity), profile.RateOfFireAffinity),
                (nameof(profile.PrecisionDamageAffinity), profile.PrecisionDamageAffinity),
                (nameof(profile.BaseCombatScore), profile.BaseCombatScore),
            ];
            foreach (var (name, value) in metrics)
            {
                Require(float.IsFinite(value) && value >= 0f, $"{profile.Kind} {name} must be finite and non-negative. Got {value}.");
            }
            Require(profile.RateOfFireAffinity <= 1f && profile.PrecisionDamageAffinity <= 1f,
                $"{profile.Kind} affinities should stay within the unit interval.");
        }
    }

    public static void DisplayNamesDoNotChangeTheProfile()
    {
        var original = BurstWeapon with { DefName = "Fixture_Burst", Label = "burst weapon" };
        var renamed = original with { DefName = "Fixture_Precision", Label = "precision weapon" };

        Require(WeaponScorer.Profile(original) == WeaponScorer.Profile(renamed),
            "Changing only the definition and display names should preserve the entire profile.");
    }

    private static float Score(WeaponSnapshot weapon) => WeaponScorer.Profile(weapon).BaseCombatScore;

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
