using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace SeedBox.Menus
{
    /// <summary>
    /// Chest-style menu with a season sidebar and three aligned category tabs.
    /// Item transfer uses the vanilla chest conventions: left click/drag,
    /// right click for single items, and Shift+left click for quick transfer.
    /// The bottom strip is the normal chest inventory, not an extra page.
    /// </summary>
    public sealed class SeedBoxMenu : ItemGrabMenu
    {
        private readonly Chest chest;
        private readonly List<ClickableComponent> seasonButtons = new();
        private readonly List<ClickableComponent> typeButtons = new();
        private readonly List<ClickableComponent> footerButtons = new();

        private List<Item> slots = EmptySlots();
        private HashSet<Item> loadedItems = new(ReferenceEqualityComparer.Instance);

        private int seasonIndex;
        private int typeIndex;
        private int hoverSeason = -1;
        private int hoverType = -1;
        private int hoverFooter = -1;

        private Rectangle sidebarRect;
        private Rectangle gridRect;
        private Rectangle playerRect;
        private Rectangle bottomPanelRect;
        private Rectangle tabStripRect;
        private Rectangle titleRect;
        private int headerY;
        private int tabY;
        private int footerY;

        public SeedBoxMenu(Chest chest)
            : base(
                inventory: EmptySlots(),
                reverseGrab: false,
                showReceivingMenu: true,
                highlightFunction: InventoryMenu.highlightAllItems,
                behaviorOnItemSelectFunction: null!,
                message: null!,
                behaviorOnItemGrab: null!,
                snapToBottom: false,
                canBeExitedWithKey: true,
                playRightClickSound: true,
                allowRightClick: true,
                showOrganizeButton: false,
                source: ItemGrabMenu.source_none,
                sourceItem: null!,
                whichSpecialButton: -1,
                // Chests Anywhere finds the open chest through the menu context
                // (ChestFactory.GetChestFromMenu). Without it, replacing the chest
                // menu with this one makes Chests Anywhere lose track of the chest
                // and its chest-switching overlay disappears.
                context: chest,
                heldItemExitBehavior: ItemExitBehavior.ReturnToPlayer,
                allowExitWithHeldItem: false)
        {
            this.chest = chest;

            // One page is a 12 x 4 grid: exactly 48 stacks.
            this.ItemsToGrabMenu = new InventoryMenu(
                0,
                0,
                false,
                this.slots,
                InventoryMenu.highlightAllItems,
                capacity: ModEntry.SlotsPerSection,
                rows: 4);

            SeedBoxSorter.SortChest(this.chest);
            this.LoadSection(0, commitCurrent: false);
            this.SetupLayout();
        }

        private static List<Item> EmptySlots()
        {
            return new List<Item>(new Item[ModEntry.SlotsPerSection]);
        }

        private int CurrentSection => this.seasonIndex * 4 + this.typeIndex;

        private void SetupLayout()
        {
            int uiWidth = Game1.uiViewport.Width;
            int uiHeight = Game1.uiViewport.Height;

            this.width = Math.Min(1000, uiWidth - 16);
            this.height = Math.Min(670, uiHeight - 16);
            this.xPositionOnScreen = Math.Max(8, (uiWidth - this.width) / 2);
            this.yPositionOnScreen = Math.Max(8, (uiHeight - this.height) / 2);

            this.headerY = this.yPositionOnScreen + 12;
            this.titleRect = new Rectangle(this.xPositionOnScreen + 16, this.headerY, 156, 50);
            this.gridRect = new Rectangle(this.xPositionOnScreen + 184, this.headerY + 60, 768, 256);
            this.tabY = this.headerY;
            this.tabStripRect = new Rectangle(this.gridRect.X - 4, this.tabY - 4, 776, 52);
            this.footerY = this.gridRect.Bottom + 24;
            this.sidebarRect = new Rectangle(this.xPositionOnScreen + 16, this.gridRect.Y - 8, 156, this.gridRect.Height + 16);

            this.bottomPanelRect = new Rectangle(this.gridRect.X - 32, this.yPositionOnScreen + 422, 832, 248);
            this.playerRect = new Rectangle(this.bottomPanelRect.X + 32, this.bottomPanelRect.Y + 32, 768, 192);

            this.ItemsToGrabMenu.SetPosition(this.gridRect.X, this.gridRect.Y);
            this.inventory.SetPosition(this.playerRect.X, this.playerRect.Y);

            this.seasonButtons.Clear();
            for (int i = 0; i < 5; i++)
            {
                this.seasonButtons.Add(new ClickableComponent(
                    new Rectangle(this.sidebarRect.X + 8, this.gridRect.Y + i * 52, 140, 48),
                    $"season-{i}"));
            }

            this.typeButtons.Clear();
            for (int i = 0; i < 4; i++)
            {
                this.typeButtons.Add(new ClickableComponent(
                    new Rectangle(this.gridRect.X + i * 192, this.tabY, 192, 50),
                    $"type-{i}"));
            }

            this.footerButtons.Clear();
            string[] footerNames = { "store-all", "store-page", "withdraw", "sort" };
            for (int i = 0; i < 4; i++)
            {
                this.footerButtons.Add(new ClickableComponent(
                    new Rectangle(this.gridRect.X + i * 192, this.footerY, 188, 48),
                    footerNames[i]));
            }

            this.upperRightCloseButton = new ClickableTextureComponent(
                new Rectangle(this.xPositionOnScreen + this.width - 44, this.yPositionOnScreen + 8, 36, 36),
                Game1.mouseCursors,
                new Rectangle(337, 494, 12, 12),
                2.9f);

            // Keep the vanilla action buttons just outside the panel, like a normal
            // chest. Chests Anywhere anchors its "sort inventory" button above the
            // OK button, so leaving the constructor-time bounds (based on the game's
            // default 800 x 600 menu) would put it on top of our footer buttons.
            if (this.okButton is not null)
            {
                this.okButton.bounds = new Rectangle(
                    this.xPositionOnScreen + this.width + 4,
                    this.yPositionOnScreen + this.height - 192 - IClickableMenu.borderWidth,
                    64,
                    64);
            }

            if (this.trashCan is not null)
            {
                this.trashCan.bounds = new Rectangle(
                    this.xPositionOnScreen + this.width + 4,
                    this.yPositionOnScreen + this.height - 192 - 32 - IClickableMenu.borderWidth - 104,
                    64,
                    104);
            }
        }

        private void LoadSection(int section, bool commitCurrent)
        {
            if (commitCurrent)
                this.CommitSection();

            this.seasonIndex = section / 4;
            this.typeIndex = section % 4;

            List<Item> found = this.chest.Items
                .Where(item => item is not null && SeedBoxSorter.GetSection(item) == section)
                .Take(ModEntry.SlotsPerSection)
                .ToList();

            this.loadedItems = new HashSet<Item>(found, ReferenceEqualityComparer.Instance);
            this.slots = EmptySlots();
            for (int i = 0; i < found.Count; i++)
                this.slots[i] = found[i];

            this.ItemsToGrabMenu.actualInventory = this.slots;
        }

        private void CommitSection()
        {
            int section = this.CurrentSection;

            // Remove only the items this page loaded, leaving anything another
            // mod inserted while the menu was open untouched.
            for (int i = this.chest.Items.Count - 1; i >= 0; i--)
            {
                if (this.loadedItems.Contains(this.chest.Items[i]))
                    this.chest.Items.RemoveAt(i);
            }

            foreach (Item? item in this.slots)
            {
                if (item is null)
                    continue;

                item.modData[ModEntry.SectionKey] = section.ToString();
                if (this.chest.Items.Any(existing => ReferenceEquals(existing, item)))
                    continue;

                this.chest.Items.Add(item);
            }

            this.slots = EmptySlots();
            this.loadedItems.Clear();
        }

        private void SwitchSection(int season, int type)
        {
            if (season == this.seasonIndex && type == this.typeIndex)
                return;

            this.CommitSection();
            this.LoadSection(season * 4 + type, commitCurrent: false);
            Game1.playSound("smallSelect");
        }

        /// <summary>Format one or more page names, e.g. “春季作物”、“夏季作物”.</summary>
        private static string FormatSectionNames(IEnumerable<int> sections)
        {
            List<int> distinct = sections.Distinct().ToList();

            string separator = ModEntry.GetText("section.separator", ", ");
            string quote = ModEntry.GetText("section.quote", "\"{section}\"");
            List<string> names = distinct
                .Take(3)
                .Select(section => quote.Replace("{section}", ModEntry.GetSectionName(section)))
                .ToList();

            if (distinct.Count > 3)
                names.Add(ModEntry.GetText("section.more", "..."));

            return string.Join(separator, names);
        }

        /// <summary>Tell the player that one specific page can't take another stack.</summary>
        private static void ShowSectionFullMessage(int section)
        {
            Game1.showRedMessage(
                ModEntry.GetText("message.section-full", "{sections} is full.")
                    .Replace("{sections}", FormatSectionNames(new[] { section })));
        }

        /// <summary>Merge a stack into existing chest stacks; returns the number of items merged.</summary>
        private int MergeIntoExistingStacks(Item item)
        {
            int merged = 0;

            foreach (Item existing in this.chest.Items)
            {
                if (existing is null || !existing.canStackWith(item))
                    continue;

                int before = item.Stack;
                int excess = existing.addToStack(item);
                int added = before - excess;
                if (added <= 0)
                    continue;

                item.Stack -= added;
                merged += added;

                if (item.Stack <= 0)
                    break;
            }

            return merged;
        }


        private void DepositFromInventory(bool onlyCurrentPage)
        {
            this.CommitSection();

            int movedItems = 0;
            int skippedStacks = 0;
            bool boxFull = false;
            HashSet<int> fullSections = new();

            for (int i = Game1.player.Items.Count - 1; i >= 0; i--)
            {
                Item? item = Game1.player.Items[i];
                if (item is null || !SeedBoxSorter.IsStorable(item))
                    continue;

                // Every item keeps its own natural page. Deposit-all never
                // re-routes an item into a different tab.
                int section = SeedBoxSorter.Classify(item);
                if (onlyCurrentPage && section != this.CurrentSection)
                    continue;

                // Topping up an existing stack doesn't need a new cell, so it
                // is always allowed, even when the page is completely full.
                int merged = this.MergeIntoExistingStacks(item);
                movedItems += merged;

                if (item.Stack <= 0)
                {
                    Game1.player.Items[i] = null!;
                    continue;
                }

                if (this.chest.Items.Count >= ModEntry.TotalCapacity)
                {
                    boxFull = true;
                    skippedStacks++;
                    continue;
                }

                if (!SeedBoxSorter.HasRoomInSection(this.chest, section))
                {
                    // The page is full (12 x 4 cells used). Leave the stack in
                    // the backpack and report the page by its tab name.
                    fullSections.Add(section);
                    skippedStacks++;
                    continue;
                }

                item.modData[ModEntry.SectionKey] = section.ToString();
                this.chest.Items.Add(item);
                movedItems += item.Stack;
                Game1.player.Items[i] = null!;
            }

            this.LoadSection(this.CurrentSection, commitCurrent: false);

            if (movedItems > 0)
            {
                Game1.playSound("Ship");
                Game1.addHUDMessage(new HUDMessage(
                    ModEntry.I18n.Get("message.stored").ToString().Replace("{count}", movedItems.ToString()),
                    2));
            }

            if (boxFull)
            {
                Game1.showRedMessage(ModEntry.I18n.Get("message.box-full"));
            }
            else if (fullSections.Count > 0)
            {
                Game1.showRedMessage(
                    ModEntry.GetText("message.deposit-full", "{sections} is full; {count} stack(s) were not stored.")
                        .Replace("{sections}", FormatSectionNames(fullSections))
                        .Replace("{count}", skippedStacks.ToString()));
            }
            else if (movedItems <= 0)
            {
                Game1.showRedMessage(ModEntry.I18n.Get("message.nothing-to-store"));
            }
        }

        private void WithdrawCurrentPage()
        {
            int moved = 0;
            for (int i = 0; i < this.slots.Count; i++)
            {
                Item? item = this.slots[i];
                if (item is null)
                    continue;

                if (!Game1.player.addItemToInventoryBool(item))
                {
                    Game1.showRedMessage(ModEntry.I18n.Get("message.no-space"));
                    break;
                }

                this.slots[i] = null!;
                moved++;
            }

            this.CommitSection();
            this.LoadSection(this.CurrentSection, commitCurrent: false);

            if (moved > 0)
            {
                Game1.playSound("coin");
                Game1.addHUDMessage(new HUDMessage(
                    ModEntry.I18n.Get("message.withdrew").ToString().Replace("{count}", moved.ToString()),
                    2));
            }
        }

        private void SortCurrentBox()
        {
            this.CommitSection();
            SeedBoxSorter.SortChest(this.chest);
            this.LoadSection(this.CurrentSection, commitCurrent: false);
            Game1.playSound("Ship");
        }

        private void RefreshPage()
        {
            this.CommitSection();
            this.LoadSection(this.CurrentSection, commitCurrent: false);
        }

        private static int GetSlotIndex(InventoryMenu menu, int x, int y)
        {
            int column = (x - menu.xPositionOnScreen) / 64;
            int row = (y - menu.yPositionOnScreen) / 64;
            if (column < 0 || column >= 12 || row < 0 || row >= menu.rows)
                return -1;

            int index = row * 12 + column;
            return index < menu.actualInventory.Count ? index : -1;
        }

        private bool TryItemTransfer(int x, int y, bool wholeStack)
        {
            int viewIndex = GetSlotIndex(this.ItemsToGrabMenu, x, y);
            if (viewIndex < 0)
                viewIndex = this.ItemsToGrabMenu.getInventoryPositionOfClick(x, y);

            if (viewIndex >= 0 && viewIndex < this.slots.Count)
            {
                Item? item = this.slots[viewIndex];
                if (item is null)
                    return false;

                // Chests Anywhere disables the item highlighters while its chest
                // list or edit form is open; without this check a right-click
                // (which Chests Anywhere doesn't suppress) would still move items.
                if (!this.ItemsToGrabMenu.highlightMethod(item))
                    return false;

                this.WithdrawItem(item, viewIndex, wholeStack);
                return true;
            }

            int inventoryIndex = GetSlotIndex(this.inventory, x, y);
            if (inventoryIndex < 0)
                inventoryIndex = this.inventory.getInventoryPositionOfClick(x, y);

            if (inventoryIndex >= 0 && inventoryIndex < Game1.player.Items.Count)
            {
                Item? item = Game1.player.Items[inventoryIndex];
                if (item is null)
                    return false;

                if (!this.inventory.highlightMethod(item))
                    return false;

                if (!SeedBoxSorter.IsStorable(item))
                {
                    Game1.showRedMessage(ModEntry.I18n.Get("message.not-plantable"));
                    return true;
                }

                this.StoreItem(item, inventoryIndex, wholeStack);
                return true;
            }

            return false;
        }

        private void WithdrawItem(Item item, int slotIndex, bool wholeStack)
        {
            Item transfer = wholeStack ? item : item.getOne();
            if (!wholeStack)
                transfer.Stack = 1;

            // For a whole stack, remove it from the chest first so it can't be
            // re-added by the page commit if the player inventory accepts it.
            int chestIndex = wholeStack ? this.chest.Items.IndexOf(item) : -1;
            if (chestIndex >= 0)
                this.chest.Items.RemoveAt(chestIndex);

            int before = transfer.Stack;
            Item? leftover = Game1.player.addItemToInventory(transfer);
            int moved = before - (leftover?.Stack ?? 0);

            if (moved <= 0)
            {
                if (chestIndex >= 0)
                    this.chest.Items.Insert(chestIndex, item);

                Game1.showRedMessage(ModEntry.I18n.Get("message.no-space"));
                return;
            }

            if (wholeStack)
            {
                if (moved >= before)
                {
                    this.slots[slotIndex] = null!;
                }
                else
                {
                    this.slots[slotIndex] = leftover!;
                }
            }
            else
            {
                item.Stack -= moved;
                if (item.Stack <= 0)
                    this.slots[slotIndex] = null!;
            }

            this.RefreshPage();
            Game1.playSound("coin");
        }

        private void StoreItem(Item item, int inventoryIndex, bool wholeStack)
        {
            if (!SeedBoxSorter.IsStorable(item))
            {
                Game1.showRedMessage(ModEntry.I18n.Get("message.not-plantable"));
                return;
            }

            this.CommitSection();

            Item working = wholeStack ? item : item.getOne();
            if (!wholeStack)
                working.Stack = 1;

            int before = working.Stack;
            int moved = this.MergeIntoExistingStacks(working);
            int section = SeedBoxSorter.Classify(working);
            bool rejected = false;

            if (working.Stack > 0)
            {
                if (this.chest.Items.Count >= ModEntry.TotalCapacity)
                {
                    Game1.showRedMessage(ModEntry.I18n.Get("message.box-full"));
                    rejected = true;
                }
                else if (!SeedBoxSorter.HasRoomInSection(this.chest, section))
                {
                    // The item's own page already uses all 12 x 4 cells. Keep
                    // it in the backpack; never push it into another tab.
                    ShowSectionFullMessage(section);
                    rejected = true;
                }
                else
                {
                    working.modData[ModEntry.SectionKey] = section.ToString();
                    this.chest.Items.Add(working);
                    moved += working.Stack;
                }
            }

            if (moved <= 0)
            {
                if (!rejected)
                    Game1.showRedMessage(ModEntry.I18n.Get("message.full"));

                this.RefreshPage();
                return;
            }

            if (wholeStack)
            {
                Game1.player.Items[inventoryIndex] = moved >= before ? null! : working;
            }
            else
            {
                item.Stack -= moved;
                if (item.Stack <= 0)
                    Game1.player.Items[inventoryIndex] = null!;
            }

            this.RefreshPage();
            Game1.playSound("Ship");
        }

        private bool TryShiftClick(int x, int y)
        {
            if (this.heldItem is not null)
                return false;

            // Shift + click a chest slot: move it straight to the backpack.
            int viewIndex = this.ItemsToGrabMenu.getInventoryPositionOfClick(x, y);
            if (viewIndex >= 0 && viewIndex < this.slots.Count)
            {
                Item? item = this.slots[viewIndex];
                if (item is null)
                    return false;

                if (Game1.player.addItemToInventoryBool(item))
                {
                    this.slots[viewIndex] = null!;
                    Game1.playSound("coin");
                }
                else
                {
                    Game1.showRedMessage(ModEntry.I18n.Get("message.no-space"));
                }

                return true;
            }

            // Shift + click a backpack slot: move it into this page.
            int inventoryIndex = GetSlotIndex(this.inventory, x, y);
            if (inventoryIndex < 0)
                inventoryIndex = this.inventory.getInventoryPositionOfClick(x, y);

            if (inventoryIndex >= 0 && inventoryIndex < Game1.player.Items.Count)
            {
                Item? item = Game1.player.Items[inventoryIndex];
                if (item is null)
                    return false;

                this.MergeIntoExistingStacks(item);
                if (item.Stack <= 0)
                {
                    Game1.player.Items[inventoryIndex] = null!;
                    Game1.playSound("coin");
                    return true;
                }

                int free = this.slots.FindIndex(slot => slot is null);
                if (free < 0)
                {
                    Game1.showRedMessage(ModEntry.I18n.Get("message.full"));
                    return true;
                }

                Game1.player.Items[inventoryIndex] = null!;
                this.slots[free] = item;
                Game1.playSound("coin");
                return true;
            }

            return false;
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.upperRightCloseButton?.containsPoint(x, y) == true)
            {
                this.exitThisMenu();
                return;
            }

            foreach (ClickableComponent button in this.seasonButtons)
            {
                if (button.containsPoint(x, y))
                {
                    int index = int.Parse(button.name.Replace("season-", ""));
                    this.SwitchSection(index, this.typeIndex);
                    return;
                }
            }

            foreach (ClickableComponent button in this.typeButtons)
            {
                if (button.containsPoint(x, y))
                {
                    int index = int.Parse(button.name.Replace("type-", ""));
                    this.SwitchSection(this.seasonIndex, index);
                    return;
                }
            }

            foreach (ClickableComponent button in this.footerButtons)
            {
                if (!button.containsPoint(x, y))
                    continue;

                switch (button.name)
                {
                    case "store-all":
                        this.DepositFromInventory(onlyCurrentPage: false);
                        break;
                    case "store-page":
                        this.DepositFromInventory(onlyCurrentPage: true);
                        break;
                    case "withdraw":
                        this.WithdrawCurrentPage();
                        break;
                    case "sort":
                        this.SortCurrentBox();
                        break;
                }

                return;
            }

            if (this.TryItemTransfer(x, y, wholeStack: true))
                return;

            base.receiveLeftClick(x, y, playSound);
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (this.TryItemTransfer(x, y, wholeStack: false))
                return;

            base.receiveRightClick(x, y, playSound);
        }

        public override void performHoverAction(int x, int y)
        {
            this.hoverSeason = -1;
            for (int i = 0; i < this.seasonButtons.Count; i++)
            {
                if (this.seasonButtons[i].containsPoint(x, y))
                {
                    this.hoverSeason = i;
                    break;
                }
            }

            this.hoverType = -1;
            for (int i = 0; i < this.typeButtons.Count; i++)
            {
                if (this.typeButtons[i].containsPoint(x, y))
                {
                    this.hoverType = i;
                    break;
                }
            }

            this.hoverFooter = -1;
            for (int i = 0; i < this.footerButtons.Count; i++)
            {
                if (this.footerButtons[i].containsPoint(x, y))
                {
                    this.hoverFooter = i;
                    break;
                }
            }

            this.ItemsToGrabMenu.performHoverAction(x, y);
            this.inventory.performHoverAction(x, y);
        }

        public override void draw(SpriteBatch b)
        {
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.72f);


            // One continuous panel behind the header labels, season column,
            // item page and the three action buttons.
            // Header: "种子箱" in the top-left cell, category tabs to its right.
            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                this.titleRect.X,
                this.headerY,
                this.titleRect.Width,
                50,
                Color.White,
                1f,
                true);

            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                this.gridRect.X,
                this.headerY,
                this.gridRect.Width,
                50,
                Color.White,
                1f,
                true);

            this.DrawHeaderCell(b, this.titleRect, ModEntry.I18n.Get("item.name"));

            // Season sidebar.
            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                this.sidebarRect.X,
                this.sidebarRect.Y,
                this.sidebarRect.Width,
                this.sidebarRect.Height,
                Color.White,
                1f,
                true);

            string[] seasonKeys = { "season.spring", "season.summer", "season.fall", "season.winter", "season.cross" };
            for (int i = 0; i < this.seasonButtons.Count; i++)
            {
                this.DrawSeasonButton(
                    b,
                    this.seasonButtons[i].bounds,
                    ModEntry.I18n.Get(seasonKeys[i]),
                    selected: i == this.seasonIndex,
                    hovered: i == this.hoverSeason);
            }

            // Tabs: exactly the same width as the 12-column page below.
            string[] typeKeys = { "type.crop", "type.fruit-tree", "type.bush", "type.flower" };
            for (int i = 0; i < this.typeButtons.Count; i++)
            {
                this.DrawTab(
                    b,
                    this.typeButtons[i].bounds,
                    ModEntry.I18n.Get(typeKeys[i]),
                    selected: i == this.typeIndex,
                    hovered: i == this.hoverType,
                    drawLeftSeparator: i > 0);
            }

            // One background image for the four item rows (and only them).
            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                this.gridRect.X - 8,
                this.gridRect.Y - 8,
                this.gridRect.Width + 16,
                this.gridRect.Height + 16,
                Color.White,
                1f,
                true);

            this.ItemsToGrabMenu.draw(b);

            // Storage shortcuts, kept above the backpack so both views remain
            // visible at the same time.
            string[] footerKeys = { "button.store-all", "button.store-page", "button.withdraw", "button.sort" };
            for (int i = 0; i < this.footerButtons.Count; i++)
            {
                this.DrawActionButton(
                    b,
                    this.footerButtons[i].bounds,
                    ModEntry.I18n.Get(footerKeys[i]),
                    hovered: i == this.hoverFooter);
            }

            // Separate backpack panel below the seed box.
            Game1.drawDialogueBox(
                this.bottomPanelRect.X,
                this.bottomPanelRect.Y,
                this.bottomPanelRect.Width,
                this.bottomPanelRect.Height,
                false,
                true);

            // Backdrop sized to the full 12 x 3 inventory, with padding.
            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                this.playerRect.X - 16,
                this.playerRect.Y - 16,
                this.playerRect.Width + 32,
                this.playerRect.Height + 32,
                Color.White,
                1f,
                true);

            this.inventory.draw(b);
            this.upperRightCloseButton?.draw(b);

            // Chests Anywhere anchors its own side buttons to the vanilla OK
            // button, so draw it when the integration is active instead of
            // leaving an invisible clickable area next to the panel.
            if (ModEntry.ChestsAnywhereLoaded)
                this.okButton?.draw(b);

            if (this.heldItem is not null)
            {
                this.heldItem.drawInMenu(
                    b,
                    new Vector2(Game1.getMouseX(), Game1.getMouseY()),
                    1f,
                    1f,
                    0.9f,
                    StackDrawType.Draw,
                    Color.White,
                    false);
            }

            this.drawMouse(b);
        }

        private static void DrawBorder(SpriteBatch b, Rectangle bounds, Color color)
        {
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), color);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), color);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, 2, bounds.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.Right - 2, bounds.Y, 2, bounds.Height), color);
        }

        private void DrawHeaderCell(SpriteBatch b, Rectangle bounds, string text)
        {
            DrawBorder(b, bounds, Color.Black * 0.45f);

            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(
                b,
                text,
                Game1.smallFont,
                new Vector2(bounds.Center.X - size.X / 2f, bounds.Center.Y - size.Y / 2f),
                Color.White);
        }

        private void DrawSeasonButton(SpriteBatch b, Rectangle bounds, string text, bool selected, bool hovered)
        {
            Color overlay = selected
                ? new Color(92, 141, 70) * 0.85f
                : hovered
                    ? new Color(205, 183, 133) * 0.45f
                    : Color.Transparent;

            if (overlay.A > 0)
            {
                Rectangle fillBounds = new Rectangle(bounds.X + 3, bounds.Y + 3, bounds.Width - 6, bounds.Height - 6);
                b.Draw(Game1.staminaRect, fillBounds, overlay);
            }

            DrawBorder(b, bounds, Color.Black * 0.45f);

            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(
                b,
                text,
                Game1.smallFont,
                new Vector2(bounds.Center.X - size.X / 2f, bounds.Center.Y - size.Y / 2f),
                selected ? Color.White : Game1.textColor);
        }

        private void DrawActionButton(SpriteBatch b, Rectangle bounds, string text, bool hovered)
        {
            IClickableMenu.drawTextureBox(
                b,
                Game1.menuTexture,
                new Rectangle(0, 256, 60, 60),
                bounds.X,
                bounds.Y,
                bounds.Width,
                bounds.Height,
                hovered ? Color.Wheat : Color.White,
                1f,
                true);

            DrawBorder(b, bounds, Color.Black * 0.5f);

            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(
                b,
                text,
                Game1.smallFont,
                new Vector2(bounds.Center.X - size.X / 2f, bounds.Center.Y - size.Y / 2f),
                Game1.textColor);
        }

        private void DrawButton(SpriteBatch b, Rectangle bounds, string text, bool selected, bool hovered)
        {
            Color fill = selected
                ? new Color(92, 141, 70)
                : hovered
                    ? new Color(205, 183, 133)
                    : new Color(166, 142, 98);

            b.Draw(Game1.staminaRect, bounds, fill);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), Color.Black * 0.35f);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), Color.Black * 0.35f);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.X, bounds.Y, 2, bounds.Height), Color.Black * 0.35f);
            b.Draw(Game1.staminaRect, new Rectangle(bounds.Right - 2, bounds.Y, 2, bounds.Height), Color.Black * 0.35f);

            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(
                b,
                text,
                Game1.smallFont,
                new Vector2(bounds.Center.X - size.X / 2f, bounds.Center.Y - size.Y / 2f),
                selected ? Color.White : Game1.textColor);
        }

        private void DrawTab(SpriteBatch b, Rectangle bounds, string text, bool selected, bool hovered, bool drawLeftSeparator)
        {
            Color fill = selected
                ? new Color(92, 141, 70) * 0.85f
                : hovered
                    ? new Color(210, 188, 138) * 0.45f
                    : Color.Transparent;

            if (fill.A > 0)
            {
                Rectangle fillBounds = new Rectangle(bounds.X + 3, bounds.Y + 3, bounds.Width - 6, bounds.Height - 6);
                b.Draw(Game1.staminaRect, fillBounds, fill);
            }

            DrawBorder(b, bounds, Color.Black * 0.45f);

            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(
                b,
                text,
                Game1.smallFont,
                new Vector2(bounds.Center.X - size.X / 2f, bounds.Center.Y - size.Y / 2f),
                selected ? Color.White : Game1.textColor);
        }

        protected override void cleanupBeforeExit()
        {
            this.CommitSection();
            SeedBoxSorter.SortChest(this.chest);
            base.cleanupBeforeExit();
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.SetupLayout();
        }
    }
}
