using System;
using System.Collections.Generic;
using System.Reflection;
using OptimalWeapons.Domain;
using RimWorld;
using UnityEngine;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class Dialog_AssignedWeapons : Window
{
    private const float HeaderHeight = 34f;
    private const float RowHeight = 54f;
    private static readonly FieldInfo? ResizerField =
        typeof(Window).GetField("resizer", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly (PawnRoleOverride Value, string Label)[] OverrideOptions =
    [
        (PawnRoleOverride.Auto, "Auto"),
        (PawnRoleOverride.LockCurrent, "Lock Current"),
        (PawnRoleOverride.ForceRanged, "Force Ranged"),
        (PawnRoleOverride.ForceMelee, "Force Melee"),
        (PawnRoleOverride.Ignore, "Ignore"),
    ];

    private Map? shownMap;
    private Vector2 scroll;
    private bool minimumSizeSet;

    public Dialog_AssignedWeapons()
    {
        doCloseX = true;
        draggable = true;
        resizeable = true;
        preventCameraMotion = false;
        closeOnClickedOutside = false;
    }

    public override Vector2 InitialSize => new(Math.Min(1100f, UI.screenWidth - 40f), Math.Min(580f, UI.screenHeight * 0.72f));

    public static void OpenOrFocus()
    {
        if (Find.WindowStack.WindowOfType<Dialog_AssignedWeapons>() is { } existing)
        {
            existing.Close();
            return;
        }
        Find.WindowStack.Add(new Dialog_AssignedWeapons());
    }

    public override void PostOpen()
    {
        base.PostOpen();
        SetMinimumResizeSize();
        shownMap = null;
        scroll = default;
    }

    private void SetMinimumResizeSize()
    {
        if (ResizerField?.GetValue(this) is WindowResizer resizer)
        {
            resizer.minWindowSize = new Vector2(760f, 320f);
            minimumSizeSet = true;
        }
    }

    public override void DoWindowContents(Rect inRect)
    {
        // RimWorld 1.7 creates its private resizer on the first GUI pass.
        if (!minimumSizeSet)
            SetMinimumResizeSize();

        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(inRect.x, inRect.y, 260f, 32f), "Assigned Weapons");

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Find.CurrentMap is not { } map || map.GetComponent<OptimalWeaponsMapComponent>() is not { } component)
            {
                shownMap = null;
                Widgets.Label(new Rect(inRect.x, inRect.y + 42f, inRect.width, 30f), "Open a colony map to review weapon assignments.");
                return;
            }

            var recalculateRect = new Rect(inRect.xMax - 125f, inRect.y + 1f, 125f, 30f);
            var equipAllRect = new Rect(recalculateRect.x - 135f, inRect.y + 1f, 125f, 30f);

            bool refresh = Widgets.ButtonText(recalculateRect, "Recalculate");
            if (shownMap != map)
            {
                shownMap = map;
                scroll = default;
                refresh = true;
            }
            if (refresh)
                component.Recalculate();

            if (Widgets.ButtonText(equipAllRect, "Equip All"))
                HandleEquipAll(component);
            TooltipHandler.TipRegion(equipAllRect, "Immediately order all eligible colonists to grab their assigned weapons (skips drafted, tending, rescuing, and firefighting colonists).");

            var table = new Rect(inRect.x, inRect.y + 42f, inRect.width, inRect.height - 42f);
            DrawTable(table, map, component);
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
        }
    }

    private static void HandleEquipAll(OptimalWeaponsMapComponent component)
    {
        var result = component.PrioritizeEquipAll();
        string message = result.OrderedCount > 0
            ? result.SkippedCount > 0
                ? $"Ordered {result.OrderedCount} colonist(s) to equip assigned weapons ({result.SkippedCount} skipped or deferred)."
                : $"Ordered {result.OrderedCount} colonist(s) to equip assigned weapons."
            : result.SkippedCount > 0
                ? $"No colonists could be ordered right now ({result.SkippedCount} skipped or deferred)."
                : "All eligible colonists already have their assigned weapons.";
        Messages.Message(message, MessageTypeDefOf.NeutralEvent, historical: false);
    }

    private void DrawTable(Rect table, Map map, OptimalWeaponsMapComponent component)
    {
        var pawns = component.LatestPawns;
        if (pawns.Count == 0)
        {
            Widgets.Label(table, "No active colonists on this map.");
            return;
        }

        float width = table.width - 18f;
        DrawHeaders(new RowColumns(table.x, table.y, width, HeaderHeight));
        var viewport = new Rect(table.x, table.y + HeaderHeight, table.width, table.height - HeaderHeight);
        var view = new Rect(0, 0, width, pawns.Count * RowHeight);
        Widgets.BeginScrollView(viewport, ref scroll, view);
        try
        {
            int first = Math.Max(0, (int)(scroll.y / RowHeight));
            int end = Math.Min(pawns.Count, Mathf.CeilToInt((scroll.y + viewport.height) / RowHeight));
            for (int i = first; i < end; i++)
            {
                var snapshot = pawns[i];
                if (component.GetScannedPawn(snapshot.PawnId) is { Spawned: true, Dead: false } pawn && pawn.Map == map)
                    DrawPawnRow(new RowColumns(0, i * RowHeight, width, RowHeight), pawn, snapshot, component);
            }
        }
        finally
        {
            Widgets.EndScrollView();
        }
    }

    private static void DrawHeaders(RowColumns row)
    {
        Widgets.Label(row.Name, "Colonist");
        Widgets.Label(row.Skills, "Shooting / Melee");
        Widgets.Label(row.Role, "Role / Reason");
        Widgets.Label(row.Weapons, "Current → Target");
        Widgets.Label(row.Override, "Override");
        Widgets.Label(row.Action, "Action");
    }

    private static void DrawPawnRow(RowColumns row, Pawn pawn, PawnSnapshot snapshot, OptimalWeaponsMapComponent component)
    {
        Widgets.DrawHighlightIfMouseover(row.Bounds);
        var nameButton = row.Name;
        nameButton.height = 30f;
        if (Widgets.ButtonText(nameButton, snapshot.Name, drawBackground: false, overrideTextAnchor: TextAnchor.MiddleLeft))
            CameraJumper.TryJumpAndSelect(pawn);
        TooltipHandler.TipRegion(nameButton, snapshot.Name);

        Widgets.Label(row.Skills, $"{snapshot.ShootingSkill} / {snapshot.MeleeSkill}\nSight {snapshot.PermanentSightCapacity:P0}");
        TooltipHandler.TipRegion(row.Skills, $"Permanent sight {snapshot.PermanentSightCapacity:P0}");
        var assignment = component.GetAssignmentForPawn(snapshot.PawnId);
        string role = assignment?.AssignedRole?.ToString() ?? "—";
        string reason = assignment == null ? "Temporary colonist excluded" : GenText.SplitCamelCase(assignment.RoleReason.ToString());
        Widgets.Label(row.Role, $"{role}\n{reason}");
        TooltipHandler.TipRegion(row.Role, reason);

        string current = pawn.equipment?.Primary?.LabelCap.ToString() ?? "Unarmed";
        string target = assignment?.TargetWeaponId is int id
            ? component.TryGetWeapon(id, out var weapon) ? weapon.LabelCap.ToString() : "Unavailable"
            : "—";
        string status = GenText.SplitCamelCase((assignment?.Status ?? WeaponAssignmentStatus.Excluded).ToString());
        string summary = $"{current} → {target}\n{status}";
        Widgets.Label(row.Weapons, summary);
        TooltipHandler.TipRegion(row.Weapons, summary);

        var overrideButton = row.Override;
        overrideButton.height = 30f;
        var store = OptimalWeaponsGameComponent.Current;
        var value = store?.GetRoleOverride(snapshot.PawnId) ?? snapshot.RoleOverride;
        if (Widgets.ButtonText(overrideButton, GenText.SplitCamelCase(value.ToString()), active: store != null) && store != null)
            OpenOverridePicker(pawn, component);

        var equipButton = row.Action;
        equipButton.height = 30f;
        var urgentAssignment = component.GetUrgentAssignmentForPawn(snapshot.PawnId);
        bool hasUrgentChange = urgentAssignment is { NeedsChange: true, TargetWeaponId: not null };
        bool canShowEquip = hasUrgentChange && EquipGuard.CanUrgentlyEquipPawn(pawn);
        string urgentTarget = urgentAssignment?.TargetWeaponId is int urgentId
            && component.TryGetWeapon(urgentId, out var urgentWeapon) ? urgentWeapon.LabelCap.ToString() : "Unavailable";
        if (Widgets.ButtonText(equipButton, "Equip", active: canShowEquip) && canShowEquip)
        {
            if (component.PrioritizeEquipPawn(pawn))
                Messages.Message($"Ordered {pawn.LabelShortCap} to equip assigned weapon.", pawn, MessageTypeDefOf.NeutralEvent, historical: false);
            else
                Messages.Message($"Could not order {pawn.LabelShortCap} to equip right now (weapon unavailable or blocked).", pawn, MessageTypeDefOf.RejectInput, historical: false);
        }
        string equipTip = hasUrgentChange
            ? canShowEquip
                ? $"Immediately prioritize equipping {urgentTarget} for {snapshot.Name}."
                : $"Equipping {urgentTarget} is currently blocked for {snapshot.Name}."
            : "No actionable weapon change available for this colonist.";
        TooltipHandler.TipRegion(equipButton, equipTip);
    }

    private static void OpenOverridePicker(Pawn pawn, OptimalWeaponsMapComponent component)
    {
        var map = pawn.Map;
        var options = new List<FloatMenuOption>(OverrideOptions.Length);
        foreach (var (value, label) in OverrideOptions)
        {
            options.Add(new FloatMenuOption(label, () =>
            {
                if (!pawn.Spawned || pawn.Dead || pawn.Map != map || Find.CurrentMap != map)
                    return;

                OptimalWeaponsGameComponent.Current?.SetRoleOverride(pawn, value);
                component.MarkDirty();
                component.Recalculate();
            }));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private readonly record struct RowColumns(float X, float Y, float Width, float Height)
    {
        public Rect Bounds => new(X, Y, Width, Height);
        public Rect Name => Cell(0f, 0.17f);
        public Rect Skills => Cell(0.17f, 0.14f);
        public Rect Role => Cell(0.31f, 0.21f);
        public Rect Weapons => Cell(0.52f, 0.25f);
        public Rect Override => Cell(0.77f, 0.13f);
        public Rect Action => Cell(0.90f, 0.10f);

        private Rect Cell(float start, float fraction) => new(X + Width * start, Y + 3f, Width * fraction - 6f, Height - 3f);
    }
}
