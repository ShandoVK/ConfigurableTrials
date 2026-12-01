using RoR2;
using RoR2.UI;
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using IL.RoR2.Items;

namespace ConfigurableTrialPlugin
{
    public partial class ConfigurableTrials
    {
        private static string currentTrial;
        private static bool trialRentalGrant;
        private static readonly HashSet<string> hexBlacklist = new HashSet<string>
        {
            "OutOfTPRadius", "HexMountain", "ITEM_CURSEEXODUS", "ITEM_CURSECONVERGENCE"
        };

        private static bool IsTrialSelector(PickupPickerPanel panel, PickupPickerController.Option[] options)
        {
            var controller = panel.pickerController;
            if (!controller)
                return false;

            if (!controller.name.StartsWith("TrialPotentialInitialPickup"))
                return false;

            return IsRentalSelector(options);
        }

        private static int GetColumnCount(int itemCount)
        {
            if (itemCount <= itemsDisplay)
                return itemsRowBase;

            int extra = Mathf.CeilToInt((itemCount - itemsDisplay) / (float)rowExpandThreshold);
            return Mathf.Min(itemsRowBase + extra, expandLimit);
        }

        private static bool IsRentalSelector(PickupPickerController.Option[] options)
        {
            foreach (var opt in options)
            {
                var def = PickupCatalog.GetPickupDef(opt.pickup.pickupIndex);
                if (def == null || def.itemIndex == ItemIndex.None)
                    return false;

                var item = ItemCatalog.GetItemDef(def.itemIndex);
                if (!item || !item.tags.Contains(ItemTag.CanBeRental))
                    return false;
            }
            return true;
        }

        // btw i hate scrollbars
        private static void HideScrollbar(ScrollRect scroll)
        {
            if (!scroll)
                return;

            if (scroll.verticalScrollbar)
                scroll.verticalScrollbar.gameObject.SetActive(false);

            scroll.verticalScrollbar = null;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        private static RectTransform FindViewport(GridLayoutGroup grid)
        {
            var rectMask = grid.GetComponentInParent<RectMask2D>();
            if (rectMask)
                return rectMask.rectTransform;

            var mask = grid.GetComponentInParent<Mask>();
            if (mask)
                return mask.rectTransform;

            var scroll = grid.GetComponentInParent<ScrollRect>();
            if (scroll && scroll.viewport)
                return scroll.viewport;

            return scroll ? scroll.transform as RectTransform : null;
        }

        private void PickupPickerPanel_SetPickupOptions(On.RoR2.UI.PickupPickerPanel.orig_SetPickupOptions orig, PickupPickerPanel self, PickupPickerController.Option[] options)
        {
            orig(self, options);

            if (options == null || options.Length <= itemsDisplay || !IsTrialSelector(self, options))
                return;

            var grid = self.GetComponentInChildren<GridLayoutGroup>(true);
            if (!grid)
                return;

            var original = (Vector2)originalItemSizes.GetValue(grid, g => g.cellSize);
            float spacing = grid.spacing.x;
            HideScrollbar(grid.GetComponentInParent<ScrollRect>());
            var viewport = FindViewport(grid);
            if (viewport)
                LayoutRebuilder.ForceRebuildLayoutImmediate(viewport);

            float available = viewport ? viewport.rect.width - grid.padding.horizontal : 0f;
            float vanillaWidth = original.x * itemsRowBase + spacing * (itemsRowBase - 1);
            if (available < vanillaWidth)
                available = vanillaWidth + original.x * 0.4f;

            int columns = GetColumnCount(options.Length);
            float cell = (available - spacing * (columns - 1)) / columns;
            if (cell < minItemSize)
            {
                columns = Mathf.Max(itemsRowBase, Mathf.FloorToInt((available + spacing) / (minItemSize + spacing)));
                cell = (available - spacing * (columns - 1)) / columns;
            }

            cell = Mathf.Min(cell, original.x);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(cell, cell * (original.y / original.x));
            LayoutRebuilder.ForceRebuildLayoutImmediate(grid.transform as RectTransform);
        }

        private static void ItemCatalog_SetItemDefs(On.RoR2.ItemCatalog.orig_SetItemDefs orig, ItemDef[] newItemDefs)
        {
            foreach (var def in newItemDefs)
            {
                if (!def)
                    continue;

                // be nice
                if (def.tier == ItemTier.Hex)
                {
                    if (def.tags != null && def.tags.Contains(ItemTag.CanBeRental))
                        def.tags = def.tags.Where(t => t != ItemTag.CanBeRental).ToArray();
                    continue;
                }

                if (def.hidden || !def.canRemove || def.isConsumed)
                    continue;
                if (!IsRentalTier(def) || def.tags.Contains(ItemTag.CanBeRental))
                    continue;

                def.tags = def.tags.Append(ItemTag.CanBeRental).ToArray();
            }
            orig(newItemDefs);
        }

        private static bool IsRentalTier(ItemDef def)
        {
            if (def.tags == null)
                def.tags = Array.Empty<ItemTag>();

            if (vanillaTiers.Contains(def.tier))
                return true;

            var tierDef = ItemTierCatalog.GetItemTierDef(def.tier);
            return tierDef && customTiers.Contains(tierDef.name);
        }

        private void TrialVariantEventRelay_OnVariantChosen(On.RoR2.TrialVariantEventRelay.orig_OnVariantChosen orig, TrialVariantEventRelay self)
        {
            currentTrial = self.customName;
            trialRentalGrant = false;
            try
            {
                orig(self);

                if (NetworkServer.active && !trialRentalGrant && trialStartItems.ContainsKey(self.customName))
                    GrantConfigItems(self.customName, TeamIndex.Player, true, true);

                GrantRandomHexes();
            }

            finally
            {
                currentTrial = null;
            }
        }

        private static List<(ItemIndex item, int count)> ParseItems(string raw, string label)
        {
            var result = new List<(ItemIndex item, int count)>();
            if (string.IsNullOrWhiteSpace(raw))
                return result;

            foreach (var part in raw.Split(','))
            {
                var trimmed = part.Trim();
                if (trimmed.Length == 0)
                    continue;

                var bits = trimmed.Split(':');
                var name = bits[0].Trim();

                int count = 1;
                if (bits.Length > 1 && !string.IsNullOrWhiteSpace(bits[1]) && !int.TryParse(bits[1].Trim(), out count))
                    continue;

                var idx = ItemCatalog.FindItemIndex(name);
                if (idx == ItemIndex.None)
                    continue;

                var itemDef = ItemCatalog.GetItemDef(idx);
                if (itemDef.requiredExpansion && (!Run.instance || !Run.instance.IsExpansionEnabled(itemDef.requiredExpansion)))
                    continue;

                if (count < 1)
                    continue;

                result.Add((idx, count));
            }
            return result;
        }

        private void GrantItemsToTeam_GrantItemsServer(On.RoR2.GrantItemsToTeam.orig_GrantItemsServer orig, GrantItemsToTeam self)
        {
            if (!NetworkServer.active || currentTrial == null || !trialStartItems.ContainsKey(currentTrial) || !enableCustomStartItems.Value)
            {
                orig(self);
                return;
            }

            trialRentalGrant = true;
            GrantConfigItems(currentTrial, self.affectedTeam, self.playerControlledOnly, self.isPickup);
        }

        private static void GrantConfigItems(string variant, TeamIndex team, bool playerOnly, bool isPickup)
        {
            if (!enableCustomStartItems.Value)
                return;

            var items = ParseItems(trialStartItems[variant].Value, variant);
            if (items.Count == 0)
                return;

            GiveRentedItems(team, playerOnly, isPickup, items);
        }

        private static List<ItemIndex> GetHexList()
        {
            if (hexList != null)
                return hexList;

            var pool = new List<ItemIndex>();
            foreach (var index in ItemCatalog.allItems)
            {
                var def = ItemCatalog.GetItemDef(index);
                if (!def || def.tier != ItemTier.Hex || hexBlacklist.Contains(def.name))
                    continue;

                pool.Add(index);
            }

            if (pool.Count > 0)
                hexList = pool;

            return pool;
        }

        private static void GrantRandomHexes()
        {
            if (!enableDebuff.Value || !NetworkServer.active || !Run.instance)
                return;

            var pool = GetHexList()
                .Where(idx =>
                {
                    var def = ItemCatalog.GetItemDef(idx);
                    return !def.requiredExpansion || Run.instance.IsExpansionEnabled(def.requiredExpansion);
                })
                .ToList();

            if (pool.Count == 0)
                return;

            int interval = rewardMilestone.Value;
            bool milestone = interval > 0 && (trialsCompleted + 1) % interval == 0;

            var rng = new Xoroshiro128Plus(Run.instance.treasureRng.nextUlong);
            int count = milestone ? rng.RangeInt(3, 6) : rng.RangeInt(1, 4);

            var stacks = new Dictionary<ItemIndex, int>();
            for (int i = 0; i < count; i++)
            {
                var pick = rng.NextElementUniform(pool);
                stacks[pick] = stacks.TryGetValue(pick, out var n) ? n + 1 : 1;
            }

            // be evil
            GiveRentedItems(TeamIndex.Player, true, true, stacks.Select(kv => (kv.Key, kv.Value)));
        }

        private static void GiveRentedItems(TeamIndex team, bool playerOnly, bool firePickupEvent, IEnumerable<(ItemIndex item, int count)> items)
        {
            foreach (var master in CharacterMaster.readOnlyInstancesList)
            {
                if (!master || master.teamIndex != team)
                    continue;
                if (playerOnly && !master.playerCharacterMasterController)
                    continue;

                var body = master.GetBody();
                foreach (var (item, count) in items)
                {
                    master.inventory.GiveItemRented(item, count);
                    if (firePickupEvent && body)
                        GlobalEventManager.OnCharacterPickupItem(body, PickupCatalog.FindPickupIndex(item), count);
                }
            }
        }
    }
}
