using System;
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

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool big = false) {
            RectTransform rect = Rect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = big && Art.FontBig != null ? Art.FontBig : Art.Font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.text = text;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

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

        public const float CELL = 9, PITCH = 10;

        /// <summary>A leather backpack with a grid; drawCell is called for every cell with the grid as parent.</summary>
        public static RectTransform Backpack(Transform parent, int width, int height, Vector2 center, Action<int, int, Transform> drawCell) {
            var size = new Vector2(width * PITCH + 7, height * PITCH + 7);
            Image straps = Image("Straps", parent, Art.Cell, LeatherDark, true);
            straps.rectTransform.Place(new Vector2(0.5f, 0.5f), center + new Vector2(0, size.y / 2 + 2), new Vector2(size.x * 0.5f, 6));

            Image body = Image("Backpack", parent, Art.Cell, Leather, true);
            body.rectTransform.Place(new Vector2(0.5f, 0.5f), center, size);
            straps.transform.SetParent(body.transform, true);

            Image flap = Image("Flap", body.transform, Art.Cell, LeatherDark, true);
            flap.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -1), new Vector2(size.x - 2, 3));

            RectTransform grid = Rect("Grid", body.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -1),
                new Vector2(width * PITCH, height * PITCH));
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    drawCell(x, y, grid);
                }
            }

            return body.rectTransform;
        }

        public static Image CellImage(int x, int y, Transform grid, Color color, int w = 1, int h = 1) {
            Image image = Image($"Cell_{x}_{y}", grid, Art.Cell, color, true);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0, 1);
            image.rectTransform.pivot = new Vector2(0, 1);
            image.rectTransform.anchoredPosition = new Vector2(x * PITCH + 0.5f, -y * PITCH - 0.5f);
            image.rectTransform.sizeDelta = new Vector2(w * PITCH - (PITCH - CELL), h * PITCH - (PITCH - CELL));
            return image;
        }

        public static void DestroyChildren(Transform parent) {
            for (int i = parent.childCount - 1; i >= 0; i--) {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
