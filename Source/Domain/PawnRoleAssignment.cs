namespace OptimalWeapons.Domain;

public sealed record PawnRoleAssignment(
    int PawnId,
    WeaponKind? AssignedRole,
    RoleAssignmentReason Reason,
    bool IsEligibleForAssignment);
