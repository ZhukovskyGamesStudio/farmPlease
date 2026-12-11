using Managers;
using System;
using System.Collections.Generic;
using DG.Tweening;
using Dialogs;
using Expeditions;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>
    /// A row of small buttons at the top of the home farm: the story journal, the flower shop, the admin panel.
    /// Each appears once it means something (a first story, a first friendship flower, an admin save).
    /// </summary>
    public class MetaHud : MonoBehaviour {
        public static MetaHud Instance { get; private set; }

        private class Entry {
            public string Id;
            public RectTransform Root;
            public TextMeshProUGUI Count;
            public GameObject Dot;
            public Func<bool> Visible;
            public Func<string> CountText;
            public Func<bool> Attention;
        }

        private readonly List<Entry> _entries = new();
        private float _nextTick;
        private RectTransform _row;

        public static void Create() {
            if (Instance != null || UIHud.Instance == null || UIHud.Instance.HomeFarmUi == null) {
                return;
            }

            var go = new GameObject("MetaHud", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.HomeFarmUi.transform, false);
            Instance = go.AddComponent<MetaHud>();
            Instance.Build();
        }

        private void Build() {
            _row = ((RectTransform)transform).Place(new Vector2(0.5f, 1), new Vector2(0, -11), new Vector2(120, 16));
            Add("journal", "note", () => Story.StoryManager.Seen.Count > 0,
                () => DialogsManager.Instance.ShowDialog(typeof(Story.StoryJournalDialog)), null, null);
            Add("flowers", "friend_flower", () => FlowerShop.IsOpen,
                () => DialogsManager.Instance.ShowDialog(typeof(FlowerShopDialog)), () => FlowerShop.Flowers.ToString(),
                () => FlowerShop.Items.Exists(FlowerShop.CanBuy));
            Add("admin", "wrench", () => Admin.AdminPanel.IsAllowed,
                () => Admin.AdminPanel.Toggle(), null, null);
            Refresh();
        }

        private void Add(string id, string sprite, Func<bool> visible, Action onClick, Func<string> count, Func<bool> attention) {
            RectTransform root = Rect(id, _row);
            root.sizeDelta = new Vector2(15, 15);
            Image frame = Image("Frame", root, ExpeditionsArt.Instance.Cell, new Color(0.10f, 0.10f, 0.20f, 0.9f), true);
            frame.rectTransform.Stretch();
            Button(frame, () => {
                Gen.Sfx("tick");
                root.DOKill(true);
                root.DOPunchScale(Vector3.one * 0.15f, 0.2f).SetLink(root.gameObject);
                onClick();
            });
            Image icon = Image("Icon", frame.transform, Gen.Sprite(sprite), Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12));

            TextMeshProUGUI countText = null;
            if (count != null) {
                countText = Text("Count", root, "", 5, Paper);
                countText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, -3), new Vector2(20, 6));
            }

            Image dot = Image("Dot", root, ExpeditionsArt.Instance.Cell, Red, true);
            dot.rectTransform.Place(new Vector2(1, 1), new Vector2(-1, -1), new Vector2(5, 5));
            dot.rectTransform.DOScale(1.3f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetLink(dot.gameObject);

            _entries.Add(new Entry {
                Id = id, Root = root, Count = countText, Dot = dot.gameObject, Visible = visible, CountText = count, Attention = attention
            });
        }

        private void Update() {
            if (Time.unscaledTime < _nextTick) {
                return;
            }

            _nextTick = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void Refresh() {
            int visible = 0;
            foreach (Entry entry in _entries) {
                bool show = SaveLoadManager.CurrentSave != null && entry.Visible();
                if (show && !entry.Root.gameObject.activeSelf) {
                    entry.Root.localScale = Vector3.zero;
                    entry.Root.DOScale(1, 0.4f).SetEase(Ease.OutBack).SetLink(entry.Root.gameObject);
                }

                entry.Root.gameObject.SetActive(show);
                if (show) {
                    visible++;
                }
            }

            float x = -(visible - 1) * 9f;
            foreach (Entry entry in _entries) {
                if (!entry.Root.gameObject.activeSelf) {
                    continue;
                }

                entry.Root.anchorMin = entry.Root.anchorMax = new Vector2(0.5f, 0.5f);
                entry.Root.anchoredPosition = new Vector2(x, 0);
                x += 18;
                if (entry.Count != null) {
                    entry.Count.text = entry.CountText();
                }

                entry.Dot.SetActive(entry.Attention != null && entry.Attention());
            }
        }

        private void OnDestroy() {
            if (Instance == this) {
                Instance = null;
            }
        }
    }
}
