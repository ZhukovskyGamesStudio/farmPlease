using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;
using Dialogs;
using Expeditions;
using Managers;
using Tables;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Neighbours {
    /// <summary>
    /// Help between neighbours: which cells each action fits, applying received help to the own farm,
    /// and what happens when the owner finds it (treasure on hoeing, double harvest, friendship flower energy).
    /// </summary>
    public static class NeighbourHelpUtils {
        public const string FERTILIZE = "fertilize";
        public const string TREASURE = "treasure";
        public const string FLOWER = "flower";
        public const string FLOWER_SCYTHE = "flowerScythe";

        public static readonly string[] Actions = { FERTILIZE, TREASURE, FLOWER, FLOWER_SCYTHE };

        private const int APPLIED_IDS_LIMIT = 500;

        public static event Action OnMarksChanged;

        private static GameSaveProfile Save => SaveLoadManager.CurrentSave;

        private static List<HelpMark> Marks {
            get {
                Save.HelpMarks ??= new List<HelpMark>();
                return Save.HelpMarks;
            }
        }

        #region Which cells fit

        public static bool Fits(string action, SmartTile tile) {
            if (tile == null) {
                return false;
            }

            switch (action) {
                case FERTILIZE:
                    return IsGrowingCrop(tile);
                case TREASURE:
                    return tile.type == TileType.Sand;
                case FLOWER:
                    return tile.type == TileType.Soil || tile.type == TileType.WateredSoil;
                case FLOWER_SCYTHE:
                    return tile.type == TileType.Weed;
                default:
                    return false;
            }
        }

        private static bool IsGrowingCrop(SmartTile tile) {
            TileType type = tile.type;
            if (type is TileType.None or TileType.Sand or TileType.Soil or TileType.WateredSoil or TileType.Weed or TileType.Rocks
                or TileType.BeautyflowerSibling) {
                return false;
            }

            string name = type.ToString();
            if (name.EndsWith("Dead") || name.StartsWith("QuestBoard") || tile.IsBuilding()) {
                return false;
            }

            return tile.CanBeCollected() || tile.CanbeNewDayed();
        }

        #endregion

        #region Marks on the own farm

        public static IReadOnlyList<HelpMark> AllMarks => Marks;

        private static HelpMark MarkAt(Vector2Int position) => Marks.Find(m => m.X == position.x && m.Y == position.y);

        private static void SetMark(Vector2Int position, string type, string from) {
            Marks.RemoveAll(m => m.X == position.x && m.Y == position.y);
            Marks.Add(new HelpMark { X = position.x, Y = position.y, Type = type, From = from });
        }

        /// <summary>Called on harvest: returns the friendship flower or fertilizer mark of this cell and removes it.</summary>
        public static HelpMark TakeMark(Vector2Int position, TileType tileType) {
            if (SmartTilemap.IsShowingOtherFarm || Save == null) {
                return null;
            }

            HelpMark mark = MarkAt(position);
            if (mark == null || mark.Type == TREASURE) {
                return null;
            }

            Marks.Remove(mark);
            OnMarksChanged?.Invoke();
            if (mark.Type == FLOWER && tileType != TileType.BeautyflowerSibling) {
                return null;
            }

            if (mark.Type == FERTILIZE) {
                HudToast.Show(ExpeditionsUtils.L($"Удобрение от {mark.From}: урожай x2", $"Fertilizer from {mark.From}: harvest x2"));
                ExpeditionsUtils.Log("help_fertilize_harvest");
            }

            return mark;
        }

        /// <summary>Called when the owner hoes sand: a buried treasure gives a seed pack or coins, and the hoeing is free.</summary>
        public static void TryOpenTreasure(Vector2Int position, bool refundEnergy) {
            if (SmartTilemap.IsShowingOtherFarm || Save == null) {
                return;
            }

            HelpMark mark = MarkAt(position);
            if (mark == null || mark.Type != TREASURE) {
                return;
            }

            Marks.Remove(mark);
            if (refundEnergy) {
                Energy.Instance.RestoreEnergy(1);
            }

            var reward = new Reward();
            string text;
            if (Random.value < 0.5f) {
                reward.Items.Add(new RewardItem { Type = RewardUtils.COINS_KEY, Amount = 3 });
                text = ExpeditionsUtils.L($"Клад от {mark.From}: 3 монеты", $"Treasure from {mark.From}: 3 coins");
            } else {
                List<Crop> crops = CropsTable.CropsTypes.Where(c => c != Crop.Weed && c != Crop.None && UnlockableUtils.HasUnlockable(c)).ToList();
                Crop crop = crops.Count > 0 ? crops[Random.Range(0, crops.Count)] : Crop.Tomato;
                reward.Items.Add(new RewardItem { Type = crop.ToString(), Amount = 2 });
                text = ExpeditionsUtils.L($"Клад от {mark.From}: семена x2", $"Treasure from {mark.From}: 2 seeds") +
                       $" ({ExpeditionsUtils.CropName(crop)})";
            }

            RewardUtils.ClaimReward(reward);
            HudToast.Show(text);
            ExpeditionsUtils.Log("help_treasure_open");
            OnMarksChanged?.Invoke();
            SaveLoadManager.SaveGame();
        }

        /// <summary>A friendship flower can't be sold or planted: picking it gives +1 energy instead of a crop.</summary>
        public static void HarvestFriendshipFlower() {
            Energy.Instance.RestoreEnergy(1);
            FlowerShop.AddFlowers(1);
            Gen.Sfx("chime");
            HudToast.Show(ExpeditionsUtils.L("Цветок дружбы: +1 энергия, +1 цветок в копилку", "Friendship flower: +1 energy, +1 flower saved"));
            ExpeditionsUtils.Log("help_flower_harvest");
            SaveLoadManager.SaveGame();
        }

        #endregion

        #region Applying received help

        /// <summary>On login: fetch help from the server, apply it to the own farm and tell the player who helped.</summary>
        public static async UniTaskVoid ApplyPendingAsync() {
            if (Save == null || string.IsNullOrEmpty(Save.UserId) || !KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                return;
            }

            List<NeighbourHelpApi.PendingHelp> pending = await NeighbourHelpApi.GetPendingAsync(Save.UserId);
            if (pending == null || pending.Count == 0 || SmartTilemap.IsShowingOtherFarm || SmartTilemap.Instance == null) {
                return;
            }

            List<string> appliedIds = ApplyList(pending);
            NeighbourHelpApi.MarkAppliedAsync(Save.UserId, appliedIds).Forget();
        }

        /// <summary>Admin: pretend neighbours visited, without the server.</summary>
        public static void SimulateLocal(int count) {
            string[] names = { "Тётя Тыква", "Kosmo_Farmer", "Дед Кабачок", "Luna" };
            var helps = new List<NeighbourHelpApi.PendingHelp>();
            List<SmartTile> tiles = SmartTilemap.Instance.GetAllTiles().ToList();
            for (int i = 0; i < count; i++) {
                string action = Actions[Random.Range(0, Actions.Length)];
                List<SmartTile> fitting = tiles.Where(tile => Fits(action, tile)).ToList();
                if (fitting.Count == 0) {
                    action = TREASURE;
                    fitting = tiles.Where(tile => Fits(action, tile)).ToList();
                }

                if (fitting.Count == 0) {
                    continue;
                }

                SmartTile target = fitting[Random.Range(0, fitting.Count)];
                Vector2Int pos = target.Position;
                tiles.Remove(target);
                helps.Add(new NeighbourHelpApi.PendingHelp {
                    id = "local_" + Guid.NewGuid(), helperId = "local", helperNickname = names[Random.Range(0, names.Length)],
                    type = action, x = pos.x, y = pos.y
                });
            }

            ApplyList(helps);
        }

        private static List<string> ApplyList(List<NeighbourHelpApi.PendingHelp> pending) {
            Save.AppliedHelpIds ??= new List<string>();
            var appliedIds = new List<string>();
            var byHelper = new Dictionary<string, Dictionary<string, int>>();
            foreach (NeighbourHelpApi.PendingHelp help in pending) {
                appliedIds.Add(help.id);
                if (Save.AppliedHelpIds.Contains(help.id)) {
                    continue;
                }

                Save.AppliedHelpIds.Add(help.id);
                bool worked = Apply(help);
                string helper = string.IsNullOrEmpty(help.helperNickname) ? "?" : help.helperNickname;
                FlowerShop.RememberHelper(helper);
                if (!byHelper.TryGetValue(helper, out Dictionary<string, int> counts)) {
                    counts = new Dictionary<string, int>();
                    byHelper[helper] = counts;
                }

                string key = worked ? help.type : "missed";
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
            }

            if (Save.AppliedHelpIds.Count > APPLIED_IDS_LIMIT) {
                Save.AppliedHelpIds.RemoveRange(0, Save.AppliedHelpIds.Count - APPLIED_IDS_LIMIT);
            }

            ExpeditionsUtils.Log("help_received", $"{appliedIds.Count}|from={byHelper.Count}");
            SaveLoadManager.SaveGame();
            OnMarksChanged?.Invoke();

            if (byHelper.Count > 0) {
                Gen.Sfx("help");
                DialogsManager.Instance.ShowDialogWithData(typeof(MessageDialog), new MessageDialogData {
                    Title = ExpeditionsUtils.L("Пока тебя не было", "While you were away"),
                    Text = Summary(byHelper)
                });
            }

            return appliedIds;
        }

        private static bool Apply(NeighbourHelpApi.PendingHelp help) {
            var position = new Vector2Int(help.x, help.y);
            if (!Save.TilesData.Tiles.ContainsKey(position)) {
                return false;
            }

            SmartTile tile = SmartTilemap.Instance.GetTile(position);
            if (!Fits(help.type, tile)) {
                return false;
            }

            string from = string.IsNullOrEmpty(help.helperNickname) ? "?" : help.helperNickname;
            switch (help.type) {
                case FERTILIZE:
                case TREASURE:
                    SetMark(position, help.type, from);
                    return true;
                case FLOWER:
                case FLOWER_SCYTHE:
                    tile.SwitchType(TileType.BeautyflowerSibling, AnimationType.Hoe);
                    SetMark(position, FLOWER, from);
                    return true;
                default:
                    return false;
            }
        }

        private static string Summary(Dictionary<string, Dictionary<string, int>> byHelper) {
            var text = new StringBuilder();
            text.AppendLine(ExpeditionsUtils.L("Соседи заглянули на ферму:", "Neighbours dropped by:"));
            foreach (var helper in byHelper) {
                IEnumerable<string> parts = helper.Value.Select(p => $"{ActionVerb(p.Key)} x{p.Value}");
                text.AppendLine($"{helper.Key}: {string.Join(", ", parts)}");
            }

            text.AppendLine();
            text.Append(ExpeditionsUtils.L(
                "Клад откроется, когда вскопаешь отмеченный песок. Удобренный овощ даст двойной урожай. " +
                "Цветы дружбы нельзя продать, но каждый сбор даёт +1 энергию.",
                "A treasure opens when you hoe the marked sand. A fertilized crop gives a double harvest. " +
                "Friendship flowers can't be sold, but each one picked gives +1 energy."));
            return text.ToString();
        }

        public static string ActionName(string action) =>
            action switch {
                FERTILIZE => ExpeditionsUtils.L("Удобрить", "Fertilize"),
                TREASURE => ExpeditionsUtils.L("Клад", "Treasure"),
                FLOWER => ExpeditionsUtils.L("Цветок", "Flower"),
                FLOWER_SCYTHE => ExpeditionsUtils.L("Серп", "Sickle"),
                _ => action
            };

        public static string ActionHint(string action) =>
            action switch {
                FERTILIZE => ExpeditionsUtils.L("Нажми на растущий овощ: урожай с него будет вдвое больше",
                    "Tap a growing crop: its harvest will be doubled"),
                TREASURE => ExpeditionsUtils.L("Нажми на песок: хозяин найдёт клад, когда вскопает его",
                    "Tap sand: the owner finds a treasure when hoeing it"),
                FLOWER => ExpeditionsUtils.L("Нажми на вскопанную клетку: там сразу вырастет цветок дружбы",
                    "Tap a hoed cell: a friendship flower grows there at once"),
                FLOWER_SCYTHE => ExpeditionsUtils.L("Нажми на сорняк: он превратится в цветок дружбы",
                    "Tap a weed: it turns into a friendship flower"),
                _ => ""
            };

        private static string ActionVerb(string action) =>
            action switch {
                FERTILIZE => ExpeditionsUtils.L("удобрил", "fertilized"),
                TREASURE => ExpeditionsUtils.L("закопал клад", "buried a treasure"),
                FLOWER => ExpeditionsUtils.L("посадил цветок", "planted a flower"),
                FLOWER_SCYTHE => ExpeditionsUtils.L("превратил сорняк в цветок", "turned a weed into a flower"),
                _ => ExpeditionsUtils.L("не успел (клетка изменилась)", "missed (the cell changed)")
            };

        #endregion
    }
}
