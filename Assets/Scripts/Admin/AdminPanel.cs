using ZhukovskyGames.DebugBridge;
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Expeditions;
using Managers;
using Neighbours;
using Tables;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Admin {
    /// <summary>
    /// Solo playtest panel: jump time, grow, fill, skip, simulate neighbours, replay the story and the tutorial.
    /// F12 or the wrench button. Shown in the editor, in development builds and for admin saves.
    /// </summary>
    public class AdminPanel : MonoBehaviour {
        private static AdminPanel _instance;
        private static bool _argSnapshotLoaded;
        private RectTransform _panel, _content;
        private TextMeshProUGUI _status;
        private string _tab = "farm";
        private float _nextStatus;

        public static bool IsOpen => _instance != null && _instance._panel.gameObject.activeSelf;

#if DEBUG_BRIDGE
        private const bool IS_TEST_BUILD = true;
#else
        private const bool IS_TEST_BUILD = false;
#endif

        private static readonly bool AdminArg = Array.IndexOf(Environment.GetCommandLineArgs(), "-admin") >= 0;

        /// <summary>Editor, development and Debug Bridge builds, a -admin launch argument, or an admin save.</summary>
        public static bool IsAllowed => Application.isEditor || Debug.isDebugBuild || IS_TEST_BUILD || AdminArg ||
                                        (SaveLoadManager.CurrentSave != null && SaveLoadManager.CurrentSave.IsAdmin);

        public static void Create() {
            if (_instance != null || UIHud.Instance == null) {
                return;
            }

            // -loadSnapshot <file>: start the game from a saved snapshot (once per launch).
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-loadSnapshot");
            if (index >= 0 && index + 1 < args.Length && !_argSnapshotLoaded && System.IO.File.Exists(args[index + 1])) {
                _argSnapshotLoaded = true;
                LoadSnapshot(args[index + 1]);
                return;
            }

            var go = new GameObject("AdminPanel", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.transform, false);
            go.transform.SetAsLastSibling();
            ((RectTransform)go.transform).Stretch();
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            // Above every HUD canvas, whatever sorting layer it uses (the profile view sits on a higher layer).
            SortingLayer[] layers = SortingLayer.layers;
            canvas.sortingLayerID = layers[layers.Length - 1].id;
            canvas.sortingOrder = 32000;
            go.AddComponent<GraphicRaycaster>();
            _instance = go.AddComponent<AdminPanel>();
            _instance.Build();
            _instance._panel.gameObject.SetActive(false);
        }

        public static void Toggle() {
            if (_instance == null) {
                Create();
            }

            if (_instance == null || !IsAllowed) {
                return;
            }

            bool show = !_instance._panel.gameObject.activeSelf;
            _instance._panel.gameObject.SetActive(show);
            _instance.transform.SetAsLastSibling();
            if (show) {
                _instance._panel.anchoredPosition = new Vector2(-PANEL_W / 2f, 0);
                _instance._panel.DOAnchorPosX(PANEL_W / 2f, 0.2f).SetEase(Ease.OutQuad).SetSnapping(true).SetLink(_instance.gameObject);
                _instance.Redraw();
            }
        }

        private void Update() {
            if (BridgeInput.GetKeyDown(KeyCode.F12) || Input.GetKeyDown(KeyCode.F12)) {
                Toggle();
            }

            if (_panel.gameObject.activeSelf && Time.unscaledTime > _nextStatus) {
                _nextStatus = Time.unscaledTime + 0.5f;
                UpdateStatus();
            }
        }

        private const int PANEL_W = 132, ROW = 11, BUTTON_H = 10;

        private void Build() {
            transform.Snap();
            Image back = Image("Panel", transform, ExpeditionsArt.Instance.Cell, new Color(0.06f, 0.06f, 0.12f, 0.96f), true);
            back.raycastTarget = true;
            _panel = back.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(PANEL_W / 2f, 0), new Vector2(PANEL_W, 144));

            TextMeshProUGUI title = Text("Title", _panel, "ADMIN", 0, Red, TextAlignmentOptions.Left, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(4 + 30, -7), new Vector2(60, 10));
            (Button close, _) = TextButton("Close", _panel, "x", Grey, Toggle);
            ((RectTransform)close.transform).Place(new Vector2(1, 1), new Vector2(-8, -7), new Vector2(12, BUTTON_H));

            string[] tabs = { "farm", "time", "trips", "help", "story", "tut", "saves", "log" };
            string[] labels = { "Ферма", "Время", "Походы", "Соседи", "Сюжет", "Обуч.", "Сейвы", "Лог" };
            for (int i = 0; i < tabs.Length; i++) {
                string tab = tabs[i];
                (Button b, _) = TextButton("Tab_" + tab, _panel, labels[i], Grey, () => {
                    _tab = tab;
                    Redraw();
                });
                RectTransform r = (RectTransform)b.transform;
                r.anchorMin = r.anchorMax = new Vector2(0, 1);
                r.pivot = new Vector2(0, 1);
                r.anchoredPosition = new Vector2(2 + (i % 4) * 32, -14 - (i / 4) * ROW);
                r.sizeDelta = new Vector2(31, BUTTON_H);
            }

            _status = Text("Status", _panel, "", 0, Accent, TextAlignmentOptions.TopLeft);
            _status.textWrappingMode = TextWrappingModes.NoWrap;
            _status.overflowMode = TextOverflowModes.Overflow;
            _status.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(PANEL_W - 4, 26));

            _content = Rect("Content", _panel);
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.anchoredPosition = new Vector2(0, -38);
            _content.sizeDelta = new Vector2(PANEL_W - 4, 80);
        }

        private void Redraw() {
            DestroyChildren(_content);
            foreach (Transform child in _panel) {
                if (child.name.StartsWith("Tab_")) {
                    ((Image)child.GetComponent<Button>().targetGraphic).color = child.name == "Tab_" + _tab ? Accent : Grey;
                }
            }

            _row = 0;
            switch (_tab) {
                case "farm": DrawFarm(); break;
                case "time": DrawTime(); break;
                case "trips": DrawTrips(); break;
                case "help": DrawHelp(); break;
                case "story": DrawStory(); break;
                case "tut": DrawTutorial(); break;
                case "saves": DrawSaves(); break;
                case "log": DrawLog(); break;
            }

            UpdateStatus();
        }

        private int _row;

        private void Btn(string label, Action action, bool half = false) {
            if (!half && _row % 2 == 1) {
                _row++;
            }

            int line = _row / 2;
            const int full = PANEL_W - 4, halfWidth = (PANEL_W - 4 - 2) / 2;
            int width = half ? halfWidth : full;
            float x = half ? (_row % 2 == 0 ? -(halfWidth + 2) / 2f : (halfWidth + 2) / 2f) : 0;
            float y = -line * ROW - BUTTON_H / 2f;
            (Button b, TextMeshProUGUI text) = TextButton("Btn_" + label, _content, label, new Color(0.3f, 0.32f, 0.45f), () => {
                try {
                    action();
                    Gen.Sfx("tick");
                } catch (Exception e) {
                    Debug.LogException(e);
                    HudToast.Show("Admin: " + e.Message);
                }

                UpdateStatus();
            });
            ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(x, y), new Vector2(width, BUTTON_H));
            text.color = Paper;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            _row += half ? 1 : 2;
        }

        private void Gap() {
            if (_row % 2 == 1) {
                _row++;
            }
        }

        #region Tabs

        private void DrawFarm() {
            Btn("+100 монет", () => InventoryManager.Instance.AddCoins(100), true);
            Btn("+1 уровень", () => AdminManager.Instance.AddXpToNextLevel(), true);
            Btn("Энергия 7", () => {
                Energy.Instance.RestoreEnergy(Energy.MAX_ENERGY);
                UIHud.Instance.SetBattery(SaveLoadManager.CurrentSave.Energy);
            }, true);
            Btn("Часы 7/7", () => Clock.Instance.RefillToMaxEnergy(), true);
            Btn("День +1 (даром)", () => AdminManager.Instance.NextDay(), true);
            Btn("Вырастить всё", () => GrowAll().Forget(), true);
            Btn("+10 урожая", () => {
                foreach (Crop crop in UnlockedCrops()) {
                    InventoryManager.Instance.AddCollectedCrop(crop, 10);
                }

                InventoryManager.Instance.UpdateInventoryUI();
            }, true);
            Btn("+5 семян", () => {
                foreach (Crop crop in UnlockedCrops()) {
                    InventoryManager.Instance.AddSeed(crop, 5);
                }
            }, true);
            Btn("+3 инструмента", () => {
                foreach (ToolBuff tool in ToolsTable.Tools.Where(t => t != ToolBuff.None)) {
                    InventoryManager.Instance.AddTool(tool, 3);
                }
            }, true);
            Btn("Открыть всё", () => AdminManager.Instance.UnlockEverything(), true);
            Gap();
            Btn("Сбросить сохранение и выйти", () => {
                SaveSnapshot("before_reset");
                SaveLoadManager.ClearSave();
                Clock.DebugOffsetMs = 0;
                Application.Quit();
            });
        }

        private void DrawTime() {
            Btn("+10 минут", () => Shift(10), true);
            Btn("+1 час", () => Shift(60), true);
            Btn("+3 часа", () => Shift(180), true);
            Btn("+8 часов", () => Shift(480), true);
            Btn("+1 сутки", () => Shift(1440), true);
            Btn("+7 суток", () => Shift(1440 * 7), true);
            Gap();
            Btn("Вернуть время", () => {
                Clock.DebugOffsetMs = 0;
                HudToast.Show("Сдвиг времени сброшен");
            });
            Btn("7 дней подряд (за заряды)", () => SkipDays(7).Forget());
            Btn("Экран «С возвращением» (8 ч)", () => {
                Toggle();
                Dialogs.DialogsManager.Instance.ShowDialogWithData(typeof(Story.WelcomeBackDialog),
                    new Story.WelcomeBackData { AwayMs = 8 * 3600_000L });
            });
        }

        private static void Shift(int minutes) {
            Clock.DebugOffsetMs += minutes * 60_000L;
            Clock.Instance.TryRefillForRealtimePassed();
            ExpeditionsHud.Instance?.Refresh();
            HudToast.Show($"Время: +{minutes} мин");
        }

        private void DrawTrips() {
            Btn("Бот вернулся", ExpeditionsUtils.FinishNow, true);
            Btn("Открыть карту", () => Dialogs.DialogsManager.Instance.ShowDialog(typeof(ExpeditionDialog)), true);
            Btn("+10 материалов", () => {
                foreach (MaterialConfig m in ExpeditionsConfig.Instance.Materials) {
                    ExpeditionBases.Add(m.Id, 10);
                }
            }, true);
            Btn("+1 записка", () => Story.StoryManager.AddNotes(1), true);
            Btn("Базы +1 ур.", () => {
                foreach (RegionConfig region in ExpeditionsConfig.Instance.Regions.Where(ExpeditionBases.HasBaseConfig)) {
                    BaseLevelConfig next = ExpeditionBases.NextLevel(region);
                    if (next != null) {
                        foreach (ItemAmount c in next.Cost) {
                            ExpeditionBases.Add(c.Id, c.Amount);
                        }

                        ExpeditionBases.Build(region);
                    }
                }
            }, true);
            Btn("Снести базы", () => {
                ExpeditionsUtils.Save.Bases.Clear();
                SaveLoadManager.SaveGame();
            }, true);
            Btn("Все регионы", () => {
                int max = ExpeditionsConfig.Instance.Regions.Max(r => r.MinLevel);
                if (SaveLoadManager.CurrentSave.CurrentLevel < max) {
                    SaveLoadManager.CurrentSave.CurrentLevel = max;
                    UIHud.Instance.ProfileView.SetData(SaveLoadManager.CurrentSave);
                }
            }, true);
            Btn("Сброс походов", () => {
                SaveLoadManager.CurrentSave.Expeditions = new ExpeditionsSaveData();
                SaveLoadManager.SaveGame();
                ExpeditionsHud.Instance?.Refresh();
            }, true);
        }

        private void DrawHelp() {
            Btn("Соседи помогли (5)", () => NeighbourHelpUtils.SimulateLocal(5));
            Btn("Проверить сервер", () => NeighbourHelpUtils.ApplyPendingAsync().Forget(), true);
            Btn("К соседу", () => {
                if (FarmerCommunityManager.Instance.IsNextFarmLoaded) {
                    Toggle();
                    FarmerCommunityManager.Instance.GoToNextFarmer().Forget();
                } else {
                    HudToast.Show("Соседей пока нет");
                }
            }, true);
            Btn("+5 цветов", () => FlowerShop.AddFlowers(5), true);
            Btn("Магазин", () => Dialogs.DialogsManager.Instance.ShowDialog(typeof(FlowerShopDialog)), true);
            Btn("Сброс магазина", FlowerShop.ResetAll, true);
            Btn("Снять метки", () => {
                SaveLoadManager.CurrentSave.HelpMarks.Clear();
                SaveLoadManager.SaveGame();
            }, true);
        }

        private void DrawStory() {
            Btn("Следующая сцена", () => {
                Story.BeatConfig next = Story.StoryConfig.Instance.Beats.FirstOrDefault(b => !Story.StoryManager.Seen.Contains(b.Id));
                if (next == null) {
                    HudToast.Show("Сцены кончились");
                    return;
                }

                Toggle();
                Story.StoryManager.Play(next, true);
            });
            Btn("Журнал", () => Dialogs.DialogsManager.Instance.ShowDialog(typeof(Story.StoryJournalDialog)), true);
            Btn("Сброс сюжета", Story.StoryManager.ResetAll, true);
        }

        private void DrawTutorial() {
            Btn("Начать обучение заново", () => {
                Toggle();
                Onboarding.OnboardingFlow.Restart();
            });
            Btn("Пропустить обучение", Onboarding.OnboardingFlow.Skip);
        }

        private static string SnapshotsDir => System.IO.Path.Combine(Application.persistentDataPath, "Snapshots");

        /// <summary>Saves the current save as a JSON file: a point to come back to while judging progression.</summary>
        private static string SaveSnapshot(string label) {
            System.IO.Directory.CreateDirectory(SnapshotsDir);
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            string name = $"{DateTime.Now:MMdd_HHmm}_{label}_lvl{ExpeditionsUtils.ShownLevel(save.CurrentLevel)}_d{save.TotalDays}.json";
            System.IO.File.WriteAllText(System.IO.Path.Combine(SnapshotsDir, name), SaveLoadManager.GenerateJsonString());
            return name;
        }

        private void DrawSaves() {
            Btn("Сделать снимок", () => {
                string name = SaveSnapshot("snap");
                HudToast.Show("Снимок: " + name);
                Redraw();
            }, true);
            Btn("Открыть папку", () => Application.OpenURL("file:///" + SnapshotsDir.Replace('\\', '/')), true);
            string[] files = System.IO.Directory.Exists(SnapshotsDir)
                ? System.IO.Directory.GetFiles(SnapshotsDir, "*.json").OrderByDescending(System.IO.File.GetLastWriteTime).Take(6).ToArray()
                : Array.Empty<string>();
            foreach (string file in files) {
                string path = file;
                Btn("> " + System.IO.Path.GetFileNameWithoutExtension(file), () => LoadSnapshot(path));
            }
        }

        public static void LoadSnapshot(string path) {
            SaveSnapshot("autosave");
            SaveLoadManager.ReplaceSave(System.IO.File.ReadAllText(path));
        }

        private void DrawLog() {
            List<string> log = SaveLoadManager.CurrentSave.PlaytestLog ?? new List<string>();
            string text = string.Join("\n", log.Skip(Math.Max(0, log.Count - 9)).Select(l => {
                string[] parts = l.Split('|');
                if (parts.Length < 2 || !long.TryParse(parts[0], out long unix)) {
                    return l;
                }

                string time = DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("HH:mm");
                return time + " " + string.Join(" ", parts.Skip(1));
            }));
            TextMeshProUGUI t = Text("Log", _content, text, 0, Paper, TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Truncate;
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(PANEL_W - 4, 72));
        }

        #endregion

        private void UpdateStatus() {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            if (save == null || _status == null) {
                return;
            }

            TimeSpan offset = TimeSpan.FromMilliseconds(Clock.DebugOffsetMs);
            string trip = ExpeditionsUtils.IsAway ? ExpeditionsUtils.FormatTimer(ExpeditionsUtils.TimeLeft) : ExpeditionsUtils.IsBack ? "вернулся" : "дома";
            _status.text = $"ур.{ExpeditionsUtils.ShownLevel(save.CurrentLevel)} xp{save.Xp} · {save.Coins}м · день {save.TotalDays}\n" +
                           $"эн. {save.Energy} · часы {save.ClockEnergy}/7 · +{(int)offset.TotalHours}:{offset.Minutes:00}\n" +
                           $"бот: {trip} · {ExpeditionsUtils.Save.TripsCompleted} пох. · цв. {FlowerShop.Flowers}";
        }

        private static List<Crop> UnlockedCrops() =>
            CropsTable.CropsTypes.Where(c => c != Crop.None && c != Crop.Weed && UnlockableUtils.HasUnlockable(c)).ToList();

        private static async UniTaskVoid GrowAll() {
            for (int i = 0; i < 6; i++) {
                foreach (SmartTile tile in SmartTilemap.Instance.GetAllTiles()) {
                    if (tile.CanBeWatered()) {
                        await tile.OnWatered(0.01f);
                    }

                    if (tile.CanbeNewDayed()) {
                        await tile.OnNeyDayed(0.01f);
                    }
                }
            }

            SaveLoadManager.SaveGame();
            HudToast.Show("Всё выросло");
        }

        private static async UniTaskVoid SkipDays(int days) {
            for (int i = 0; i < days; i++) {
                await UniTask.WaitUntil(() => PlayerController.CanInteract);
                Clock.Instance.RefillToMaxEnergy();
                AdminManager.Instance.NextDay();
                await UniTask.Delay(300);
            }
        }
    }
}
