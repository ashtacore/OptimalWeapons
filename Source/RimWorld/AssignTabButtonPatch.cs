using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace OptimalWeapons.RimWorldIntegration;

[HarmonyPatch(typeof(MainTabWindow_PawnTable), nameof(MainTabWindow_PawnTable.DoWindowContents))]
internal static class AssignTabButtonPatch
{
    private const float ButtonWidth = 165f;
    private const float ButtonHeight = 30f;

    public static void Postfix(MainTabWindow_PawnTable __instance, Rect rect)
    {
        if (__instance is not MainTabWindow_Assign)
            return;

        var buttonRect = new Rect(rect.x, rect.y + 2f, ButtonWidth, ButtonHeight);
        if (Widgets.ButtonText(buttonRect, "Assigned Weapons"))
            Dialog_AssignedWeapons.OpenOrFocus();
    }
}
