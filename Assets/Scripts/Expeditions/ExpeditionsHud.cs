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

            Image frame = Image("Frame", _button, ExpeditionsArt.Instance.Cell, new Color(0.10f, 0.10f, 0.20f, 0.9f), true);
            frame.rectTransform.Stretch();
            Button(frame, OnClick);

            Image planet = Image("Planet", frame.transform, ExpeditionsArt.Instance.Planet, Color.white);
            planet.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(13, 13));

            Image rocket = Image("Rocket", frame.transform, ExpeditionsArt.Instance.Rocket, Color.white);
            rocket.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(5, 6), new Vector2(12, 6));

            _label = Text("Label", _button, "", 5, Paper);
            _label.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, -3), new Vector2(40, 6));

            Image badge = Image("Badge", _button, ExpeditionsArt.Instance.Cell, Accent, true);
            badge.rectTransform.Place(new Vector2(1, 1), new Vector2(-1, -1), new Vector2(7, 7));
            TextMeshProUGUI mark = Text("Mark", badge.transform, "!", 6, Ink, big: true);
            mark.rectTransform.Stretch();
            _badge = badge.gameObject;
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
