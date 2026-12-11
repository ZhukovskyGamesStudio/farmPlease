using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Expeditions;
using Managers;
using Tables;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Onboarding {
    [Serializable]
    public class OnboardingSaveData {
        /// <summary>-1: never started (old saves), 0..N: current step, DONE: finished.</summary>
        public int Step = -1;
    }

    /// <summary>
    /// First session on the real farm, one mechanic at a time: hoe, seed, water, new day, harvest, sell, first trip.
    /// Progress is saved per step, so quitting never restarts it and nothing planted is lost.
    /// A card at the top of the screen explains the step; an arrow points at the button to press.
    /// </summary>
    public class OnboardingFlow : MonoBehaviour {
        public const int DONE = 100;
        private static OnboardingFlow _instance;

        public static bool IsRunning => _instance != null && _instance.enabled && Step >= 0 && Step < DONE;

        private static OnboardingSaveData Save {
            get {
                GameSaveProfile save = SaveLoadManager.CurrentSave;
                save.Onboarding ??= new OnboardingSaveData();
                return save.Onboarding;
            }
        }

        private static int Step {
            get => SaveLoadManager.CurrentSave == null ? DONE : Save.Step;
            set {
                Save.Step = value;
                SaveLoadManager.SaveGame();
            }
        }

        private RectTransform _card, _arrow;
        private TextMeshProUGUI _text, _counter;
        private Button _next;
        private Image _portrait;
        private int _shownStep = -2;
        private int _baseline;
        private float _nextCheck;

        private const int STEP_COUNT = 9;

        /// <summary>
        /// Called instead of the old tutorial for a save without Knowledge.Training:
        /// the real farm is set up at once (so the server player, the clock timer and saving work), then the steps run.
        /// </summary>
        public static void BeginForNewPlayer(Action finishOldTutorialSetup) {
            finishOldTutorialSetup();
            InventoryManager.Instance.AddSeed(Crop.Tomato, 5);
            Step = 0;
            ExpeditionsUtils.Log("tut_start");
            Create();
        }

        /// <summary>On game start: resumes an unfinished onboarding.</summary>
        public static void TryResume() {
            if (Step >= 0 && Step < DONE) {
                Create();
            }
        }

        public static void Restart() {
            Step = 0;
            if ((SaveLoadManager.CurrentSave.Seeds.ContainsKey(Crop.Tomato) ? SaveLoadManager.CurrentSave.Seeds[Crop.Tomato] : 0) < 2) {
                InventoryManager.Instance.AddSeed(Crop.Tomato, 5);
            }

            Create();
            _instance.Show(true);
        }

        public static void Skip() {
            Step = DONE;
            if (_instance != null) {
                _instance.Finish(false);
            }
        }

        private static void Create() {
            if (_instance != null || UIHud.Instance == null) {
                return;
            }

            var go = new GameObject("Onboarding", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.HomeFarmUi.transform, false);
            ((RectTransform)go.transform).Stretch();
            _instance = go.AddComponent<OnboardingFlow>();
            _instance.Build();
        }

        private void Build() {
            transform.Snap();
            Image card = Image("Card", transform, ExpeditionsArt.Instance.Cell, Night, true);
            card.raycastTarget = true;
            _card = card.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(14, -50), new Vector2(212, 42));
            // Between ProfileView (bottom 28) and the farm (top 71), right of the hoe arrow; every step fits in 3 lines

            // The bot at 1:1 in its frame, the text to the right, "Next" under the text
            Image frame = Image("Frame", _card, ExpeditionsArt.Instance.Cell, new Color(0.2f, 0.2f, 0.34f), true);
            frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(27.5f, 0), new Vector2(51, 40));
            _portrait = FitIcon("Bot", frame.transform, Gen.Sprite("portrait_bot"), new Vector2(49, 38));

            _text = Text("Text", _card, "", 0, Paper, TextAlignmentOptions.TopLeft);
            _text.rectTransform.Place(new Vector2(0, 1), new Vector2(57 + 76, -15), new Vector2(152, 24));

            _counter = Label("Counter", _card, "", Grey);
            _counter.alignment = TextAlignmentOptions.Right;
            _counter.rectTransform.anchorMin = _counter.rectTransform.anchorMax = new Vector2(0, 0);
            _counter.rectTransform.pivot = Vector2.zero;
            _counter.rectTransform.anchoredPosition = new Vector2(57, 3);

            (Button next, _) = TextButton("Next", _card, L("Дальше", "Next"), Green, NextPressed);
            _next = next;
            ((RectTransform)next.transform).Place(new Vector2(1, 0), new Vector2(-23, 8), new Vector2(40, 11));

            Sprite arrow = Gen.Sprite("arrow");
            _arrow = Image("Arrow", transform, arrow, Color.white).rectTransform;
            _arrow.sizeDelta = arrow != null ? arrow.rect.size : new Vector2(11, 9);
            _arrow.gameObject.SetActive(false);
            _arrow.Snap();
        }

        private void Update() {
            if (Step >= DONE) {
                return;
            }

            if (Step != _shownStep) {
                Show(false);
            }

            if (Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + 0.3f;
            if (IsStepDone()) {
                Advance();
            }
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);

        #region Steps

        private (string text, Transform target, bool needsNext) StepView(int step) {
            var tools = UIHud.Instance.FastPanelScript.toolButtons;
            return step switch {
                0 => (L("Привет! Я бот-лейка. Ракета упала, зато грядки целы. Давай вырастим первый урожай!",
                    "Hi! I'm the watering-can bot. The rocket crashed, but the garden is fine. Let's grow our first crop!"), null, true),
                1 => (L("Возьми мотыгу (клавиша 1) и вскопай клетку с песком.", "Take the hoe (key 1) and dig a sand cell."),
                    tools[0].transform, false),
                2 => (L("Открой мешок семян (клавиша 2), выбери помидор и посади на вскопанную клетку.",
                    "Open the seed bag (key 2), pick a tomato and plant it on the dug cell."), tools[2].transform, false),
                3 => (L("Полей грядку лейкой (клавиша 3). Без воды помидор не растёт.",
                    "Water the bed with the can (key 3). Tomatoes don't grow without water."), tools[1].transform, false),
                4 => (L("Растения растут ночью. Нажми на часы, чтобы наступил новый день. Заряды часов копятся сами, пока тебя нет.",
                    "Plants grow overnight. Press the clock for a new day. Clock charges refill by themselves while you're away."),
                    UIHud.Instance.ClockView.transform, false),
                5 => (L("Поливай и меняй день, пока помидор не созреет. Каждое действие тратит 1 энергию из 7.",
                    "Water and change the day until the tomato is ripe. Each action costs 1 of 7 energy."), null, false),
                6 => (L("Созрел! Возьми серп (клавиша 4) и собери урожай.", "Ripe! Take the sickle (key 4) and harvest."),
                    tools[3].transform, false),
                7 => (L("Урожай можно продать на весах. Открой их и продай помидоры.", "You can sell crops on the scales. Open them and sell the tomatoes."),
                    UIHud.Instance.ShopsPanel.ScalesButton.transform, false),
                8 => (L("А ещё овощи можно отдать боту в поход по планете. Он вернётся с семенами и находками. Попробуй!",
                    "Crops can also go with the bot on a trip around the planet. It comes back with seeds and finds. Try it!"),
                    ExpeditionsHud.Instance != null ? ExpeditionsHud.Instance.transform : null, true),
                _ => ("", null, true)
            };
        }

        private bool IsStepDone() {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            SmartTile[] tiles = SmartTilemap.Instance.GetAllTiles();
            switch (Step) {
                case 1:
                    return tiles.Count(t => t.type == TileType.Soil) > _baseline;
                case 2:
                    return tiles.Any(t => t.type.ToString().Contains("Seed") && !t.type.ToString().StartsWith("Watered"));
                case 3:
                    return tiles.Any(t => t.type.ToString().StartsWith("Watered") && t.type != TileType.WateredSoil);
                case 4:
                    return save.TotalDays > _baseline;
                case 5:
                    return tiles.Any(IsRipe);
                case 6:
                    return save.CropPoints > _baseline;
                case 7:
                    return save.Coins > _baseline;
                case 8:
                    return ExpeditionsUtils.Active.IsActive || ExpeditionsUtils.Save.TripsCompleted > _baseline;
                default:
                    return false;
            }
        }

        /// <summary>A crop at its last stage (Tomato3, Eggplant3...): earlier stages can be cut too, but give nothing.</summary>
        private static bool IsRipe(SmartTile tile) {
            string name = tile.type.ToString();
            return tile.CanBeCollected() && TilesTable.TileByType(tile.type).collectAmount > 0 &&
                   !name.EndsWith("1") && !name.EndsWith("2") && !name.Contains("Seed") && tile.type != TileType.BeautyflowerSibling;
        }

        private int Baseline(int step) {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            return step switch {
                1 => SmartTilemap.Instance.GetAllTiles().Count(t => t.type == TileType.Soil),
                4 => save.TotalDays,
                6 => save.CropPoints,
                7 => save.Coins,
                8 => ExpeditionsUtils.Save.TripsCompleted,
                _ => 0
            };
        }

        #endregion

        private void Show(bool force) {
            if (Step >= DONE) {
                Finish(false);
                return;
            }

            if (!force && _shownStep == Step) {
                return;
            }

            _shownStep = Step;
            _baseline = Baseline(Step);
            (string text, Transform target, bool needsNext) = StepView(Step);
            _text.text = text;
            _text.maxVisibleCharacters = 0;
            DOTween.To(() => _text.maxVisibleCharacters, v => _text.maxVisibleCharacters = v, text.Length, text.Length * 0.015f)
                .SetLink(_text.gameObject);
            _counter.text = $"{Mathf.Min(Step + 1, STEP_COUNT)}/{STEP_COUNT}";
            _counter.rectTransform.sizeDelta = new Vector2(TextWidth(_counter, _counter.text), LINE);
            _next.gameObject.SetActive(needsNext);
            if (Step == 8) {
                ((TMP_Text)_next.GetComponentInChildren<TextMeshProUGUI>()).text = L("Потом", "Later");
            }

            _card.DOKill(true);
            _card.DOAnchorPosY(-40, 0.2f).From().SetEase(Ease.OutQuad).SetSnapping(true).SetLink(_card.gameObject);
            _portrait.rectTransform.DOKill(true);
            _portrait.rectTransform.DOAnchorPosY(2, 0.1f).SetLoops(2, LoopType.Yoyo).SetSnapping(true).SetLink(_portrait.gameObject);
            Gen.Sfx("blip_talk", 0.6f);
            ApplyUi();
            PointAt(target);
        }

        private void PointAt(Transform target) {
            _arrow.DOKill();
            if (target == null || !target.gameObject.activeInHierarchy) {
                _arrow.gameObject.SetActive(false);
                return;
            }

            _arrow.gameObject.SetActive(true);
            _arrow.SetParent(target, false);
            _arrow.anchorMin = _arrow.anchorMax = new Vector2(1, 0.5f);
            bool rightSide = target.position.x > Screen.width * 0.5f;
            _arrow.localScale = new Vector3(rightSide ? -1 : 1, 1, 1);
            _arrow.anchorMin = _arrow.anchorMax = new Vector2(rightSide ? 0 : 1, 0.5f);
            float x = rightSide ? -9 : 9;
            _arrow.anchoredPosition = new Vector2(x, 0);
            _arrow.DOAnchorPosX(x + (rightSide ? -3 : 3), 0.4f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetSnapping(true)
                .SetLink(_arrow.gameObject);
        }

        /// <summary>One mechanic at a time: shops and the book appear once the basics are done.</summary>
        private static void ApplyUi() {
            bool basics = Step >= 8;
            UIHud.Instance.ShopsPanel.gameObject.SetActive(true);
            UIHud.Instance.ShopsPanel.SeedShopButton.gameObject.SetActive(basics);
            UIHud.Instance.ShopsPanel.ToolShopButton.gameObject.SetActive(basics && UnlockableUtils.HasUnlockable(nameof(Unlockable.ToolShop)));
            UIHud.Instance.ShopsPanel.BuildingShopButton.gameObject.SetActive(basics);
            UIHud.Instance.ShopsPanel.ScalesButton.gameObject.SetActive(Step >= 7);
            UIHud.Instance.CroponomButton.gameObject.SetActive(basics);
            UIHud.Instance.QuestsInvisibleButton.gameObject.SetActive(Step >= 8);
        }

        private void NextPressed() {
            Gen.Sfx("tick");
            if (Step == 8) {
                Finish(true);
                return;
            }

            Advance();
        }

        private void Advance() {
            ExpeditionsUtils.Log("tut_step", Step.ToString());
            Gen.Sfx("reveal");
            Step++;
            if (Step >= STEP_COUNT) {
                Finish(true);
            }
        }

        private void Finish(bool celebrate) {
            Step = DONE;
            if (celebrate) {
                ExpeditionsUtils.Log("tut_done");
                Gen.Sfx("fanfare");
                Neighbours.HudToast.Show(L("Ферма твоя! Заглядывай в журнал и на карту планеты.", "The farm is yours! Check the journal and the planet map."));
            }

            _arrow.DOKill();
            Destroy(_arrow.gameObject);
            UIHud.Instance.UpdateLockedUI();
            UIHud.Instance.ShopsPanel.SeedShopButton.gameObject.SetActive(true);
            UIHud.Instance.ShopsPanel.BuildingShopButton.gameObject.SetActive(true);
            UIHud.Instance.ShopsPanel.ScalesButton.gameObject.SetActive(true);
            UIHud.Instance.CroponomButton.gameObject.SetActive(true);
            UIHud.Instance.QuestsInvisibleButton.gameObject.SetActive(true);
            var fade = _card.gameObject.AddComponent<CanvasGroup>();
            fade.DOFade(0, 0.2f).SetLink(_card.gameObject).OnComplete(() => Destroy(gameObject));
            _instance = null;
        }

        private void OnDestroy() {
            if (_instance == this) {
                _instance = null;
            }

            if (_arrow != null) {
                Destroy(_arrow.gameObject);
            }
        }
    }
}
