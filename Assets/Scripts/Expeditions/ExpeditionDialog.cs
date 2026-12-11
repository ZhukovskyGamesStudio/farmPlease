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
    /// The planet with its regions on the left, the trip or base of the selected region on the right.
    /// Built from code on the 256x144 pixel canvas: fonts at their native sizes, sprites 1:1, everything snapped.
    /// </summary>
    public class ExpeditionDialog : DialogBase {
        private const int WINDOW_W = 252, WINDOW_H = 140;
        private const int RIGHT_W = 128, RIGHT_X = 62;
        private static readonly Vector2 PlanetCenter = new(-64, -6);
        private static readonly Vector2 SpaceCenter = new(-18, 42);
        private static readonly Color PanelDark = new(0.16f, 0.16f, 0.28f);
        private static readonly Color TagBack = new(0.06f, 0.06f, 0.12f, 0.85f);

        private RectTransform _window, _right, _intro, _space;
        private TextMeshProUGUI _regionTitle, _regionDesc;
        private PlanetMap _planet;
        private RegionConfig _region;
        private TripConfig _trip;
        private readonly HashSet<char> _loaded = new();
        private TextMeshProUGUI _timerText;
        private float _nextTick;
        private bool _baseView;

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
            root.Snap();
            root.AboveHud();

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, Art.Cell, new Color(0.10f, 0.10f, 0.20f), true);
            window.raycastTarget = true;
            _window = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(WINDOW_W, WINDOW_H));

            if (Art.StarsBg != null) {
                // The planet dialog's own starfield, 1:1, cropped by the window
                RectTransform mask = Rect("StarsMask", _window);
                mask.Stretch();
                mask.offsetMin = new Vector2(2, 2);
                mask.offsetMax = new Vector2(-2, -2);
                mask.gameObject.AddComponent<RectMask2D>();
                Image stars = Icon("Stars", mask, Art.StarsBg);
                stars.color = new Color(1, 1, 1, 0.5f);
                stars.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);
            }

            // The selected region's name over the planet, its description under it
            _regionTitle = Text("RegionTitle", _window, "", 0, Accent, big: true);
            _regionTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(62, -8), new Vector2(116, 10));

            _planet = PlanetMap.Create(_window, PlanetCenter);
            _planet.OnPieceClicked = OnPieceClicked;

            _regionDesc = Text("RegionDesc", _window, "", 0, Paper, TextAlignmentOptions.Top);
            _regionDesc.rectTransform.Place(new Vector2(0, 0), new Vector2(62, 10), new Vector2(116, 16));

            _right = Rect("Right", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(RIGHT_X, 0), new Vector2(RIGHT_W, WINDOW_H));

            Image close = Icon("Close", _window, Art.Close);
            close.rectTransform.PlaceAt(new Vector2(1, 1), new Vector2(-8, -8));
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
            DrawMap();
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

        #region Map

        /// <summary>Planet piece of a region; null for the orbit, which is drawn in space.</summary>
        private static string PieceOf(RegionConfig region) =>
            region.Biome switch {
                "Rocks" => PlanetMap.ROCKS,
                "Forest" => PlanetMap.SWAMPS,
                "Ocean" => PlanetMap.OCEANS,
                _ => null
            };

        private void DrawMap() {
            DestroyChildren(_planet.Markers);
            if (_space != null) {
                Destroy(_space.gameObject);
            }

            foreach (RegionConfig region in Config.Regions) {
                bool unlocked = ExpeditionsUtils.IsRegionUnlocked(region);
                bool selected = region == _region;
                string piece = PieceOf(region);
                Transform parent;
                Vector2 spot;
                if (piece != null) {
                    _planet.SetState(piece, !unlocked, selected);
                    parent = _planet.Markers;
                    spot = _planet.Hotspot(piece);
                } else {
                    DrawSpace(region, unlocked, selected);
                    parent = _space;
                    spot = Vector2.zero;
                }

                DrawMarkers(region, parent, spot, unlocked, piece == null);
            }

            _regionTitle.text = L(_region.NameRu, _region.NameEn);
            _regionDesc.text = L(_region.DescRu, _region.DescEn);
        }

        private void DrawSpace(RegionConfig region, bool unlocked, bool selected) {
            Image icon = Icon("Space", _window, Art.Biome(region.Biome));
            icon.color = unlocked ? Color.white : new Color(0.42f, 0.42f, 0.55f);
            _space = icon.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), SpaceCenter);
            Button(icon, () => SelectRegion(region));
            if (selected) {
                Image ring = Icon("Ring", icon.transform, Gen.Sprite("planet_ring_space"));
                ring.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);
            }
        }

        /// <summary>Name tag (or the level it opens at), base and bot over a region.</summary>
        private void DrawMarkers(RegionConfig region, Transform parent, Vector2 spot, bool unlocked, bool inSpace) {
            int level = ExpeditionBases.Level(region.Id);
            bool hasBase = unlocked && ExpeditionBases.HasBaseConfig(region) && level > 0;
            if (hasBase) {
                Image baseIcon = Icon("Base_" + region.Id, parent, Gen.Sprite(region.Base.Sprite));
                baseIcon.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), spot + new Vector2(0, inSpace ? -14 : 8));
            }

            string label = unlocked
                ? L(region.NameRu, region.NameEn)
                : L($"ур. {ExpeditionsUtils.ShownLevel(region.MinLevel)}", $"lvl {ExpeditionsUtils.ShownLevel(region.MinLevel)}");
            Vector2 tagPos = inSpace ? new Vector2(0, 14) : spot + new Vector2(0, hasBase ? -3 : 0);
            Tag("Tag_" + region.Id, parent, label, unlocked ? Paper : Grey, tagPos);

            // The bot walks there while it is away (once it is back, it is home: no marker). Beside the base on the side
            // facing the planet's centre (markers are centred on the planet), so it never hangs off the edge; or above the tag.
            bool botHere = ExpeditionsUtils.IsAway && ExpeditionsUtils.Active.Region == region.Id;
            if (botHere) {
                Image bot = Icon("Bot", parent, Gen.Sprite("map_bot"));
                float side = spot.x > 0 ? -21 : 21;
                Vector2 offset = hasBase ? new Vector2(side, inSpace ? -14 : 8) : new Vector2(0, inSpace ? -14 : 15);
                RectTransform rect = bot.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), spot + offset);
                // A little waddle: hop and rock from foot to foot
                rect.DOAnchorPosY(rect.anchoredPosition.y + 1.5f, 0.3f).SetEase(Ease.OutQuad).SetLoops(-1, LoopType.Yoyo).SetLink(bot.gameObject);
                rect.localRotation = Quaternion.Euler(0, 0, -6);
                rect.DOLocalRotate(new Vector3(0, 0, 6), 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(bot.gameObject);
            }
        }

        /// <summary>A one-line label on a dark plate sized to the text.</summary>
        private static void Tag(string name, Transform parent, string text, Color color, Vector2 position) {
            Image plate = Image(name, parent, null, TagBack);
            TextMeshProUGUI label = Label("Text", plate.transform, text, color);
            // 1 px of plate around the glyphs: cap height 5, so the plate is 7 high
            plate.rectTransform.Place(new Vector2(0.5f, 0.5f), position, new Vector2(label.rectTransform.sizeDelta.x + 1, 7));
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0, 0);
            label.rectTransform.pivot = new Vector2(0, 0);
            label.rectTransform.anchoredPosition = new Vector2(1, 0);
        }

        private void OnPieceClicked(string piece) {
            if (piece == PlanetMap.DUNES) {
                Toast(L("Здесь твоя ферма", "Your farm is here"));
                return;
            }

            RegionConfig region = Config.Regions.FirstOrDefault(r => PieceOf(r) == piece);
            if (region != null) {
                SelectRegion(region);
            }
        }

        private void SelectRegion(RegionConfig region) {
            if (ExpeditionsUtils.Active.IsActive) {
                return;
            }

            if (!ExpeditionsUtils.IsRegionUnlocked(region)) {
                Gen.Sfx("error");
                Toast(L($"Регион откроется на {ExpeditionsUtils.ShownLevel(region.MinLevel)} уровне",
                    $"Opens at level {ExpeditionsUtils.ShownLevel(region.MinLevel)}"));
                return;
            }

            if (region == _region) {
                return;
            }

            _region = region;
            _trip = region.Trips[0];
            _baseView = false;
            _loaded.Clear();
            Gen.Sfx("tick");
            Redraw();
        }

        #endregion

        #region Choice

        private TextMeshProUGUI RightTitle(string text) {
            TextMeshProUGUI title = Text("Title", _right, text, 0, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(-6, -8), new Vector2(RIGHT_W - 12, 10));
            return title;
        }

        private void DrawChoice() {
            DrawTripRow();
            if (_baseView) {
                DrawBase();
                return;
            }

            DrawBackpack(_trip.Height, _trip.Width, (x, y, cell) => DrawChoiceCell(x, y, cell));

            Dictionary<Crop, int> needed = ExpeditionsUtils.CropsNeeded(_trip, _loaded);
            if (!string.IsNullOrEmpty(_region.Supply) && _region.SupplyAmount > 0) {
                Crop supplyCrop = ExpeditionsUtils.ParseCrop(_region.Supply);
                needed.TryGetValue(supplyCrop, out int already);
                needed[supplyCrop] = already + _region.SupplyAmount;
            }

            if (needed.Count == 0) {
                TextMeshProUGUI hint = Text("Need", _right, L("Нажми на тёмную ячейку", "Tap a dark cell"), 0, Paper);
                hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(RIGHT_W, 8));
            } else {
                DrawNeeds(needed, 21);
            }

            int open = CountOpen();
            string info = ExpeditionsUtils.Save.FirstTripDone
                ? L($"+{_trip.Xp} оп. · {open} яч.", $"+{_trip.Xp} XP · {open} cells")
                : L("Первый поход: 1 мин", "First trip: 1 min");
            TextMeshProUGUI infoText = Text("Info", _right, info, 0, Accent, TextAlignmentOptions.Left);
            infoText.rectTransform.Place(new Vector2(0, 0), new Vector2(38, 8), new Vector2(72, 8));

            (Button send, _) = TextButton("Send", _right, L("Отправить", "Send"), Green, Send);
            ((RectTransform)send.transform).Place(new Vector2(1, 0), new Vector2(-27, 8), new Vector2(50, 11));
            send.interactable = ExpeditionsUtils.HasCrops(needed);
        }

        /// <summary>Trip lengths and, where the region has one, the base tab, in one row under the title.</summary>
        private void DrawTripRow() {
            bool hasBase = ExpeditionBases.HasBaseConfig(_region);
            if (!hasBase) {
                _baseView = false;
            }

            const int y = -9, height = 11;
            int count = _region.Trips.Count;
            int baseWidth = hasBase ? 29 : 0;
            const int rowWidth = RIGHT_W - 18; // the close button sits at the right end
            int tripWidth = Mathf.Min(30, (rowWidth - baseWidth - count * 2) / count);
            float x = -RIGHT_W / 2f + 2;
            foreach (TripConfig trip in _region.Trips) {
                bool selected = !_baseView && trip == _trip;
                string duration = trip.Minutes >= 60 ? ExpeditionsUtils.FormatDuration(TimeSpan.FromMinutes(trip.Minutes))
                    : L($"{trip.Minutes}м", $"{trip.Minutes}m");
                (Button button, _) = TextButton("Trip_" + trip.Id, _right, duration, selected ? Accent : Grey, () => {
                    _trip = trip;
                    _baseView = false;
                    _loaded.Clear();
                    Redraw();
                });
                ((RectTransform)button.transform).Place(new Vector2(0.5f, 1), new Vector2(x + tripWidth / 2f, y), new Vector2(tripWidth, height));
                x += tripWidth + 2;
            }

            if (!hasBase) {
                return;
            }

            string baseLabel = ExpeditionBases.Level(_region.Id) > 0 ? L("База", "Base") : L("База +", "Base +");
            (Button bases, _) = TextButton("TabBase", _right, baseLabel, _baseView ? Accent : Grey, () => {
                _baseView = true;
                Redraw();
            });
            ((RectTransform)bases.transform).Place(new Vector2(0.5f, 1), new Vector2(x + baseWidth / 2f, y),
                new Vector2(baseWidth, height));
            if (!_baseView && ExpeditionBases.CanBuild(_region)) {
                Image dot = Image("Dot", bases.transform, Art.Cell, Red, true);
                dot.rectTransform.Place(new Vector2(1, 1), new Vector2(-1, -1), new Vector2(5, 5));
                dot.rectTransform.DOScale(1.3f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(dot.gameObject);
            }
        }

        /// <summary>Crop icons with owned/needed counts, centered in a row.</summary>
        private void DrawNeeds(Dictionary<Crop, int> needed, float y) {
            RectTransform row = Rect("Need", _right);
            row.Place(new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(RIGHT_W, 12));
            var items = new List<(Sprite, string, Color)>();
            foreach ((Crop crop, int amount) in needed) {
                int owned = ExpeditionsUtils.CropsOwned(crop);
                items.Add((CropsTable.CropByType(crop)?.VegSprite, $"{owned}/{amount}", owned >= amount ? Green : Red));
            }

            IconRow(row, items);
        }

        /// <summary>Lays out icon + count pairs centered in a row: 1 px between icon and text, 5 px between pairs.</summary>
        private static List<Image> IconRow(RectTransform row, List<(Sprite sprite, string text, Color color)> items) {
            var widths = new List<(int icon, int text)>();
            var icons = new List<Image>();
            int total = 0;
            foreach ((Sprite sprite, string text, Color _) in items) {
                int icon = sprite != null ? (int)sprite.rect.width : 0;
                int textWidth = TextWidth(text);
                widths.Add((icon, textWidth));
                total += icon + 1 + textWidth;
            }

            total += (items.Count - 1) * 5;
            int x = -total / 2;
            for (int i = 0; i < items.Count; i++) {
                Image icon = Icon("Icon", row, items[i].sprite);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                icon.rectTransform.pivot = new Vector2(0, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(x, 0);
                icons.Add(icon);
                x += widths[i].icon + 1;
                TextMeshProUGUI text = Text("Count", row, items[i].text, 0, items[i].color, TextAlignmentOptions.Left);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                text.rectTransform.pivot = new Vector2(0, 0.5f);
                text.rectTransform.anchoredPosition = new Vector2(x, 0);
                text.rectTransform.sizeDelta = new Vector2(widths[i].text + 1, 8);
                x += widths[i].text + 5;
            }

            return icons;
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
            Image cropIcon = CenteredIcon("Crop", image.transform, CropsTable.CropByType(crop)?.VegSprite);
            cropIcon.color = loaded ? Color.white : new Color(1, 1, 1, 0.45f);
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
                Gen.Sfx("error");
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
            if (!ExpeditionsUtils.Active.IsActive) {
                Gen.Sfx("error");
                Toast(L("Не хватает овощей", "Not enough crops"));
                return;
            }

            _loaded.Clear();
            Gen.Sfx("zip");
            Gen.Sfx("launch", 0.6f);
            ExpeditionsHud.Instance?.Refresh();
            Redraw();
        }

        #endregion

        #region Base

        private void DrawBase() {
            BaseConfig config = _region.Base;
            int level = ExpeditionBases.Level(_region.Id);
            BaseLevelConfig next = ExpeditionBases.NextLevel(_region);

            // Card: the base in a little scene of its own size, its name, what it does and what one trip turns into what
            Image card = Image("Card", _right, Art.Cell, PanelDark, true);
            card.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(RIGHT_W - 4, 50));

            // In a 1 px frame, like the story portraits
            Image frame = Image("Frame", card.transform, null, new Color(0.04f, 0.04f, 0.09f));
            frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(34, 32));
            frame.gameObject.AddComponent<RectMask2D>(); // the build bounce stays inside the frame
            Image sprite = CenteredIcon("Sprite", frame.transform, Gen.Sprite((level > 0 ? config.Sprite : "base_site") + "_scene"));

            string name = L(config.NameRu, config.NameEn) + (level > 0 ? L($" · ур. {level}", $" · lvl {level}") : "");
            TextMeshProUGUI title = Text("Name", card.transform, name, 0, Accent, TextAlignmentOptions.TopLeft);
            title.rectTransform.anchorMin = new Vector2(0, 0);
            title.rectTransform.anchorMax = new Vector2(1, 1);
            title.rectTransform.offsetMin = new Vector2(37, 3);
            title.rectTransform.offsetMax = new Vector2(-3, -3);

            TextMeshProUGUI desc = Text("Desc", card.transform, L(config.DescRu, config.DescEn), 0, Paper, TextAlignmentOptions.TopLeft);
            desc.rectTransform.anchorMin = new Vector2(0, 0);
            desc.rectTransform.anchorMax = new Vector2(1, 1);
            desc.rectTransform.offsetMin = new Vector2(37, 14);
            desc.rectTransform.offsetMax = new Vector2(-3, -11);

            int amount = config.Levels[Mathf.Clamp(Mathf.Max(level, 1) - 1, 0, config.Levels.Count - 1)].OutputAmount;
            RectTransform production = Rect("Production", card.transform);
            production.Place(new Vector2(0.5f, 0), new Vector2(17, 8), new Vector2(84, 12));
            var items = config.Input.Select(i => (ExpeditionBases.MaterialIcon(i.Id), i.Amount.ToString(), Paper)).ToList();
            items.Add((Gen.Sprite("arrow"), "", Paper));
            items.Add((OutputIcon(config.Output), "x" + amount, Accent));
            List<Image> icons = IconRow(production, items);
            // The arrow points left in the art: mirror it in place to read "input -> output"
            RectTransform arrow = icons[icons.Count - 2].rectTransform;
            arrow.pivot = new Vector2(1, 0.5f);
            arrow.localScale = new Vector3(-1, 1, 1);

            TextMeshProUGUI storage = Text("StorageLabel", _right, L("Склад", "Storage"), 0, Accent, TextAlignmentOptions.Left);
            storage.rectTransform.Place(new Vector2(0, 1), new Vector2(RIGHT_W / 2f + 2, -74), new Vector2(RIGHT_W - 4, 8));
            DrawStorage(-80);

            if (next == null) {
                TextMeshProUGUI max = Text("Max", _right, L("База улучшена до предела", "The base is fully upgraded"), 0, Accent);
                max.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(RIGHT_W, 8));
                return;
            }

            RectTransform cost = Rect("Cost", _right);
            cost.Place(new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(RIGHT_W, 12));
            IconRow(cost, next.Cost.Select(c => (ExpeditionBases.MaterialIcon(c.Id), $"{ExpeditionBases.Count(c.Id)}/{c.Amount}",
                ExpeditionBases.Count(c.Id) >= c.Amount ? Green : Red)).ToList());

            string label = level == 0 ? L("Построить", "Build") : L("Улучшить", "Upgrade");
            (Button build, _) = TextButton("Build", _right, label, Green, () => {
                ExpeditionBases.Build(_region);
                Gen.Sfx("build");
                Redraw();
                Transform s = _right.Find("Card/Frame/Sprite");
                if (s != null) {
                    var r = (RectTransform)s;
                    r.DOAnchorPosY(r.anchoredPosition.y + 6, 0.3f).From().SetEase(Ease.OutBounce).SetLink(s.gameObject);
                    r.DOPunchScale(new Vector3(0.15f, -0.1f), 0.4f, 6).SetLink(s.gameObject);
                }
            });
            ((RectTransform)build.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(56, 11));
            build.interactable = ExpeditionBases.Has(next.Cost);
        }

        /// <summary>A small icon for what a base makes; loot icons that are not item-sized fall back to a generic one.</summary>
        private static Sprite OutputIcon(string output) {
            Sprite sprite = output switch {
                "Tool" => Gen.Sprite("wrench"),
                "RareSeed" or "Seed" => Gen.Sprite("shop_seeds"),
                _ => null
            };
            if (sprite == null) {
                try {
                    sprite = ExpeditionsUtils.LootIcon(output);
                } catch (Exception) {
                    sprite = null;
                }
            }

            return sprite != null && sprite.rect.width <= 14 && sprite.rect.height <= 14 ? sprite : Gen.Sprite("trophy");
        }

        /// <summary>All materials with counts, four to a row.</summary>
        private void DrawStorage(float top) {
            List<MaterialConfig> materials = Config.Materials;
            const int columnWidth = 31, rowHeight = 13;
            for (int i = 0; i < materials.Count; i++) {
                MaterialConfig material = materials[i];
                int count = ExpeditionBases.Count(material.Id);
                RectTransform slot = Rect("Mat_" + material.Id, _right);
                slot.anchorMin = slot.anchorMax = new Vector2(0, 1);
                slot.pivot = new Vector2(0, 1);
                slot.anchoredPosition = new Vector2(3 + (i % 4) * columnWidth, top - (i / 4) * rowHeight);
                slot.sizeDelta = new Vector2(columnWidth, rowHeight);

                Image icon = Icon("Icon", slot, Gen.Sprite(material.Sprite));
                icon.color = count > 0 ? Color.white : new Color(0.3f, 0.3f, 0.4f, 0.8f);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f);
                icon.rectTransform.pivot = new Vector2(0, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(Mathf.Floor((12 - icon.rectTransform.sizeDelta.x) / 2), 0);

                TextMeshProUGUI n = Text("N", slot, count.ToString(), 0, count > 0 ? Paper : Grey, TextAlignmentOptions.Left);
                n.rectTransform.anchorMin = new Vector2(0, 0);
                n.rectTransform.anchorMax = new Vector2(1, 1);
                n.rectTransform.offsetMin = new Vector2(14, 0);
                n.rectTransform.offsetMax = Vector2.zero;
            }
        }

        #endregion

        #region Away and back

        private void DrawAway() {
            ActiveExpedition active = ExpeditionsUtils.Active;
            RightTitle(L("Бот в походе", "The bot is away"));

            var open = new HashSet<string>(active.OpenCells);
            DrawBackpack(active.Height, active.Width, (x, y, bag) => {
                if (open.Contains($"{x},{y}")) {
                    Image cell = CellImage(x, y, bag, CellOpen);
                    TextMeshProUGUI q = Text("Q", cell.transform, "?", 0, LeatherDark);
                    q.rectTransform.Stretch();
                }
            });

            _timerText = Text("Timer", _right, "", 0, Paper, big: true);
            _timerText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(RIGHT_W, 10));

            DateTime back = new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(active.EndMs).ToLocalTime();
            TextMeshProUGUI when = Text("When", _right, L($"Вернётся в {back:HH:mm}", $"Back at {back:HH:mm}"), 0, Accent);
            when.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(RIGHT_W, 8));
            Tick();
        }

        private void DrawBack() {
            RightTitle(L("Бот вернулся!", "The bot is back!"));

            Image bag = Icon("Bag", _right, Gen.Sprite("backpack_mid"));
            RectTransform rect = bag.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), new Vector2(0, 6));
            rect.DOPunchScale(Vector3.one * 0.1f, 0.8f, 2).SetLoops(-1).SetLink(bag.gameObject);

            (Button open, _) = TextButton("Open", _right, L("Открыть рюкзак", "Open the backpack"), Green, () => {
                CloseByButton();
                ExpeditionsHud.ShowReturn();
            });
            ((RectTransform)open.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(72, 11));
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

        /// <summary>The backpack at 1:1, centered in the space between the trip row and the bottom rows.</summary>
        private void DrawBackpack(int height, int width, Action<int, int, Transform> drawCell) {
            Backpack(_right, width, height, new Vector2(0, 4), drawCell);
        }

        #region Intro and toast

        private void ShowIntro() {
            Image panel = Image("Intro", _window, Art.Cell, new Color(0.08f, 0.08f, 0.16f, 0.97f), true);
            panel.raycastTarget = true;
            _intro = panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 100));

            Image bag = Icon("Bag", _intro, Gen.Sprite("backpack_mid"));
            bag.rectTransform.PlaceAt(new Vector2(0, 0.5f), new Vector2(25, 4));

            TextMeshProUGUI text = Text("Text", _intro, L(
                "Бот-сборщик собран! Пока ты работаешь на ферме, он ходит в походы по Галатее-38.\n\n" +
                "Тёмные ячейки рюкзака закрыты: положи в них овощи, и они откроются. " +
                "Бот вернётся, и все открытые ячейки будут полны добычи.\n\nПервый поход займёт всего минуту.",
                "The harvester bot is built! It explores Galatea-38 while you work on the farm.\n\n" +
                "Dark backpack cells are locked: put crops in them to open them. " +
                "When the bot is back, every open cell is full of loot.\n\nThe first trip takes just a minute."), 0, Paper,
                TextAlignmentOptions.TopLeft);
            text.rectTransform.Place(new Vector2(0, 1), new Vector2(48 + 90, -38), new Vector2(180, 68));

            (Button ok, _) = TextButton("Ok", _intro, L("Понятно!", "Got it!"), Green, () => {
                ExpeditionsUtils.Save.IntroShown = true;
                ExpeditionsUtils.Log("exp_intro");
                SaveLoadManager.SaveGame();
                Destroy(_intro.gameObject);
            });
            ((RectTransform)ok.transform).Place(new Vector2(0, 0), new Vector2(138, 10), new Vector2(48, 11));
        }

        private void Toast(string message) {
            Transform old = _window.Find("Toast");
            if (old != null) {
                Destroy(old.gameObject);
            }

            Image toast = Image("Toast", _window, Art.Cell, new Color(0.05f, 0.05f, 0.1f, 0.95f), true);
            TextMeshProUGUI text = Text("Text", toast.transform, message, 0, Accent);
            int width = Mathf.Min(WINDOW_W - 8, Mathf.CeilToInt(text.GetPreferredValues(message).x) + 10);
            RectTransform rect = toast.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(width, 13));
            text.rectTransform.Stretch();
            rect.DOAnchorPosY(34, 0.15f).From().SetEase(Ease.OutQuad).SetLink(toast.gameObject);
            Destroy(toast.gameObject, 2.2f);
        }

        #endregion

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
