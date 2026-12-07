using System.Reflection;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using SeedBox.Menus;

namespace SeedBox.Patches
{
    /// <summary>
    /// Chests Anywhere 1.30+ builds its own ItemGrabMenu and draws a chest
    /// navigation overlay on top of the active menu. This optional Harmony
    /// integration swaps that menu for our categorised one when the target is
    /// a seed box.
    ///
    /// The replacement menu is still an ItemGrabMenu whose <c>context</c> is the
    /// chest, so Chests Anywhere can find the open container again and keeps its
    /// own overlay (chest/category dropdowns and edit button) available. Without
    /// that context the overlay is dropped as soon as the seed box opens.
    ///
    /// The field is filled by ModEntry only when Chests Anywhere is loaded.
    /// </summary>
    internal static class ChestsAnywherePatch
    {
        /// <summary>The Chests Anywhere <c>ChestContainer.Chest</c> field.</summary>
        internal static FieldInfo? ChestField;

        /// <summary>
        /// Swap the categorised menu in when Chests Anywhere opens a seed box.
        /// </summary>
        private static bool OpenMenuPrefix(object __instance, ref IClickableMenu __result)
        {
            if (ChestField?.GetValue(__instance) is not Chest chest || !ModEntry.IsSeedBox(chest))
                return true;

            SeedBoxMenu menu = new SeedBoxMenu(chest);
            Game1.activeClickableMenu = menu;
            __result = menu;
            return false;
        }
    }
}
