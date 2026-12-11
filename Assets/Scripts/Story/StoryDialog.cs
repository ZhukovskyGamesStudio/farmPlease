using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Dialogs;
using Expeditions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Story {
    /// <summary>
    /// One story scene: a portrait card at the bottom of the screen, text typed letter by letter with a blip.
    /// A tap finishes the line, the next tap goes on. The field stays visible above.
    /// </summary>
    public class StoryDialog : DialogWithData<BeatConfig> {
        private BeatConfig _beat;
        private int _line = -1;
        private TextMeshProUGUI _text, _more;
        private Tween _typing;
        private RectTransform _card, _portrait;

        protected override bool IsHideProfile => false;

        public override void SetData(BeatConfig data) {
            _beat = data;
        }

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            Build();
            await base.Show(onClose, onHideUI);
        }

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();
            SpeakerConfig speaker = StoryConfig.Instance.Speaker(_beat.Speaker);
            bool isNote = speaker.Id == "note";

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.45f));
            dim.rectTransform.Stretch();
            Button(dim, Next);

            root.Snap();
            root.AboveHud();
            Color cardColor = isNote ? new Color(0.95f, 0.9f, 0.78f) : Night;
            Image card = Image("Card", root, ExpeditionsArt.Instance.Cell, cardColor, true);
            _card = card.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 37), new Vector2(244, 66));
            Button(card, Next);

            // Portrait at the largest whole scale that fits a 48 px frame
            Image frame = Image("PortraitFrame", _card, ExpeditionsArt.Instance.Cell, isNote ? CellOpen : new Color(0.2f, 0.2f, 0.34f), true);
            frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(33, 0), new Vector2(52, 52));
            frame.raycastTarget = false;
            Image portrait = FitIcon("Portrait", frame.transform, Gen.Sprite(speaker.Sprite), new Vector2(48, 48));
            _portrait = portrait.rectTransform;
            _portrait.DOAnchorPosY(1, 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetSnapping(true).SetLink(portrait.gameObject);

            TextMeshProUGUI name = Text("Name", _card, ExpeditionsUtils.L(speaker.NameRu, speaker.NameEn), 0,
                isNote ? LeatherDark : Accent, TextAlignmentOptions.TopLeft, big: true);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(64 + 88, -8), new Vector2(176, 10));

            _text = Text("Text", _card, "", 0, isNote ? Ink : Paper, TextAlignmentOptions.TopLeft);
            _text.rectTransform.Place(new Vector2(0, 1), new Vector2(64 + 88, -38), new Vector2(176, 48));

            _more = Label("More", _card, ">", isNote ? LeatherDark : Accent);
            _more.rectTransform.anchorMin = _more.rectTransform.anchorMax = new Vector2(1, 0);
            _more.rectTransform.pivot = new Vector2(1, 0);
            _more.rectTransform.anchoredPosition = new Vector2(-5, 2);
            _more.rectTransform.DOAnchorPosY(4, 0.4f).SetLoops(-1, LoopType.Yoyo).SetSnapping(true).SetLink(_more.gameObject);

            _card.anchoredPosition = new Vector2(0, -60);
            _card.DOAnchorPosY(37, 0.35f).SetEase(Ease.OutBack).SetSnapping(true).SetLink(_card.gameObject);
            Gen.Sfx(isNote ? "zip" : "blip_talk");
            Next();
        }

        private void Next() {
            if (_typing != null && _typing.IsActive() && _typing.IsPlaying()) {
                _typing.Complete();
                return;
            }

            _line++;
            var lines = ExpeditionsUtils.L("ru", "en") == "ru" ? _beat.Ru : _beat.En;
            if (_line >= lines.Count) {
                Gen.Sfx("tick");
                CloseByButton();
                return;
            }

            string line = lines[_line];
            _text.text = line;
            _text.maxVisibleCharacters = 0;
            _more.gameObject.SetActive(false);
            int total = line.Length;
            int lastBlip = 0;
            _typing = DOTween.To(() => _text.maxVisibleCharacters, v => {
                    _text.maxVisibleCharacters = v;
                    if (v - lastBlip >= 6) {
                        lastBlip = v;
                        Gen.Sfx("tick", 0.35f);
                        // The speaker hops a pixel with the blip, as if talking
                        var frameRect = (RectTransform)_portrait.parent;
                        frameRect.DOKill(true);
                        frameRect.DOAnchorPosY(frameRect.anchoredPosition.y + 1, 0.06f).SetLoops(2, LoopType.Yoyo).SetSnapping(true)
                            .SetLink(frameRect.gameObject);
                    }
                }, total, total * 0.025f)
                .SetEase(Ease.Linear)
                .OnComplete(() => _more.gameObject.SetActive(true))
                .SetLink(gameObject);
        }
    }
}
