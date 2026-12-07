using HarmonyLib;
using StardewValley.Objects;

namespace SeedBox.Patches
{
    /// <summary>Opens the categorised UI instead of the vanilla chest menu.</summary>
    [HarmonyPatch(typeof(Chest), nameof(Chest.checkForAction))]
    internal static class ChestActionPatch
    {
        private static bool Prefix(Chest __instance, bool justCheckingForActivity, ref bool __result)
        {
            if (!ModEntry.IsSeedBox(__instance))
                return true;

            if (justCheckingForActivity)
            {
                __result = true;
                return false;
            }

            if (StardewValley.Game1.activeClickableMenu is not null)
            {
                __result = false;
                return false;
            }

            ModEntry.OpenSeedBox(__instance);
            __result = true;
            return false;
        }
    }
}
