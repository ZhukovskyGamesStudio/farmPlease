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
            root.Snap();
            root.AboveHud();

            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.7f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image window = Image("Window", root, ExpeditionsArt.Instance.Cell, new Color(0.93f, 0.88f, 0.74f), true);
            window.raycastTarget = true;
            window.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 112));

            TextMeshProUGUI title = Text("Title", window.transform, _data?.Title, 0, LeatherDark, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -9), new Vector2(190, 10));

            TextMeshProUGUI text = Text("Text", window.transform, _data?.Text, 0, Ink, TextAlignmentOptions.TopLeft);
            text.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(188, 72));

            (Button ok, _) = TextButton("Ok", window.transform, ExpeditionsUtils.L("Спасибо, соседи!", "Thanks, neighbours!"), Green,
                CloseByButton);
            ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(84, 11));

            window.rectTransform.DOAnchorPosY(-12, 0.25f).From().SetEase(Ease.OutQuad).SetSnapping(true).SetLink(window.gameObject);
            await base.Show(onClose, onHideUI);
        }
    }
}
