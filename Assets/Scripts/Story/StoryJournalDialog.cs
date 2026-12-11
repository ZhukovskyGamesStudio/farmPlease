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
            root.Snap();
            root.AboveHud();
            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            window.raycastTarget = true;
            RectTransform w = window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 136));

            Image close = Icon("Close", w, ExpeditionsArt.Instance.Close);
            close.rectTransform.PlaceAt(new Vector2(1, 1), new Vector2(-8, -8));
            Button(close, CloseByButton);

            TextMeshProUGUI title = Text("Title", w, ExpeditionsUtils.L("Журнал фермера", "Farmer's journal"), 0, LeatherDark, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(200, 10));

            int total = StoryConfig.Instance.Beats.Count;
            int seen = StoryManager.Seen.Count;
            TextMeshProUGUI sub = Text("Sub", w,
                ExpeditionsUtils.L($"Открыто историй: {seen}/{total} · Записок найдено: {StoryManager.Notes}",
                    $"Stories: {seen}/{total} · Notes found: {StoryManager.Notes}"), 0, Ink);
            sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(220, 8));

            var all = StoryConfig.Instance.Beats;
            var beats = all.Where(b => StoryManager.Seen.Contains(b.Id)).Reverse().ToList();
            BeatConfig next = all.FirstOrDefault(b => !StoryManager.Seen.Contains(b.Id));
            if (next != null) {
                beats.Insert(0, next);
            }

            // One line per scene: who speaks, then the start of the first line, cut at the row's end
            float y = -27;
            int shown = 0;
            foreach (BeatConfig beat in beats) {
                if (shown >= 10) {
                    break;
                }

                bool isSeen = StoryManager.Seen.Contains(beat.Id);
                SpeakerConfig speaker = StoryConfig.Instance.Speaker(beat.Speaker);
                Image row = Image("Row_" + beat.Id, w, ExpeditionsArt.Instance.Cell, isSeen ? CellOpen : new Color(0.8f, 0.74f, 0.6f), true);
                RectTransform r = row.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1);
                r.pivot = new Vector2(0.5f, 1);
                r.anchoredPosition = new Vector2(0, y);
                r.sizeDelta = new Vector2(224, 10);

                string who = ExpeditionsUtils.L(speaker.NameRu, speaker.NameEn);
                string first = isSeen ? (ExpeditionsUtils.L("ru", "en") == "ru" ? beat.Ru : beat.En).FirstOrDefault() ?? "" : "? ? ?";
                first = first.Replace("\n", " ");
                if (isSeen) {
                    first = FitWords(first, 218 - TextWidth(who + ": "));
                }
                string line = isSeen ? $"<color=#{ColorUtility.ToHtmlStringRGB(LeatherDark)}>{who}:</color> {first}" : first;
                TextMeshProUGUI text = Text("Text", r, line, 0, isSeen ? Ink : Grey, TextAlignmentOptions.Left);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Truncate;
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = new Vector2(3, 1);
                text.rectTransform.offsetMax = new Vector2(-3, 1);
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

        /// <summary>Cuts the line after the last whole word that fits, then adds "...", instead of clipping mid-word.</summary>
        private static string FitWords(string text, float width) {
            if (TextWidth(text) <= width) {
                return text;
            }

            float room = width - TextWidth("...");
            int cut = text.Length;
            while (cut > 0 && TextWidth(text.Substring(0, cut)) > room) {
                cut = text.LastIndexOf(' ', cut - 1);
            }

            return (cut > 0 ? text.Substring(0, cut).TrimEnd(',', ':', ';', '-', '.', ' ') : "") + "...";
        }
    }
}
