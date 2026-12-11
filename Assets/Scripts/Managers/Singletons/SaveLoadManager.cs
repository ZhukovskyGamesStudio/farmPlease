using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Abstract;
using Cysharp.Threading.Tasks;
using ZG_Localization;
using Tables;
using UnityEngine;
using ZhukovskyGames.DebugBridge;
using Random = UnityEngine.Random;

namespace Managers {
    public class SaveLoadManager : PreloadableSingleton<SaveLoadManager> {
        public static GameSaveProfile CurrentSave;
        private static bool _needToSave;
        private static bool _isWaitingSequence;

        // Игра под отладочным мостом хранит сохранение отдельно и не трогает настоящее
        private static string SaveKey => DebugBridge.IsActive ? "saveProfile_debugbridge" : "saveProfile";

        // Пока в игре происходят какие-то действия, игрок не может ничего сделать
        // По окончанию этих действий игрок снова может что-то делать, а игра сохраняется. Если последовательность не была завершена - то игра не сохранится и откатится назад при след. загрузке

        private List<string> _activeSequences = new List<string>();
        
        public override int InitPriority => -1000;

        protected override void OnFirstInit() {
            base.OnFirstInit();
        }
        

        public string StartSequence() {
            _isWaitingSequence = true;
            PlayerController.CanInteract = false;
            string sequenceId = DateTime.Now.ToString(CultureInfo.InvariantCulture) + Random.Range(0, 1f);
            _activeSequences.Add(sequenceId);
            return sequenceId;
        }

        public void EndSequence(string sequenceId) {
            _activeSequences.Remove(sequenceId);
            if (_activeSequences.Count == 0) {
                _isWaitingSequence = false;
                PlayerController.CanInteract = true;
                QuestsManager.TriggerQuest(QuestTypes.Special.ToString() + SpecialTargetTypes.DigAllField, 1, true);
                SaveGame();
            }
        }

        public static string GenerateJsonString() {
            CurrentSave.SavedDate = DateTime.Now.Date.ToString(CultureInfo.InvariantCulture);

            return JsonUtility.ToJson(CurrentSave, false);
        }

        /// <summary>LastSeenMs as it was before this session's first save, for the welcome-back screen.</summary>
        public static long LastSeenAtLoad = -1;

        public static void SaveGame() {
            _needToSave = true;
        }

        private static void RewriteGameSavedData() {
            //TODO optimize
            if (LastSeenAtLoad < 0) {
                LastSeenAtLoad = CurrentSave.LastSeenMs;
            }

            CurrentSave.LastSeenMs = Clock.NowTotalMilliseconds;
            string jsonData = GenerateJsonString();
            PlayerPrefs.SetString(SaveKey, jsonData);
        }

        private void LateUpdate() {
            if (_isWaitingSequence) {
                return;
            }

            if (_needToSave) {
                _needToSave = false;
                RewriteGameSavedData();

                if (KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                    if (!string.IsNullOrEmpty(CurrentSave.UserId)) {
                        PlayerAPI.UpdatePlayerAsync(CurrentSave.UserId, CurrentSave).Forget();
                    }
                }
            }
        }

        public static void LoadGame(string jsonString = null) {
            if (PlayerPrefs.HasKey(SaveKey)) {
                string jsonData = PlayerPrefs.GetString(SaveKey);

                CurrentSave = JsonUtility.FromJson<GameSaveProfile>(jsonData);
                TryUpdateSave();
            } else {
                GenerateGame();
                Debug.Log("Generating finished. Saving started");
                RewriteGameSavedData();
                Debug.Log("New profile is saved");
            }
        }

        private static void TryUpdateSave() {
            UpdateTools();
            if (!KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                GenerateGame();
                Debug.Log("Generating finished. Saving started");
                RewriteGameSavedData();
                Debug.Log("New profile is saved");
            }

            if (CurrentSave.Unlocked == null) {
                CurrentSave.Unlocked = UnlockableUtils.GetInitialUnlockables();
            } else {
                CurrentSave.Unlocked.AddRange(UnlockableUtils.GetInitialUnlockables());
                CurrentSave.Unlocked = CurrentSave.Unlocked.Distinct().ToList();
            }

            if (string.IsNullOrEmpty(CurrentSave.Nickname)) {
                CurrentSave.Nickname = "Farmer #" + Random.Range(999, 10000);
            }

            foreach (var toSkip in UnlockableUtils.NotInCroponom) {
                UnlockableUtils.TryRemoveSeenPage(toSkip);
            }
           
            for (int i = 0; i < CurrentSave.CurrentLevel; i++) {
                var unlockable = ConfigsManager.Instance.LevelsConfig.LevelRewards[i].Reward.Unlockable;
                if (!CurrentSave.Unlocked.Contains(unlockable)) {
                    UnlockableUtils.Unlock(unlockable);
                }
            }

            MigrationUtils.TryMigrateToBuildingShopData(CurrentSave);
            MigrationUtils.TryMigrateToQuestsData(CurrentSave);

            if (KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                if (string.IsNullOrEmpty(CurrentSave.UserId)) {
                    CreatePlayerOnServer().Forget();
                } else {
                    FindPlayerOnServer().Forget();
                }
            }
           
            //TODO update everything else and move to another manager
        }

        public static void TryCreateFirstSave() {
            if (string.IsNullOrEmpty(CurrentSave.UserId)&& KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                CreatePlayerOnServer().Forget();
            }
        }

        private static async UniTask CreatePlayerOnServer() {
            string createdId = await PlayerAPI.CreatePlayerAsync(CurrentSave);
            if (!string.IsNullOrEmpty(createdId)) {
                CurrentSave.UserId = createdId;
                SaveGame();
            }
        }

        private static async UniTaskVoid FindPlayerOnServer() {
            var res = await PlayerAPI.GetPlayerAsync(CurrentSave.UserId);
            if (res == null) {
                Debug.Log("❌ Player not found on server, creating new player");
                await CreatePlayerOnServer();
            }
        }

        private static void UpdateTools() {
            if (CurrentSave.ToolBuffs.Count < ToolsTable.Tools.Count) {
                foreach (var buff in ToolsTable.Tools) {
                    if (!CurrentSave.ToolBuffs.ContainsKey(buff)) {
                        CurrentSave.ToolBuffs.Add(buff, 0);
                    }
                }
            }

            foreach (ToolBuff buff in CurrentSave.ToolBuffsStored.Keys) {
                if (CurrentSave.ToolBuffsStored[buff] < 0) {
                    CurrentSave.ToolBuffsStored[buff] = 0;
                }
            }
        }

        private static void GenerateGame() {
            CurrentSave = new GameSaveProfile() {
                Coins = 0,
                SavedDate = DateTime.Now.Date.ToString(CultureInfo.InvariantCulture),
                Date = TimeManager.FirstDayOfGame.ToString(CultureInfo.InvariantCulture),
                Unlocked = UnlockableUtils.GetInitialUnlockables(),
                TilesData = SmartTilemap.GenerateFtueTiles(),
                Nickname = "Farmer #" + Random.Range(999, 10000),
                CurrentLanguage = LocalizationUtils.GetDeviceLanguage(),
            };

            InventoryManager.GenerateInventory();

            Energy.GenerateEnergy();
            Clock.GenerateEnergy();
            TimeManager.GenerateDays(CurrentSave.ParsedDate);
        }

        /// <summary>Admin: replaces the whole save with a JSON snapshot and reloads the game scene.</summary>
        public static void ReplaceSave(string json) {
            GameSaveProfile profile = JsonUtility.FromJson<GameSaveProfile>(json);
            if (profile == null) {
                throw new ArgumentException("Not a save file");
            }

            CurrentSave = profile;
            TryUpdateSave();
            _needToSave = false;
            LastSeenAtLoad = -1;
            RewriteGameSavedData();
            PlayerPrefs.Save();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        public static void ClearSave() {
            PlayerPrefs.DeleteKey(SaveKey);
        }

#if UNITY_EDITOR
        private void OnApplicationQuit() {
            if (GameModeManager.Instance.DoNotSave) {
                ClearSave();
            }
        }
#endif
    }
}