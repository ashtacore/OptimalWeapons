using System.Collections.Generic;
using OptimalWeapons.Domain;
using Verse;
using Verse.AI;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class OptimalWeaponsGameComponent : GameComponent
{
    private const int PendingEquipLifetimeTicks = 60000;

    private Dictionary<int, PawnRoleOverride> roleOverrides = new();
    private Dictionary<int, int> lastSwapTicks = new();
    private Dictionary<int, PendingEquip> pendingEquips = new();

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

    internal void SetRoleOverride(Pawn pawn, PawnRoleOverride roleOverride)
    {
        int pawnId = pawn.thingIDNumber;
        SetRoleOverride(pawnId, roleOverride);
        if (roleOverride is not (PawnRoleOverride.LockCurrent or PawnRoleOverride.Ignore)
            || pawn.jobs is not { } tracker || !pendingEquips.TryGetValue(pawnId, out var pending))
        {
            return;
        }

        // Vanilla Equip jobs already on the way can finish without checking the new override.
        // Cancel only the job dispatched by this mod and leave player orders in the queue.
        tracker.jobQueue.RemoveAll(pawn, job => job.loadID == pending.JobId && !job.playerForced);
        if (pawn.CurJob is { playerForced: false } current && current.loadID == pending.JobId)
            tracker.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
        pendingEquips.Remove(pawnId);
    }

    public int GetLastSwapTick(int pawnId) => lastSwapTicks.GetValueOrDefault(pawnId, int.MinValue);

    public void RecordSwap(int pawnId, int tick) => lastSwapTicks[pawnId] = tick;

    internal void TrackEquip(Pawn pawn, ThingWithComps weapon, int jobId) =>
        pendingEquips[pawn.thingIDNumber] = new PendingEquip
        {
            WeaponId = weapon.thingIDNumber,
            WeaponDefName = weapon.def.defName,
            JobId = jobId,
            DispatchTick = Find.TickManager.TicksGame,
        };

    internal bool HasPendingEquip(Pawn pawn, int tick)
    {
        int pawnId = pawn.thingIDNumber;
        if (!pendingEquips.TryGetValue(pawnId, out var pending))
            return false;

        if (!pending.IsExpired(tick))
        {
            if (pawn.CurJob?.loadID == pending.JobId)
                return true;

            var queue = pawn.jobs?.jobQueue;
            if (queue != null)
            {
                for (int i = 0; i < queue.Count; i++)
                {
                    if (queue[i].job.loadID == pending.JobId)
                        return true;
                }
            }
        }

        pendingEquips.Remove(pawnId);
        return false;
    }

    internal void NotifyWeaponEquipped(Pawn pawn, ThingWithComps equipment)
    {
        int pawnId = pawn.thingIDNumber;
        int tick = Find.TickManager.TicksGame;
        // The active job identifies a mod pickup even when SplitOff changes the equipped thing ID.
        if (!pendingEquips.TryGetValue(pawnId, out var pending) || pending.IsExpired(tick)
            || pawn.equipment?.Primary != equipment || pawn.CurJob?.loadID != pending.JobId
            || (equipment.thingIDNumber != pending.WeaponId && equipment.def.defName != pending.WeaponDefName))
        {
            return;
        }

        pendingEquips.Remove(pawnId);
        RecordSwap(pawnId, tick);
    }

    public override void GameComponentTick()
    {
        int tick = Find.TickManager.TicksGame;
        if (tick % OptimalWeaponsMapComponent.EvalIntervalTicks != 0)
            return;

        // Expire abandoned entries even if the pawn has left the map.
        foreach (var (pawnId, pending) in pendingEquips)
        {
            if (pending.IsExpired(tick))
                pendingEquips.Remove(pawnId);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref roleOverrides, nameof(roleOverrides), LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref lastSwapTicks, nameof(lastSwapTicks), LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref pendingEquips, nameof(pendingEquips), LookMode.Value, LookMode.Deep);
        roleOverrides ??= new();
        lastSwapTicks ??= new();
        pendingEquips ??= new();
    }

    private sealed class PendingEquip : IExposable
    {
        public int WeaponId;
        public string WeaponDefName = string.Empty;
        public int JobId;
        public int DispatchTick;

        public bool IsExpired(int tick) => (long)tick - DispatchTick >= PendingEquipLifetimeTicks;

        public void ExposeData()
        {
            Scribe_Values.Look(ref WeaponId, nameof(WeaponId));
            Scribe_Values.Look(ref WeaponDefName, nameof(WeaponDefName), string.Empty);
            WeaponDefName ??= string.Empty;
            Scribe_Values.Look(ref JobId, nameof(JobId));
            Scribe_Values.Look(ref DispatchTick, nameof(DispatchTick));
        }
    }
}
