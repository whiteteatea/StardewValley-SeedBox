using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace SeedBox.Patches
{
    /// <summary>Places the bought BigCraftable as a real Chest (so other chest mods can see it).</summary>
    [HarmonyPatch(typeof(SObject), nameof(SObject.placementAction))]
    internal static class PlacementPatch
    {
        private static bool Prefix(SObject __instance, GameLocation location, int x, int y, Farmer who, ref bool __result)
        {
            if (__instance.QualifiedItemId != ModEntry.SeedBoxQualifiedId)
                return true;

            Vector2 tile = new Vector2(x / 64, y / 64);
            if (location.objects.ContainsKey(tile) || !location.CanItemBePlacedHere(tile))
            {
                Game1.showRedMessage(ModEntry.I18n.Get("message.placement-failed"));
                __result = false;
                return false;
            }

            Chest chest = ModEntry.CreateSeedBoxChest(location, tile);
            location.objects.Add(tile, chest);
            location.playSound("axe");
            __result = true;
            return false;
        }
    }
}
