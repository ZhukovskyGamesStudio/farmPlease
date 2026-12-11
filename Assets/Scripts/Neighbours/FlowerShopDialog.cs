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

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();
            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.98f, 0.9f, 0.93f), true);
            window.raycastTarget = true;
            _window = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 130));
            _window.localScale = Vector3.one * 0.7f;
            _window.DOScale(1, 0.25f).SetEase(Ease.OutBack).SetLink(_window.gameObject);

            Image awning = Image("Awning", _window, Gen.Sprite("flower_shop"), Color.white);
            awning.rectTransform.Place(new Vector2(0, 1), new Vector2(16, -12), new Vector2(26, 24));

            TextMeshProUGUI title = Text("Title", _window, L("Цветочный магазин", "Flower shop"), 7, new Color(0.46f, 0.26f, 0.54f), big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(140, 10));

            Image close = Image("Close", _window, ExpeditionsArt.Instance.Close, Color.white);
            close.rectTransform.Place(new Vector2(1, 1), new Vector2(-8, -8), new Vector2(11, 11));
            Button(close, CloseByButton);

            Image flowerIcon = Image("FlowerIcon", _window, Gen.Sprite("friend_flower"), Color.white);
            flowerIcon.rectTransform.Place(new Vector2(1, 1), new Vector2(-46, -20), new Vector2(14, 14));
            _flowers = Text("Flowers", _window, "", 7, new Color(0.46f, 0.26f, 0.54f), TextAlignmentOptions.Left, true);
            _flowers.rectTransform.Place(new Vector2(1, 1), new Vector2(-24, -20), new Vector2(28, 10));

            _content = Rect("Content", _window).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(200, 100));
            Redraw();
        }

        private void Redraw() {
            DestroyChildren(_content);
            _flowers.text = FlowerShop.Flowers.ToString();

            (Button shop, _) = TextButton("TabShop", _content, L("Товары", "Goods"), _leaders ? Grey : Pink, () => {
                _leaders = false;
                Redraw();
            }, 5);
            ((RectTransform)shop.transform).Place(new Vector2(0.5f, 1), new Vector2(-24, -2), new Vector2(44, 10));
            (Button leaders, _) = TextButton("TabLeaders", _content, L("Лидеры", "Leaders"), _leaders ? Pink : Grey, () => {
                _leaders = true;
                Redraw();
            }, 5);
            ((RectTransform)leaders.transform).Place(new Vector2(0.5f, 1), new Vector2(24, -2), new Vector2(44, 10));

            if (_leaders) {
                DrawLeadersAsync().Forget();
            } else {
                DrawGoods();
            }
        }

        private void DrawGoods() {
            List<ShopItem> items = FlowerShop.Items;
            for (int i = 0; i < items.Count; i++) {
                ShopItem item = items[i];
                int col = i % 3, row = i / 3;
                var pos = new Vector2(-66 + col * 66, -36 - row * 44);
                bool owned = item.Permanent && FlowerShop.Owns(item.Id);
                bool can = FlowerShop.CanBuy(item);

                Image card = Image("Item_" + item.Id, _content, ExpeditionsArt.Instance.Cell, owned ? new Color(0.8f, 0.92f, 0.75f) : Color.white, true);
                RectTransform c = card.rectTransform.Place(new Vector2(0.5f, 1), pos, new Vector2(62, 42));

                Image icon = Image("Icon", c, Gen.Sprite(item.Sprite), Color.white);
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(11, -12), new Vector2(14, 14));

                TextMeshProUGUI name = Text("Name", c, L(item.NameRu, item.NameEn), 5, Ink, TextAlignmentOptions.TopLeft);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(42, -7), new Vector2(38, 12));

                TextMeshProUGUI desc = Text("Desc", c, L(item.DescRu, item.DescEn), 4, new Color(0.35f, 0.3f, 0.4f), TextAlignmentOptions.TopLeft);
                desc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(58, 14));

                string label = owned ? L("Есть", "Owned") : item.Price.ToString();
                (Button buy, TextMeshProUGUI buyText) = TextButton("Buy", c, label, owned ? Grey : can ? Pink : Grey, () => {
                    if (FlowerShop.Buy(item)) {
                        Gen.Sfx("shop_buy");
                        icon.rectTransform.DOPunchScale(Vector3.one * 0.5f, 0.4f).SetLink(icon.gameObject);
                        HudToast.Show(L("Куплено: ", "Bought: ") + L(item.NameRu, item.NameEn));
                        DOVirtual.DelayedCall(0.35f, Redraw).SetLink(gameObject);
                    } else {
                        Gen.Sfx("error");
                        c.DOShakeAnchorPos(0.25f, new Vector2(2, 0), 20).SetLink(c.gameObject);
                    }
                }, 5);
                ((RectTransform)buy.transform).Place(new Vector2(1, 1), new Vector2(-12, -13), new Vector2(18, 9));
                if (!owned) {
                    Image mini = Image("Flower", buy.transform, Gen.Sprite("friend_flower"), Color.white);
                    mini.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(-3, 0), new Vector2(7, 7));
                }
            }

            if (FlowerShop.Flowers == 0) {
                TextMeshProUGUI hint = Text("Hint", _content, L(
                    "Цветы дружбы сажают соседи. Помогай другим фермам, и они будут заглядывать к тебе.",
                    "Friendship flowers are planted by neighbours. Help other farms and they will visit you back."), 5, Ink);
                hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, -2), new Vector2(190, 10));
            }
        }

        private async UniTaskVoid DrawLeadersAsync() {
            TextMeshProUGUI loading = Text("Loading", _content, L("Загружаем...", "Loading..."), 5, Ink);
            loading.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 8));
            List<NeighbourHelpApi.Leader> leaders = await NeighbourHelpApi.GetLeadersAsync();
            if (this == null || !_leaders) {
                return;
            }

            Destroy(loading.gameObject);
            Image cup = Image("Cup", _content, Gen.Sprite("trophy"), Color.white);
            cup.rectTransform.Place(new Vector2(0, 1), new Vector2(14, -22), new Vector2(14, 12));
            TextMeshProUGUI sub = Text("Sub", _content, L("Лучшие помощники за неделю. Кто помогает чаще, к тому чаще заходят.",
                "Top helpers this week. The more you help, the more often others visit you."), 5, Ink, TextAlignmentOptions.Left);
            sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(10, -22), new Vector2(160, 12));

            if (leaders == null || leaders.Count == 0) {
                TextMeshProUGUI empty = Text("Empty", _content, leaders == null
                    ? L("Сервер не ответил", "The server didn't answer")
                    : L("Пока никто не помогал. Стань первым!", "Nobody has helped yet. Be the first!"), 5, Ink);
                empty.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(180, 8));
                return;
            }

            string me = SaveLoadManager.CurrentSave.UserId;
            for (int i = 0; i < Mathf.Min(8, leaders.Count); i++) {
                NeighbourHelpApi.Leader leader = leaders[i];
                bool isMe = leader.playerId == me;
                Image row = Image("Row", _content, ExpeditionsArt.Instance.Cell, isMe ? new Color(1f, 0.85f, 0.5f) : Color.white, true);
                row.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -36 - i * 9), new Vector2(170, 8));
                Color place = i == 0 ? new Color(0.85f, 0.65f, 0.1f) : i == 1 ? new Color(0.5f, 0.55f, 0.65f) : i == 2 ? new Color(0.7f, 0.42f, 0.2f) : Ink;
                TextMeshProUGUI n = Text("N", row.transform, $"{i + 1}. {leader.nickname}", 5, place, TextAlignmentOptions.Left);
                n.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(64, 0), new Vector2(120, 7));
                TextMeshProUGUI c = Text("C", row.transform, L($"помог {leader.helps}", $"helped {leader.helps}"), 5, Ink, TextAlignmentOptions.Right);
                c.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(44, 7));
                row.rectTransform.localScale = new Vector3(0, 1, 1);
                row.rectTransform.DOScaleX(1, 0.2f).SetDelay(i * 0.04f).SetLink(row.gameObject);
            }
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
