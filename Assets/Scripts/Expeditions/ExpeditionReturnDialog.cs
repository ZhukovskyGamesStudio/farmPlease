using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Dialogs;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Expeditions {
    /// <summary>
    /// The bot is back: the backpack pops up, a tap opens it, every item is a black "?" silhouette
    /// revealed by a tap. When all are open, "Take" sends the loot flying to storage.
    /// </summary>
    public class ExpeditionReturnDialog : DialogBase {
        private RectTransform _window, _stage;
        private TextMeshProUGUI _hint, _caption;
        private Button _claim, _openAll;
        private readonly List<ItemView> _items = new();
        private bool _opened, _claiming;
        private static readonly Color Silhouette = new(0.16f, 0.12f, 0.2f);

        protected override bool IsHideProfile => true;
        private ExpeditionsArt Art => ExpeditionsArt.Instance;

        private class ItemView {
            public PackedLoot Loot;
            public Image Back, Icon;
            public GameObject Question;
            public bool Revealed;
        }

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            Build();
            await base.Show(onClose, onHideUI);
        }

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();
            root.Snap();
            root.AboveHud();

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.8f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            // Left half: the backpack; right half: the trip log, the last find and the buttons
            _window = Rect("Window", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(252, 140));
            _stage = Rect("Stage", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(-62, -2), new Vector2(124, 104));

            RegionConfig region = ExpeditionsConfig.Instance.Region(ExpeditionsUtils.Active.Region);
            TextMeshProUGUI title = Text("Title", _window,
                L($"{region?.NameRu}: бот вернулся", $"{region?.NameEn}: the bot is back"), 0, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(-62, -8), new Vector2(124, 10));

            BuildJournal();

            _hint = Text("Hint", _window, L("Нажми на рюкзак", "Tap the backpack"), 0, Paper);
            _hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(-62, 8), new Vector2(124, 8));
            _hint.DOFade(0.4f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetLink(_hint.gameObject);

            _caption = Text("Caption", _window, "", 0, Accent);
            _caption.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(62, 22), new Vector2(120, 8));

            (Button openAll, _) = TextButton("OpenAll", _window, L("Открыть все", "Open all"), Grey, RevealAll);
            _openAll = openAll;
            ((RectTransform)openAll.transform).Place(new Vector2(0.5f, 0), new Vector2(62, 9), new Vector2(52, 11));
            openAll.gameObject.SetActive(false);

            (Button claim, _) = TextButton("Claim", _window, L("Забрать", "Take it"), Green, () => ClaimAsync().Forget());
            _claim = claim;
            ((RectTransform)claim.transform).Place(new Vector2(0.5f, 0), new Vector2(62, 9), new Vector2(52, 11));
            claim.gameObject.SetActive(false);

            Image bag = Icon("ClosedBag", _stage, Art.Backpack, 3);
            bag.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);
            Button(bag, () => OpenBag(bag));
            bag.color = new Color(1, 1, 1, 0);
            bag.DOFade(1, 0.2f).SetDelay(0.15f).SetLink(bag.gameObject);
            bag.rectTransform.DOAnchorPosY(-16, 0.45f).From().SetEase(Ease.OutBack).SetDelay(0.15f).SetSnapping(true).SetLink(bag.gameObject);
        }

        private void BuildJournal() {
            Image panel = Image("Journal", _window, Art.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            panel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(62, -53), new Vector2(120, 100));

            TextMeshProUGUI header = Text("Header", panel.transform, L("Журнал похода", "Trip log"), 0, LeatherDark, big: true);
            header.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(112, 10));

            string lines = string.Join("\n", ExpeditionsUtils.Active.Journal ?? new List<string>());
            TextMeshProUGUI text = Text("Lines", panel.transform, lines, 0, Ink, TextAlignmentOptions.TopLeft);
            text.paragraphSpacing = 50; // half a line (4 px) between entries
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(4, 4);
            text.rectTransform.offsetMax = new Vector2(-4, -16);
        }

        private void OpenBag(Image bag) {
            if (_opened) {
                return;
            }

            _opened = true;
            Gen.Sfx("zip");
            _hint.text = L("Нажимай на находки", "Tap the finds");
            bag.raycastTarget = false;
            Sequence open = DOTween.Sequence().SetLink(gameObject);
            open.Append(bag.rectTransform.DOShakeAnchorPos(0.35f, new Vector2(3, 0), 14).SetSnapping(true));
            open.Append(bag.DOFade(0, 0.15f));
            open.AppendCallback(() => {
                Destroy(bag.gameObject);
                BuildGrid();
            });
        }

        private void BuildGrid() {
            ActiveExpedition active = ExpeditionsUtils.Active;
            var open = new HashSet<string>(active.OpenCells);
            RectTransform body = Backpack(_stage, active.Width, active.Height, Vector2.zero, (x, y, grid) => {
                if (open.Contains($"{x},{y}")) {
                    CellImage(x, y, grid, CellOpen);
                }
            });

            var appear = body.gameObject.AddComponent<CanvasGroup>();
            appear.alpha = 0;
            appear.DOFade(1, 0.2f).SetLink(body.gameObject);
            body.DOAnchorPosY(8, 0.3f).From().SetEase(Ease.OutQuad).SetSnapping(true).SetLink(body.gameObject);

            Transform grid = body.Find("Grid");
            foreach (PackedLoot loot in active.Loot) {
                Image back = CellImage(loot.X, loot.Y, grid, new Color(0.98f, 0.92f, 0.78f), loot.W, loot.H);
                Image icon = FitIcon("Icon", back.transform, ExpeditionsUtils.LootIcon(loot.Type), back.rectTransform.sizeDelta, 2);
                icon.color = Silhouette;

                // A "?" tag in the corner: 5x7, the glyph with a 1 px margin
                Image badge = Image("Badge", back.transform, null, Ink);
                badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1, 0);
                badge.rectTransform.pivot = new Vector2(1, 0);
                badge.rectTransform.anchoredPosition = Vector2.zero;
                badge.rectTransform.sizeDelta = new Vector2(5, 7);
                TextMeshProUGUI question = Label("Q", badge.transform, "?", Accent);
                question.rectTransform.anchorMin = question.rectTransform.anchorMax = Vector2.zero;
                question.rectTransform.pivot = Vector2.zero;
                question.rectTransform.anchoredPosition = new Vector2(1, 0);

                var view = new ItemView { Loot = loot, Back = back, Icon = icon, Question = badge.gameObject };
                Button(back, () => Reveal(view, true));
                _items.Add(view);
            }
        }

        private void Reveal(ItemView view, bool sound) {
            if (view.Revealed || _claiming) {
                return;
            }

            view.Revealed = true;
            bool rare = view.Loot.Type == ExpeditionBases.NOTE || view.Loot.W * view.Loot.H > 1;
            if (sound) {
                Gen.Sfx(rare ? "reveal_rare" : "reveal");
            }

            if (rare) {
                Image glow = Image("Glow", view.Back.transform, ExpeditionsArt.Instance.Cell, new Color(1f, 0.9f, 0.4f, 0.8f), true);
                glow.rectTransform.Stretch();
                glow.transform.SetAsFirstSibling();
                glow.raycastTarget = false;
                glow.DOFade(0, 0.8f).SetLink(glow.gameObject);
            }

            Destroy(view.Question);
            view.Icon.DOColor(Color.white, 0.25f).SetLink(view.Icon.gameObject);
            // The find jumps out of its cell by two pixels and lands back
            RectTransform icon = view.Icon.rectTransform;
            icon.DOKill(true);
            icon.DOAnchorPosY(icon.anchoredPosition.y + (rare ? 4 : 2), rare ? 0.15f : 0.1f).SetLoops(2, LoopType.Yoyo).SetEase(Ease.OutQuad)
                .SetSnapping(true).SetLink(icon.gameObject);

            if (view.Loot.Amount > 1) {
                // Just the number on a small paper tag in the corner (the caption below says "x2" in full):
                // a 13 px cell has no room for more without hiding the find
                Image tag = Image("Amount", view.Back.transform, null, new Color(1f, 0.97f, 0.88f));
                TextMeshProUGUI amount = Label("N", tag.transform, view.Loot.Amount.ToString(), Ink);
                RectTransform r = tag.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(1, 0);
                r.pivot = new Vector2(1, 0);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(amount.rectTransform.sizeDelta.x + 1, 7);
                amount.rectTransform.anchorMin = amount.rectTransform.anchorMax = Vector2.zero;
                amount.rectTransform.pivot = Vector2.zero;
                amount.rectTransform.anchoredPosition = new Vector2(1, 0);
            }

            _caption.text = $"{ExpeditionsUtils.LootName(view.Loot.Type)} x{view.Loot.Amount}";
            _caption.DOKill();
            _caption.alpha = 0.3f;
            _caption.DOFade(1, 0.2f).SetLink(_caption.gameObject);

            bool allRevealed = _items.TrueForAll(i => i.Revealed);
            _openAll.gameObject.SetActive(!allRevealed && _items.Count > 4);
            if (allRevealed && !_claim.gameObject.activeSelf) {
                _hint.text = "";
                _claim.gameObject.SetActive(true);
                var r = (RectTransform)_claim.transform;
                r.DOAnchorPosY(r.anchoredPosition.y - 6, 0.25f).From().SetEase(Ease.OutBack).SetSnapping(true).SetLink(_claim.gameObject);
            }
        }

        private void RevealAll() {
            RevealAllAsync().Forget();
        }

        private async UniTaskVoid RevealAllAsync() {
            _openAll.gameObject.SetActive(false);
            foreach (ItemView item in _items) {
                if (item.Revealed) {
                    continue;
                }

                Reveal(item, false);
                await UniTask.Delay(70, cancellationToken: this.GetCancellationTokenOnDestroy());
            }

            Gen.Sfx("coin");
        }

        private async UniTaskVoid ClaimAsync() {
            if (_claiming) {
                return;
            }

            _claiming = true;
            _claim.interactable = false;
            Gen.Sfx("whoosh");

            Transform target = UIHud.Instance != null && UIHud.Instance.Backpack != null ? UIHud.Instance.Backpack.transform : null;
            float delay = 0;
            foreach (ItemView item in _items) {
                RectTransform icon = item.Icon.rectTransform;
                icon.SetParent(_window, true);
                Sequence fly = DOTween.Sequence().SetDelay(delay).SetLink(icon.gameObject);
                if (target != null) {
                    fly.Append(icon.DOMove(target.position, 0.45f).SetEase(Ease.InBack));
                } else {
                    fly.Append(icon.DOAnchorPosY(icon.anchoredPosition.y - 120, 0.45f).SetEase(Ease.InBack));
                }

                fly.Join(item.Icon.DOFade(0, 0.45f).SetEase(Ease.InQuad));
                delay += 0.04f;
            }

            await UniTask.Delay(TimeSpan.FromSeconds(0.5f + delay), cancellationToken: this.GetCancellationTokenOnDestroy());
            ExpeditionsUtils.ClaimResult result = ExpeditionsUtils.Claim();
            ExpeditionsHud.Instance?.Refresh();
            Gen.Sfx("coin");
            CloseByButton();
            foreach (string line in result.Lines) {
                Neighbours.HudToast.Show(line);
            }

            Story.StoryManager.ShowPending();
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
