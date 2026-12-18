namespace OptimalWeapons.Domain;

public enum WeaponAssignmentStatus
{
    Excluded,
    Ignored,
    Locked,
    NoEligibleWeapon,
    Unchanged,
    SuppressedByCooldown,
    SuppressedByHysteresis,
    EquipUnarmed,
    RoleChange,
    Upgrade,
}

public sealed record WeaponAssignment(
    int PawnId,
    WeaponKind? AssignedRole,
    int? TargetWeaponId,
    float TargetScore,
    int? CurrentWeaponId,
    float CurrentScore,
    WeaponAssignmentStatus Status)
{
    public RoleAssignmentReason RoleReason { get; init; }

    public bool NeedsChange => Status is WeaponAssignmentStatus.EquipUnarmed
        or WeaponAssignmentStatus.RoleChange or WeaponAssignmentStatus.Upgrade;
}
