using Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Expeditions {
    /// <summary>
    /// Materials from trips and the bases they build. A base stands in its region: every trip there drops off
    /// the base's input materials and brings back what the base made.
    /// </summary>
    public static class ExpeditionBases {
        public const string MATERIAL_PREFIX = "mat:";
        public const string NOTE = "note";

        private static ExpeditionsSaveData Save => ExpeditionsUtils.Save;

        public static event Action OnChanged;

        #region Materials

        public static bool IsMaterial(string lootType) => lootType != null && lootType.StartsWith(MATERIAL_PREFIX);
        public static string MaterialId(string lootType) => lootType.Substring(MATERIAL_PREFIX.Length);

        public static int Count(string id) => Save.Materials.Find(m => m.Id == id)?.Amount ?? 0;

        public static void Add(string id, int amount) {
            ItemAmount item = Save.Materials.Find(m => m.Id == id);
            if (item == null) {
                item = new ItemAmount { Id = id };
                Save.Materials.Add(item);
            }

            item.Amount = Math.Max(0, item.Amount + amount);
            OnChanged?.Invoke();
        }

        public static bool Has(List<ItemAmount> cost) => cost.All(c => Count(c.Id) >= c.Amount);

        public static void Spend(List<ItemAmount> cost) {
            foreach (ItemAmount c in cost) {
                Add(c.Id, -c.Amount);
            }
        }

        public static Sprite MaterialIcon(string id) {
            MaterialConfig config = ExpeditionsConfig.Instance.Material(id);
            return Gen.Sprite(config?.Sprite ?? "mat_stone");
        }

        public static string MaterialName(string id) {
            MaterialConfig config = ExpeditionsConfig.Instance.Material(id);
            return config == null ? id : ExpeditionsUtils.L(config.NameRu, config.NameEn);
        }

        public static string CostText(List<ItemAmount> cost) =>
            string.Join("  ", cost.Select(c =>
                $"<color={(Count(c.Id) >= c.Amount ? "#8fde5d" : "#e05a5a")}>{MaterialName(c.Id)} {Count(c.Id)}/{c.Amount}</color>"));

        #endregion

        #region Bases

        public static BaseState State(string region) => Save.Bases.Find(b => b.Region == region);
        public static int Level(string region) => State(region)?.Level ?? 0;

        public static BaseLevelConfig NextLevel(RegionConfig region) {
            int level = Level(region.Id);
            return region.Base?.Levels != null && level < region.Base.Levels.Count ? region.Base.Levels[level] : null;
        }

        public static bool HasBaseConfig(RegionConfig region) => region.Base != null && !string.IsNullOrEmpty(region.Base.Id);

        public static bool CanBuild(RegionConfig region) {
            BaseLevelConfig next = NextLevel(region);
            return next != null && Has(next.Cost);
        }

        public static void Build(RegionConfig region) {
            BaseLevelConfig next = NextLevel(region);
            if (next == null || !Has(next.Cost)) {
                return;
            }

            Spend(next.Cost);
            BaseState state = State(region.Id);
            if (state == null) {
                state = new BaseState { Region = region.Id };
                Save.Bases.Add(state);
            }

            state.Level++;
            ExpeditionsUtils.Log("base_build", $"{region.Id}|lvl{state.Level}");
            OnChanged?.Invoke();
            SaveLoadManager.SaveGame();
            Story.StoryManager.Trigger(state.Level == 1 ? "base:any" : "base_up:any");
            Story.StoryManager.Trigger("base:" + region.Base.Id);
        }

        /// <summary>
        /// On claim: the bot drops the base's input and takes the product. Returns reward items and a line for the player.
        /// </summary>
        public static (List<RewardItem> items, string line) Process(RegionConfig region, Random random) {
            var items = new List<RewardItem>();
            int level = Level(region.Id);
            if (level <= 0 || !HasBaseConfig(region)) {
                return (items, null);
            }

            BaseConfig config = region.Base;
            string name = ExpeditionsUtils.L(config.NameRu, config.NameEn);
            if (!Has(config.Input)) {
                return (items, ExpeditionsUtils.L($"{name} простаивает: нужно {CostText(config.Input)}",
                    $"{name} is idle: needs {CostText(config.Input)}"));
            }

            Spend(config.Input);
            int amount = config.Levels[Mathf.Clamp(level - 1, 0, config.Levels.Count - 1)].OutputAmount;
            (string type, int count) = ExpeditionsUtils.ResolveType(config.Output, amount, random);
            items.Add(new RewardItem { Type = type, Amount = count });
            State(region.Id).Produced += count;
            ExpeditionsUtils.Log("base_output", $"{region.Id}|{type}x{count}");
            return (items, ExpeditionsUtils.L($"{name}: +{count} {ExpeditionsUtils.LootName(type)}",
                $"{name}: +{count} {ExpeditionsUtils.LootName(type)}"));
        }

        public static int RegionTrips(string region) => Save.RegionTrips.Find(r => r.Id == region)?.Amount ?? 0;

        public static void CountTrip(string region) {
            ItemAmount item = Save.RegionTrips.Find(r => r.Id == region);
            if (item == null) {
                item = new ItemAmount { Id = region };
                Save.RegionTrips.Add(item);
            }

            item.Amount++;
            if (!Save.RegionsVisited.Contains(region)) {
                Save.RegionsVisited.Add(region);
            }
        }

        #endregion
    }
}
