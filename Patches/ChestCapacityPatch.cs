using HarmonyLib;
using StardewValley.Objects;

namespace SeedBox.Patches
{
    /// <summary>
    /// Make the box report all 540 slots so Convenient Inventory / vanilla
    /// addItem calls can fill every compartment.
    /// </summary>
    [HarmonyPatch(typeof(Chest), nameof(Chest.GetActualCapacity))]
    internal static class ChestCapacityPatch
    {
        private static void Postfix(Chest __instance, ref int __result)
        {
            if (ModEntry.IsSeedBox(__instance))
                __result = ModEntry.TotalCapacity;
        }
    }
}
