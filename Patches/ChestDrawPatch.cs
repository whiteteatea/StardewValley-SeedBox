using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Objects;

namespace SeedBox.Patches
{
    /// <summary>Draw the custom seed box sprite instead of the vanilla big-craftable sheet.</summary>
    internal static class ChestDrawPatch
    {
        [HarmonyPatch(typeof(Chest), nameof(Chest.draw), new Type[] { typeof(SpriteBatch), typeof(int), typeof(int), typeof(float) })]
        [HarmonyPrefix]
        private static bool Prefix(Chest __instance, SpriteBatch b, int x, int y, float alpha)
        {
            if (!ModEntry.IsSeedBox(__instance))
                return true;

            Draw(b, x, y, alpha, local: false);
            return false;
        }

        [HarmonyPatch(typeof(Chest), nameof(Chest.draw), new Type[] { typeof(SpriteBatch), typeof(int), typeof(int), typeof(float), typeof(bool) })]
        [HarmonyPrefix]
        private static bool PrefixLocal(Chest __instance, SpriteBatch b, int x, int y, float alpha, bool local)
        {
            if (!ModEntry.IsSeedBox(__instance))
                return true;

            Draw(b, x, y, alpha, local);
            return false;
        }

        private static void Draw(SpriteBatch b, int x, int y, float alpha, bool local)
        {
            Texture2D? texture = ModEntry.SeedBoxTexture;
            if (texture is null)
                return;

            // Frame 0 is the inventory icon; frame 1 is the closed placed chest.
            Rectangle source = new Rectangle(16, 0, 16, 32);
            Vector2 world = new Vector2(x * 64, y * 64 - 64);
            Vector2 position = local ? world : Game1.GlobalToLocal(Game1.viewport, world);

            b.Draw(
                texture,
                position,
                source,
                Color.White * alpha,
                0f,
                Vector2.Zero,
                4f,
                SpriteEffects.None,
                0.0001f);
        }
    }
}
