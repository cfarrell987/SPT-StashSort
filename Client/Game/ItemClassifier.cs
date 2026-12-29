using System.Linq;
using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT;
using EFT.UI;
using StashSort.Core;

namespace StashSort.Game
{
    internal static class ItemClassifier
    {
        private const int MaxChainSteps = 64;

        // All ids verified against SPT 5.0 (client 1.3.5) items.json.
        private const string SimpleContainer = "5795f317245977243854e041";
        private const string LockableContainer = "5671435f4bdc2d96058b4569";
        private const string Key = "543be5e94bdc2df1348b4568";
        // The brief listed 543be5dd4bdc2df15c8b4569 (not a template); Money is ...deb348b4569.
        private const string Money = "543be5dd4bdc2deb348b4569";
        private const string Info = "5448ecbe4bdc2d60728b4568";
        private const string Stimulator = "5448f3a64bdc2d60728b456a";
        private const string Meds = "543be5664bdc2dd4348b4569";
        private const string Food = "5448e8d04bdc2ddf718b4569";
        private const string Drink = "5448e8d64bdc2dce718b4568";
        private const string AmmoBox = "543be5cb4bdc2deb348b4568";
        private const string Ammo = "5485a8684bdc2da71d8b4567";
        private const string Magazine = "5448bc234bdc2d3c308b4569";
        private const string Weapon = "5422acb9af1c889c16000029";
        private const string ArmorPlate = "644120aa86ffbe10ee032b6f";
        private const string Armor = "5448e54d4bdc2dcc718b4568";
        private const string Vest = "5448e5284bdc2dcb718b4567";
        private const string Backpack = "5448e53e4bdc2d60728b4567";
        private const string Headwear = "5a341c4086f77401f2541505";
        private const string Mod = "5448fe124bdc2da5018b4567";
        private const string ArmoredEquipment = "57bef4c42459772e8d35a53b";
        private const string BarterItem = "5448eb774bdc2d0a728b4567";
        private const string SpecItem = "5447e0e74bdc2d3c308b4567";
        // Equipment is the root of ArmoredEquipment, Headphones and ArmBand.
        private const string Equipment = "543be5f84bdc2dd4348b456a";
        private const string Knife = "5447e1d04bdc2dff2f8b4567";
        private const string ThrowWeap = "543be6564bdc2df4348b4568";
        private const string Map = "567849dd4bdc2d150f8b456e";
        private const string Flyer = "6759673c76e93d8eb20b2080";
        private const string RandomLootContainer = "62f109593b54472778797866";

        public static Category Classify(Item item)
        {
            if (item == null)
                return Category.Other;

            if (CaseTypes.TypeOf(item.TemplateId.ToString()) != null)
                return Category.Containers;

            foreach (var id in TemplateChain(item))
            {
                var c = FromTemplateId(id);
                if (c.HasValue)
                    return c.Value;
            }
            return Category.Other;
        }

        /// <summary>Template ids from the item's own template up to the root (bounded walk).</summary>
        private static IEnumerable<string> TemplateChain(Item item)
        {
            var template = item?.Template;
            for (int i = 0; template != null && i < MaxChainSteps; i++)
            {
                yield return template._id.ToString();
                template = template.Parent;
            }
        }

        // Order matters only where one id is an ancestor of another and both are listed
        // (e.g. Stimulator under Meds, ArmorPlate/Armor/Headwear under ArmoredEquipment);
        // the walk goes child -> root, so the most specific listed id wins.
        private static Category? FromTemplateId(string id)
        {
            switch (id)
            {
                case SimpleContainer:
                case LockableContainer: return Category.Containers;
                case Key: return Category.Keys;
                case Money: return Category.Money;
                case Info:
                case Map:
                case Flyer: return Category.Info; // posters; the Documents case treats them as info
                case RandomLootContainer: return Category.Crates; // sealed weapon cases, gifts
                case Stimulator: return Category.Stims;
                case Meds: return Category.Meds;
                case Food:
                case Drink: return Category.Provisions;
                case AmmoBox: return Category.AmmoBoxes;
                case Ammo: return Category.Ammo;
                case Magazine: return Category.Magazines;
                case Weapon:
                case Knife:
                case ThrowWeap: return Category.Weapons;
                case ArmorPlate: return Category.Plates;
                case Armor: return Category.Armor;
                case Vest: return Category.Rigs;
                case Backpack: return Category.Backpacks;
                case Headwear: return Category.Headwear;
                case Mod: return Category.WeaponParts;
                case ArmoredEquipment:
                case Equipment: return Category.Gear;
                case BarterItem: return Category.Barter;
                case SpecItem: return Category.Special;
                default: return null;
            }
        }

        /// <summary>Whether the item's template descends from SimpleContainer or LockableContainer (stash cases).</summary>
        public static bool HasContainerBase(Item item)
        {
            foreach (var id in TemplateChain(item).Skip(1))
            {
                if (id == SimpleContainer || id == LockableContainer)
                    return true;
            }
            return false;
        }

        /// <summary>Whether the item is a throwable (grenade): its template descends from ThrowWeap.</summary>
        public static bool IsThrowable(Item item)
        {
            foreach (var id in TemplateChain(item))
            {
                if (id == ThrowWeap)
                    return true;
            }
            return false;
        }

        public static SortItem ToSortItem(Item item, bool fixedItem)
        {
            var category = Classify(item);
            var size = item.CalculateCellSize();
            var shortName = item.ShortName.Localized();
            var name = string.IsNullOrEmpty(shortName) || shortName == item.ShortName
                ? item.Name.Localized()
                : shortName;
            return new SortItem
            {
                Id = item.Id.ToString(),
                TemplateId = item.TemplateId.ToString(),
                Name = name,
                Category = category,
                IsContainer = category == Category.Containers,
                Width = size.X,
                Height = size.Y,
                Fir = item.SpawnedInSession,
                QuestNeeded = false,
                Fixed = fixedItem,
            };
        }
    }
}
