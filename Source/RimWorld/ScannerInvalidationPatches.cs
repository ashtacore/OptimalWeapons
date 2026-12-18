using HarmonyLib;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

internal static class ScannerInvalidationPatches
{
    private static bool AffectsScanner(Thing thing) =>
        thing.def?.IsWeapon == true || (thing is Pawn pawn && pawn.IsColonist);

    private static void MarkDirty(Map? map) =>
        map?.GetComponent<OptimalWeaponsMapComponent>()?.MarkDirty();

    private static void MarkColonistMapDirty(Pawn pawn)
    {
        if (pawn.IsColonist)
            MarkDirty(pawn.MapHeld);
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.AddEquipment), typeof(ThingWithComps))]
    private static class EquipmentAdded
    {
        private static void Postfix(Pawn_EquipmentTracker __instance) => MarkColonistMapDirty(__instance.pawn);
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.Notify_EquipmentRemoved), typeof(ThingWithComps))]
    private static class EquipmentRemoved
    {
        private static void Postfix(Pawn_EquipmentTracker __instance) => MarkColonistMapDirty(__instance.pawn);
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.SpawnSetup), typeof(Map), typeof(bool))]
    private static class ThingSpawned
    {
        private static void Postfix(Thing __instance, Map map)
        {
            if (AffectsScanner(__instance))
                MarkDirty(map);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.DeSpawn), typeof(DestroyMode))]
    private static class ThingDespawned
    {
        // Thing.DeSpawn clears the map before the postfix runs.
        private static void Prefix(Thing __instance, out Map? __state) =>
            __state = AffectsScanner(__instance) ? __instance.Map : null;

        private static void Postfix(Map? __state) => MarkDirty(__state);
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.Notify_HediffChanged), typeof(Hediff))]
    private static class HediffChanged
    {
        private static void Postfix(Pawn ___pawn) => MarkColonistMapDirty(___pawn);
    }
}
