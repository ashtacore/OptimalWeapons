using System;
using OptimalWeapons.Domain;
using RimWorld;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

public static class SnapshotMapper
{
    [DefOf]
    private static class SnapshotTraitDefOf
    {
        public static TraitDef ShootingAccuracy = null!;
        public static TraitDef SpeedOffset = null!;
        public static TraitDef Tough = null!;
        public static TraitDef Nimble = null!;

        static SnapshotTraitDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(SnapshotTraitDefOf));
    }

    public static PawnSnapshot MapPawn(Pawn pawn, OptimalWeaponsGameComponent? store)
    {
        int pawnId = pawn.thingIDNumber;
        var primary = pawn.equipment?.Primary;
        var shooting = pawn.skills?.GetSkill(SkillDefOf.Shooting);
        var melee = pawn.skills?.GetSkill(SkillDefOf.Melee);
        var traits = pawn.story?.traits;

        // EquipmentUtility.CanEquip requires a concrete item. Item-specific checks belong at execution.
        bool canEquip = pawn.equipment != null
            && (DevelopmentalStage.Child | DevelopmentalStage.Adult).Has(pawn.DevelopmentalStage);
        // RimWorld records the bond on the tracker even when the weapon is unequipped.
        bool hasBondedPersona = pawn.equipment?.bondedWeapon is ThingWithComps { Destroyed: false } bonded
            && WeaponFilter.GetPersonaStatus(bonded).BondedPawnId == pawnId;

        return new PawnSnapshot(
            pawnId,
            pawn.LabelShort,
            IsCapableOfViolence: !pawn.WorkTagIsDisabled(WorkTags.Violent),
            CanEquipWeapons: canEquip,
            PermanentSightCapacity: ComputePermanentSightCapacity(pawn),
            ShootingSkill: shooting?.Level ?? 0,
            ShootingPassion: MapPassion(shooting?.passion),
            MeleeSkill: melee?.Level ?? 0,
            MeleePassion: MapPassion(melee?.passion),
            // The matcher computes accuracy from skill, permanent sight, and traits.
            ShootingAccuracyStat: 1f,
            IsBrawler: traits?.HasTrait(TraitDefOf.Brawler) == true,
            IsTriggerHappy: traits?.HasTrait(SnapshotTraitDefOf.ShootingAccuracy, -1) == true,
            IsCarefulShooter: traits?.HasTrait(SnapshotTraitDefOf.ShootingAccuracy, 1) == true,
            IsTough: traits?.HasTrait(SnapshotTraitDefOf.Tough) == true,
            IsNimble: traits?.HasTrait(SnapshotTraitDefOf.Nimble) == true,
            IsJogger: traits?.HasTrait(SnapshotTraitDefOf.SpeedOffset, 2) == true,
            RoleOverride: store?.GetRoleOverride(pawnId) ?? PawnRoleOverride.Auto,
            EquippedWeaponId: primary?.thingIDNumber,
            EquippedWeaponKind: primary == null ? null : WeaponFilter.GetWeaponKind(primary),
            LastSwapTick: store?.GetLastSwapTick(pawnId) ?? int.MinValue,
            HasBondedPersonaWeapon: hasBondedPersona);
    }

    private static PassionLevel MapPassion(Passion? passion) => passion switch
    {
        Passion.Minor => PassionLevel.Minor,
        Passion.Major => PassionLevel.Major,
        _ => PassionLevel.None,
    };

    public static float ComputePermanentSightCapacity(Pawn pawn)
    {
        HediffSet? permanent = null;
        foreach (var hediff in pawn.health.hediffSet.hediffs)
        {
            if (hediff is Hediff_MissingPart or Hediff_AddedPart || hediff.IsPermanent()
                || (hediff.def.chronic && hediff.TryGetComp<HediffComp_Disappears>() == null))
            {
                (permanent ??= new HediffSet(pawn)).hediffs.Add(hediff);
            }
        }
        if (permanent == null)
            return 1f;

        // The sight worker uses part health and implant efficiency without the live consciousness gate.
        var sightDef = PawnCapacityDefOf.Sight;
        float sight = sightDef.Worker.CalculateCapacityLevel(permanent);
        if (sight <= 0f)
            return 0f;

        float factor = 1f;
        float cap = float.PositiveInfinity;
        foreach (var hediff in permanent.hediffs)
        {
            if (hediff.CapMods is not { } modifiers)
                continue;
            foreach (var modifier in modifiers)
            {
                if (modifier.capacity != sightDef)
                    continue;

                sight += modifier.offset;
                float postFactor = modifier.postFactor;
                if (hediff.CurStage?.capacityFactorEffectMultiplier is StatDef effectStat)
                    postFactor = StatWorker.ScaleFactor(postFactor, pawn.GetStatValue(effectStat));
                factor *= postFactor;
                cap = Math.Min(cap, modifier.EvaluateSetMax(pawn));
            }
        }

        sight = Math.Min(sight * factor, cap);
        return float.IsNaN(sight) ? 0f : Math.Clamp(sight, 0f, 1.5f);
    }

    public static WeaponSnapshot MapWeapon(ThingWithComps weapon)
    {
        var (location, ownerId) = WeaponFilter.GetWeaponLocation(weapon);
        var (bondedId, unbonded) = WeaponFilter.GetPersonaStatus(weapon);
        var snapshot = new WeaponSnapshot
        {
            WeaponId = weapon.thingIDNumber,
            DefName = weapon.def.defName,
            Label = weapon.LabelShort,
            Kind = WeaponFilter.GetWeaponKind(weapon),
            Location = location,
            OwnerPawnId = ownerId,
            BiocodedPawnId = WeaponFilter.GetBiocodedPawnId(weapon),
            BondedPawnId = bondedId,
            IsUnbondedPersona = unbonded,
            IsExplosiveOrUtility = WeaponFilter.IsExplosiveOrUtility(weapon),
            IsImprovised = WeaponFilter.IsImprovisedWeapon(weapon),
            HitPointsRatio = weapon.def.useHitPoints ? (float)weapon.HitPoints / weapon.MaxHitPoints : 1f,
        };

        var equippable = weapon.GetComp<CompEquippable>();
        if (snapshot.Kind == WeaponKind.Ranged)
        {
            var verb = GetRangedVerb(equippable);
            var properties = verb?.verbProps;
            var projectile = (verb is Verb_LaunchProjectile launcher ? launcher.Projectile
                : properties?.defaultProjectile)?.projectile;
            return snapshot with
            {
                BurstShotCount = properties?.burstShotCount ?? 0,
                TicksBetweenBurstShots = properties?.ticksBetweenBurstShots ?? 0,
                WarmupSeconds = properties?.warmupTime ?? 0f,
                CooldownSeconds = weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown),
                ProjectileDamage = projectile != null ? projectile.GetDamageAmount(weapon) : properties?.beamTotalDamage ?? 0f,
                ArmorPenetration = projectile?.GetArmorPenetration(weapon) ?? 0f,
                AccuracyTouch = weapon.GetStatValue(StatDefOf.AccuracyTouch),
                AccuracyShort = weapon.GetStatValue(StatDefOf.AccuracyShort),
                AccuracyMedium = weapon.GetStatValue(StatDefOf.AccuracyMedium),
                AccuracyLong = weapon.GetStatValue(StatDefOf.AccuracyLong),
                Range = properties?.rangeStat is StatDef rangeStat ? weapon.GetStatValue(rangeStat) : properties?.range ?? 0f,
            };
        }

        float totalWeight = 0f;
        float penetration = 0f;
        float cooldown = 0f;
        if (equippable != null)
        {
            foreach (var verb in equippable.AllVerbs)
            {
                if (!verb.IsMeleeAttack)
                    continue;

                // Use item stats and selection weights without applying its current wielder's stats.
                float weight = verb.verbProps.AdjustedMeleeSelectionWeight(verb, null);
                totalWeight += weight;
                penetration += weight * verb.verbProps.AdjustedArmorPenetration(verb, null);
                cooldown += weight * verb.verbProps.AdjustedCooldown(verb, null);
            }
        }
        return snapshot with
        {
            MeleeDps = weapon.GetStatValue(StatDefOf.MeleeWeapon_AverageDPS),
            MeleeArmorPenetration = totalWeight > 0f ? penetration / totalWeight : 0f,
            MeleeAttackCooldownSeconds = totalWeight > 0f ? cooldown / totalWeight : 0f,
        };
    }

    private static Verb? GetRangedVerb(CompEquippable? equippable)
    {
        if (equippable == null)
            return null;
        if (equippable.PrimaryVerb is { IsMeleeAttack: false } primary)
            return primary;

        // A modded weapon may expose ranged verbs without marking one primary.
        foreach (var verb in equippable.AllVerbs)
        {
            if (!verb.IsMeleeAttack)
                return verb;
        }
        return null;
    }
}
