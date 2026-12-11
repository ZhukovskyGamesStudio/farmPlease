using System;
using DG.Tweening;
using DG.Tweening.Core;
using DG.Tweening.Plugins.Options;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Expeditions {
    /// <summary>
    /// Small helpers to build pixel UI from code. The canvas is 256x144 units, one sprite pixel per unit.
    /// </summary>
    public static class ExpeditionsUi {
        public static readonly Color Ink = new(0.12f, 0.09f, 0.16f);
        public static readonly Color Paper = new(1f, 0.96f, 0.86f);
        public static readonly Color Leather = new(0.55f, 0.34f, 0.18f);
        public static readonly Color LeatherDark = new(0.36f, 0.21f, 0.11f);
        public static readonly Color CellOpen = new(0.93f, 0.82f, 0.62f);
        public static readonly Color CellLocked = new(0.27f, 0.17f, 0.10f);
        public static readonly Color Accent = new(0.98f, 0.78f, 0.25f);
        public static readonly Color Green = new(0.45f, 0.78f, 0.35f);
        public static readonly Color Grey = new(0.55f, 0.55f, 0.6f);
        public static readonly Color Red = new(0.9f, 0.3f, 0.3f);
        public static readonly Color Pink = new(0.85f, 0.48f, 0.73f);
        public static readonly Color Night = new(0.08f, 0.08f, 0.16f, 0.95f);

        private static ExpeditionsArt Art => ExpeditionsArt.Instance;

        public static RectTransform Rect(string name, Transform parent) {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Place(this RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size) {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Stretch(this RectTransform rect) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool sliced = false) {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sliced && sprite != null && sprite.border != Vector4.zero) {
                image.type = UnityEngine.UI.Image.Type.Sliced;
            } else {
                image.preserveAspect = sprite != null;
            }

            return image;
        }

        /// <summary>Native sizes of the pixel fonts: any other size breaks their pixels.</summary>
        public const float FONT_SIZE = 8, FONT_BIG_SIZE = 9;

        /// <summary>Line height of the small font in canvas units.</summary>
        public const int LINE = 8;

        /// <summary>
        /// Pixel text. The 5x3 font is drawn at 8 only, the 7x4 font (big) at 9 only; the size argument is kept
        /// for old call sites and ignored.
        /// </summary>
        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool big = false) {
            RectTransform rect = Rect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = big && Art.FontBig != null ? Art.FontBig : Art.Font;
            tmp.fontSize = big ? FONT_BIG_SIZE : FONT_SIZE;
            tmp.enableAutoSizing = false;
            tmp.characterSpacing = 0;
            tmp.wordSpacing = 0;
            tmp.lineSpacing = 0;
            tmp.margin = Vector4.zero;
            tmp.extraPadding = false;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.text = text;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        /// <summary>Width of a one-line text in canvas units (the fonts have whole-pixel advances).</summary>
        /// Summed from the font's glyph advances, so it works before TMP has laid anything out (e.g. in an inactive dialog).
        public static int TextWidth(TMP_Text text, string value) => TextWidth(text.font, text.fontSize, value);

        /// <summary>Width of a one-line text in one of the pixel fonts at its native size.</summary>
        public static int TextWidth(string value, bool big = false) =>
            TextWidth(big && Art.FontBig != null ? Art.FontBig : Art.Font, big ? FONT_BIG_SIZE : FONT_SIZE, value);

        private static int TextWidth(TMP_FontAsset font, float fontSize, string value) {
            if (string.IsNullOrEmpty(value) || font == null) {
                return 0;
            }

            float scale = fontSize / font.faceInfo.pointSize * font.faceInfo.scale;
            float width = 0;
            bool inTag = false;
            foreach (char c in value) {
                if (c == '<') {
                    inTag = true;
                } else if (c == '>' && inTag) {
                    inTag = false;
                } else if (!inTag && c != '\n') {
                    width += font.characterLookupTable.TryGetValue(c, out TMP_Character character)
                        ? character.glyph.metrics.horizontalAdvance * scale
                        : 4;
                }
            }

            return Mathf.CeilToInt(width);
        }

        /// <summary>A one-line text sized to its content: no wrapping, width = text width.</summary>
        public static TextMeshProUGUI Label(string name, Transform parent, string text, Color color, bool big = false) {
            TextMeshProUGUI tmp = Text(name, parent, text, 0, color, TextAlignmentOptions.Left, big);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(TextWidth(tmp, text), big ? 10 : LINE);
            return tmp;
        }

        /// <summary>A sprite at its native size (1 sprite pixel = 1 canvas unit), times a whole scale.</summary>
        public static Image Icon(string name, Transform parent, Sprite sprite, int scale = 1) {
            Image image = Image(name, parent, sprite, Color.white);
            image.preserveAspect = false;
            if (sprite != null) {
                image.rectTransform.sizeDelta = sprite.rect.size * scale;
            }

            return image;
        }

        /// <summary>Places a native-size icon: keeps its own size.</summary>
        public static RectTransform PlaceAt(this RectTransform rect, Vector2 anchor, Vector2 position) {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            return rect;
        }

        /// <summary>Keeps everything under the root on whole canvas pixels (see PixelSnap).</summary>
        /// <summary>Draws this dialog above the farm HUD (see <see cref="Expeditions.AboveHud"/>).</summary>
        public static void AboveHud(this Transform root) {
            if (root.GetComponent<AboveHud>() == null) {
                root.gameObject.AddComponent<AboveHud>();
            }
        }

        public static PixelSnap Snap(this Transform root) =>
            root.GetComponent<PixelSnap>() ?? root.gameObject.AddComponent<PixelSnap>();

        public static Button Button(Image image, Action onClick) {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 0.85f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            button.colors = colors;
            button.onClick.AddListener(() => {
                Audio.Instance?.PlaySound(Sounds.Button);
                onClick();
            });
            return button;
        }

        /// <summary>A panel button with a centered label.</summary>
        public static (Button, TextMeshProUGUI) TextButton(string name, Transform parent, string label, Color color, Action onClick,
            float fontSize = 6) {
            Image image = Image(name, parent, Art.Panel, color, true);
            Button button = Button(image, onClick);
            TextMeshProUGUI text = Text("Label", image.transform, label, fontSize, Ink);
            text.rectTransform.Stretch();
            return (button, text);
        }

        /// <summary>Backpack cells: 13 px with a 1 px gap, so 12 px crop and loot icons fit at their native size.</summary>
        public const int CELL = 13, PITCH = 14;

        /// <summary>A leather backpack with a grid; drawCell is called for every cell with the grid as parent.</summary>
        public static RectTransform Backpack(Transform parent, int width, int height, Vector2 center, Action<int, int, Transform> drawCell) {
            var grid = new Vector2(width * PITCH - 1, height * PITCH - 1);
            var size = new Vector2(grid.x + 8, grid.y + 10);
            Image body = Image("Backpack", parent, Art.Cell, Leather, true);
            body.rectTransform.Place(new Vector2(0.5f, 0.5f), center, size);

            int strapWidth = Mathf.RoundToInt(size.x / 2);
            Image straps = Image("Straps", body.transform, Art.Cell, LeatherDark, true);
            straps.rectTransform.anchorMin = straps.rectTransform.anchorMax = new Vector2(0.5f, 1);
            straps.rectTransform.pivot = new Vector2(0.5f, 0);
            straps.rectTransform.anchoredPosition = new Vector2(0, -1);
            straps.rectTransform.sizeDelta = new Vector2(strapWidth, 6);
            straps.transform.SetAsFirstSibling();

            Image flap = Image("Flap", body.transform, Art.Cell, LeatherDark, true);
            flap.rectTransform.anchorMin = new Vector2(0, 1);
            flap.rectTransform.anchorMax = new Vector2(1, 1);
            flap.rectTransform.pivot = new Vector2(0.5f, 1);
            flap.rectTransform.offsetMin = new Vector2(1, -4);
            flap.rectTransform.offsetMax = new Vector2(-1, -1);

            RectTransform gridRect = Rect("Grid", body.transform);
            gridRect.anchorMin = gridRect.anchorMax = new Vector2(0, 0);
            gridRect.pivot = Vector2.zero;
            gridRect.anchoredPosition = new Vector2(4, 3);
            gridRect.sizeDelta = grid;
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    drawCell(x, y, gridRect);
                }
            }

            return body.rectTransform;
        }

        public static Image CellImage(int x, int y, Transform grid, Color color, int w = 1, int h = 1) {
            Image image = Image($"Cell_{x}_{y}", grid, Art.Cell, color, true);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0, 1);
            image.rectTransform.pivot = new Vector2(0, 1);
            image.rectTransform.anchoredPosition = new Vector2(x * PITCH, -y * PITCH);
            image.rectTransform.sizeDelta = new Vector2(w * PITCH - 1, h * PITCH - 1);
            return image;
        }

        /// <summary>An icon centered in a box at the largest whole scale that fits (at least 1).</summary>
        public static Image FitIcon(string name, Transform parent, Sprite sprite, Vector2 box, int maxScale = 4) {
            int scale = 1;
            if (sprite != null) {
                Vector2 size = sprite.rect.size;
                scale = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(box.x / size.x, box.y / size.y)), 1, maxScale);
            }

            Image image = Icon(name, parent, sprite, scale);
            image.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);
            return image;
        }

        /// <summary>Makes a position tween move in whole units, so animated pixel UI stays on the grid.</summary>
        public static T SetSnapping<T>(this T tween, bool snapping) where T : Tween {
            switch (tween) {
                case TweenerCore<Vector2, Vector2, VectorOptions> v2:
                    v2.plugOptions.snapping = snapping;
                    break;
                case TweenerCore<Vector3, Vector3, VectorOptions> v3:
                    v3.plugOptions.snapping = snapping;
                    break;
                case TweenerCore<Vector3, Vector3[], Vector3ArrayOptions> shake:
                    shake.plugOptions.snapping = snapping;
                    break;
            }

            return tween;
        }

        public static void DestroyChildren(Transform parent) {
            for (int i = parent.childCount - 1; i >= 0; i--) {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
