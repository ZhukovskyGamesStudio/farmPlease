using System;
using Cysharp.Threading.Tasks;
using Dialogs;
using DG.Tweening;
using Expeditions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    [Serializable]
    public class MessageDialogData {
        public string Title;
        public string Text;
    }

    /// <summary>A plain message with a title and an OK button, built from code.</summary>
    public class MessageDialog : DialogWithData<MessageDialogData> {
        private MessageDialogData _data;

        public override void SetData(MessageDialogData data) {
            _data = data;
        }

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            var root = (RectTransform)transform;
            root.Stretch();

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.7f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            window.raycastTarget = true;
            window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 104));

            TextMeshProUGUI title = Text("Title", window.transform, _data?.Title, 7, LeatherDark, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(160, 10));

            TextMeshProUGUI text = Text("Text", window.transform, _data?.Text, 5, Ink, TextAlignmentOptions.TopLeft);
            text.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(156, 70));

            (Button ok, _) = TextButton("Ok", window.transform, ExpeditionsUtils.L("Спасибо, соседи!", "Thanks, neighbours!"), Green,
                CloseByButton, 6);
            ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(80, 12));

            window.rectTransform.localScale = Vector3.one * 0.6f;
            window.rectTransform.DOScale(1, 0.3f).SetEase(Ease.OutBack).SetLink(window.gameObject);
            await base.Show(onClose, onHideUI);
        }
    }
}
