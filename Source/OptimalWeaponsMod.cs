using UnityEngine;
using Verse;

namespace OptimalWeapons;

public sealed class OptimalWeaponsMod : Mod
{
    internal static OptimalWeaponsSettings? Settings { get; private set; }

    public OptimalWeaponsMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<OptimalWeaponsSettings>();
    }

    public override string SettingsCategory() => "OptimalWeapons";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var listing = new Listing_Standard();
        listing.Begin(inRect);
        listing.Label("Weapon assignment controls will be available in a future update.");
        listing.End();
    }
}
