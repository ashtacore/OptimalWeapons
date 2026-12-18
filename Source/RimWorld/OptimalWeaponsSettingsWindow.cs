using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

internal sealed class OptimalWeaponsSettingsWindow
{
    private readonly Listing_Standard listing = new(GameFont.Small);
    private Vector2 scroll;
    private float contentHeight;

    public void DoWindowContents(Rect inRect, OptimalWeaponsSettings settings)
    {
        var font = Text.Font;
        var anchor = Text.Anchor;
        var view = new Rect(0, 0, inRect.width - 18f, Math.Max(inRect.height, contentHeight));
        Widgets.BeginScrollView(inRect, ref scroll, view);
        try
        {
            Text.Anchor = TextAnchor.UpperLeft;
            listing.maxOneColumn = true;
            listing.Begin(view);
            try
            {
                DrawSettings(settings);
                contentHeight = Math.Max(inRect.height, listing.CurHeight + 24f);
            }
            finally
            {
                listing.End();
            }
        }
        finally
        {
            Widgets.EndScrollView();
            Text.Font = font;
            Text.Anchor = anchor;
        }
    }

    private void DrawSettings(OptimalWeaponsSettings settings)
    {
        Heading("Role Assignment Hierarchy");
        listing.CheckboxLabeled("Permanent zero sight forces melee", ref settings.ZeroSightForcesMelee);
        listing.CheckboxLabeled("Brawler forces melee", ref settings.BrawlerForcesMelee);
        listing.CheckboxLabeled("Shooting passion forces ranged", ref settings.ShootingPassionForcesRanged);
        listing.CheckboxLabeled("Major Melee passion forces melee", ref settings.MajorMeleePassionForcesMelee);
        listing.CheckboxLabeled("Major Melee passion takes priority over Shooting passion", ref settings.MajorMeleeBeatsShootingPassion);
        listing.CheckboxLabeled("Single colonist uses best combat role", ref settings.SingleColonistUsesBestCombat);

        Heading("Colony Ratios & Minimums");
        settings.TargetRangedRatio = Slider($"Target ranged ratio ({settings.TargetRangedRatio:P0})", settings.TargetRangedRatio, 1f, 0.01f);
        settings.MinMeleeCount = (int)Slider($"Minimum melee, 4+ colonists ({settings.MinMeleeCount})", settings.MinMeleeCount, 10f, 1f);
        settings.SmallColonyMinMeleeCount = (int)Slider($"Minimum melee, 2–3 colonists ({settings.SmallColonyMinMeleeCount})", settings.SmallColonyMinMeleeCount, 3f, 1f);

        Heading("Stability & Hysteresis");
        settings.MinScoreImprovementRatio = Slider($"Minimum score improvement ({settings.MinScoreImprovementRatio:P0})", settings.MinScoreImprovementRatio, 1f, 0.01f);
        float hours = settings.SwapCooldownTicks / (float)RimWorld.GenDate.TicksPerHour;
        float selectedHours = Slider($"Swap cooldown ({hours:0.##} in-game hours)", hours, 48f, 1f);
        if (selectedHours != hours)
            settings.SwapCooldownTicks = Mathf.RoundToInt(selectedHours * RimWorld.GenDate.TicksPerHour);

        Heading("Shooter Accuracy");
        settings.PermanentSightWeight = Slider($"Permanent sight weighting ({settings.PermanentSightWeight:P0})",
            settings.PermanentSightWeight, 2f, 0.01f);

        Heading("Weapon Safety & Colonist Scope");
        listing.CheckboxLabeled("Exclude explosives and utility weapons", ref settings.ExcludeExplosivesAndUtility);
        listing.CheckboxLabeled("Exclude improvised weapons", ref settings.ExcludeImprovisedWeapons);
        listing.CheckboxLabeled("Allow unbonded Persona weapons", ref settings.AllowUnbondedPersona);
        listing.Label("Warning: equipping an unbonded Persona weapon can permanently bond it to the colonist.");
        listing.CheckboxLabeled("Include slaves", ref settings.IncludeSlaves);
        listing.CheckboxLabeled("Include temporary colonists", ref settings.IncludeTemporaryColonists);
        listing.Gap();
        DrawWeaponList("Blacklist", settings.BlacklistedWeaponDefs);
        DrawWeaponList("Whitelist", settings.WhitelistedWeaponDefs);
        listing.Label("Whitelist entries bypass the explosive, utility and improvised filters. The blacklist takes priority.");

        Heading("Low-Disruption Scheduling");
        listing.CheckboxLabeled("Cleaning", ref settings.TriggerOnCleaning);
        listing.CheckboxLabeled("Hauling", ref settings.TriggerOnHauling);
        listing.CheckboxLabeled("Going to bed", ref settings.TriggerOnGoingToBed);
        listing.CheckboxLabeled("Socializing or joy", ref settings.TriggerOnSocializingOrJoy);
        listing.CheckboxLabeled("Idle or wandering", ref settings.TriggerOnIdleOrWandering);
        listing.CheckboxLabeled("Allow bounded pickup detours", ref settings.EnableBoundedDetour);
        settings.MaxDetourCells = (int)Slider($"Maximum detour distance ({settings.MaxDetourCells} cells)", settings.MaxDetourCells, 40f, 1f);

        Heading("Diagnostics & Reset");
        listing.CheckboxLabeled("Debug logging", ref settings.DebugLogging);
        if (listing.ButtonText("Reset to Defaults"))
            settings.ResetToDefaults();
    }

    private void Heading(string label)
    {
        if (listing.CurHeight > 0f)
            listing.GapLine();
        Text.Font = GameFont.Medium;
        listing.Label(label);
        Text.Font = GameFont.Small;
        listing.Gap(4f);
    }

    private float Slider(string label, float value, float max, float step)
    {
        listing.Label(label);
        float selected = Widgets.HorizontalSlider(listing.GetRect(24f), value, 0f, max);
        return selected == value ? value : Math.Clamp(Mathf.RoundToInt(selected / step) * step, 0f, max);
    }

    private void DrawWeaponList(string name, List<string> entries)
    {
        if (listing.ButtonText($"Add to {name}"))
            Find.WindowStack.Add(new Dialog_WeaponDefPicker($"Add weapon to {name.ToLowerInvariant()}", entries));

        int removeIndex = -1;
        for (int i = 0; i < entries.Count; i++)
        {
            string defName = entries[i];
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            string label = def == null ? $"{defName} (unavailable)" : def.LabelCap.ToString();
            var row = listing.GetRect(30f);
            var labelRect = new Rect(row.x, row.y, row.width - 90f, row.height);
            Widgets.Label(labelRect, label);
            TooltipHandler.TipRegion(labelRect, defName);
            if (Widgets.ButtonText(new Rect(row.xMax - 82f, row.y, 82f, 26f), "Remove"))
                removeIndex = i;
        }
        if (removeIndex >= 0)
            entries.RemoveAt(removeIndex);
    }
}

internal sealed class Dialog_WeaponDefPicker : Window
{
    private const float RowHeight = 48f;
    private readonly string title;
    private readonly List<string> entries;
    private readonly List<(string DefName, string Label)> weapons;
    private readonly List<(string DefName, string Label)> matches;
    private string search = string.Empty;
    private Vector2 scroll;

    public override Vector2 InitialSize => new(Math.Min(460f, UI.screenWidth), Math.Min(560f, UI.screenHeight));

    public Dialog_WeaponDefPicker(string title, List<string> entries)
    {
        this.title = title;
        this.entries = entries;
        doCloseX = true;
        closeOnClickedOutside = true;
        absorbInputAroundWindow = true;

        weapons = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(def => def.IsWeapon && !entries.Contains(def.defName))
            .Select(def => (DefName: def.defName, Label: def.LabelCap.ToString()))
            .OrderBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.DefName, StringComparer.Ordinal)
            .ToList();
        matches = new(weapons);
    }

    public override void DoWindowContents(Rect inRect)
    {
        var font = Text.Font;
        var anchor = Text.Anchor;
        var color = GUI.color;
        bool wordWrap = Text.WordWrap;
        try
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 36f, 32f), title);

            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, inRect.y + 40f, 58f, 30f), "Search");
            string query = Widgets.TextField(new Rect(inRect.x + 62f, inRect.y + 40f, inRect.width - 62f, 30f), search);
            if (query != search)
            {
                search = query;
                scroll = default;
                matches.Clear();
                string term = query.Trim();
                foreach (var weapon in weapons)
                {
                    if (weapon.Label.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                        || weapon.DefName.Contains(term, StringComparison.OrdinalIgnoreCase))
                        matches.Add(weapon);
                }
            }

            var viewport = new Rect(inRect.x, inRect.y + 80f, inRect.width, inRect.height - 80f);
            if (matches.Count == 0)
            {
                Widgets.Label(new Rect(viewport.x, viewport.y, viewport.width, 30f),
                    weapons.Count == 0 ? "No more weapons to add." : "No weapons match your search.");
                return;
            }

            string? selected = DrawMatches(viewport, color);
            if (selected != null)
            {
                entries.Add(selected);
                Close();
            }
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wordWrap;
            GUI.color = color;
        }
    }

    private string? DrawMatches(Rect viewport, Color color)
    {
        var view = new Rect(0f, 0f, viewport.width - 18f, matches.Count * RowHeight);
        Widgets.BeginScrollView(viewport, ref scroll, view);
        try
        {
            int first = Math.Max(0, (int)(scroll.y / RowHeight));
            int end = Math.Min(matches.Count, Mathf.CeilToInt((scroll.y + viewport.height) / RowHeight));
            for (int i = first; i < end; i++)
            {
                var (defName, label) = matches[i];
                var row = new Rect(0f, i * RowHeight, view.width, RowHeight);
                Widgets.DrawHighlightIfMouseover(row);
                Widgets.Label(new Rect(6f, row.y + 2f, row.width - 12f, 24f), label);

                Text.Font = GameFont.Tiny;
                GUI.color = new Color(color.r, color.g, color.b, color.a * 0.7f);
                Widgets.Label(new Rect(6f, row.y + 24f, row.width - 12f, 22f), $"({defName})");
                GUI.color = color;
                Text.Font = GameFont.Small;

                TooltipHandler.TipRegion(row, $"{label} ({defName})");
                if (Widgets.ButtonInvisible(row))
                    return defName;
            }
        }
        finally
        {
            Widgets.EndScrollView();
        }

        return null;
    }
}
