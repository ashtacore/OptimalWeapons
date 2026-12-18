using System;
using System.Collections.Generic;
using OptimalWeapons.Domain;
using RimWorld;
using UnityEngine;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

public sealed class MainTabWindow_OptimalWeapons : MainTabWindow
{
    private const float HeaderHeight = 34f;
    private const float RowHeight = 54f;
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

    public override Vector2 RequestedTabSize => new(Math.Min(1040f, UI.screenWidth), Math.Min(540f, UI.screenHeight * 0.7f));

    public override void PostOpen()
    {
        base.PostOpen();
        shownMap = null;
        scroll = default;
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (Find.CurrentMap is not { } map || map.GetComponent<OptimalWeaponsMapComponent>() is not { } component)
        {
            shownMap = null;
            Widgets.Label(inRect, "Open a colony map to review weapon assignments.");
            return;
        }

        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            var recalculate = new Rect(inRect.xMax - 130f, inRect.y, 130f, 30f);
            bool refresh = Widgets.ButtonText(recalculate, "Recalculate");
            if (shownMap != map)
            {
                shownMap = map;
                scroll = default;
                refresh = true;
            }
            if (refresh)
                component.Recalculate();

            var table = new Rect(inRect.x, inRect.y + 38f, inRect.width, inRect.height - 38f);
            DrawTable(table, map, component);
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
        }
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
        public Rect Name => Cell(0f, 0.19f);
        public Rect Skills => Cell(0.19f, 0.17f);
        public Rect Role => Cell(0.36f, 0.23f);
        public Rect Weapons => Cell(0.59f, 0.27f);
        public Rect Override => Cell(0.86f, 0.14f);

        private Rect Cell(float start, float fraction) => new(X + Width * start, Y + 3f, Width * fraction - 6f, Height - 3f);
    }
}
