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

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.8f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            _window = Rect("Window", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(224, 134));
            _stage = Rect("Stage", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(-40, 2), new Vector2(130, 120));

            RegionConfig region = ExpeditionsConfig.Instance.Region(ExpeditionsUtils.Active.Region);
            TextMeshProUGUI title = Text("Title", _window,
                L($"Бот вернулся: {region?.NameRu}", $"The bot is back: {region?.NameEn}"), 7, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(220, 10));

            BuildJournal();

            _hint = Text("Hint", _window, L("Нажми на рюкзак", "Tap the backpack"), 6, Paper);
            _hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(-40, 8), new Vector2(130, 8));
            _hint.DOFade(0.4f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetLink(_hint.gameObject);

            _caption = Text("Caption", _window, "", 6, Accent);
            _caption.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(62, 33), new Vector2(92, 10));

            (Button openAll, _) = TextButton("OpenAll", _window, L("Открыть все", "Open all"), Grey, RevealAll, 5);
            _openAll = openAll;
            ((RectTransform)openAll.transform).Place(new Vector2(0.5f, 0), new Vector2(62, 22), new Vector2(50, 10));
            openAll.gameObject.SetActive(false);

            (Button claim, _) = TextButton("Claim", _window, L("Забрать", "Take it"), Green, () => ClaimAsync().Forget(), 7);
            _claim = claim;
            ((RectTransform)claim.transform).Place(new Vector2(0.5f, 0), new Vector2(62, 9), new Vector2(60, 13));
            claim.gameObject.SetActive(false);

            Image bag = Image("ClosedBag", _stage, Art.Backpack, Color.white);
            bag.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(57, 84));
            Button(bag, () => OpenBag(bag));
            bag.rectTransform.localScale = Vector3.zero;
            bag.rectTransform.DOScale(1, 0.5f).SetEase(Ease.OutBack).SetDelay(0.15f).SetLink(bag.gameObject);
        }

        private void BuildJournal() {
            Image panel = Image("Journal", _window, Art.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(62, 16), new Vector2(92, 74));

            TextMeshProUGUI header = Text("Header", panel.transform, L("Журнал похода", "Trip log"), 6, LeatherDark, big: true);
            header.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(88, 8));

            string lines = string.Join("\n\n", ExpeditionsUtils.Active.Journal ?? new List<string>());
            TextMeshProUGUI text = Text("Lines", panel.transform, lines, 5, Ink, TextAlignmentOptions.TopLeft);
            text.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -5), new Vector2(84, 58));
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
            open.Append(bag.rectTransform.DOShakeRotation(0.35f, new Vector3(0, 0, 18), 14));
            open.Append(bag.rectTransform.DOScale(0, 0.2f).SetEase(Ease.InBack));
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

            float scale = Mathf.Min(1.6f, 104f / body.sizeDelta.y, 124f / body.sizeDelta.x);
            body.localScale = Vector3.zero;
            body.DOScale(scale, 0.35f).SetEase(Ease.OutBack).SetLink(body.gameObject);

            Transform grid = body.Find("Grid");
            foreach (PackedLoot loot in active.Loot) {
                Image back = CellImage(loot.X, loot.Y, grid, new Color(0.98f, 0.92f, 0.78f), loot.W, loot.H);
                Image icon = Image("Icon", back.transform, ExpeditionsUtils.LootIcon(loot.Type), Silhouette);
                icon.rectTransform.Stretch();
                icon.rectTransform.offsetMin = new Vector2(1, 1);
                icon.rectTransform.offsetMax = new Vector2(-1, -1);
                Image badge = Image("Badge", back.transform, Art.Cell, Ink, true);
                badge.rectTransform.Place(new Vector2(1, 0), new Vector2(-2.5f, 3f), new Vector2(5, 6));
                TextMeshProUGUI question = Text("Q", badge.transform, "?", 5, Accent);
                question.rectTransform.Stretch();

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
                view.Back.transform.DORotate(new Vector3(0, 0, 360), 0.4f, RotateMode.FastBeyond360).SetLink(view.Back.gameObject);
            }

            Destroy(view.Question);
            view.Icon.DOColor(Color.white, 0.25f).SetLink(view.Icon.gameObject);
            view.Back.rectTransform.DOKill();
            view.Back.rectTransform.localScale = Vector3.one;
            view.Back.rectTransform.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6).SetLink(view.Back.gameObject);

            if (view.Loot.Amount > 1) {
                TextMeshProUGUI amount = Text("Amount", view.Back.transform, "x" + view.Loot.Amount, 5, Ink, TextAlignmentOptions.BottomRight);
                amount.rectTransform.Stretch();
                amount.rectTransform.offsetMax = new Vector2(0, 2);
            }

            _caption.text = $"{ExpeditionsUtils.LootName(view.Loot.Type)} x{view.Loot.Amount}";
            _caption.rectTransform.DOKill();
            _caption.rectTransform.localScale = Vector3.one;
            _caption.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.2f).SetLink(_caption.gameObject);

            bool allRevealed = _items.TrueForAll(i => i.Revealed);
            _openAll.gameObject.SetActive(!allRevealed && _items.Count > 4);
            if (allRevealed && !_claim.gameObject.activeSelf) {
                _hint.text = "";
                _claim.gameObject.SetActive(true);
                _claim.transform.DOPunchScale(Vector3.one * 0.25f, 0.4f).SetLink(_claim.gameObject);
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

                fly.Join(icon.DOScale(0.4f, 0.45f));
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
