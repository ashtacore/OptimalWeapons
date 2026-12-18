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
            OpenWeaponPicker(entries);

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

    private static void OpenWeaponPicker(List<string> entries)
    {
        var options = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(def => def.IsWeapon && !entries.Contains(def.defName))
            .Select(def => (DefName: def.defName, Label: def.LabelCap.ToString()))
            .OrderBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.DefName, StringComparer.Ordinal)
            .Select(item => new FloatMenuOption($"{item.Label} ({item.DefName})", () => entries.Add(item.DefName)))
            .ToList();
        if (options.Count == 0)
            options.Add(new FloatMenuOption("No more weapons to add", null));
        Find.WindowStack.Add(new FloatMenu(options));
    }
}
