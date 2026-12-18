using OptimalWeapons.Domain;
using RimWorld;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

public static class WeaponFilter
{
    public static bool IsCandidateWeapon(ThingWithComps thing) =>
        thing.def?.IsWeapon == true && !thing.Destroyed && thing.def.category == ThingCategory.Item;

    public static WeaponKind GetWeaponKind(ThingWithComps weapon) =>
        weapon.def.IsRangedWeapon ? WeaponKind.Ranged : WeaponKind.Melee;

    public static bool IsExplosiveOrUtility(ThingWithComps weapon)
    {
        if (weapon.GetComp<CompExplosive>() != null
            || IsUtilityProjectile(weapon.GetComp<CompChangeableProjectile>()?.Projectile?.projectile))
        {
            return true;
        }

        foreach (var verb in weapon.def.Verbs)
        {
            if ((verb.verbClass != null && typeof(Verb_ShootOneUse).IsAssignableFrom(verb.verbClass))
                || verb.onlyManualCast || verb.ForcedMissRadius > 0.1f || verb.ai_IsBuildingDestroyer
                || IsUtilityDamage(verb.beamDamageDef) || IsUtilityDamage(verb.meleeDamageDef)
                || IsUtilityProjectile(verb.defaultProjectile?.projectile))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsUtilityProjectile(ProjectileProperties? projectile)
    {
        if (projectile == null)
            return false;
        if (projectile.explosionRadius > 0.1f || IsUtilityDamage(projectile.damageDef))
            return true;
        if (projectile.extraDamages != null)
        {
            foreach (var damage in projectile.extraDamages)
            {
                if (IsUtilityDamage(damage.def))
                    return true;
            }
        }
        return false;
    }

    private static bool IsUtilityDamage(DamageDef? damage) =>
        damage != null && (damage == DamageDefOf.EMP || damage == DamageDefOf.Smoke || damage == DamageDefOf.Flame);

    public static bool IsImprovisedWeapon(ThingWithComps weapon)
    {
        var def = weapon.def;
        return def.IsStuff || def.IsIngestible || def.IsDrug
            || ThingCategoryDefOf.ResourcesRaw.ContainedInThisOrDescendant(def)
            || (!def.IsRangedWeapon && def.weaponClasses.NullOrEmpty() && def.weaponTags.NullOrEmpty());
    }

    public static int? GetBiocodedPawnId(ThingWithComps weapon)
    {
        var biocodable = weapon.GetComp<CompBiocodable>();
        return biocodable?.Biocoded == true ? biocodable.CodedPawn?.thingIDNumber ?? -1 : null;
    }

    public static (int? BondedPawnId, bool IsUnbondedPersona) GetPersonaStatus(ThingWithComps weapon)
    {
        var persona = weapon.GetComp<CompBladelinkWeapon>();
        return persona == null ? (null, false)
            : persona.CodedPawn is Pawn owner ? (owner.thingIDNumber, false)
            : (null, !persona.Biocoded && persona.Biocodable && persona.Props.biocodeOnEquip);
    }

    public static bool IsSpawnedAndAllowed(ThingWithComps weapon, Map map) =>
        weapon.Spawned && weapon.Map == map && !weapon.Position.Fogged(map) && !weapon.IsForbidden(Faction.OfPlayer);

    public static (WeaponLocationKind Location, int? OwnerPawnId) GetWeaponLocation(ThingWithComps weapon) =>
        weapon.ParentHolder switch
        {
            Pawn_EquipmentTracker equipment => (WeaponLocationKind.Equipped, equipment.pawn.thingIDNumber),
            Pawn_InventoryTracker inventory => (WeaponLocationKind.PawnInventory, inventory.pawn.thingIDNumber),
            _ when weapon.Spawned && weapon.IsInAnyStorage() => (WeaponLocationKind.ShelfOrStockpile, null),
            _ => (WeaponLocationKind.Ground, null),
        };
}
