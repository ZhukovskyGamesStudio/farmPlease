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

            Color cardColor = isNote ? new Color(0.95f, 0.9f, 0.78f) : Night;
            Image card = Image("Card", root, ExpeditionsArt.Instance.Cell, cardColor, true);
            _card = card.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(200, 50));
            Button(card, Next);

            Image frame = Image("PortraitFrame", _card, ExpeditionsArt.Instance.Cell, isNote ? CellOpen : new Color(0.2f, 0.2f, 0.34f), true);
            frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(23, 4), new Vector2(38, 38));
            frame.raycastTarget = false;
            Image portrait = Image("Portrait", frame.transform, Gen.Sprite(speaker.Sprite), Color.white);
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            Sprite sprite = portrait.sprite;
            Vector2 size = sprite != null ? new Vector2(sprite.rect.width, sprite.rect.height) : new Vector2(22, 22);
            float longest = Mathf.Max(size.x, size.y);
            float k = longest > 34 ? 34f / longest : Mathf.Max(1, Mathf.Floor(32f / longest));
            _portrait = portrait.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, size * k);
            _portrait.DOAnchorPosY(1.5f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(portrait.gameObject);

            TextMeshProUGUI name = Text("Name", _card, ExpeditionsUtils.L(speaker.NameRu, speaker.NameEn), 6,
                isNote ? LeatherDark : Accent, TextAlignmentOptions.TopLeft, big: true);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(121, -7), new Vector2(146, 8));

            _text = Text("Text", _card, "", 5, isNote ? Ink : Paper, TextAlignmentOptions.TopLeft);
            _text.rectTransform.Place(new Vector2(0, 1), new Vector2(121, -27), new Vector2(146, 32));

            _more = Text("More", _card, ">", 5, isNote ? LeatherDark : Accent);
            _more.rectTransform.Place(new Vector2(1, 0), new Vector2(-6, 5), new Vector2(8, 6));
            _more.rectTransform.DOAnchorPosY(3, 0.4f).SetLoops(-1, LoopType.Yoyo).SetLink(_more.gameObject);

            _card.anchoredPosition = new Vector2(0, -60);
            _card.DOAnchorPosY(30, 0.35f).SetEase(Ease.OutBack).SetLink(_card.gameObject);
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
                        var frameRect = (RectTransform)_portrait.parent;
                        frameRect.DOKill(true);
                        frameRect.DOPunchScale(new Vector3(0.06f, -0.06f), 0.12f, 1).SetLink(frameRect.gameObject);
                    }
                }, total, total * 0.025f)
                .SetEase(Ease.Linear)
                .OnComplete(() => _more.gameObject.SetActive(true))
                .SetLink(gameObject);
        }
    }
}
