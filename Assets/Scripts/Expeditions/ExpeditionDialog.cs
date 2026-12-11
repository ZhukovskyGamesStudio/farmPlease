using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Dialogs;
using Managers;
using Tables;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Expeditions {
    /// <summary>
    /// Planet map with regions, trip choice and the backpack: put crops into locked cell groups to open them.
    /// Built from code; the prefab is only the root object.
    /// </summary>
    public class ExpeditionDialog : DialogBase {
        private RectTransform _window, _right, _pins, _intro;
        private RegionConfig _region;
        private TripConfig _trip;
        private readonly HashSet<char> _loaded = new();
        private TextMeshProUGUI _timerText;
        private float _nextTick;

        protected override bool IsHideProfile => true;

        private ExpeditionsConfig Config => ExpeditionsConfig.Instance;
        private ExpeditionsArt Art => ExpeditionsArt.Instance;

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            Build();
            await base.Show(onClose, onHideUI);
        }

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, Art.Cell, new Color(0.10f, 0.10f, 0.20f), true);
            window.raycastTarget = true;
            _window = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(224, 134));

            if (Art.StarsBg != null) {
                Image stars = Image("Stars", _window, Art.StarsBg, new Color(1, 1, 1, 0.35f));
                stars.preserveAspect = false;
                stars.rectTransform.Stretch();
                stars.rectTransform.offsetMin = new Vector2(2, 2);
                stars.rectTransform.offsetMax = new Vector2(-2, -2);
            }

            Image planet = Image("Planet", _window, Art.Planet, Color.white);
            planet.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-56, -4), new Vector2(100, 98));
            _pins = Rect("Pins", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(-56, -4), new Vector2(100, 98));

            TextMeshProUGUI header = Text("Header", _window, L("Карта Галатеи-38", "Galatea-38 map"), 7, Accent, big: true);
            header.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-56, 57), new Vector2(104, 10));

            _right = Rect("Right", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(54, 0), new Vector2(108, 134));

            Image close = Image("Close", _window, Art.Close, Color.white);
            close.rectTransform.Place(new Vector2(1, 1), new Vector2(-8, -8), new Vector2(11, 11));
            Button(close, CloseByButton);

            _region = Config.Regions.FirstOrDefault(r => r.Id == ExpeditionsUtils.Active.Region) ??
                      Config.Regions.Last(r => ExpeditionsUtils.IsRegionUnlocked(r) || r == Config.Regions[0]);
            _trip = _region.Trips[0];
            Redraw();

            if (!ExpeditionsUtils.Save.IntroShown) {
                ShowIntro();
            }
        }

        private void Redraw() {
            DrawPins();
            DestroyChildren(_right);
            _timerText = null;
            if (ExpeditionsUtils.IsBack) {
                DrawBack();
            } else if (ExpeditionsUtils.IsAway) {
                DrawAway();
            } else {
                DrawChoice();
            }
        }

        private void DrawPins() {
            DestroyChildren(_pins);
            foreach (RegionConfig region in Config.Regions) {
                bool unlocked = ExpeditionsUtils.IsRegionUnlocked(region);
                bool selected = region == _region;
                bool botHere = ExpeditionsUtils.Active.IsActive && ExpeditionsUtils.Active.Region == region.Id;
                var position = new Vector2(region.MapX, region.MapY);

                Image frame = Image("Pin_" + region.Id, _pins, Art.Cell,
                    selected ? Accent : new Color(0.1f, 0.1f, 0.2f, 0.85f), true);
                frame.rectTransform.Place(new Vector2(0.5f, 0.5f), position, new Vector2(26, 26));
                Button(frame, () => SelectRegion(region));

                Image icon = Image("Icon", frame.transform, Art.Biome(region.Biome), unlocked ? Color.white : new Color(0.3f, 0.3f, 0.35f));
                icon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));

                string label = unlocked
                    ? L(region.NameRu, region.NameEn)
                    : L($"ур. {ExpeditionsUtils.ShownLevel(region.MinLevel)}", $"lvl {ExpeditionsUtils.ShownLevel(region.MinLevel)}");
                TextMeshProUGUI text = Text("Name", frame.transform, label, 5, unlocked ? Paper : Grey);
                text.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, -5), new Vector2(50, 7));

                if (botHere) {
                    Image rocket = Image("Bot", frame.transform, Art.Rocket, Color.white);
                    rocket.rectTransform.Place(new Vector2(1, 1), new Vector2(-2, -2), new Vector2(14, 7));
                    rocket.rectTransform.DOAnchorPosY(-4, 0.6f).SetLoops(-1, LoopType.Yoyo).SetLink(rocket.gameObject);
                }
            }
        }

        private void SelectRegion(RegionConfig region) {
            if (ExpeditionsUtils.Active.IsActive) {
                return;
            }

            if (!ExpeditionsUtils.IsRegionUnlocked(region)) {
                Toast(L($"Регион откроется на {ExpeditionsUtils.ShownLevel(region.MinLevel)} уровне",
                    $"Opens at level {ExpeditionsUtils.ShownLevel(region.MinLevel)}"));
                return;
            }

            _region = region;
            _trip = region.Trips[0];
            _loaded.Clear();
            Redraw();
        }

        #region Choice

        private void DrawChoice() {
            TextMeshProUGUI title = Text("Title", _right, L(_region.NameRu, _region.NameEn), 8, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(104, 10));

            TextMeshProUGUI desc = Text("Desc", _right, L(_region.DescRu, _region.DescEn), 5, Paper);
            desc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -17), new Vector2(104, 8));

            for (int i = 0; i < _region.Trips.Count; i++) {
                TripConfig trip = _region.Trips[i];
                bool selected = trip == _trip;
                string duration = ExpeditionsUtils.FormatDuration(TimeSpan.FromMinutes(trip.Minutes));
                (Button button, _) = TextButton("Trip_" + trip.Id, _right, duration, selected ? Accent : Grey, () => {
                    _trip = trip;
                    _loaded.Clear();
                    Redraw();
                }, 5);
                float x = (i - (_region.Trips.Count - 1) / 2f) * 34;
                ((RectTransform)button.transform).Place(new Vector2(0.5f, 1), new Vector2(x, -28), new Vector2(32, 10));
            }

            DrawBackpack(_trip.Layout.Count, _trip.Width, new Vector2(0, -4), (x, y, cell) => DrawChoiceCell(x, y, cell));

            Dictionary<Crop, int> needed = ExpeditionsUtils.CropsNeeded(_trip, _loaded);
            string need = needed.Count == 0
                ? L("Нажми на тёмные ячейки, чтобы положить овощи", "Tap dark cells to put crops in")
                : string.Join(", ", needed.Select(n => $"{ExpeditionsUtils.CropName(n.Key)} {n.Value}"));
            TextMeshProUGUI needText = Text("Need", _right, need, 5, Paper);
            needText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(104, 10));

            int open = CountOpen();
            string first = ExpeditionsUtils.Save.FirstTripDone ? "" : L(" · Первый поход: 1 мин", " · First trip: 1 min");
            TextMeshProUGUI info = Text("Info", _right,
                L($"Ячеек с добычей: {open} · Опыт +{_trip.Xp}", $"Loot cells: {open} · XP +{_trip.Xp}") + first, 5, Accent);
            info.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 19), new Vector2(104, 7));

            (Button send, _) = TextButton("Send", _right, L("Отправить бота", "Send the bot"), Green, Send, 6);
            ((RectTransform)send.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(64, 12));
            send.interactable = ExpeditionsUtils.HasCrops(needed);
        }

        private int CountOpen() {
            int count = 0;
            for (int y = 0; y < _trip.Height; y++) {
                for (int x = 0; x < _trip.Width; x++) {
                    char cell = _trip.Cell(x, y);
                    if (cell == '#' || _loaded.Contains(cell)) {
                        count++;
                    }
                }
            }

            return count;
        }

        private void DrawChoiceCell(int x, int y, Transform bag) {
            char cell = _trip.Cell(x, y);
            if (cell == '.') {
                return;
            }

            Image image = CellImage(x, y, bag, cell == '#' || _loaded.Contains(cell) ? CellOpen : CellLocked);
            if (cell == '#') {
                return;
            }

            LockConfig lockConfig = _trip.Locks.Find(l => l.Letter == cell);
            if (lockConfig == null) {
                return;
            }

            Crop crop = ExpeditionsUtils.ParseCrop(lockConfig.Crop);
            bool loaded = _loaded.Contains(cell);
            Image cropIcon = Image("Crop", image.transform, CropsTable.CropByType(crop)?.VegSprite, new Color(1, 1, 1, loaded ? 1f : 0.55f));
            cropIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CELL - 1, CELL - 1));
            Button(image, () => ToggleGroup(cell, crop));
        }

        private void ToggleGroup(char group, Crop crop) {
            if (_loaded.Contains(group)) {
                _loaded.Remove(group);
                Redraw();
                return;
            }

            var withGroup = new HashSet<char>(_loaded) { group };
            Dictionary<Crop, int> needed = ExpeditionsUtils.CropsNeeded(_trip, withGroup);
            int owned = ExpeditionsUtils.CropsOwned(crop);
            if (owned < needed[crop]) {
                Toast(L($"Нужно {needed[crop]} шт.: {ExpeditionsUtils.CropName(crop)}, а у тебя {owned}",
                    $"Need {needed[crop]} {ExpeditionsUtils.CropName(crop)}, you have {owned}"));
                return;
            }

            _loaded.Add(group);
            Audio.Instance.PlaySound(Sounds.Seeded);
            Redraw();
        }

        private void Send() {
            ExpeditionsUtils.StartExpedition(_region, _trip, _loaded);
            _loaded.Clear();
            Audio.Instance.PlaySound(Sounds.Collect);
            ExpeditionsHud.Instance?.Refresh();
            Redraw();
        }

        #endregion

        #region Away and back

        private void DrawAway() {
            ActiveExpedition active = ExpeditionsUtils.Active;
            RegionConfig region = Config.Region(active.Region);
            TextMeshProUGUI title = Text("Title", _right, L("Бот в походе", "The bot is away"), 8, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -9), new Vector2(104, 10));

            TextMeshProUGUI where = Text("Where", _right, L(region?.NameRu, region?.NameEn), 6, Paper);
            where.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(104, 8));

            var open = new HashSet<string>(active.OpenCells);
            DrawBackpack(active.Height, active.Width, new Vector2(0, 6), (x, y, bag) => {
                if (open.Contains($"{x},{y}")) {
                    Image cell = CellImage(x, y, bag, CellOpen);
                    TextMeshProUGUI q = Text("Q", cell.transform, "?", 6, LeatherDark);
                    q.rectTransform.Stretch();
                }
            });

            _timerText = Text("Timer", _right, "", 10, Paper, big: true);
            _timerText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(104, 12));

            DateTime back = new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(active.EndMs).ToLocalTime();
            TextMeshProUGUI when = Text("When", _right, L($"Вернётся в {back:HH:mm}", $"Back at {back:HH:mm}"), 5, Accent);
            when.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(104, 7));
            Tick();
        }

        private void DrawBack() {
            TextMeshProUGUI title = Text("Title", _right, L("Бот вернулся!", "The bot is back!"), 8, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(104, 10));

            Image bag = Image("Bag", _right, Art.Backpack, Color.white);
            bag.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(28, 40));
            bag.rectTransform.DOPunchScale(Vector3.one * 0.1f, 0.8f, 2).SetLoops(-1).SetLink(bag.gameObject);

            (Button open, _) = TextButton("Open", _right, L("Открыть рюкзак", "Open the backpack"), Green, () => {
                CloseByButton();
                ExpeditionsHud.ShowReturn();
            }, 6);
            ((RectTransform)open.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(72, 12));
        }

        private void Update() {
            if (_timerText == null || Time.unscaledTime < _nextTick) {
                return;
            }

            Tick();
        }

        private void Tick() {
            _nextTick = Time.unscaledTime + 0.25f;
            if (ExpeditionsUtils.IsBack) {
                Redraw();
                return;
            }

            if (_timerText != null) {
                _timerText.text = ExpeditionsUtils.FormatTimer(ExpeditionsUtils.TimeLeft);
            }
        }

        #endregion

        private void DrawBackpack(int height, int width, Vector2 center, Action<int, int, Transform> drawCell) {
            RectTransform body = Backpack(_right, width, height, center, drawCell);
            float scale = Mathf.Min(1.5f, 100f / body.sizeDelta.x, 58f / (body.sizeDelta.y + 8));
            body.localScale = Vector3.one * Mathf.Max(1f, scale);
        }

        #region Intro and toast

        private void ShowIntro() {
            Image panel = Image("Intro", _window, Art.Cell, new Color(0.08f, 0.08f, 0.16f, 0.97f), true);
            panel.raycastTarget = true;
            _intro = panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 104));

            Image bag = Image("Bag", _intro, Art.Backpack, Color.white);
            bag.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(22, 4), new Vector2(26, 38));

            TextMeshProUGUI text = Text("Text", _intro, L(
                "Бот-сборщик наконец собран! Он может ходить в походы по Галатее-38, пока ты работаешь на ферме.\n\n" +
                "Тёмные ячейки рюкзака закрыты. Положи в них овощи с фермы, и они откроются. " +
                "Бот вернётся, и все открытые ячейки будут полны добычи.\n\nПервый поход займёт всего минуту.",
                "The harvester bot is finally built! It can explore Galatea-38 while you work on the farm.\n\n" +
                "Dark backpack cells are locked. Put crops from the farm into them to open them. " +
                "When the bot is back, every open cell is full of loot.\n\nThe first trip takes just a minute."), 5, Paper,
                TextAlignmentOptions.TopLeft);
            text.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(18, 8), new Vector2(140, 80));

            (Button ok, _) = TextButton("Ok", _intro, L("Понятно!", "Got it!"), Green, () => {
                ExpeditionsUtils.Save.IntroShown = true;
                ExpeditionsUtils.Log("exp_intro");
                SaveLoadManager.SaveGame();
                Destroy(_intro.gameObject);
            }, 6);
            ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(18, 11), new Vector2(50, 12));
        }

        private void Toast(string message) {
            Image toast = Image("Toast", _window, Art.Cell, new Color(0.05f, 0.05f, 0.1f, 0.95f), true);
            toast.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(180, 14));
            TextMeshProUGUI text = Text("Text", toast.transform, message, 5, Accent);
            text.rectTransform.Stretch();
            toast.rectTransform.DOPunchScale(Vector3.one * 0.08f, 0.25f).SetLink(toast.gameObject);
            Destroy(toast.gameObject, 2.2f);
        }

        #endregion

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
