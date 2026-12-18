namespace OptimalWeapons.Domain;

public static class WeaponEligibility
{
    public static bool CanPawnUseWeapon(PawnSnapshot pawn, WeaponSnapshot weapon, AssignmentConfig config) =>
        pawn.IsCapableOfViolence && pawn.CanEquipWeapons
        && (weapon.BiocodedPawnId is null || weapon.BiocodedPawnId == pawn.PawnId)
        && (weapon.BondedPawnId is null || weapon.BondedPawnId == pawn.PawnId)
        && (!weapon.IsUnbondedPersona || config.AllowUnbondedPersona || pawn.EquippedWeaponId == weapon.WeaponId)
        && (!weapon.IsExplosiveOrUtility || !config.ExcludeExplosivesAndUtility)
        && (!weapon.IsImprovised || !config.ExcludeImprovisedWeapons);
}
