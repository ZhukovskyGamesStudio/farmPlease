using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Expeditions {
    /// <summary>
    /// Keeps a code-built UI on the pixel grid: every rect under this one gets its bottom-left corner on a whole
    /// canvas unit, and every text gets its first glyph's pen position and baseline on one.
    /// Only things at rest are snapped. Animations and effects keep their sub-pixel motion, which is what makes them
    /// smooth: a rect that something else moved since the last frame, or that is rotated or scaled, is left alone
    /// together with everything under it, and snaps back onto the grid a couple of frames after it stops.
    /// </summary>
    [DisallowMultipleComponent]
    public class PixelSnap : MonoBehaviour {
        private const float EPSILON = 0.01f;
        private const int SETTLE_FRAMES = 2;
        private readonly List<RectTransform> _rects = new();
        private readonly Dictionary<RectTransform, Vector3> _lastPosition = new();
        private readonly Dictionary<RectTransform, int> _still = new();
        private readonly HashSet<Transform> _free = new();
        private readonly List<RectTransform> _stale = new();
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
                Prune();
            }

            float canvasScale = _canvas.lossyScale.x;
            _free.Clear();
            // Parents come before their children in this list, so "free" passes down the hierarchy
            foreach (RectTransform rect in _rects) {
                if (rect == null || !rect.gameObject.activeInHierarchy || rect == transform && rect.parent == _canvas) {
                    continue;
                }

                if (IsAnimated(rect, canvasScale)) {
                    _free.Add(rect);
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

                _lastPosition[rect] = rect.localPosition;
            }
        }

        /// <summary>Forgets destroyed rects; the rest keep their history, or a looping tween would snap on every refresh.</summary>
        private void Prune() {
            _stale.Clear();
            foreach (RectTransform rect in _lastPosition.Keys) {
                if (rect == null) {
                    _stale.Add(rect);
                }
            }

            foreach (RectTransform rect in _stale) {
                _lastPosition.Remove(rect);
                _still.Remove(rect);
            }
        }

        /// <summary>Moving (by anything but this snapper), rotated, scaled, or under such a parent.</summary>
        private bool IsAnimated(RectTransform rect, float canvasScale) {
            if (rect.parent != null && _free.Contains(rect.parent)) {
                return true;
            }

            if (rect.localRotation != Quaternion.identity ||
                Mathf.Abs(rect.lossyScale.x / canvasScale - 1) > EPSILON || Mathf.Abs(rect.lossyScale.y / canvasScale - 1) > EPSILON) {
                return true;
            }

            Vector3 position = rect.localPosition;
            if (_lastPosition.TryGetValue(rect, out Vector3 last) && (position - last).sqrMagnitude > EPSILON * EPSILON) {
                _still[rect] = 0;
                _lastPosition[rect] = position;
                return true;
            }

            _lastPosition[rect] = position;
            int still = _still.TryGetValue(rect, out int s) ? s : SETTLE_FRAMES;
            if (still < SETTLE_FRAMES) {
                _still[rect] = still + 1;
                return true;
            }

            return false;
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
