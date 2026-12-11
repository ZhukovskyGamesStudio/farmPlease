using DG.Tweening;
using Dialogs;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Expeditions {
    /// <summary>
    /// The expeditions button on the home farm HUD: shows the trip timer, pulses when the bot is back.
    /// Created from code so the HUD prefab stays untouched.
    /// </summary>
    public class ExpeditionsHud : MonoBehaviour {
        public static ExpeditionsHud Instance { get; private set; }

        private RectTransform _button;
        private TextMeshProUGUI _label;
        private GameObject _badge;
        private Tween _pulse;
        private float _nextTick;
        private bool _wasBack;

        public static void Create() {
            if (Instance != null || UIHud.Instance == null || UIHud.Instance.HomeFarmUi == null) {
                return;
            }

            var go = new GameObject("ExpeditionsHud", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(UIHud.Instance.HomeFarmUi.transform, false);
            Instance = go.AddComponent<ExpeditionsHud>();
            Instance.Build();
            Instance.Refresh();
        }

        public static void ShowReturn() {
            DialogsManager.Instance.ShowDialog(typeof(ExpeditionReturnDialog));
        }

        /// <summary>On game start: if the bot came back while the game was closed, greet the player with the backpack.</summary>
        public static void TryShowReturnOnEnter() {
            if (ExpeditionsUtils.IsUnlocked && ExpeditionsUtils.IsBack) {
                ShowReturn();
            }
        }

        private void Build() {
            HudButtonPlacement placement = ExpeditionsConfig.Instance.HudButton;
            var anchor = new Vector2(placement.AnchorX, placement.AnchorY);
            _button = ((RectTransform)transform).Place(anchor, new Vector2(placement.X, placement.Y), new Vector2(17, 17));
            transform.Snap();

            Image frame = Image("Frame", _button, ExpeditionsArt.Instance.Cell, new Color(0.10f, 0.10f, 0.20f, 0.9f), true);
            frame.rectTransform.Stretch();
            Button(frame, OnClick);

            Image planet = Icon("Planet", frame.transform, Gen.Sprite("planet_icon"));
            planet.rectTransform.PlaceAt(new Vector2(0.5f, 0.5f), Vector2.zero);

            _label = Text("Label", _button, "", 0, Paper);
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            // Right-aligned under the button: it sits by the screen's right edge, a centered "Explore" would run off it
            _label.alignment = TextAlignmentOptions.Right;
            _label.rectTransform.anchorMin = _label.rectTransform.anchorMax = new Vector2(1, 0);
            _label.rectTransform.pivot = new Vector2(1, 1);
            _label.rectTransform.anchoredPosition = new Vector2(0, -1);
            _label.rectTransform.sizeDelta = new Vector2(40, 8);

            // "!" in a 5x7 tag on the corner
            Image badge = Image("Badge", _button, null, Accent);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1, 1);
            badge.rectTransform.pivot = new Vector2(0.5f, 0.5f); // turns about its middle when it wiggles
            badge.rectTransform.anchoredPosition = new Vector2(-1.5f, -2.5f);
            badge.rectTransform.sizeDelta = new Vector2(5, 7);
            TextMeshProUGUI mark = Label("Mark", badge.transform, "!", Ink);
            mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0.5f, 0);
            mark.rectTransform.pivot = new Vector2(0.5f, 0);
            mark.rectTransform.anchoredPosition = Vector2.zero;
            _badge = badge.gameObject;
            // A wiggle every couple of seconds; effects may leave the grid, the snapper puts it back at rest
            DOTween.Sequence()
                .Append(badge.rectTransform.DOPunchRotation(new Vector3(0, 0, 25), 0.6f, 8, 0.5f))
                .AppendInterval(1.4f)
                .SetLoops(-1).SetLink(badge.gameObject);
        }

        private void OnClick() {
            if (ExpeditionsUtils.IsBack) {
                ShowReturn();
            } else {
                DialogsManager.Instance.ShowDialog(typeof(ExpeditionDialog));
            }
        }

        private void Update() {
            Story.StoryManager.Poll();
            if (Time.unscaledTime < _nextTick) {
                return;
            }

            _nextTick = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void Refresh() {
            bool unlocked = ExpeditionsUtils.IsUnlocked;
            for (int i = 0; i < transform.childCount; i++) {
                transform.GetChild(i).gameObject.SetActive(unlocked);
            }

            if (!unlocked) {
                return;
            }

            bool back = ExpeditionsUtils.IsBack;
            bool needsAttention = back || !ExpeditionsUtils.Save.IntroShown || !ExpeditionsUtils.Active.IsActive;
            _badge.SetActive(back || !ExpeditionsUtils.Save.IntroShown);

            if (back) {
                _label.text = L("Вернулся!", "Back!");
            } else if (ExpeditionsUtils.IsAway) {
                _label.text = ExpeditionsUtils.FormatTimer(ExpeditionsUtils.TimeLeft);
            } else {
                _label.text = L("Поход", "Explore");
            }

            if (back && !_wasBack) {
                Gen.Sfx("fanfare", 0.7f);
            }

            _wasBack = back;
            SetPulse(needsAttention && (back || !ExpeditionsUtils.Save.IntroShown));
        }

        private void SetPulse(bool on) {
            if (on && _pulse == null) {
                _pulse = _button.DOScale(1.08f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(gameObject);
            } else if (!on && _pulse != null) {
                _pulse.Kill();
                _pulse = null;
                _button.localScale = Vector3.one;
            }
        }

        private float _unfocusedAt = -1;

        /// <summary>The game may stay open in the background; log when the player comes back to it after a break.</summary>
        private void OnApplicationFocus(bool hasFocus) {
            if (!hasFocus) {
                _unfocusedAt = Time.realtimeSinceStartup;
                return;
            }

            if (_unfocusedAt >= 0 && Time.realtimeSinceStartup - _unfocusedAt > 300) {
                ExpeditionsUtils.Log("return", $"{(int)((Time.realtimeSinceStartup - _unfocusedAt) / 60)}m");
                Managers.SaveLoadManager.SaveGame();
            }

            _unfocusedAt = -1;
        }

        private void OnDestroy() {
            if (Instance == this) {
                Instance = null;
            }
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
