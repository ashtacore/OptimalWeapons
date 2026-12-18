using HarmonyLib;
using RimWorld;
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
        private static void Postfix(Pawn_EquipmentTracker __instance, ThingWithComps __0, bool __runOriginal)
        {
            Pawn pawn = __instance.pawn;
            if (__runOriginal && pawn.IsColonist)
                pawn.MapHeld?.GetComponent<OptimalWeaponsMapComponent>()?.NotifyWeaponEquipped(pawn, __0);
        }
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

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction), typeof(Faction), typeof(Pawn))]
    private static class FactionChanged
    {
        private static void Prefix(Pawn __instance, out Faction? __state) => __state = __instance.Faction;

        private static void Postfix(Pawn __instance, Faction? __state, bool __runOriginal)
        {
            if (!__runOriginal || __instance.Map is not { } map || __instance.Faction == __state)
                return;

            if (Faction.OfPlayer is { } player && (__state == player || __instance.Faction == player))
                MarkDirty(map);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned", typeof(DamageInfo?), typeof(Hediff))]
    private static class PawnDowned
    {
        private static void Postfix(Pawn ___pawn, bool __runOriginal)
        {
            if (__runOriginal && ___pawn.IsColonist)
                MarkDirty(___pawn.Map);
        }
    }
}
