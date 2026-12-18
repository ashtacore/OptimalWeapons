namespace OptimalWeapons.Domain;

public enum PassionLevel
{
    None = 0,
    Minor = 1,
    Major = 2,
}

public enum PawnRoleOverride
{
    Auto = 0,
    ForceRanged = 1,
    ForceMelee = 2,
    LockCurrent = 3,
    Ignore = 4,
}

public enum RoleAssignmentReason
{
    Excluded,
    Ignored,
    LockedCurrent,
    ForcedRanged,
    ForcedMelee,
    ZeroSight,
    Brawler,
    ShootingPassion,
    MajorMeleePassion,
    SingleColonistBestCombat,
    RatioRanged,
    RatioMinMelee,
    RatioMeleeFallback,
}
