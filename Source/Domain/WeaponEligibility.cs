namespace OptimalWeapons.Domain;

public static class WeaponEligibility
{
    public static bool CanPawnUseWeapon(PawnSnapshot pawn, WeaponSnapshot weapon, AssignmentConfig config) =>
        pawn.IsCapableOfViolence && pawn.CanEquipWeapons
        && !(pawn.UnreachableWeaponIds?.Contains(weapon.WeaponId) ?? false)
        && !(weapon.Kind == WeaponKind.Ranged && config.ZeroSightForcesMelee
            && pawn.PermanentSightCapacity <= 0.001f && pawn.RoleOverride != PawnRoleOverride.ForceRanged)
        && (weapon.BiocodedPawnId is null || weapon.BiocodedPawnId == pawn.PawnId)
        && (weapon.BondedPawnId is null || weapon.BondedPawnId == pawn.PawnId)
        && (!weapon.IsUnbondedPersona || pawn.EquippedWeaponId == weapon.WeaponId
            || (config.AllowUnbondedPersona && !pawn.HasBondedPersonaWeapon))
        && (!IsBlacklisted(weapon.DefName, config)
            || (pawn.EquippedWeaponId == weapon.WeaponId && pawn.RoleOverride == PawnRoleOverride.LockCurrent))
        && (IsWhitelisted(weapon.DefName, config)
            || ((!weapon.IsExplosiveOrUtility || !config.ExcludeExplosivesAndUtility)
                && (!weapon.IsImprovised || !config.ExcludeImprovisedWeapons)));

    public static bool IsBlacklisted(string defName, AssignmentConfig config) =>
        config.BlacklistedWeaponDefs?.Contains(defName) == true;

    public static bool IsWhitelisted(string defName, AssignmentConfig config) =>
        config.WhitelistedWeaponDefs?.Contains(defName) == true;
}
