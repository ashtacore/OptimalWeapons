using System.Collections.Generic;

namespace OptimalWeapons.Domain;

public sealed record PawnSnapshot(
    int PawnId,
    string Name,
    bool IsCapableOfViolence = true,
    bool CanEquipWeapons = true,
    float PermanentSightCapacity = 1f,
    int ShootingSkill = 0,
    PassionLevel ShootingPassion = PassionLevel.None,
    int MeleeSkill = 0,
    PassionLevel MeleePassion = PassionLevel.None,
    float ShootingAccuracyStat = 1f,
    bool IsBrawler = false,
    bool IsTriggerHappy = false,
    bool IsCarefulShooter = false,
    bool IsTough = false,
    bool IsNimble = false,
    bool IsJogger = false,
    PawnRoleOverride RoleOverride = PawnRoleOverride.Auto,
    int? EquippedWeaponId = null,
    WeaponKind? EquippedWeaponKind = null,
    int LastSwapTick = int.MinValue,
    bool HasBondedPersonaWeapon = false,
    IReadOnlySet<int>? UnreachableWeaponIds = null);
