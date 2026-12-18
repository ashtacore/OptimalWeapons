using System.Collections.Generic;
using OptimalWeapons.Domain;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class OptimalWeaponsGameComponent : GameComponent
{
    private Dictionary<int, PawnRoleOverride> roleOverrides = new();
    private Dictionary<int, int> lastSwapTicks = new();

    public OptimalWeaponsGameComponent(Game game)
    {
    }

    public static OptimalWeaponsGameComponent? Current =>
        Verse.Current.Game?.GetComponent<OptimalWeaponsGameComponent>();

    public PawnRoleOverride GetRoleOverride(int pawnId) =>
        roleOverrides.GetValueOrDefault(pawnId, PawnRoleOverride.Auto);

    public void SetRoleOverride(int pawnId, PawnRoleOverride roleOverride)
    {
        if (roleOverride == PawnRoleOverride.Auto)
            roleOverrides.Remove(pawnId);
        else
            roleOverrides[pawnId] = roleOverride;
    }

    public int GetLastSwapTick(int pawnId) => lastSwapTicks.GetValueOrDefault(pawnId, int.MinValue);

    public void RecordSwap(int pawnId, int tick) => lastSwapTicks[pawnId] = tick;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref roleOverrides, nameof(roleOverrides), LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref lastSwapTicks, nameof(lastSwapTicks), LookMode.Value, LookMode.Value);
        roleOverrides ??= new();
        lastSwapTicks ??= new();
    }
}
