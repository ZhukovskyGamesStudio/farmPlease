using System.Collections.Generic;
using DG.Tweening;
using Dialogs;
using Expeditions;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>
    /// Decor bought in the flower shop, standing on the desert around the field. Drawn as UI pinned to world cells,
    /// on the home HUD only, so it hides while visiting. The mailbox opens the list of helpers.
    /// </summary>
    public class FarmDecorView : MonoBehaviour {
        private static readonly Dictionary<string, Vector2Int> Spots = new() {
            { "mailbox", new Vector2Int(4, 3) },
            { "flamingo", new Vector2Int(-5, 1) },
            { "gnome", new Vector2Int(5, -2) },
        };

        private readonly List<(Vector2Int cell, RectTransform view)> _views = new();
        private Canvas _canvas;
        private Camera _camera;

        public static void Create() {
            if (UIHud.Instance == null || UIHud.Instance.HomeFarmUi == null) {
                return;
            }

            var go = new GameObject("FarmDecor", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.HomeFarmUi.transform, false);
            go.transform.SetAsFirstSibling();
            ((RectTransform)go.transform).Stretch();
            go.AddComponent<FarmDecorView>();
        }

        private void Start() {
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            FlowerShop.OnChanged += Rebuild;
            Rebuild();
        }

        private void OnDestroy() {
            FlowerShop.OnChanged -= Rebuild;
        }

        private void Rebuild() {
            var before = new HashSet<string>();
            foreach (Transform child in transform) {
                before.Add(child.name);
            }

            DestroyChildren(transform);
            _views.Clear();
            foreach (var spot in Spots) {
                if (!FlowerShop.Owns(spot.Key)) {
                    continue;
                }

                ShopItem item = FlowerShop.Items.Find(i => i.Id == spot.Key);
                Sprite sprite = Gen.Sprite(item.Sprite);
                RectTransform holder = Rect(spot.Key, transform);
                holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
                holder.pivot = Vector2.zero;
                holder.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
                Image image = Image("Image", holder, sprite, Color.white);
                image.rectTransform.Stretch();
                image.rectTransform.pivot = new Vector2(0.5f, 0); // sways and breathes from its foot
                if (spot.Key == "mailbox") {
                    Button(image, ShowHelpers);
                    image.rectTransform.DORotate(new Vector3(0, 0, 3), 1.2f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(image.gameObject);
                } else if (spot.Key == "flamingo") {
                    image.rectTransform.DOScaleY(0.95f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(image.gameObject);
                }

                if (!before.Contains(spot.Key)) {
                    // New decor drops onto the sand
                    image.rectTransform.DOAnchorPosY(14, 0.45f).From().SetEase(Ease.OutBounce).SetDelay(0.3f)
                        .SetLink(holder.gameObject);
                }

                _views.Add((spot.Value, holder));
            }

            LateUpdate();
        }

        private static void ShowHelpers() {
            Gen.Sfx("zip");
            List<string> helpers = FlowerShop.Helpers;
            string text = helpers.Count == 0
                ? ExpeditionsUtils.L("Пока пусто. Помогай соседям, и они ответят тем же.", "Empty so far. Help your neighbours and they'll help back.")
                : ExpeditionsUtils.L("Тебе помогали:\n", "Helped you:\n") + string.Join(", ", helpers);
            DialogsManager.Instance.ShowDialogWithData(typeof(MessageDialog), new MessageDialogData {
                Title = ExpeditionsUtils.L("Почтовый ящик", "Mailbox"), Text = text
            });
        }

        private void LateUpdate() {
            if (_views.Count == 0 || SmartTilemap.Instance == null || SmartTilemap.Instance.MainTilemap == null || _canvas == null) {
                return;
            }

            if (_camera == null) {
                _camera = Camera.main;
                if (_camera == null) {
                    return;
                }
            }

            Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            var parent = (RectTransform)transform;
            foreach ((Vector2Int cell, RectTransform view) in _views) {
                if (view == null) {
                    continue;
                }

                Vector3 world = SmartTilemap.Instance.MainTilemap.GetCellCenterWorld((Vector3Int)cell);
                Vector3 screen = _camera.WorldToScreenPoint(world);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local)) {
                    // Bottom-left corner on a whole pixel, the sprite centered on the cell
                    view.anchoredPosition = new Vector2(Mathf.Round(local.x - view.sizeDelta.x / 2), Mathf.Round(local.y - 3));
                }
            }
        }
    }
}
