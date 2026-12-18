namespace OptimalWeapons.Domain;

public sealed record WeaponProfile
{
    public int WeaponId { get; init; }
    public WeaponKind Kind { get; init; }
    public float CycleSeconds { get; init; }
    public float ShotsPerSecond { get; init; }
    public float SingleShotDamage { get; init; }
    public float RawDps { get; init; }
    public float EffectiveAccuracy { get; init; }
    public float ArmorPenetrationFactor { get; init; }
    public float ConditionFactor { get; init; }
    public float RateOfFireAffinity { get; init; }
    public float PrecisionDamageAffinity { get; init; }
    public float BaseCombatScore { get; init; }
}
