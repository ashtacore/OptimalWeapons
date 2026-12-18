using OptimalWeapons.Domain;
using OptimalWeapons.RimWorldIntegration;
using UnityEngine;
using Verse;

namespace OptimalWeapons;

public sealed class OptimalWeaponsMod : Mod
{
    private readonly OptimalWeaponsSettingsWindow settingsWindow = new();
    internal static OptimalWeaponsSettings? Settings { get; private set; }

    public OptimalWeaponsMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<OptimalWeaponsSettings>();
    }

    public override string SettingsCategory() => "OptimalWeapons";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        if (Settings is { } settings)
            settingsWindow.DoWindowContents(inRect, settings);
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        OptimalWeaponsMapComponent.OnSettingsChanged(Settings?.ToDomainConfig() ?? AssignmentConfig.Defaults);
    }
}
