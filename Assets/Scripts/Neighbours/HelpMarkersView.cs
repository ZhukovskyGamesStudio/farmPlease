using System.Collections.Generic;
using DG.Tweening;
using Expeditions;
using Tables;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>
    /// Small icons over the own farm's cells that hold a neighbour's help: a gift over buried treasure,
    /// the fertilizer icon over a fertilized crop. Lives on the home HUD, so it hides while visiting.
    /// </summary>
    public class HelpMarkersView : MonoBehaviour {
        private readonly List<(HelpMark mark, RectTransform icon)> _icons = new();
        private Canvas _canvas;
        private Camera _camera;
        private bool _warned;

        public static void Create() {
            if (UIHud.Instance == null || UIHud.Instance.HomeFarmUi == null) {
                return;
            }

            var go = new GameObject("HelpMarkers", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.HomeFarmUi.transform, false);
            go.transform.SetAsFirstSibling();
            ((RectTransform)go.transform).Stretch();
            go.AddComponent<HelpMarkersView>();
            go.transform.Snap();
        }

        private void Start() {
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            NeighbourHelpUtils.OnMarksChanged += Rebuild;
            Rebuild();
        }

        private void OnDestroy() {
            NeighbourHelpUtils.OnMarksChanged -= Rebuild;
        }

        private void Rebuild() {
            DestroyChildren(transform);
            _icons.Clear();
            Sprite fertilizer = ToolsTable.ToolByType(ToolBuff.Fertilizer)?.gridIcon;
            foreach (HelpMark mark in NeighbourHelpUtils.AllMarks) {
                Sprite sprite = mark.Type switch {
                    NeighbourHelpUtils.TREASURE => Gen.Sprite("gift_mini"),
                    NeighbourHelpUtils.FERTILIZE => fertilizer,
                    _ => null
                };
                if (sprite == null) {
                    continue;
                }

                RectTransform holder = Rect("Mark", transform).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12));
                Image icon = Icon("Icon", holder, sprite);
                icon.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);
                icon.rectTransform.DOAnchorPosY(2, 0.7f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetSnapping(true).SetLink(icon.gameObject);
                _icons.Add((mark, holder));
            }

            LateUpdate();
        }

        private void LateUpdate() {
            if (_icons.Count == 0 || SmartTilemap.Instance == null || SmartTilemap.Instance.MainTilemap == null || _canvas == null) {
                if (!_warned && _icons.Count > 0) {
                    _warned = true;
                    Debug.LogWarning($"HelpMarkersView: tilemap {SmartTilemap.Instance != null} canvas {_canvas != null}");
                }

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
            foreach ((HelpMark mark, RectTransform icon) in _icons) {
                if (icon == null) {
                    continue;
                }

                Vector3 world = SmartTilemap.Instance.MainTilemap.GetCellCenterWorld(new Vector3Int(mark.X, mark.Y, 0));
                Vector3 screen = _camera.WorldToScreenPoint(world);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local)) {
                    icon.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y + 6));
                }
            }
        }
    }
}
