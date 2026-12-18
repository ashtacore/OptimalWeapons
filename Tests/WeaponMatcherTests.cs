using System.Collections.Generic;
using OptimalWeapons.Domain;
using static OptimalWeapons.Tests.TestRunner;

namespace OptimalWeapons.Tests;

internal static class WeaponMatcherTests
{
    private static WeaponSnapshot BurstWeapon => new()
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

    private static WeaponSnapshot Sniper => new()
    {
        WeaponId = 2,
        Kind = WeaponKind.Ranged,
        WarmupSeconds = 3.5f,
        CooldownSeconds = 2f,
        ProjectileDamage = 45f,
        AccuracyTouch = 0.6f,
        AccuracyShort = 0.8f,
        AccuracyMedium = 0.9f,
        AccuracyLong = 0.9f,
        Range = 45f,
    };

    public static void PairsShootersBySkill() => AssertShooterPairing(Shooter(1, 3), Shooter(2, 18));

    public static void PermanentSightChangesPairing()
    {
        var impaired = Shooter(1, 18) with { PermanentSightCapacity = 0.5f };
        var healthy = Shooter(2, 17);
        Equal(true, WeaponMatcher.ComputeEffectiveShooterAccuracy(impaired)
            < WeaponMatcher.ComputeEffectiveShooterAccuracy(healthy), "Permanent sight loss outweighs the skill advantage");
        AssertShooterPairing(impaired, healthy);
    }

    public static void PermanentSightWeightChangesAccuracyAndPairing()
    {
        var healthy = Shooter(1, 20);
        var impaired = healthy with { PermanentSightCapacity = 0.75f };
        var noWeight = AssignmentConfig.Defaults with { PermanentSightWeight = 0f };
        var defaultWeight = AssignmentConfig.Defaults;
        var doubleWeight = defaultWeight with { PermanentSightWeight = 2f };

        Equal(WeaponMatcher.ComputeEffectiveShooterAccuracy(healthy, noWeight),
            WeaponMatcher.ComputeEffectiveShooterAccuracy(impaired, noWeight), "Zero weight ignores permanent sight loss");
        Equal(0.75f, WeaponMatcher.ComputeEffectiveShooterAccuracy(impaired, defaultWeight), "Default weight applies the sight penalty");
        Equal(0.5f, WeaponMatcher.ComputeEffectiveShooterAccuracy(impaired, doubleWeight), "Double weight doubles the sight penalty");

        var lowerSkill = Shooter(2, 17);
        var assignments = WeaponMatcher.MatchWeapons([impaired, lowerSkill], [BurstWeapon, Sniper], noWeight, 0);
        AssertAssignment(assignments[0], Sniper.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(assignments[1], BurstWeapon.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
    }

    public static void ShooterTraitsChangePairing()
    {
        var triggerHappy = Shooter(1, 10) with { IsTriggerHappy = true };
        var careful = Shooter(2, 10) with { IsCarefulShooter = true };
        AssertShooterPairing(triggerHappy, careful);
        AssertShooterPairing(triggerHappy with { PawnId = 2 }, careful with { PawnId = 1 });
    }

    public static void BestMeleeWeaponGoesToStrongerFighter()
    {
        var weak = Fighter(1, 3);
        var strong = Fighter(2, 16) with { IsTough = true, IsNimble = true };
        var result = WeaponMatcher.MatchWeapons([weak, strong], [Blade(2, 20), Blade(1, 8)], AssignmentConfig.Defaults, 0);
        AssertAssignment(result[0], 1, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(result[1], 2, WeaponAssignmentStatus.EquipUnarmed);
    }

    public static void HysteresisSuppressesOnlyMarginalUpgrades()
    {
        var pawn = Fighter(1, 10) with { EquippedWeaponId = 1, EquippedWeaponKind = WeaponKind.Melee };
        var current = Blade(1, 10) with { Location = WeaponLocationKind.Equipped };
        var marginal = WeaponMatcher.MatchWeapons([pawn], [current, Blade(2, 10.5f)], AssignmentConfig.Defaults, 0)[0];
        var upgrade = WeaponMatcher.MatchWeapons([pawn], [current, Blade(2, 12)], AssignmentConfig.Defaults, 0)[0];

        AssertAssignment(marginal, 1, WeaponAssignmentStatus.SuppressedByHysteresis);
        Equal(false, marginal.NeedsChange, "A marginal upgrade schedules no change");
        AssertAssignment(upgrade, 2, WeaponAssignmentStatus.Upgrade);
        Equal(true, upgrade.NeedsChange, "A qualifying upgrade schedules a change");
    }

    public static void HysteresisDoesNotBlockArmingOrRoleCorrection()
    {
        var config = AssignmentConfig.Defaults with { MinScoreImprovementRatio = 10f };
        var unarmed = Fighter(1, 10);
        var armed = Fighter(2, 10) with
        {
            EquippedWeaponId = Sniper.WeaponId,
            EquippedWeaponKind = WeaponKind.Ranged,
            LastSwapTick = 0,
        };
        var result = WeaponMatcher.MatchWeapons([unarmed, armed],
            [Blade(3, 0.25f), Blade(4, 0.25f) with { BiocodedPawnId = armed.PawnId }, Sniper], config, 1);
        AssertAssignment(result[0], 3, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(result[1], 4, WeaponAssignmentStatus.RoleChange);
    }

    public static void CooldownReservesWeaponUntilExpiry()
    {
        var pawn = Fighter(1, 10) with
        {
            EquippedWeaponId = 1,
            EquippedWeaponKind = WeaponKind.Melee,
            LastSwapTick = 100,
        };
        var other = Fighter(2, 20);
        var current = Blade(1, 10) with { Location = WeaponLocationKind.Equipped };
        var config = AssignmentConfig.Defaults with { SwapCooldownTicks = 50 };

        var protectedResult = WeaponMatcher.MatchWeapons([pawn, other], [current, Blade(2, 20)], config, 149);
        AssertAssignment(protectedResult[0], 1, WeaponAssignmentStatus.SuppressedByCooldown);
        AssertAssignment(protectedResult[1], 2, WeaponAssignmentStatus.EquipUnarmed);

        var expiredResult = WeaponMatcher.MatchWeapons([pawn], [current, Blade(2, 20)], config, 150);
        AssertAssignment(expiredResult[0], 2, WeaponAssignmentStatus.Upgrade);
        var noImprovement = WeaponMatcher.MatchWeapons([pawn, other], [current], config, 149);
        AssertAssignment(noImprovement[0], 1, WeaponAssignmentStatus.Unchanged);
        AssertAssignment(noImprovement[1], null, WeaponAssignmentStatus.NoEligibleWeapon);
    }

    public static void AppliesWeaponUseRestrictions()
    {
        var owner = Fighter(1, 3);
        var other = Fighter(2, 20);
        var defaults = AssignmentConfig.Defaults;
        foreach (var restricted in new[] { Blade(1, 20) with { BiocodedPawnId = 1 }, Blade(1, 20) with { BondedPawnId = 1 } })
        {
            var result = WeaponMatcher.MatchWeapons([other, owner], [restricted], defaults, 0);
            AssertAssignment(result[0], null, WeaponAssignmentStatus.NoEligibleWeapon);
            AssertAssignment(result[1], 1, WeaponAssignmentStatus.EquipUnarmed);
        }

        var persona = Blade(1, 20) with { IsUnbondedPersona = true };
        foreach (var blocked in new[] { persona, Blade(1, 20) with { IsExplosiveOrUtility = true }, Blade(1, 20) with { IsImprovised = true } })
        {
            var result = WeaponMatcher.MatchWeapons([owner], [blocked], defaults, 0);
            AssertAssignment(result[0], null, WeaponAssignmentStatus.NoEligibleWeapon);
        }

        var optedIn = WeaponMatcher.MatchWeapons([owner], [persona], defaults with { AllowUnbondedPersona = true }, 0);
        AssertAssignment(optedIn[0], 1, WeaponAssignmentStatus.EquipUnarmed);
        var alreadyEquipped = owner with { EquippedWeaponId = 1, EquippedWeaponKind = WeaponKind.Melee };
        var retained = WeaponMatcher.MatchWeapons([alreadyEquipped], [persona], defaults, 0);
        AssertAssignment(retained[0], 1, WeaponAssignmentStatus.Unchanged);
    }

    public static void BlacklistBlocksAssignmentButPreservesLockedEquipment()
    {
        var pawn = Fighter(1, 12);
        var blocked = Blade(1, 40) with { DefName = "CustomBlade" };
        var fallback = Blade(2, 10);
        var config = AssignmentConfig.Defaults with
        {
            BlacklistedWeaponDefs = new HashSet<string> { blocked.DefName },
            WhitelistedWeaponDefs = new HashSet<string> { blocked.DefName },
        };

        AssertAssignment(WeaponMatcher.MatchWeapons([pawn], [blocked, fallback], AssignmentConfig.Defaults, 0)[0],
            blocked.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(WeaponMatcher.MatchWeapons([pawn], [blocked, fallback], config, 0)[0],
            fallback.WeaponId, WeaponAssignmentStatus.EquipUnarmed);

        var locked = pawn with
        {
            RoleOverride = PawnRoleOverride.LockCurrent,
            EquippedWeaponId = blocked.WeaponId,
            EquippedWeaponKind = blocked.Kind,
        };
        var held = blocked with { Location = WeaponLocationKind.Equipped, OwnerPawnId = pawn.PawnId };
        Equal(true, WeaponEligibility.CanPawnUseWeapon(locked, held, config),
            "The blacklist permits the weapon already held by its locked pawn");
        AssertAssignment(WeaponMatcher.MatchWeapons([locked], [held, fallback], config, 0)[0],
            held.WeaponId, WeaponAssignmentStatus.Locked);
    }

    public static void WhitelistBypassesCategoryFiltersButPreservesSafety()
    {
        var sighted = Shooter(1, 12) with { RoleOverride = PawnRoleOverride.Auto };
        var launcher = Sniper with { DefName = "CustomLauncher", IsExplosiveOrUtility = true };
        var improvised = Blade(3, 20) with { DefName = "CustomImprovised", IsImprovised = true };
        var defaults = AssignmentConfig.Defaults;
        var config = defaults with
        {
            WhitelistedWeaponDefs = new HashSet<string> { launcher.DefName, improvised.DefName },
        };

        foreach (var weapon in new[] { launcher, improvised })
        {
            AssertAssignment(WeaponMatcher.MatchWeapons([sighted], [weapon], defaults, 0)[0],
                null, WeaponAssignmentStatus.NoEligibleWeapon);
            AssertAssignment(WeaponMatcher.MatchWeapons([sighted], [weapon], config, 0)[0],
                weapon.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        }

        var blind = sighted with { PermanentSightCapacity = 0f };
        AssertAssignment(WeaponMatcher.MatchWeapons([blind], [launcher], config, 0)[0],
            null, WeaponAssignmentStatus.NoEligibleWeapon);

        foreach (var weapon in new[]
        {
            improvised with { BiocodedPawnId = 2 },
            improvised with { BondedPawnId = 2 },
            improvised with { IsUnbondedPersona = true },
        })
        {
            AssertAssignment(WeaponMatcher.MatchWeapons([sighted], [weapon], config, 0)[0],
                null, WeaponAssignmentStatus.NoEligibleWeapon);
        }

        var optedIn = config with { AllowUnbondedPersona = true };
        var persona = improvised with { IsUnbondedPersona = true };
        AssertAssignment(WeaponMatcher.MatchWeapons([sighted], [persona], optedIn, 0)[0],
            persona.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(WeaponMatcher.MatchWeapons([sighted with { HasBondedPersonaWeapon = true }],
            [persona], optedIn, 0)[0], null, WeaponAssignmentStatus.NoEligibleWeapon);
    }

    public static void AssignsWeaponToPawnWhoCanReachIt()
    {
        var weapon = Blade(1, 20);
        var stronger = Fighter(1, 20) with { UnreachableWeaponIds = new HashSet<int> { weapon.WeaponId } };
        var weaker = Fighter(2, 5);

        var result = WeaponMatcher.MatchWeapons([stronger, weaker], [weapon], AssignmentConfig.Defaults, 0);

        AssertAssignment(result[0], null, WeaponAssignmentStatus.NoEligibleWeapon);
        AssertAssignment(result[1], weapon.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
    }

    public static void ExistingPersonaBondBlocksSecondUnbondedPersona()
    {
        var bonded = Fighter(1, 12) with { HasBondedPersonaWeapon = true };
        var persona = Blade(1, 40) with { IsUnbondedPersona = true };
        var ordinary = Blade(2, 10);
        var config = AssignmentConfig.Defaults with { AllowUnbondedPersona = true };

        var optedIn = WeaponMatcher.MatchWeapons([bonded with { HasBondedPersonaWeapon = false }],
            [ordinary, persona], config, 0);
        AssertAssignment(optedIn[0], persona.WeaponId, WeaponAssignmentStatus.EquipUnarmed);

        var blocked = WeaponMatcher.MatchWeapons([bonded], [ordinary, persona], config, 0);
        AssertAssignment(blocked[0], ordinary.WeaponId, WeaponAssignmentStatus.EquipUnarmed);

        var alreadyEquipped = bonded with { EquippedWeaponId = persona.WeaponId, EquippedWeaponKind = WeaponKind.Melee };
        var retained = WeaponMatcher.MatchWeapons([alreadyEquipped],
            [ordinary, persona with { Location = WeaponLocationKind.Equipped, OwnerPawnId = bonded.PawnId }], config, 0);
        AssertAssignment(retained[0], persona.WeaponId, WeaponAssignmentStatus.Unchanged);
    }

    public static void ZeroSightBlocksRangedFallbackUnlessForced()
    {
        var blind = Shooter(1, 20) with { PermanentSightCapacity = 0f, RoleOverride = PawnRoleOverride.Auto };
        var config = AssignmentConfig.Defaults;

        var noEligibleWeapon = WeaponMatcher.MatchWeapons([blind], [Sniper], config, 0)[0];
        AssertAssignment(noEligibleWeapon, null, WeaponAssignmentStatus.NoEligibleWeapon);

        var armed = blind with { EquippedWeaponId = 3, EquippedWeaponKind = WeaponKind.Melee };
        var retained = WeaponMatcher.MatchWeapons([armed], [Blade(3, 1), Sniper], config, 0)[0];
        AssertAssignment(retained, 3, WeaponAssignmentStatus.Unchanged);

        var forced = blind with { RoleOverride = PawnRoleOverride.ForceRanged };
        var ranged = WeaponMatcher.MatchWeapons([forced], [Sniper], config, 0)[0];
        AssertAssignment(ranged, Sniper.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
    }

    public static void FallbackUpgradesRespectCooldownAndHysteresis()
    {
        var shooter = Shooter(1, 10) with
        {
            EquippedWeaponId = 3,
            EquippedWeaponKind = WeaponKind.Melee,
            LastSwapTick = 100,
        };
        var current = Blade(3, 100) with { Location = WeaponLocationKind.Equipped };
        var marginal = Blade(4, 105);
        var upgrade = Blade(5, 120);
        var config = AssignmentConfig.Defaults with { SwapCooldownTicks = 50, MinScoreImprovementRatio = 0.10f };

        var coolingDown = WeaponMatcher.MatchWeapons([shooter], [current, upgrade], config, 149)[0];
        AssertAssignment(coolingDown, current.WeaponId, WeaponAssignmentStatus.SuppressedByCooldown);

        var belowThreshold = WeaponMatcher.MatchWeapons([shooter], [current, marginal], config, 150)[0];
        AssertAssignment(belowThreshold, current.WeaponId, WeaponAssignmentStatus.SuppressedByHysteresis);

        var aboveThreshold = WeaponMatcher.MatchWeapons([shooter], [current, upgrade], config, 150)[0];
        AssertAssignment(aboveThreshold, upgrade.WeaponId, WeaponAssignmentStatus.Upgrade);

        var roleMatch = WeaponMatcher.MatchWeapons([shooter], [current, upgrade, Sniper], config, 149)[0];
        AssertAssignment(roleMatch, Sniper.WeaponId, WeaponAssignmentStatus.RoleChange);
    }

    public static void ProtectsLockedPawnsEquipment()
    {
        var locked = Fighter(1, 2) with
        {
            RoleOverride = PawnRoleOverride.LockCurrent,
            EquippedWeaponId = 1,
            EquippedWeaponKind = WeaponKind.Melee,
        };
        var eligible = Fighter(2, 20);
        var result = WeaponMatcher.MatchWeapons([eligible, locked],
            [Blade(1, 30) with { Location = WeaponLocationKind.Equipped }, Blade(2, 5)], AssignmentConfig.Defaults, 0);
        AssertAssignment(result[0], 2, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(result[1], 1, WeaponAssignmentStatus.Locked);
    }

    public static void UsesFallbacksOnlyWhenRoleWeaponsAreScarce()
    {
        var shooter = Shooter(1, 20);
        var blade = Blade(3, 1000);
        var result = WeaponMatcher.MatchWeapons([shooter], [Sniper, blade], AssignmentConfig.Defaults, 0);
        AssertAssignment(result[0], Sniper.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        var fallback = WeaponMatcher.MatchWeapons([shooter], [blade], AssignmentConfig.Defaults, 0);
        AssertAssignment(fallback[0], blade.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        Equal<WeaponKind?>(WeaponKind.Ranged, fallback[0].AssignedRole, "Fallback retains the assigned role");
    }

    public static void BreaksEqualScoreTiesByLocationAndId()
    {
        var pawn = Fighter(1, 10);
        var equipped = Blade(1, 10) with { Location = WeaponLocationKind.Equipped };
        var inventory = Blade(2, 10) with { Location = WeaponLocationKind.PawnInventory };
        var ground = Blade(3, 10) with { Location = WeaponLocationKind.Ground };
        var shelf = Blade(4, 10);
        var largerId = Blade(5, 10);
        var result = WeaponMatcher.MatchWeapons([pawn], [equipped, largerId, shelf, ground, inventory], AssignmentConfig.Defaults, 0);
        AssertAssignment(result[0], 4, WeaponAssignmentStatus.EquipUnarmed);
        var armed = pawn with { EquippedWeaponId = 1, EquippedWeaponKind = WeaponKind.Melee };
        var retained = WeaponMatcher.MatchWeapons([armed], [shelf, equipped], AssignmentConfig.Defaults, 0);
        AssertAssignment(retained[0], 1, WeaponAssignmentStatus.Unchanged);
    }

    public static void FindsBothRoleMatchesWhenOnePawnHasFewerOptions()
    {
        var flexible = Fighter(1, 20);
        var constrained = Fighter(2, 10);
        var shared = Blade(1, 30);
        var coded = Blade(2, 2) with { BiocodedPawnId = flexible.PawnId };
        var result = WeaponMatcher.MatchWeapons([flexible, constrained], [shared, coded], AssignmentConfig.Defaults, 0);
        AssertAssignment(result[0], 2, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(result[1], 1, WeaponAssignmentStatus.EquipUnarmed);
    }

    private static void AssertShooterPairing(PawnSnapshot burstShooter, PawnSnapshot precisionShooter)
    {
        var assignments = WeaponMatcher.MatchWeapons([precisionShooter, burstShooter], [BurstWeapon, Sniper], AssignmentConfig.Defaults, 0);
        Equal(precisionShooter.PawnId, assignments[0].PawnId, "Results preserve input pawn order");
        AssertAssignment(assignments[0], Sniper.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
        AssertAssignment(assignments[1], BurstWeapon.WeaponId, WeaponAssignmentStatus.EquipUnarmed);
    }

    private static PawnSnapshot Shooter(int id, int skill) =>
        new(id, $"Shooter {id}", ShootingSkill: skill, RoleOverride: PawnRoleOverride.ForceRanged);

    private static PawnSnapshot Fighter(int id, int skill) =>
        new(id, $"Fighter {id}", MeleeSkill: skill, RoleOverride: PawnRoleOverride.ForceMelee);

    private static WeaponSnapshot Blade(int id, float dps) =>
        new() { WeaponId = id, Kind = WeaponKind.Melee, MeleeDps = dps, Location = WeaponLocationKind.ShelfOrStockpile };

    private static void AssertAssignment(WeaponAssignment assignment, int? weaponId, WeaponAssignmentStatus status)
    {
        Equal(weaponId, assignment.TargetWeaponId, $"Pawn {assignment.PawnId} target weapon");
        Equal(status, assignment.Status, $"Pawn {assignment.PawnId} status");
    }
}
