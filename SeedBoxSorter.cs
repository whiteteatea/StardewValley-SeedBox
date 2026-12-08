using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FruitTrees;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace SeedBox
{
    /// <summary>
    /// Classifies items into one of the 20 logical compartments
    /// (5 seasons x 4 types) and keeps the chest list tidy.
    /// </summary>
    public static class SeedBoxSorter
    {
        public const int TypeCrop = 0;
        public const int TypeFruitTree = 1;
        public const int TypeBush = 2;
        public const int TypeFlower = 3;
        public const int SeasonCross = 4;

        private static Dictionary<string, List<Season>>? customBushCache;
        private static bool customBushCacheLoaded;

        /// <summary>Get the logical section (0..19) stored on an item, reclassifying if needed.</summary>
        public static int GetSection(Item item)
        {
            if (item.modData.TryGetValue(ModEntry.SectionKey, out string? raw)
                && int.TryParse(raw, out int section)
                && section >= 0
                && section < ModEntry.SectionCount)
            {
                return section;
            }

            return Classify(item);
        }

        /// <summary>Classify an item into its natural section.</summary>
        public static int Classify(Item item)
        {
            if (item is not SObject obj)
                return Section(SeasonCross, TypeCrop);

            // Custom Bush Framework (used by Cornucopia's olive/raspberry/etc.
            // bushes) stores its seed item IDs and seasons in its own asset.
            if (TryGetCustomBushSeasons(item, out List<Season>? bushSeasons))
                return Section(GetSeasonIndex(bushSeasons), TypeBush);

            // Tea saplings and modded bush saplings.
            if (obj.IsTeaSapling()
                || item.HasContextTag("bush_item")
                || item.HasContextTag("bush_sapling")
                || item.HasContextTag("shrub_item"))
            {
                return Section(SeasonCross, TypeBush);
            }

            // Fruit tree saplings have category -19. Prefer the fruit-tree data
            // because some mods use -19 for other saplings too.
            bool isSapling = obj.Category == -19 || obj.IsFruitTreeSapling();
            if (isSapling)
            {
                FruitTreeData? tree = FindFruitTree(item);
                if (tree is not null || obj.IsFruitTreeSapling())
                    return Section(GetSeasonIndex(tree?.Seasons), TypeFruitTree);

                // Unknown saplings are usually tea/bush saplings.
                return Section(SeasonCross, TypeBush);
            }

            CropData? crop = FindCrop(item);
            if (crop is not null)
            {
                bool isFlower = IsFlowerCrop(crop);
                int season = GetSeasonIndex(crop.Seasons);
                return Section(season, isFlower ? TypeFlower : TypeCrop);
            }

            // A flower item itself (not a seed) is still most useful in the flower tab.
            if (obj.Category == -80 || item.HasContextTag("flower_item"))
                return Section(SeasonCross, TypeFlower);

            // Content mods sometimes add seed items without Data/Crops data (or
            // with a custom category). Keep them accessible in cross-season crops.
            if (obj.Category == -74 || obj.Type == "Seeds" || item.HasContextTag("seed_item"))
                return Section(SeasonCross, TypeCrop);

            return Section(SeasonCross, TypeCrop);
        }

        private static bool TryGetCustomBushSeasons(Item item, out List<Season>? seasons)
        {
            seasons = null;
            EnsureCustomBushCache();
            if (customBushCache is null)
                return false;

            foreach (string key in GetLookupKeys(item))
            {
                if (customBushCache.TryGetValue(key, out List<Season>? found))
                {
                    seasons = found;
                    return true;
                }
            }

            return false;
        }

        private static void EnsureCustomBushCache()
        {
            if (customBushCacheLoaded)
                return;

            customBushCacheLoaded = true;

            // Prefer the actual Custom Bush data asset: it contains the same
            // seasons used by the bushes in-game.
            if (TryLoadCustomBushAsset(out Dictionary<string, List<Season>> assetCache))
            {
                customBushCache = assetCache;
                return;
            }

            try
            {
                object? api = ModEntry.ModHelper.ModRegistry.GetApi<object>("furyx639.CustomBush");
                Type? apiType = api?.GetType();
                MethodInfo? getAll = apiType?.GetMethod("GetAllBushes", BindingFlags.Instance | BindingFlags.Public);
                if (getAll is null && apiType is not null)
                {
                    getAll = apiType.GetInterfaces()
                        .Select(type => type.GetMethod("GetAllBushes"))
                        .FirstOrDefault(method => method is not null);
                }

                if (api is null || getAll?.Invoke(api, null) is not IEnumerable bushes)
                    return;

                Dictionary<string, List<Season>> cache = new(StringComparer.OrdinalIgnoreCase);
                foreach (object bush in bushes)
                {
                    Type type = bush.GetType();
                    PropertyInfo? idProperty = type.GetProperty("Id")
                        ?? type.GetInterfaces().Select(i => i.GetProperty("Id")).FirstOrDefault(p => p is not null);

                    if (idProperty?.GetValue(bush) is not string id || string.IsNullOrWhiteSpace(id))
                        continue;

                    List<Season> seasons = ReadBushSeasons(bush);
                    AddBushToCache(cache, id, seasons);
                }

                customBushCache = cache;
            }
            catch
            {
                // Optional integration: ignore missing/incompatible CustomBush.
            }
        }

        private static bool TryLoadCustomBushAsset(out Dictionary<string, List<Season>> cache)
        {
            cache = new Dictionary<string, List<Season>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                IDictionary? data = ModEntry.ModHelper.GameContent.Load<IDictionary>("furyx639.CustomBush/Data");
                if (data is null)
                    return false;

                foreach (DictionaryEntry entry in data)
                {
                    if (entry.Key?.ToString() is not string id || string.IsNullOrWhiteSpace(id) || entry.Value is null)
                        continue;

                    AddBushToCache(cache, id, ReadBushSeasons(entry.Value));
                }
            }
            catch
            {
                return false;
            }

            return cache.Count > 0;
        }

        private static List<Season> ReadBushSeasons(object bush)
        {
            Type type = bush.GetType();
            PropertyInfo? seasonsProperty = type.GetProperty("Seasons")
                ?? type.GetInterfaces().Select(i => i.GetProperty("Seasons")).FirstOrDefault(p => p is not null);

            return seasonsProperty?.GetValue(bush) is IEnumerable<Season> list
                ? list.ToList()
                : new List<Season>();
        }

        private static void AddBushToCache(Dictionary<string, List<Season>> cache, string id, List<Season> seasons)
        {
            cache[id] = seasons;
            int close = id.IndexOf(')');
            if (close >= 0 && close + 1 < id.Length)
                cache[id[(close + 1)..]] = seasons;
        }

        /// <summary>
        /// Whether an item belongs in a seed box. This deliberately accepts
        /// seeds/saplings/flower seeds from content mods (including Cornucopia)
        /// even when their data uses categories or IDs we don't know about.
        /// </summary>
        public static bool IsStorable(Item item)
        {
            if (item is not SObject obj)
                return false;

            // Only plantable items: seeds and real saplings. Harvested
            // flowers/fruit and non-plantable category -19 items are rejected.
            if (obj.Category == -74 || item.HasContextTag("seed_item"))
                return true;

            if (obj.IsFruitTreeSapling()
                || obj.IsTeaSapling()
                || FindFruitTree(item) is not null
                || TryGetCustomBushSeasons(item, out _)
                || item.HasContextTag("sapling_item")
                || item.HasContextTag("fruit_tree_sapling")
                || item.HasContextTag("bush_sapling"))
            {
                return true;
            }

            // Seeds added by content mods sometimes only have Data/Crops data.
            return FindCrop(item) is not null;
        }

        /// <summary>
        /// Number of item stacks stored in one section. Every stack occupies
        /// exactly one of the 12 x 4 = 48 cells of that page.
        /// </summary>
        public static int CountInSection(Chest chest, int section)
        {
            return chest.Items.Count(item => item is not null && GetSection(item) == section);
        }

        /// <summary>Whether the section still has a free grid cell for a new stack.</summary>
        public static bool HasRoomInSection(Chest chest, int section)
        {
            return CountInSection(chest, section) < ModEntry.SlotsPerSection;
        }

        /// <summary>Re-classify and compact the chest contents. Call when a menu opens/closes.</summary>
        public static void SortChest(Chest chest)
        {
            List<Item> items = chest.Items.Where(item => item is not null).ToList();
            List<Item>[] buckets = new List<Item>[ModEntry.SectionCount];
            for (int i = 0; i < buckets.Length; i++)
                buckets[i] = new List<Item>();

            foreach (Item item in items)
            {
                int section = Classify(item);
                item.modData[ModEntry.SectionKey] = section.ToString();
                buckets[section].Add(item);
            }

            // A page holds at most 12 x 4 = 48 stacks. Overflow is never pushed
            // into another tab: that would mix seasons/categories and let a
            // "full" page quietly keep accepting items. Instead, the surplus is
            // handed back to the player (legacy saves and mods that insert into
            // the chest directly can still cause this).
            List<Item> overflow = new();
            for (int section = 0; section < buckets.Length; section++)
            {
                while (buckets[section].Count > ModEntry.SlotsPerSection)
                {
                    overflow.Add(buckets[section][^1]);
                    buckets[section].RemoveAt(buckets[section].Count - 1);
                }
            }

            // Group identical items next to each other (same item id, then
            // quality), which is what the "整理" button is expected to do.
            foreach (List<Item> bucket in buckets)
            {
                bucket.Sort((left, right) =>
                {
                    int compare = string.Compare(left.QualifiedItemId, right.QualifiedItemId, StringComparison.Ordinal);
                    if (compare != 0)
                        return compare;

                    compare = left.Quality.CompareTo(right.Quality);
                    if (compare != 0)
                        return compare;

                    return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
                });
            }

            chest.Items.Clear();
            foreach (List<Item> bucket in buckets)
            {
                foreach (Item item in bucket)
                    chest.Items.Add(item);
            }

            ReturnOverflowToPlayer(overflow);
        }

        /// <summary>
        /// Hand stacks that don't fit into their 48-slot page back to the
        /// player, dropping them at the player's feet only when the backpack is
        /// full so nothing is ever lost.
        /// </summary>
        private static void ReturnOverflowToPlayer(List<Item> overflow)
        {
            if (overflow.Count == 0)
                return;

            foreach (Item item in overflow)
            {
                Item? leftover = Game1.player.addItemToInventory(item);
                if (leftover is not null)
                    Game1.createItemDebris(leftover, Game1.player.getStandingPosition(), Game1.player.FacingDirection, Game1.player.currentLocation);
            }

            Game1.showRedMessage(
                ModEntry.GetText("message.overflow", "{count} stack(s) exceeded the page capacity and were returned to you.")
                    .Replace("{count}", overflow.Count.ToString()));
        }

        private static int Section(int season, int type)
        {
            return season * 4 + type;
        }

        private static int GetSeasonIndex(List<Season>? seasons)
        {
            if (seasons is null || seasons.Count != 1)
                return SeasonCross;

            return seasons[0] switch
            {
                Season.Spring => 0,
                Season.Summer => 1,
                Season.Fall => 2,
                Season.Winter => 3,
                _ => SeasonCross
            };
        }

        private static CropData? FindCrop(Item item)
        {
            foreach (string key in GetLookupKeys(item))
            {
                if (Game1.cropData.TryGetValue(key, out CropData? crop))
                    return crop;
            }

            return null;
        }

        private static FruitTreeData? FindFruitTree(Item item)
        {
            foreach (string key in GetLookupKeys(item))
            {
                if (Game1.fruitTreeData.TryGetValue(key, out FruitTreeData? tree))
                    return tree;
            }

            return null;
        }

        private static IEnumerable<string> GetLookupKeys(Item item)
        {
            yield return item.ItemId;
            if (item.QualifiedItemId != item.ItemId)
                yield return item.QualifiedItemId;

            // Some 1.6 data assets use the unqualified id even when the item is
            // referenced elsewhere with a type prefix. Try the bare id too.
            int close = item.QualifiedItemId.IndexOf(')');
            if (close >= 0 && close + 1 < item.QualifiedItemId.Length)
                yield return item.QualifiedItemId[(close + 1)..];
        }

        private static bool IsFlowerCrop(CropData crop)
        {
            if (string.IsNullOrWhiteSpace(crop.HarvestItemId))
                return false;

            try
            {
                Item? harvest = ItemRegistry.Create(crop.HarvestItemId, 1, 0, allowNull: true);
                return harvest is SObject obj
                    && (obj.Category == -80 || harvest.HasContextTag("flower_item"));
            }
            catch
            {
                return false;
            }
        }
    }
}
