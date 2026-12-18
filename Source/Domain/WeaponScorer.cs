using System;

namespace OptimalWeapons.Domain;

public static class WeaponScorer
{
    private const double MinimumCycleSeconds = 0.1;
    private const double TicksPerSecond = 60.0;
    private const double MinimumScoringAccuracy = 0.15;

    public static WeaponProfile Profile(WeaponSnapshot weapon)
    {
        double hitPointsRatio = Math.Clamp(NonNegative(weapon.HitPointsRatio, 1f), 0.0, 1.0);
        double conditionFactor = 0.35 + 0.65 * Math.Min(hitPointsRatio / 0.5, 1.0);
        double combatScoreMultiplier = PositiveMultiplier(weapon.QualityMultiplier) * PositiveMultiplier(weapon.MaterialMultiplier);

        if (weapon.Kind == WeaponKind.Melee)
        {
            double rawDps = NonNegative(weapon.MeleeDps);
            double armorFactor = ArmorFactor(weapon.MeleeArmorPenetration);
            return new WeaponProfile
            {
                WeaponId = weapon.WeaponId,
                Kind = weapon.Kind,
                CycleSeconds = (float)Math.Max(MinimumCycleSeconds, NonNegative(weapon.MeleeAttackCooldownSeconds)),
                RawDps = (float)rawDps,
                ArmorPenetrationFactor = (float)armorFactor,
                ConditionFactor = (float)conditionFactor,
                BaseCombatScore = ToFiniteFloat(rawDps * armorFactor * conditionFactor * combatScoreMultiplier),
            };
        }

        int burstCount = Math.Max(1, weapon.BurstShotCount);
        double burstInterval = Math.Max(0, weapon.TicksBetweenBurstShots) / TicksPerSecond;
        double cycleSeconds = Math.Max(MinimumCycleSeconds,
            NonNegative(weapon.WarmupSeconds) + NonNegative(weapon.CooldownSeconds) + (burstCount - 1) * burstInterval);
        double shotsPerSecond = burstCount / cycleSeconds;
        double singleShotDamage = NonNegative(weapon.ProjectileDamage);
        double rangedDps = shotsPerSecond * singleShotDamage;
        double accuracy = 0.15 * Math.Min(NonNegative(weapon.AccuracyTouch), 1.0)
            + 0.35 * Math.Min(NonNegative(weapon.AccuracyShort), 1.0)
            + 0.35 * Math.Min(NonNegative(weapon.AccuracyMedium), 1.0)
            + 0.15 * Math.Min(NonNegative(weapon.AccuracyLong), 1.0);
        double rangedArmorFactor = ArmorFactor(weapon.ArmorPenetration);

        // The scales set the midpoint of each saturating curve in game-stat units.
        double rateOfFire = Normalize(shotsPerSecond, 1.5) * (0.75 + 0.25 * Normalize(burstCount - 1, 3.0));
        double precisionDamage = 0.40 * Normalize(singleShotDamage, 20.0)
            + 0.20 * Normalize(cycleSeconds, 2.0)
            + 0.20 * accuracy
            + 0.20 * Normalize(NonNegative(weapon.Range), 25.0);

        return new WeaponProfile
        {
            WeaponId = weapon.WeaponId,
            Kind = weapon.Kind,
            CycleSeconds = ToFiniteFloat(cycleSeconds),
            ShotsPerSecond = (float)shotsPerSecond,
            SingleShotDamage = (float)singleShotDamage,
            RawDps = ToFiniteFloat(rangedDps),
            EffectiveAccuracy = (float)accuracy,
            ArmorPenetrationFactor = (float)rangedArmorFactor,
            ConditionFactor = (float)conditionFactor,
            RateOfFireAffinity = (float)rateOfFire,
            PrecisionDamageAffinity = (float)precisionDamage,
            BaseCombatScore = ToFiniteFloat(rangedDps * Math.Max(accuracy, MinimumScoringAccuracy)
                * rangedArmorFactor * conditionFactor * combatScoreMultiplier),
        };
    }

    private static double NonNegative(float value, float nonFiniteFallback = 0f) =>
        float.IsFinite(value) ? Math.Max(value, 0f) : nonFiniteFallback;

    private static double PositiveMultiplier(float value) => float.IsFinite(value) && value > 0f ? value : 1f;

    private static double ArmorFactor(float penetration) => 1.0 + 0.5 * Math.Min(NonNegative(penetration), 1.5);

    private static double Normalize(double value, double midpoint) => value / (value + midpoint);

    // Finite float inputs can still produce a result too large for a float.
    private static float ToFiniteFloat(double value) => (float)Math.Min(value, float.MaxValue);
}
