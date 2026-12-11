using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Expeditions {
    /// <summary>
    /// Keeps a code-built UI on the pixel grid: every rect under this one gets its bottom-left corner on a whole
    /// canvas unit, and every text gets its first glyph's pen position and baseline on one. Runs after animations
    /// each frame, so moving things step pixel by pixel; things being scaled are left alone until they settle.
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelSnap : MonoBehaviour {
        private const float EPSILON = 0.01f;
        private readonly List<RectTransform> _rects = new();
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _canvas;
        private int _frame;

        private void LateUpdate() {
            if (_canvas == null) {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas == null) {
                    return;
                }

                _canvas = (RectTransform)canvas.rootCanvas.transform;
            }

            if (_frame++ % 15 == 0 || _rects.Count == 0) {
                _rects.Clear();
                GetComponentsInChildren(true, _rects);
            }

            float canvasScale = _canvas.lossyScale.x;
            foreach (RectTransform rect in _rects) {
                if (rect == null || !rect.gameObject.activeInHierarchy || rect == transform && rect.parent == _canvas) {
                    continue;
                }

                // Mid-animation scale: snapping would only fight the tween
                if (Mathf.Abs(rect.lossyScale.x / canvasScale - 1) > EPSILON || Mathf.Abs(rect.lossyScale.y / canvasScale - 1) > EPSILON) {
                    continue;
                }

                Vector2 frac;
                var text = rect.GetComponent<TMP_Text>();
                if (text != null) {
                    if (!GlyphFraction(text, out frac)) {
                        continue;
                    }
                } else {
                    rect.GetWorldCorners(_corners);
                    frac = Fraction(_corners[0]);
                }

                if (Mathf.Abs(frac.x) > EPSILON || Mathf.Abs(frac.y) > EPSILON) {
                    rect.anchoredPosition -= frac;
                }
            }
        }

        private Vector2 Fraction(Vector3 world) {
            Vector2 local = (Vector2)_canvas.InverseTransformPoint(world) - _canvas.rect.min;
            return new Vector2(local.x - Snapped(local.x), local.y - Snapped(local.y));
        }

        /// <summary>
        /// Nearest whole unit, with halves always going down: centered layouts land on exact halves, and plain rounding
        /// (to even, plus float noise either side of .5) would send neighbouring rows of the same layout different ways.
        /// </summary>
        private static float Snapped(float value) => Mathf.Round(value - 0.25f);

        private bool GlyphFraction(TMP_Text text, out Vector2 frac) {
            frac = Vector2.zero;
            TMP_TextInfo info = text.textInfo;
            if (info == null || info.characterCount == 0) {
                return false;
            }

            for (int i = 0; i < info.characterCount; i++) {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) {
                    continue;
                }

                frac = Fraction(text.transform.TransformPoint(new Vector3(c.origin, c.baseLine, 0)));
                return true;
            }

            return false;
        }
    }
}
