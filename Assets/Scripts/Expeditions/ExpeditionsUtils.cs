using System;
using System.Collections.Generic;
using System.Linq;
using Managers;
using ScriptableObjects;
using Tables;
using UnityEngine;
using Random = System.Random;

namespace Expeditions {
    public static class ExpeditionsUtils {
        private const int PLAYTEST_LOG_LIMIT = 1000;

        public static ExpeditionsSaveData Save {
            get {
                GameSaveProfile save = SaveLoadManager.CurrentSave;
                save.Expeditions ??= new ExpeditionsSaveData();
                save.Expeditions.Active ??= new ActiveExpedition();
                return save.Expeditions;
            }
        }

        public static ActiveExpedition Active => Save.Active;
        public static bool IsUnlocked => SaveLoadManager.CurrentSave != null && KnowledgeUtils.HasKnowledge(Knowledge.Training) &&
                                         (SaveLoadManager.CurrentSave.Onboarding == null || SaveLoadManager.CurrentSave.Onboarding.Step < 0
                                             ? SaveLoadManager.CurrentSave.CurrentLevel >= ExpeditionsConfig.Instance.UnlockLevel
                                             : SaveLoadManager.CurrentSave.Onboarding.Step >= 8);

        public static bool IsRegionUnlocked(RegionConfig region) => SaveLoadManager.CurrentSave.CurrentLevel >= region.MinLevel;

        /// <summary>The level number the player sees for a region gate.</summary>
        public static int ShownLevel(int level) => level + 1;

        public static bool IsAway => Active.IsActive && Clock.NowTotalMilliseconds < Active.EndMs;
        public static bool IsBack => Active.IsActive && Clock.NowTotalMilliseconds >= Active.EndMs;
        public static TimeSpan TimeLeft => TimeSpan.FromMilliseconds(Math.Max(0, Active.EndMs - Clock.NowTotalMilliseconds));

        public static int TripMinutes(TripConfig trip) => Save.FirstTripDone ? trip.Minutes : ExpeditionsConfig.Instance.FirstTripMinutes;

        public static string L(string ru, string en) => SaveLoadManager.CurrentSave?.CurrentLanguage == "ru" ? ru : en;

        public static string FormatDuration(TimeSpan time) {
            if (time.TotalHours >= 1) {
                int hours = (int)time.TotalHours;
                return time.Minutes > 0 ? L($"{hours}ч {time.Minutes}м", $"{hours}h {time.Minutes}m") : L($"{hours}ч", $"{hours}h");
            }

            if (time.TotalMinutes >= 1 && time.Seconds == 0) {
                return L($"{time.Minutes} мин", $"{time.Minutes} min");
            }

            return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        public static string FormatTimer(TimeSpan time) {
            if (time.TotalHours >= 1) {
                return $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
            }

            return $"{time.Minutes}:{time.Seconds:00}";
        }

        #region Crops

        public static Crop ParseCrop(string crop) => Enum.TryParse(crop, out Crop parsed) ? parsed : Crop.None;

        public static int CropsOwned(Crop crop) => InventoryManager.Instance.CountCrops(crop);

        /// <summary>How many crops of each type the chosen lock groups need.</summary>
        public static Dictionary<Crop, int> CropsNeeded(TripConfig trip, ICollection<char> groups) {
            var needed = new Dictionary<Crop, int>();
            foreach (LockConfig lockConfig in trip.Locks) {
                if (!groups.Contains(lockConfig.Letter)) {
                    continue;
                }

                Crop crop = ParseCrop(lockConfig.Crop);
                needed.TryGetValue(crop, out int amount);
                needed[crop] = amount + trip.GroupSize(lockConfig.Letter);
            }

            return needed;
        }

        public static bool HasCrops(Dictionary<Crop, int> needed) => needed.All(pair => CropsOwned(pair.Key) >= pair.Value);

        private static void SpendCrops(Dictionary<Crop, int> needed) {
            int total = 0;
            foreach (var pair in needed) {
                for (int i = 0; i < pair.Value; i++) {
                    SaveLoadManager.CurrentSave.CropsCollected.Remove(pair.Key);
                }

                total += pair.Value;
            }

            InventoryManager.Instance.AddCropPoint(-total);
            InventoryManager.Instance.UpdateInventoryUI();
        }

        #endregion

        #region Start and claim

        public static void StartExpedition(RegionConfig region, TripConfig trip, ICollection<char> groups) {
            Dictionary<Crop, int> needed = CropsNeeded(trip, groups);
            if (Active.IsActive || !HasCrops(needed)) {
                return;
            }

            if (!string.IsNullOrEmpty(region.Supply) && region.SupplyAmount > 0) {
                Crop supply = ParseCrop(region.Supply);
                if (!needed.ContainsKey(supply)) {
                    needed[supply] = 0;
                }

                needed[supply] += region.SupplyAmount;
                if (!HasCrops(needed)) {
                    return;
                }
            }

            SpendCrops(needed);

            var open = new HashSet<Vector2Int>();
            for (int y = 0; y < trip.Height; y++) {
                for (int x = 0; x < trip.Width; x++) {
                    char cell = trip.Cell(x, y);
                    if (cell == '#' || groups.Contains(cell)) {
                        open.Add(new Vector2Int(x, y));
                    }
                }
            }

            var random = new Random(Guid.NewGuid().GetHashCode());
            long now = Clock.NowTotalMilliseconds;
            int minutes = TripMinutes(trip);
            Save.Active = new ActiveExpedition {
                IsActive = true,
                Region = region.Id,
                Trip = trip.Id,
                StartMs = now,
                EndMs = now + minutes * 60_000L,
                Width = trip.Width,
                Height = trip.Height,
                OpenCells = open.Select(c => $"{c.x},{c.y}").ToList(),
                Loot = Pack(trip, open, random),
                Journal = PickJournal(region, random, 3)
            };

            Log("exp_start", $"{region.Id}|{trip.Id}|{minutes}m|open={open.Count}|groups={new string(groups.ToArray())}");
            SaveLoadManager.SaveGame();
        }

        /// <summary>What a claim brought besides the backpack: base products, pocket finds. Shown as lines after the backpack closes.</summary>
        public class ClaimResult {
            public readonly List<string> Lines = new();
            public readonly List<RewardItem> Extra = new();
            public int Notes;
        }

        public static ClaimResult Claim() {
            var result = new ClaimResult();
            if (!IsBack) {
                return result;
            }

            ActiveExpedition active = Active;
            RegionConfig region = ExpeditionsConfig.Instance.Region(active.Region);
            var random = new Random(Guid.NewGuid().GetHashCode());
            var reward = new Reward();

            void AddItem(string type, int amount) {
                if (ExpeditionBases.IsMaterial(type)) {
                    ExpeditionBases.Add(ExpeditionBases.MaterialId(type), amount);
                    return;
                }

                if (type == ExpeditionBases.NOTE) {
                    result.Notes += amount;
                    return;
                }

                RewardItem item = reward.Items.Find(i => i.Type == type);
                if (item == null) {
                    reward.Items.Add(new RewardItem { Type = type, Amount = amount });
                } else {
                    item.Amount += amount;
                }
            }

            foreach (PackedLoot loot in active.Loot) {
                AddItem(loot.Type, loot.Amount);
            }

            if (region != null) {
                (List<RewardItem> baseItems, string line) = ExpeditionBases.Process(region, random);
                foreach (RewardItem item in baseItems) {
                    AddItem(item.Type, item.Amount);
                    result.Extra.Add(item);
                }

                if (line != null) {
                    result.Lines.Add(line);
                }
            }

            if (Neighbours.FlowerShop.Owns("pocket")) {
                (string type, int amount) = ResolveType(random.Next(2) == 0 ? "Tool" : "Seed", 1, random);
                AddItem(type, amount);
                result.Extra.Add(new RewardItem { Type = type, Amount = amount });
                result.Lines.Add(L($"Боковой карман: +{amount} {LootName(type)}", $"Side pocket: +{amount} {LootName(type)}"));
            }

            RewardUtils.ClaimReward(reward);

            TripConfig trip = region?.Trip(active.Trip);
            Log("exp_claim", $"{active.Region}|{active.Trip}|late={(Clock.NowTotalMilliseconds - active.EndMs) / 60000}m|" +
                             string.Join(",", reward.Items.Select(i => $"{i.Type}x{i.Amount}")));

            Save.FirstTripDone = true;
            Save.TripsCompleted++;
            bool firstInRegion = !Save.RegionsVisited.Contains(active.Region);
            ExpeditionBases.CountTrip(active.Region);
            Save.Active = new ActiveExpedition();
            SaveLoadManager.SaveGame();

            if (trip != null && trip.Xp > 0) {
                InventoryManager.Instance.AddXp(trip.Xp);
            }

            Story.StoryManager.AddNotes(result.Notes);
            Story.StoryManager.Trigger("trip:" + Save.TripsCompleted);
            if (firstInRegion) {
                Story.StoryManager.Trigger("region:" + active.Region);
            }

            return result;
        }

        public static void FinishNow() {
            if (Active.IsActive) {
                Active.EndMs = Clock.NowTotalMilliseconds;
                SaveLoadManager.SaveGame();
            }
        }

        #endregion

        #region Packing

        /// <summary>
        /// Fills every open cell with loot. Cells are scanned row by row; at each free cell a weighted
        /// random item that fits there is placed, so big items only appear where the open cells leave room.
        /// </summary>
        public static List<PackedLoot> Pack(TripConfig trip, HashSet<Vector2Int> open, Random random) {
            var free = new HashSet<Vector2Int>(open);
            var packed = new List<PackedLoot>();
            for (int y = 0; y < trip.Height; y++) {
                for (int x = 0; x < trip.Width; x++) {
                    if (!free.Contains(new Vector2Int(x, y))) {
                        continue;
                    }

                    int ax = x, ay = y;
                    List<LootConfig> fitting = trip.Loot.Where(l => Fits(l, ax, ay, free)).ToList();
                    if (fitting.Count == 0) {
                        free.Remove(new Vector2Int(x, y));
                        continue;
                    }

                    LootConfig chosen = PickWeighted(fitting, random);
                    for (int dy = 0; dy < chosen.H; dy++) {
                        for (int dx = 0; dx < chosen.W; dx++) {
                            free.Remove(new Vector2Int(x + dx, y + dy));
                        }
                    }

                    (string type, int amount) = Resolve(chosen, random);
                    packed.Add(new PackedLoot { Type = type, Amount = amount, X = x, Y = y, W = chosen.W, H = chosen.H });
                }
            }

            return packed;
        }

        private static bool Fits(LootConfig loot, int x, int y, HashSet<Vector2Int> free) {
            for (int dy = 0; dy < loot.H; dy++) {
                for (int dx = 0; dx < loot.W; dx++) {
                    if (!free.Contains(new Vector2Int(x + dx, y + dy))) {
                        return false;
                    }
                }
            }

            return true;
        }

        private static LootConfig PickWeighted(List<LootConfig> options, Random random) {
            int total = options.Sum(o => Math.Max(1, o.Weight));
            int roll = random.Next(total);
            foreach (LootConfig option in options) {
                roll -= Math.Max(1, option.Weight);
                if (roll < 0) {
                    return option;
                }
            }

            return options[options.Count - 1];
        }

        private static (string, int) Resolve(LootConfig loot, Random random) => ResolveType(loot.Type, loot.Amount, random);

        /// <summary>Turns a loot kind into a concrete reward type: random seed, rarest seed, random tool, or the type itself.</summary>
        public static (string, int) ResolveType(string type, int amount, Random random) {
            var loot = new LootConfig { Type = type, Amount = amount };
            switch (loot.Type) {
                case "Seed": {
                    List<Crop> crops = SeedCrops();
                    return (crops[random.Next(crops.Count)].ToString(), loot.Amount);
                }
                case "RareSeed": {
                    Crop rarest = SeedCrops().OrderByDescending(c => CropsTable.CropByType(c).Rarity).First();
                    return (rarest.ToString(), loot.Amount);
                }
                case "Tool": {
                    List<ToolBuff> tools = ToolsTable.Tools
                        .Where(t => t != ToolBuff.WeekBattery && t != ToolBuff.None && UnlockableUtils.HasUnlockable(t)).ToList();
                    if (tools.Count == 0) {
                        return (RewardUtils.COINS_KEY, loot.Amount * 5);
                    }

                    return (tools[random.Next(tools.Count)].ToString(), loot.Amount);
                }
                default:
                    return (loot.Type, loot.Amount);
            }
        }

        private static List<Crop> SeedCrops() {
            List<Crop> crops = CropsTable.CropsTypes
                .Where(c => c != Crop.Weed && c != Crop.None && UnlockableUtils.HasUnlockable(c)).ToList();
            if (crops.Count == 0) {
                crops.Add(Crop.Tomato);
            }

            return crops;
        }

        private static List<string> PickJournal(RegionConfig region, Random random, int count) {
            List<string> ru = region.JournalRu ?? new List<string>();
            List<string> en = region.JournalEn ?? new List<string>();
            List<int> indexes = Enumerable.Range(0, ru.Count).OrderBy(_ => random.Next()).Take(count).ToList();
            return indexes.Select(i => L(ru[i], i < en.Count ? en[i] : ru[i])).ToList();
        }

        #endregion

        #region Loot view

        public static Sprite LootIcon(string type) {
            if (ExpeditionBases.IsMaterial(type)) {
                return ExpeditionBases.MaterialIcon(ExpeditionBases.MaterialId(type));
            }

            if (type == ExpeditionBases.NOTE) {
                return Gen.Sprite("note");
            }

            if (type == RewardUtils.COINS_KEY) {
                return Gen.Sprite("loot_coin") ?? ExpeditionsArt.Instance.Coin; // the HUD coin is only 5x5
            }

            if (Enum.TryParse(type, out Crop crop)) {
                CropConfig config = CropsTable.CropByType(crop);
                return config.SeedSprite != null ? config.SeedSprite : config.VegSprite;
            }

            return RewardUtils.GetRewardIcon(type);
        }

        public static string LootName(string type) {
            if (ExpeditionBases.IsMaterial(type)) {
                return ExpeditionBases.MaterialName(ExpeditionBases.MaterialId(type));
            }

            if (type == ExpeditionBases.NOTE) {
                return L("Странная записка", "A strange note");
            }

            if (type == RewardUtils.COINS_KEY) {
                return L("Монеты", "Coins");
            }

            if (Enum.TryParse(type, out Crop _)) {
                return L("Семена: ", "Seeds: ") + RewardUtils.GetRewardName(type);
            }

            return RewardUtils.GetRewardName(type);
        }

        public static string CropName(Crop crop) => RewardUtils.GetRewardName(crop.ToString());

        #endregion

        #region Playtest log

        /// <summary>
        /// Short event lines kept in the save. The save is uploaded to the server, so the playtest
        /// can be read from there: when people come back, which trips they send, how late they claim.
        /// </summary>
        public static void Log(string eventName, string data = "") {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            if (save == null) {
                return;
            }

            save.PlaytestLog ??= new List<string>();
            save.PlaytestLog.Add($"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|{eventName}|lvl{save.CurrentLevel}|{data}");
            if (save.PlaytestLog.Count > PLAYTEST_LOG_LIMIT) {
                save.PlaytestLog.RemoveRange(0, save.PlaytestLog.Count - PLAYTEST_LOG_LIMIT);
            }
        }

        #endregion
    }
}
