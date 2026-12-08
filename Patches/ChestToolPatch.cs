using System.Linq;
using HarmonyLib;
using StardewValley;
using StardewValley.Objects;
using StardewValley.Tools;

namespace SeedBox.Patches
{
    /// <summary>
    /// Prevent a full seed box from spilling its 960 items on the ground when
    /// picked up. An empty box can still be picked up normally.
    /// </summary>
    [HarmonyPatch(typeof(Chest), nameof(Chest.performToolAction))]
    internal static class ChestToolPatch
    {
        private static bool Prefix(Chest __instance, Tool t, ref bool __result)
        {
            if (!ModEntry.IsSeedBox(__instance))
                return true;

            if (t is not Axe && t is not Pickaxe)
            {
                __result = false;
                return false;
            }

            if (__instance.Items.Any(item => item is not null))
            {
                Game1.showRedMessage(ModEntry.I18n.Get("message.cannot-remove"));
                __result = false;
                return false;
            }

            GameLocation? location = __instance.Location;
            location?.objects.Remove(__instance.TileLocation);
            Game1.player.addItemByMenuIfNecessary(ItemRegistry.Create(ModEntry.SeedBoxQualifiedId));
            location?.playSound("hammer");
            __result = false;
            return false;
        }
    }
}
