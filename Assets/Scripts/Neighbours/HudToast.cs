using DG.Tweening;
using Expeditions;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>A short line of text that floats up over the farm and fades.</summary>
    public static class HudToast {
        private static int _shown;

        public static void Show(string message) {
            if (UIHud.Instance == null) {
                return;
            }

            Image back = Image("Toast", UIHud.Instance.transform, ExpeditionsArt.Instance.Cell, new Color(0.08f, 0.08f, 0.16f, 0.92f), true);
            float y = 28 + (_shown++ % 3) * 13;
            TextMeshProUGUI text = Text("Text", back.transform, message, 0, Accent);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            back.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(Mathf.Min(250, TextWidth(text, message) + 9), 12));
            text.rectTransform.Stretch();
            back.transform.Snap();

            var group = back.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Sequence sequence = DOTween.Sequence().SetLink(back.gameObject);
            sequence.Append(back.rectTransform.DOAnchorPosY(y - 4, 0.2f).From().SetEase(Ease.OutQuad));
            sequence.AppendInterval(1.8f);
            sequence.Append(back.rectTransform.DOAnchorPosY(y + 10, 0.5f));
            sequence.Join(group.DOFade(0, 0.5f));
            sequence.OnComplete(() => Object.Destroy(back.gameObject));
        }
    }
}
