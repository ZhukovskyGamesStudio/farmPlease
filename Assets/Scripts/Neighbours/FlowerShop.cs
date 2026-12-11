using System;
using System.Collections.Generic;
using System.Linq;
using Expeditions;
using Managers;
using Tables;
using UnityEngine;

namespace Neighbours {
    [Serializable]
    public class FlowerShopSaveData {
        /// <summary>Friendship flowers to spend.</summary>
        public int Flowers;

        public int TotalFlowers;
        public List<string> Owned = new();

        /// <summary>Help given to other farms, for the helper badge.</summary>
        public int HelpGiven;
    }

    public class ShopItem {
        public string Id, Sprite;
        public string NameRu, NameEn, DescRu, DescEn;
        public int Price;

        /// <summary>Bought once and kept (decor, upgrades) or bought again and again.</summary>
        public bool Permanent;

        public Action Apply;
    }

    /// <summary>
    /// The flower shop: friendship flowers grown by neighbours buy things that tie the farm to other players.
    /// Opens after the first friendship flower is picked.
    /// </summary>
    public static class FlowerShop {
        public static event Action OnChanged;

        private static FlowerShopSaveData Save {
            get {
                GameSaveProfile save = SaveLoadManager.CurrentSave;
                save.FlowerShop ??= new FlowerShopSaveData();
                return save.FlowerShop;
            }
        }

        public static int Flowers => SaveLoadManager.CurrentSave == null ? 0 : Save.Flowers;
        public static int TotalFlowers => SaveLoadManager.CurrentSave == null ? 0 : Save.TotalFlowers;
        public static bool IsOpen => TotalFlowers > 0;
        public static bool Owns(string id) => SaveLoadManager.CurrentSave != null && Save.Owned.Contains(id);

        public static readonly List<ShopItem> Items = new() {
            new ShopItem {
                Id = "bouquet", Sprite = "shop_bouquet", Price = 3,
                NameRu = "Букет бодрости", NameEn = "Pep bouquet",
                DescRu = "Полная батарея прямо сейчас. Соседи плохого не посоветуют.",
                DescEn = "A full battery right now. Neighbours know best.",
                Apply = () => {
                    Energy.Instance.RestoreEnergy(Energy.MAX_ENERGY);
                    UI.UIHud.Instance.SetBattery(SaveLoadManager.CurrentSave.Energy);
                }
            },
            new ShopItem {
                Id = "seeds", Sprite = "shop_seeds", Price = 4,
                NameRu = "Семена от соседей", NameEn = "Neighbour seeds",
                DescRu = "3 пакета самых редких семян, что у тебя открыты.",
                DescEn = "3 packs of the rarest seeds you have unlocked.",
                Apply = () => {
                    List<Crop> crops = CropsTable.CropsTypes.Where(c => c != Crop.Weed && c != Crop.None && UnlockableUtils.HasUnlockable(c)).ToList();
                    Crop rare = crops.Count == 0 ? Crop.Tomato : crops.OrderByDescending(c => CropsTable.CropByType(c).Rarity).First();
                    InventoryManager.Instance.AddSeed(rare, 3);
                    HudToast.Show(ExpeditionsUtils.L("Семена: ", "Seeds: ") + ExpeditionsUtils.CropName(rare) + " x3");
                }
            },
            new ShopItem {
                Id = "pocket", Sprite = "shop_backpack", Price = 8, Permanent = true,
                NameRu = "Боковой карман", NameEn = "Side pocket",
                DescRu = "Пришить к рюкзаку бота: каждый поход приносит ещё одну находку.",
                DescEn = "Sewn onto the bot's backpack: every trip brings one more find.",
            },
            new ShopItem {
                Id = "mailbox", Sprite = "shop_mailbox", Price = 5, Permanent = true,
                NameRu = "Почтовый ящик", NameEn = "Mailbox",
                DescRu = "Встаёт у дома. В нём хранятся имена всех, кто тебе помогал.",
                DescEn = "Stands by the house. Keeps the names of everyone who helped you.",
            },
            new ShopItem {
                Id = "flamingo", Sprite = "shop_flamingo", Price = 6, Permanent = true,
                NameRu = "Фламинго", NameEn = "Flamingo",
                DescRu = "Розовый, пластиковый, бесполезный. Соседи обзавидуются.",
                DescEn = "Pink, plastic, useless. The neighbours will be so jealous.",
            },
            new ShopItem {
                Id = "gnome", Sprite = "shop_gnome", Price = 10, Permanent = true,
                NameRu = "Садовый гном", NameEn = "Garden gnome",
                DescRu = "Овощетяне считают его богом. Это не точно.",
                DescEn = "The Vegetablians think he is a god. Unconfirmed.",
            },
        };

        public static void AddFlowers(int amount) {
            bool wasOpen = IsOpen;
            Save.Flowers = Math.Max(0, Save.Flowers + amount);
            if (amount > 0) {
                Save.TotalFlowers += amount;
            }

            OnChanged?.Invoke();
            if (!wasOpen && IsOpen) {
                HudToast.Show(ExpeditionsUtils.L("Открылся цветочный магазин!", "The flower shop is open!"));
                ExpeditionsUtils.Log("flower_shop_open");
            }

            Story.StoryManager.Trigger("flowers");
        }

        public static bool CanBuy(ShopItem item) => Save.Flowers >= item.Price && !(item.Permanent && Owns(item.Id));

        public static bool Buy(ShopItem item) {
            if (!CanBuy(item)) {
                return false;
            }

            Save.Flowers -= item.Price;
            if (item.Permanent) {
                Save.Owned.Add(item.Id);
            }

            item.Apply?.Invoke();
            ExpeditionsUtils.Log("flower_buy", item.Id);
            SaveLoadManager.SaveGame();
            OnChanged?.Invoke();
            return true;
        }

        public static void CountHelpGiven() {
            Save.HelpGiven++;
        }

        /// <summary>Names of neighbours who helped, newest first, for the mailbox.</summary>
        public static List<string> Helpers {
            get {
                GameSaveProfile save = SaveLoadManager.CurrentSave;
                save.HelpersSeen ??= new List<string>();
                return save.HelpersSeen;
            }
        }

        public static void RememberHelper(string name) {
            List<string> helpers = Helpers;
            helpers.Remove(name);
            helpers.Insert(0, name);
            if (helpers.Count > 20) {
                helpers.RemoveAt(helpers.Count - 1);
            }
        }

        public static void ResetAll() {
            Save.Flowers = 0;
            Save.TotalFlowers = 0;
            Save.Owned.Clear();
            OnChanged?.Invoke();
        }
    }
}
