namespace OptimalWeapons.Domain;

/// <summary>Weapon stats and residual modifiers used to calculate a combat profile.</summary>
/// <remarks>
/// When the scanner supplies RimWorld's evaluated final stats, such as <c>MeleeWeapon_AverageDPS</c>,
/// <c>Accuracy*</c>, or <c>RangedWeapon_Cooldown</c>, leave <see cref="QualityMultiplier"/> and
/// <see cref="MaterialMultiplier"/> at their neutral default of <c>1f</c> to avoid double-counting.
/// Supply a non-neutral multiplier only for an explicit residual or synthetic quality or stuff
/// adjustment that the base stat inputs do not already include.
/// </remarks>
public sealed record WeaponSnapshot
{
    public int WeaponId { get; init; }
    public string DefName { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public WeaponKind Kind { get; init; }
    public WeaponLocationKind Location { get; init; }
    public int? OwnerPawnId { get; init; }
    public int? BiocodedPawnId { get; init; }
    public int? BondedPawnId { get; init; }
    public bool IsUnbondedPersona { get; init; }
    public bool IsExplosiveOrUtility { get; init; }
    public bool IsImprovised { get; init; }

    public float HitPointsRatio { get; init; } = 1f;

    /// <summary>Residual quality multiplier for the base combat score. Defaults to <c>1f</c>.</summary>
    public float QualityMultiplier { get; init; } = 1f;

    /// <summary>Residual material (stuff) multiplier for the base combat score. Defaults to <c>1f</c>.</summary>
    public float MaterialMultiplier { get; init; } = 1f;

    public int BurstShotCount { get; init; }
    public int TicksBetweenBurstShots { get; init; }
    public float WarmupSeconds { get; init; }
    public float CooldownSeconds { get; init; }
    public float ProjectileDamage { get; init; }
    public float ArmorPenetration { get; init; }
    public float AccuracyTouch { get; init; }
    public float AccuracyShort { get; init; }
    public float AccuracyMedium { get; init; }
    public float AccuracyLong { get; init; }
    public float Range { get; init; }

    public float MeleeDps { get; init; }
    public float MeleeArmorPenetration { get; init; }
    public float MeleeAttackCooldownSeconds { get; init; }
}
