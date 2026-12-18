using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace OptimalWeapons;

[StaticConstructorOnStartup]
internal static class OptimalWeaponsBootstrap
{
    static OptimalWeaponsBootstrap()
    {
        try
        {
            ApplyHarmonyPatches();
        }
        catch (Exception exception)
        {
            Log.Error($"[OptimalWeapons] Harmony patch initialization failed: {exception}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ApplyHarmonyPatches()
    {
        Version? version = typeof(Harmony).Assembly.GetName().Version;
        if (version?.Major != 3)
        {
            Log.Error($"[OptimalWeapons] Harmony 3 is required. Found {version?.ToString() ?? "an unknown version"}. Skipping patching.");
            return;
        }

        var harmony = new Harmony("ashtacore.optimalweapons");
        harmony.PatchAll(Assembly.GetExecutingAssembly());

        if (OptimalWeaponsMod.Settings?.DebugLogging == true)
        {
            Log.Message("[OptimalWeapons] Harmony initialization completed.");
        }
    }
}
