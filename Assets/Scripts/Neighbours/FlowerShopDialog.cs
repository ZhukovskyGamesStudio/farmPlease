using Managers;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Dialogs;
using Expeditions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>Flower shop and the helpers leaderboard, two tabs of one window.</summary>
    public class FlowerShopDialog : DialogBase {
        private RectTransform _window, _content;
        private TextMeshProUGUI _flowers;
        private bool _leaders;

        protected override bool IsHideProfile => true;

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            Build();
            await base.Show(onClose, onHideUI);
        }

        private static readonly Color Plum = new(0.46f, 0.26f, 0.54f);
        private static readonly Color Muted = new(0.35f, 0.3f, 0.4f);
        private int _selected;

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();
            root.Snap();
            root.AboveHud();
            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.98f, 0.9f, 0.93f), true);
            window.raycastTarget = true;
            _window = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(252, 140));
            _window.anchoredPosition = new Vector2(0, -12);
            _window.DOAnchorPosY(0, 0.2f).SetEase(Ease.OutQuad).SetSnapping(true).SetLink(_window.gameObject);

            Image awning = Icon("Awning", _window, Gen.Sprite("flower_shop"));
            awning.rectTransform.PlaceAt(new Vector2(0, 1), new Vector2(10, -9));

            TextMeshProUGUI title = Text("Title", _window, L("Цветочный магазин", "Flower shop"), 0, Plum, TextAlignmentOptions.Left, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(80, -9), new Vector2(120, 10));

            Image close = Icon("Close", _window, ExpeditionsArt.Instance.Close);
            close.rectTransform.PlaceAt(new Vector2(1, 1), new Vector2(-8, -8));
            Button(close, CloseByButton);

            Image flowerIcon = Icon("FlowerIcon", _window, Gen.Sprite("friend_flower"));
            flowerIcon.rectTransform.PlaceAt(new Vector2(1, 1), new Vector2(-46, -9));
            _flowers = Text("Flowers", _window, "", 0, Plum, TextAlignmentOptions.Left, true);
            _flowers.rectTransform.Place(new Vector2(1, 1), new Vector2(-24, -9), new Vector2(28, 10));

            _content = Rect("Content", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(252, 124));
            Redraw();
        }

        private void Redraw() {
            DestroyChildren(_content);
            _flowers.text = FlowerShop.Flowers.ToString();

            (Button shop, _) = TextButton("TabShop", _content, L("Товары", "Goods"), _leaders ? Grey : Pink, () => {
                _leaders = false;
                Redraw();
            });
            ((RectTransform)shop.transform).Place(new Vector2(0, 1), new Vector2(26, -6), new Vector2(44, 11));
            (Button leaders, _) = TextButton("TabLeaders", _content, L("Лидеры", "Leaders"), _leaders ? Pink : Grey, () => {
                _leaders = true;
                Redraw();
            });
            ((RectTransform)leaders.transform).Place(new Vector2(0, 1), new Vector2(72, -6), new Vector2(44, 11));

            if (_leaders) {
                DrawLeadersAsync().Forget();
            } else {
                DrawGoods();
            }
        }

        /// <summary>A 3x2 grid of goods on the left (icon at 2x and price), the selected one in detail on the right.</summary>
        private void DrawGoods() {
            List<ShopItem> items = FlowerShop.Items;
            _selected = Mathf.Clamp(_selected, 0, items.Count - 1);
            const int tileW = 30, tileH = 36, gap = 3;
            for (int i = 0; i < items.Count; i++) {
                ShopItem item = items[i];
                int index = i;
                bool owned = item.Permanent && FlowerShop.Owns(item.Id);
                bool selected = i == _selected;
                Color back = selected ? new Color(1f, 0.85f, 0.5f) : owned ? new Color(0.8f, 0.92f, 0.75f) : Color.white;
                Image tile = Image("Item_" + item.Id, _content, ExpeditionsArt.Instance.Cell, back, true);
                RectTransform t = tile.rectTransform;
                t.anchorMin = t.anchorMax = new Vector2(0, 1);
                t.pivot = new Vector2(0, 1);
                t.anchoredPosition = new Vector2(6 + (i % 3) * (tileW + gap), -16 - (i / 3) * (tileH + gap));
                t.sizeDelta = new Vector2(tileW, tileH);
                Button(tile, () => {
                    _selected = index;
                    Gen.Sfx("tick");
                    Redraw();
                });

                Image icon = Icon("Icon", t, Gen.Sprite(item.Sprite), 2);
                icon.rectTransform.PlaceAt(new Vector2(0.5f, 1), new Vector2(0, -14));

                RectTransform price = Rect("Price", t).Place(new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(tileW, 8));
                if (owned) {
                    TextMeshProUGUI ownedText = Text("Owned", price, L("есть", "owned"), 0, Muted);
                    ownedText.rectTransform.Stretch();
                } else {
                    PriceTag(price, item.Price, FlowerShop.Flowers >= item.Price ? Plum : Red);
                }
            }

            DrawDetails(items[_selected]);

            if (FlowerShop.Flowers == 0) {
                TextMeshProUGUI hint = Text("Hint", _content, L(
                    "Цветы дружбы сажают соседи. Помогай другим фермам, и они будут заглядывать к тебе.",
                    "Friendship flowers are planted by neighbours. Help other farms and they will visit you back."), 0, Muted,
                    TextAlignmentOptions.TopLeft);
                hint.rectTransform.Place(new Vector2(0, 0), new Vector2(6 + 120, 12), new Vector2(240, 16));
            }
        }

        /// <summary>A number and a tiny flower, centered in the rect.</summary>
        private static void PriceTag(RectTransform parent, int price, Color color) {
            TextMeshProUGUI number = Label("N", parent, price.ToString(), color);
            int width = (int)number.rectTransform.sizeDelta.x + 1 + 5;
            number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(0.5f, 0);
            number.rectTransform.pivot = new Vector2(0, 0);
            number.rectTransform.anchoredPosition = new Vector2(-Mathf.Floor(width / 2f), 0);
            Image mini = Icon("Flower", parent, Gen.Sprite("flower_mini"));
            mini.rectTransform.anchorMin = mini.rectTransform.anchorMax = new Vector2(0.5f, 0);
            mini.rectTransform.pivot = new Vector2(0, 0);
            mini.rectTransform.anchoredPosition = new Vector2(-Mathf.Floor(width / 2f) + width - 5, 1);
        }

        private void DrawDetails(ShopItem item) {
            bool owned = item.Permanent && FlowerShop.Owns(item.Id);
            bool can = FlowerShop.CanBuy(item);
            Image panel = Image("Details", _content, ExpeditionsArt.Instance.Cell, Color.white, true);
            RectTransform p = panel.rectTransform;
            p.anchorMin = p.anchorMax = new Vector2(0, 1);
            p.pivot = new Vector2(0, 1);
            p.anchoredPosition = new Vector2(108, -16);
            p.sizeDelta = new Vector2(138, 75);

            TextMeshProUGUI name = Text("Name", p, L(item.NameRu, item.NameEn), 0, Plum, TextAlignmentOptions.TopLeft, true);
            name.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(130, 10));

            TextMeshProUGUI desc = Text("Desc", p, L(item.DescRu, item.DescEn), 0, Ink, TextAlignmentOptions.TopLeft);
            desc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(130, 32));

            if (owned) {
                TextMeshProUGUI have = Text("Owned", p, L("Уже у тебя", "You have it"), 0, Muted);
                have.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(130, 8));
                return;
            }

            (Button buy, TextMeshProUGUI buyText) = TextButton("Buy", p, "", can ? Pink : Grey, () => {
                if (FlowerShop.Buy(item)) {
                    Gen.Sfx("shop_buy");
                    HudToast.Show(L("Куплено: ", "Bought: ") + L(item.NameRu, item.NameEn));
                    DOVirtual.DelayedCall(0.2f, Redraw).SetLink(gameObject);
                } else {
                    Gen.Sfx("error");
                    p.DOShakeAnchorPos(0.25f, new Vector2(2, 0), 20).SetSnapping(true).SetLink(p.gameObject);
                }
            });
            RectTransform b = ((RectTransform)buy.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(60, 11));
            buyText.text = "";
            TextMeshProUGUI label = Label("Label", b, L("Купить", "Buy"), Ink);
            // "Купить 5*" centered as one line: label, a space, then the price tag
            int labelWidth = (int)label.rectTransform.sizeDelta.x;
            TextMeshProUGUI number = Label("N", b, item.Price.ToString(), Ink);
            int total = labelWidth + 4 + (int)number.rectTransform.sizeDelta.x + 1 + 5;
            float left = -Mathf.Floor(total / 2f);
            foreach ((RectTransform r, float x) in new[] { (label.rectTransform, left), (number.rectTransform, left + labelWidth + 4) }) {
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.pivot = new Vector2(0, 0.5f);
                r.anchoredPosition = new Vector2(x, 0);
            }

            Image mini = Icon("Flower", b, Gen.Sprite("flower_mini"));
            mini.rectTransform.anchorMin = mini.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            mini.rectTransform.pivot = new Vector2(0, 0.5f);
            mini.rectTransform.anchoredPosition = new Vector2(left + total - 5, 0);
        }

        private async UniTaskVoid DrawLeadersAsync() {
            TextMeshProUGUI loading = Text("Loading", _content, L("Загружаем...", "Loading..."), 0, Ink);
            loading.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 8));
            List<NeighbourHelpApi.Leader> leaders = await NeighbourHelpApi.GetLeadersAsync();
            if (this == null || !_leaders) {
                return;
            }

            Destroy(loading.gameObject);
            Image cup = Icon("Cup", _content, Gen.Sprite("trophy"));
            cup.rectTransform.PlaceAt(new Vector2(0, 1), new Vector2(13, -23));
            TextMeshProUGUI sub = Text("Sub", _content, L("Лучшие помощники за неделю. Кто помогает чаще, к тому чаще заходят.",
                "Top helpers this week. The more you help, the more often others visit you."), 0, Ink, TextAlignmentOptions.TopLeft);
            sub.rectTransform.Place(new Vector2(0, 1), new Vector2(22 + 110, -24), new Vector2(220, 16));

            if (leaders == null || leaders.Count == 0) {
                TextMeshProUGUI empty = Text("Empty", _content, leaders == null
                    ? L("Сервер не ответил", "The server didn't answer")
                    : L("Пока никто не помогал. Стань первым!", "Nobody has helped yet. Be the first!"), 0, Ink);
                empty.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(220, 8));
                return;
            }

            string me = SaveLoadManager.CurrentSave.UserId;
            for (int i = 0; i < Mathf.Min(8, leaders.Count); i++) {
                NeighbourHelpApi.Leader leader = leaders[i];
                bool isMe = leader.playerId == me;
                Image row = Image("Row", _content, ExpeditionsArt.Instance.Cell, isMe ? new Color(1f, 0.85f, 0.5f) : Color.white, true);
                RectTransform r = row.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -39 - i * 10), new Vector2(200, 9));
                Color place = i == 0 ? new Color(0.85f, 0.65f, 0.1f) : i == 1 ? new Color(0.4f, 0.45f, 0.56f) : i == 2 ? new Color(0.7f, 0.42f, 0.2f) : Ink;
                TextMeshProUGUI n = Label("N", r, $"{i + 1}. {leader.nickname}", isMe ? Ink : place); // medal colours vanish on the yellow row
                n.rectTransform.anchorMin = n.rectTransform.anchorMax = new Vector2(0, 0);
                n.rectTransform.pivot = Vector2.zero;
                n.rectTransform.anchoredPosition = new Vector2(3, 1);
                TextMeshProUGUI c = Label("C", r, L($"помог {leader.helps}", $"helped {leader.helps}"), Ink);
                c.rectTransform.anchorMin = c.rectTransform.anchorMax = new Vector2(1, 0);
                c.rectTransform.pivot = new Vector2(1, 0);
                c.rectTransform.anchoredPosition = new Vector2(-3, 1);
                r.anchoredPosition += new Vector2(-8, 0);
                r.DOAnchorPosX(0, 0.15f).SetDelay(i * 0.04f).SetSnapping(true).SetLink(row.gameObject);
            }
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
