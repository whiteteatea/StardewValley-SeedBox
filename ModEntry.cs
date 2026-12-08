using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.BigCraftables;
using StardewValley.GameData.Shops;
using StardewValley.Objects;

namespace SeedBox
{
    /// <summary>The SMAPI entry point and shared helpers for the seed box mod.</summary>
    public sealed class ModEntry : Mod
    {
        public const string SeedBoxId = "SeedBox";
        public const string SeedBoxQualifiedId = "(BC)SeedBox";
        public const string MarkerKey = "YourName.SeedBox/IsSeedBox";
        public const string SectionKey = "YourName.SeedBox/Section";
        public const string TextureAsset = "Mods/YourName.SeedBox/assets/seedbox";

        public const int SlotsPerSection = 48;
        public const int SectionCount = 20;
        public const int TotalCapacity = SlotsPerSection * SectionCount;

        public static ModEntry Instance { get; private set; } = null!;
        public static IModHelper ModHelper { get; private set; } = null!;
        public static ITranslationHelper I18n { get; private set; } = null!;

        /// <summary>Whether the optional Chests Anywhere integration was applied.</summary>
        public static bool ChestsAnywhereLoaded { get; private set; }

        public ModConfig Config { get; private set; } = new();

        private Harmony? harmony;
        private static Texture2D? seedBoxTexture;

        public static Texture2D? SeedBoxTexture
        {
            get
            {
                if (seedBoxTexture is null && ModHelper is not null)
                    seedBoxTexture = ModHelper.ModContent.Load<Texture2D>("assets/seedbox.png");
                return seedBoxTexture;
            }
        }

        public override void Entry(IModHelper helper)
        {
            Instance = this;
            ModHelper = helper;
            I18n = helper.Translation;
            this.Config = helper.ReadConfig<ModConfig>();

            this.harmony = new Harmony(this.ModManifest.UniqueID);
            this.harmony.PatchAll();
            this.ApplyChestsAnywherePatch();

            helper.Events.Content.AssetRequested += this.OnAssetRequested;










            // At launch the game may still be in English while the asset is
            // first created. Once a save is loaded the locale is final, so
            // rebuild the data asset to pick up the localized name.
            helper.Events.GameLoop.SaveLoaded += (_, _) =>
            {
                helper.GameContent.InvalidateCache("Data/BigCraftables");
                helper.GameContent.InvalidateCache("Data/Shops");
            };



            this.Monitor.Log("Seed Box loaded. Buy it from Pierre's shop.", LogLevel.Info);
        }

        private static readonly string[] SeasonKeys = { "season.spring", "season.summer", "season.fall", "season.winter", "season.cross" };
        private static readonly string[] TypeKeys = { "type.crop", "type.fruit-tree", "type.bush", "type.flower" };

        /// <summary>
        /// Read a translation without ever exposing SMAPI's
        /// "(no translation:...)" placeholder (or an empty value) to the player.
        /// </summary>
        public static string GetText(string key, string fallback)
        {
            string text = I18n.Get(key).ToString();
            if (text.Trim().Length == 0)
                return fallback;

            return text.StartsWith("(no translation:", StringComparison.Ordinal)
                ? fallback
                : text;
        }

        /// <summary>
        /// The localized page name built from the two-dimensional tab layout,
        /// e.g. section 0 is "春季作物" / "Spring Crops".
        /// </summary>
        public static string GetSectionName(int section)
        {
            if (section < 0 || section >= SectionCount)
                return string.Empty;

            string season = I18n.Get(SeasonKeys[section / 4]).ToString();
            string type = I18n.Get(TypeKeys[section % 4]).ToString();
            return GetText("section.name", "{season} {type}")
                .Replace("{season}", season)
                .Replace("{type}", type);
        }

        /// <summary>Whether a chest object is one of our seed boxes.</summary>
        public static bool IsSeedBox(Chest? chest)
        {
            return chest is not null && chest.modData.ContainsKey(MarkerKey);
        }

        /// <summary>Create and initialize a seed box chest at the given tile.</summary>
        public static Chest CreateSeedBoxChest(GameLocation location, Microsoft.Xna.Framework.Vector2 tile)
        {
            Chest chest = new Chest(true, tile, SeedBoxId);
            chest.modData[MarkerKey] = "1";
            chest.Name = I18n.Get("item.name");
            chest.TileLocation = tile;
            chest.Location = location;
            return chest;
        }

        /// <summary>Replace the current menu with the seed box UI.</summary>
        public static void OpenSeedBox(Chest chest)
        {
            if (Game1.activeClickableMenu is not null)
                return;

            Game1.player.Halt();
            Game1.playSound("openChest");
            Game1.activeClickableMenu = new Menus.SeedBoxMenu(chest);
        }

        private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.IsEquivalentTo(TextureAsset))
            {
                e.LoadFromModFile<Texture2D>("assets/seedbox.png", AssetLoadPriority.Medium);
                return;
            }

            if (e.NameWithoutLocale.IsEquivalentTo("Data/BigCraftables"))
            {
                e.Edit(asset =>
                {
                    var data = asset.AsDictionary<string, BigCraftableData>().Data;
                    data[SeedBoxId] = new BigCraftableData
                    {
                        Name = "SeedBox",
                        DisplayName = I18n.Get("item.name"),
                        Description = I18n.Get("item.description"),
                        Texture = TextureAsset,
                        SpriteIndex = 0,
                        Price = 100,
                        Fragility = 0,
                        CanBePlacedOutdoors = true,
                        CanBePlacedIndoors = true
                    };
                }, AssetEditPriority.Default);
            }

            if (e.NameWithoutLocale.IsEquivalentTo("Data/Shops"))
            {
                e.Edit(asset =>
                {
                    var data = asset.AsDictionary<string, ShopData>().Data;
                    if (!data.TryGetValue("SeedShop", out ShopData? shop))
                    {
                        this.Monitor.Log("Could not find Pierre's shop ('SeedShop') in Data/Shops.", LogLevel.Warn);
                        return;
                    }

                    if (shop.Items.Any(item => item.ItemId == SeedBoxQualifiedId))
                        return;

                    shop.Items.Add(new ShopItemData
                    {
                        Id = "SeedBox",
                        ItemId = SeedBoxQualifiedId,
                        Price = Math.Max(0, this.Config.ShopPrice),
                        AvailableStock = -1,
                        AvailableStockLimit = LimitedStockMode.None,
                        IgnoreShopPriceModifiers = true
                    });
                }, AssetEditPriority.Default);
            }
        }

        /// <summary>
        /// Chests Anywhere 1.30+ builds its own ItemGrabMenu instead of calling Chest.ShowMenu.
        /// Intercept its container opener so a seed box still opens our categorised UI.
        /// The patch is optional: if Chests Anywhere isn't installed nothing happens.
        /// </summary>
        private void ApplyChestsAnywherePatch()
        {
            try
            {
                Type? containerType = AccessTools.TypeByName("Pathoschild.Stardew.ChestsAnywhere.Framework.Containers.ChestContainer");
                if (containerType is null)
                {
                    this.Monitor.Log("Chests Anywhere not detected; optional integration skipped.", LogLevel.Trace);
                    return;
                }

                MethodInfo? openMenu = AccessTools.Method(containerType, "OpenMenu");
                FieldInfo? chestField = AccessTools.Field(containerType, "Chest");
                MethodInfo? prefix = AccessTools.Method(typeof(Patches.ChestsAnywherePatch), "OpenMenuPrefix");
                if (openMenu is null || chestField is null || prefix is null)
                {
                    this.Monitor.Log("Chests Anywhere integration: expected members were not found.", LogLevel.Warn);
                    return;
                }

                Patches.ChestsAnywherePatch.ChestField = chestField;
                this.harmony!.Patch(openMenu, prefix: new HarmonyMethod(prefix));
                ChestsAnywhereLoaded = true;

                this.Monitor.Log("Chests Anywhere integration enabled (chest switcher stays available on the seed box).", LogLevel.Info);
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Chests Anywhere integration failed (the mod will still work): {ex}", LogLevel.Warn);
            }
        }
    }
}
