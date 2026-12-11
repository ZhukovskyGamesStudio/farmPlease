using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Dialogs;
using Expeditions;
using Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Story {
    [Serializable]
    public class WelcomeBackData {
        public long AwayMs;
        public int ClockBefore;
    }

    /// <summary>
    /// The return screen: after a long absence, one card says what piled up — clock charges, the bot, the story.
    /// The backpack and the neighbours' help open right after it, through the dialog queue.
    /// </summary>
    public class WelcomeBackDialog : DialogWithData<WelcomeBackData> {
        private const long MIN_AWAY_MS = 30 * 60_000L;
        private WelcomeBackData _data;

        protected override bool IsHideProfile => false;

        public override void SetData(WelcomeBackData data) {
            _data = data;
        }

        /// <summary>On game start, before the backpack: shows the card if the player was away long enough.</summary>
        public static void TryShow() {
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            long lastSeen = SaveLoadManager.LastSeenAtLoad >= 0 ? SaveLoadManager.LastSeenAtLoad : save?.LastSeenMs ?? 0;
            if (save == null || !KnowledgeUtils.HasKnowledge(Knowledge.Training) || lastSeen <= 0) {
                return;
            }

            long away = Clock.NowTotalMilliseconds - lastSeen;
            if (away < MIN_AWAY_MS || Onboarding.OnboardingFlow.IsRunning) {
                return;
            }

            ExpeditionsUtils.Log("welcome_back", $"{away / 60000}m");
            DialogsManager.Instance.ShowDialogWithData(typeof(WelcomeBackDialog), new WelcomeBackData { AwayMs = away });
        }

        public override async UniTask Show(Action onClose, Action<bool> onHideUI) {
            Build();
            await base.Show(onClose, onHideUI);
        }

        private void Build() {
            var root = (RectTransform)transform;
            root.Stretch();
            root.Snap();
            root.AboveHud();
            Image dim = Image("Dim", root, null, new Color(0, 0, 0, 0.6f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;

            Image card = Image("Card", root, ExpeditionsArt.Instance.Cell, Night, true);
            card.raycastTarget = true;
            RectTransform c = card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 112));

            TimeSpan away = TimeSpan.FromMilliseconds(_data.AwayMs);
            TextMeshProUGUI title = Text("Title", c, L("С возвращением!", "Welcome back!"), 0, Accent, big: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -9), new Vector2(190, 10));
            TextMeshProUGUI sub = Text("Sub", c, L($"Тебя не было {ExpeditionsUtils.FormatDuration(away)}", $"You were away for {ExpeditionsUtils.FormatDuration(away)}"), 0, Grey);
            sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(190, 8));

            var rows = new List<(string sprite, string text)>();
            GameSaveProfile save = SaveLoadManager.CurrentSave;
            rows.Add(("clock_charge", L($"Заряды часов: {save.ClockEnergy}/7", $"Clock charges: {save.ClockEnergy}/7")));
            if (ExpeditionsUtils.IsUnlocked) {
                if (ExpeditionsUtils.IsBack) {
                    rows.Add(("shop_backpack", L("Бот вернулся с полным рюкзаком!", "The bot is back with a full backpack!")));
                } else if (ExpeditionsUtils.IsAway) {
                    rows.Add(("shop_backpack", L($"Бот в пути, вернётся через {ExpeditionsUtils.FormatTimer(ExpeditionsUtils.TimeLeft)}",
                        $"The bot is on the way, back in {ExpeditionsUtils.FormatTimer(ExpeditionsUtils.TimeLeft)}")));
                } else {
                    rows.Add(("shop_backpack", L("Бот скучает. Отправь его в поход!", "The bot is bored. Send it on a trip!")));
                }
            }

            if (StoryManager.NextReady() != null) {
                rows.Add(("note", L("Новая история ждёт в журнале", "A new story is waiting")));
            }

            if (Neighbours.FlowerShop.IsOpen) {
                rows.Add(("friend_flower", L($"Цветов дружбы: {Neighbours.FlowerShop.Flowers}", $"Friendship flowers: {Neighbours.FlowerShop.Flowers}")));
            }

            for (int i = 0; i < rows.Count; i++) {
                Image row = Image("Row", c, ExpeditionsArt.Instance.Cell, new Color(0.16f, 0.16f, 0.28f), true);
                float rowY = -33 - i * 15;
                RectTransform r = row.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, rowY), new Vector2(186, 14));
                Image icon = Icon("Icon", r, Gen.Sprite(rows[i].sprite));
                icon.rectTransform.PlaceAt(new Vector2(0, 0.5f), new Vector2(9, 0));
                TextMeshProUGUI text = Text("Text", r, rows[i].text, 0, Paper, TextAlignmentOptions.Left);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(18 + 82, 0), new Vector2(164, 8));
                // Rows slide in from the left in whole pixels and fade in
                var group = r.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0;
                group.DOFade(1, 0.2f).SetDelay(0.15f + i * 0.12f).SetLink(r.gameObject);
                r.DOAnchorPosX(-10, 0.25f).From().SetDelay(0.15f + i * 0.12f).SetEase(Ease.OutQuad).SetSnapping(true).SetLink(r.gameObject);
            }

            (Button play, _) = TextButton("Play", c, L("На ферму!", "To the farm!"), Green, () => {
                Gen.Sfx("tick");
                CloseByButton();
            });
            ((RectTransform)play.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(60, 11));

            c.DOAnchorPosY(-12, 0.25f).From().SetEase(Ease.OutQuad).SetSnapping(true).SetLink(c.gameObject);
            Gen.Sfx("chime", 0.7f);
        }

        private static string L(string ru, string en) => ExpeditionsUtils.L(ru, en);
    }
}
