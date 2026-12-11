using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using Dialogs;
using Expeditions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Story {
    /// <summary>Every story scene seen so far, newest first; a tap replays it. Unseen scenes show as locked lines.</summary>
    public class StoryJournalDialog : DialogBase {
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

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            window.raycastTarget = true;
            RectTransform w = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 128));

            Image close = Image("Close", w, ExpeditionsArt.Instance.Close, Color.white);
            close.rectTransform.Place(new Vector2(1, 1), new Vector2(-8, -8), new Vector2(11, 11));
            Button(close, CloseByButton);

            TextMeshProUGUI title = Text("Title", w, ExpeditionsUtils.L("Журнал фермера", "Farmer's journal"), 7, LeatherDark, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(150, 10));

            int total = StoryConfig.Instance.Beats.Count;
            int seen = StoryManager.Seen.Count;
            TextMeshProUGUI sub = Text("Sub", w,
                ExpeditionsUtils.L($"Открыто историй: {seen}/{total} · Записок найдено: {StoryManager.Notes}",
                    $"Stories: {seen}/{total} · Notes found: {StoryManager.Notes}"), 5, Ink);
            sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(170, 7));

            var all = StoryConfig.Instance.Beats;
            var beats = all.Where(b => StoryManager.Seen.Contains(b.Id)).Reverse().ToList();
            BeatConfig next = all.FirstOrDefault(b => !StoryManager.Seen.Contains(b.Id));
            if (next != null) {
                beats.Insert(0, next);
            }
            float y = -30;
            int shown = 0;
            foreach (BeatConfig beat in beats) {
                if (shown >= 9) {
                    break;
                }

                bool isSeen = StoryManager.Seen.Contains(beat.Id);
                SpeakerConfig speaker = StoryConfig.Instance.Speaker(beat.Speaker);
                Image row = Image("Row_" + beat.Id, w, ExpeditionsArt.Instance.Cell, isSeen ? CellOpen : new Color(0.8f, 0.74f, 0.6f), true);
                row.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(176, 10));
                Image icon = Image("Icon", row.transform, Gen.Sprite(speaker.Sprite), isSeen ? Color.white : new Color(0, 0, 0, 0.3f));
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(7, 0), new Vector2(9, 9));
                string first = isSeen ? (ExpeditionsUtils.L("ru", "en") == "ru" ? beat.Ru : beat.En).FirstOrDefault() ?? "" : "? ? ?";
                if (first.Length > 52) {
                    first = first.Substring(0, 50) + "...";
                }

                TextMeshProUGUI text = Text("Text", row.transform, first, 5, isSeen ? Ink : Grey, TextAlignmentOptions.Left);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(96, 0), new Vector2(160, 8));
                if (isSeen) {
                    BeatConfig b = beat;
                    Button(row, () => {
                        CloseByButton();
                        StoryManager.Play(b, false);
                    });
                }

                y -= 11;
                shown++;
            }
        }
    }
}
