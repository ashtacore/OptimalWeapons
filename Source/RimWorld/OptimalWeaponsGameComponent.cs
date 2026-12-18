using System.Collections.Generic;
using OptimalWeapons.Domain;
using RimWorld;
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

    public override void LoadedGame()
    {
        base.LoadedGame();
        OptimalWeaponsMapComponent.OnSettingsChanged(
            OptimalWeaponsMod.Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults);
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
        SetRoleOverride(pawn.thingIDNumber, roleOverride);
        if (roleOverride is PawnRoleOverride.LockCurrent or PawnRoleOverride.Ignore)
            CancelWeaponJobs(pawn, config: null);
    }

    internal void CancelDisallowedJobs(Pawn pawn, AssignmentConfig config) => CancelWeaponJobs(pawn, config);

    // A null config means the pawn's override blocks all automatic weapon jobs.
    private void CancelWeaponJobs(Pawn pawn, AssignmentConfig? config)
    {
        if (pawn.jobs is not { } tracker)
            return;

        pendingEquips.TryGetValue(pawn.thingIDNumber, out var pending);
        if (tracker.jobQueue.Count > 0)
            tracker.jobQueue.RemoveAll(pawn, ShouldCancel);
        if (pawn.CurJob is { } current && ShouldCancel(current))
        {
            // End the walker first so its finish action can also end the waiter.
            int currentJobId = current.loadID;
            if (current.def == EquipJobDefOf.OptimalWeapons_WaitForWeaponSwap
                && current.targetA.Thing is Pawn walker && walker.CurJob is { playerForced: false }
                && WeaponSwapJob.IsPartnerJob(walker, EquipJobDefOf.OptimalWeapons_PairwiseSwap, pawn))
            {
                walker.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            }

            if (pawn.CurJob is { playerForced: false } remaining && remaining.loadID == currentJobId)
                tracker.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
        }

        if (pending != null)
            HasPendingEquip(pawn, Find.TickManager.TicksGame);

        bool ShouldCancel(Job job)
        {
            if (job.playerForced)
                return false;

            if (EquipGuard.IsSwapJob(job.def))
            {
                return config == null || job.targetB.Thing is not ThingWithComps { Destroyed: false } incoming
                    || !WeaponEquipExecutor.CanReceiveSwapWeapon(pawn, incoming, config);
            }

            bool modEquip = job.def == EquipJobDefOf.OptimalWeapons_BoundedEquip
                || job.def == EquipJobDefOf.OptimalWeapons_EquipFromInventory
                || (job.def == JobDefOf.Equip && job.loadID == pending?.JobId);
            return modEquip && (config == null || job.targetA.Thing is not ThingWithComps { Destroyed: false } weapon
                || !WeaponEquipExecutor.CanEquip(pawn, weapon, config));
        }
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
