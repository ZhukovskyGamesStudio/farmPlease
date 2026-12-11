using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Expeditions {
    /// <summary>
    /// Galatea-38 assembled from the planet dialog's biome pieces, with their two-frame idle animation.
    /// Each expedition region is a piece of the planet (the orbit is an icon in space); the selected one gets an
    /// outline, locked ones are dimmed. Clicks go to the nearest piece, so overlapping sprite rects don't matter.
    /// </summary>
    public class PlanetMap : MonoBehaviour, IPointerClickHandler {
        public const string DUNES = "dunes", SWAMPS = "swamps", OCEANS = "oceans", ROCKS = "rocks";
        private const float FRAME_SECONDS = 0.5f;

        private static readonly Color LockedTint = new(0.42f, 0.42f, 0.55f);
        private static readonly Color OutlineColor = new(1f, 0.93f, 0.55f);

        /// <summary>Piece layout from PlanetDialog.prefab: frame sprite and its center relative to the planet center.</summary>
        private struct Frame {
            public Sprite Sprite;
            public Vector2 Center;
        }

        private class Piece {
            public string Id;
            public Vector2 Hotspot;
            public Frame[] Frames;
            public RectTransform Root;
            public readonly List<Image>[] Images = { new(), new() };
            public readonly List<GameObject> FrameRoots = new();
        }

        private readonly List<Piece> _pieces = new();
        private RectTransform _markers;
        private int _frame;
        private float _nextFrame;

        public Action<string> OnPieceClicked;
        public RectTransform Markers => _markers;

        public static PlanetMap Create(Transform parent, Vector2 center) {
            RectTransform rect = Rect("Planet", parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = new Vector2(112, 112);

            // An invisible catcher for clicks over the whole planet
            Image catcher = rect.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            catcher.raycastTarget = true;

            var map = rect.gameObject.AddComponent<PlanetMap>();
            map.Build();
            return map;
        }

        private void Build() {
            ExpeditionsArt art = ExpeditionsArt.Instance;
            // Order matters: later pieces draw on top, as in the planet dialog
            AddPiece(OCEANS, new Vector2(0, -32), new Frame { Sprite = art.Oceans1, Center = new Vector2(11, -2.5f) },
                new Frame { Sprite = art.Oceans2, Center = new Vector2(-4, -13.5f) });
            AddPiece(DUNES, new Vector2(4, 40), new Frame { Sprite = art.Dunes1, Center = new Vector2(5, 37.5f) },
                new Frame { Sprite = art.Dunes2, Center = new Vector2(6, 37.5f) });
            AddPiece(SWAMPS, new Vector2(-28, 14), new Frame { Sprite = art.Swamps1, Center = new Vector2(-24, 15.5f) },
                new Frame { Sprite = art.Swamps2, Center = new Vector2(-24, 15.5f) });
            AddPiece(ROCKS, new Vector2(33, 2), new Frame { Sprite = art.Rocks1, Center = new Vector2(31, 5) },
                new Frame { Sprite = art.Rocks2, Center = new Vector2(31, 3.5f) });

            _markers = Rect("Markers", transform);
            _markers.anchorMin = _markers.anchorMax = new Vector2(0.5f, 0.5f);
            _markers.sizeDelta = Vector2.zero;
            ShowFrame(0);
        }

        private void AddPiece(string id, Vector2 hotspot, params Frame[] frames) {
            var piece = new Piece { Id = id, Hotspot = hotspot, Frames = frames };
            piece.Root = Rect("Piece_" + id, transform);
            piece.Root.anchorMin = piece.Root.anchorMax = new Vector2(0.5f, 0.5f);
            piece.Root.sizeDelta = Vector2.zero;
            for (int f = 0; f < frames.Length; f++) {
                RectTransform frameRoot = Rect("Frame" + (f + 1), piece.Root);
                frameRoot.anchorMin = frameRoot.anchorMax = new Vector2(0.5f, 0.5f);
                frameRoot.sizeDelta = Vector2.zero;
                piece.FrameRoots.Add(frameRoot.gameObject);
                piece.Images[f].Add(PieceImage("Sprite", frameRoot, frames[f], Vector2.zero));
            }

            _pieces.Add(piece);
        }

        /// <summary>A piece frame at its native size, its top-left corner on a whole pixel (the prefab has half-pixel centers).</summary>
        private static Image PieceImage(string name, Transform parent, Frame frame, Vector2 offset) {
            Image image = Icon(name, parent, frame.Sprite);
            Vector2 size = frame.Sprite != null ? frame.Sprite.rect.size : Vector2.zero;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(Mathf.Floor(frame.Center.x - size.x / 2), Mathf.Floor(frame.Center.y + size.y / 2)) + offset;
            return image;
        }

        /// <summary>Selected: an outline and on top of the others. Locked: dimmed.</summary>
        public void SetState(string id, bool locked, bool selected) {
            Piece piece = _pieces.Find(p => p.Id == id);
            if (piece == null) {
                return;
            }

            for (int f = 0; f < piece.Frames.Length; f++) {
                Transform frameRoot = piece.FrameRoots[f].transform;
                for (int i = frameRoot.childCount - 1; i >= 0; i--) {
                    if (frameRoot.GetChild(i).name.StartsWith("Outline")) {
                        Destroy(frameRoot.GetChild(i).gameObject);
                    }
                }

                if (selected) {
                    // A ring drawn from the piece's own silhouette (Generated/Source~/planet_rings.py), 1 px larger on every side
                    var ringFrame = new Frame { Sprite = Gen.Sprite($"planet_ring_{piece.Id}_{f + 1}"), Center = piece.Frames[f].Center };
                    Image ring = PieceImage("Outline", frameRoot, ringFrame, Vector2.zero);
                    ring.rectTransform.anchoredPosition = ((RectTransform)frameRoot.GetChild(0)).anchoredPosition + new Vector2(-1, 1);
                }

                piece.Images[f][0].color = locked ? LockedTint : Color.white;
            }

            if (selected) {
                piece.Root.SetSiblingIndex(_markers.GetSiblingIndex() - 1);
            }
        }

        public Vector2 Hotspot(string id) => _pieces.Find(p => p.Id == id)?.Hotspot ?? Vector2.zero;

        private void Update() {
            if (Time.unscaledTime < _nextFrame) {
                return;
            }

            _nextFrame = Time.unscaledTime + FRAME_SECONDS;
            ShowFrame(1 - _frame);
        }

        private void ShowFrame(int frame) {
            _frame = frame;
            foreach (Piece piece in _pieces) {
                for (int f = 0; f < piece.FrameRoots.Count; f++) {
                    piece.FrameRoots[f].SetActive(f == frame);
                }
            }
        }

        public void OnPointerClick(PointerEventData eventData) {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position,
                    eventData.pressEventCamera, out Vector2 local)) {
                return;
            }

            Piece nearest = null;
            float best = float.MaxValue;
            foreach (Piece piece in _pieces) {
                float distance = (piece.Hotspot - local).sqrMagnitude;
                if (distance < best) {
                    best = distance;
                    nearest = piece;
                }
            }

            if (nearest != null && local.magnitude < 60) {
                OnPieceClicked?.Invoke(nearest.Id);
            }
        }
    }
}
