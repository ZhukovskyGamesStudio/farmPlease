using System;
using System.Collections.Generic;
using System.Globalization;
using Abstract;
using Cysharp.Threading.Tasks;
using Expeditions;
using Tables;
using UI;
using UnityEngine.SceneManagement;

namespace Managers {
    public class GameSceneEntryPoint : SceneEntryPoint {
        private void Awake() {
            if(ChangeToLoading.TryChangeScene()) {
                SceneManager.LoadScene("LoadingScene");
                return;
            }
        }

        protected override void Start() {
            Init();
            LoadGame();
            AdminManager.Instance.Init(SaveLoadManager.CurrentSave.IsAdmin);
            Settings.Instance.InitSettingsView();
            VibrationsUtils.SetVibrations(SaveLoadManager.CurrentSave.SettingsData.Vibrations);
            
            Clock.Instance.TryRefillForRealtimePassed();
            InventoryManager.Instance.CheckNewLevelDialog();
            KnowledgeHintsFactory.Instance.CheckAllUnshownHints();
            UIHud.Instance.UpdateLockedUI();
            UIHud.Instance.FarmerCommunityBadgeView.gameObject.SetActive(false);
            UIHud.Instance.OpenCroponomButton.UpdateGoldenState();
            UIHud.Instance.BatteryView.UpdateGoldenState();
            UIHud.Instance.FastPanelScript.UpdateGoldenScytheState();
            UIHud.Instance.ClockView.UpdateGoldenState();
            QuestsManager.Instance.TryStartQuestsTimer();
            ExpeditionsHud.Create();
            Neighbours.HelpMarkersView.Create();
            Neighbours.FarmDecorView.Create();
            Neighbours.MetaHud.Create();
            Admin.AdminPanel.Create();
          
            if (KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                SmartTilemap.Instance.BrobotAnimTilemap.ShowIdle();
                QuestsUtils.ChangeTileView(SaveLoadManager.CurrentSave.QuestsData);

                UpdateDecorUpgradeState();
            } 
          
            
            if (!string.IsNullOrEmpty(SaveLoadManager.CurrentSave.UserId)) {
                FarmerCommunityManager.Instance.PreloadNextFarm().Forget();
            }
            ZhukovskyAnalyticsManager.Instance.SendCustomEvent("technical", new Dictionary<string, object> {
                {"step_name", "02_gameLoad"},
                {"first_start", SaveLoadManager.CurrentSave.FirstLoad}
            }, true);
            ExpeditionsUtils.Log("session", $"coins={SaveLoadManager.CurrentSave.Coins}|crops={SaveLoadManager.CurrentSave.CropPoints}|clock={SaveLoadManager.CurrentSave.ClockEnergy}");
            SaveLoadManager.CurrentSave.FirstLoad = false;
            SaveLoadManager.SaveGame();
            
            FirstSessionManager firstSessionManager = new();
            firstSessionManager.TryStartFtue();
            Story.WelcomeBackDialog.TryShow();
            ExpeditionsHud.TryShowReturnOnEnter();
            Onboarding.OnboardingFlow.TryResume();
            Neighbours.NeighbourHelpUtils.ApplyPendingAsync().Forget();
        }

        public static void UpdateDecorUpgradeState() {
            int decorUpgradeState = 1;
            if (UnlockableUtils.HasUnlockable(nameof(Unlockable.Field1))) {
                decorUpgradeState++;
            }

            if (UnlockableUtils.HasUnlockable(nameof(Unlockable.Field2))) {
                decorUpgradeState++;
            }

            if (AnimatedFarmBackground.Instance != null) {
                AnimatedFarmBackground.Instance.SetUpgradeState(decorUpgradeState);
            }
        }

        private static void Init() {
            SmartTilemap.IsShowingOtherFarm = false;
            PlayerController.Instance.Init();
            UIHud.Instance.FastPanelScript.Init();
            TilesTable.Instance.CreateDictionary();
        }

        private static void LoadGame() {
            if (GameModeManager.Instance.DoNotSave)
                SaveLoadManager.ClearSave();

            SetLoadedData();
        }

        private static void SetLoadedData() {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            Energy.Instance.SetEnergy(save.Energy);
            Clock.Instance.SetEnergy(save.ClockEnergy);

            SmartTilemap.Instance.GenerateTilesWithData(save.TilesData);

            InventoryManager.Instance.SetInventoryWithData();
            UIHud.Instance.FastPanelScript.UpdateToolsImages();

            // В этом методе запускается ежесекудный корутин, который подсчитывает кол-во прошедших дней.

            DateTime dateTime = DateTime.Parse(save.Date, CultureInfo.InvariantCulture);
            TimeManager.Instance.SetDaysWithData(save.Days, dateTime);
        }
    }
}