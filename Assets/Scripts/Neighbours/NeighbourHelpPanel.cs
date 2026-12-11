using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Expeditions;
using Managers;
using Tables;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using static Expeditions.ExpeditionsUi;

namespace Neighbours {
    /// <summary>
    /// Help bar on another player's farm: pick one of four actions and tap a cell.
    /// 3 actions per farm; the first action on a farm spends 1 fuel of 7, fuel refills in 12 hours.
    /// </summary>
    public class NeighbourHelpPanel : MonoBehaviour {
        public static NeighbourHelpPanel Instance { get; private set; }

        private const int ACTIONS_PER_FARM = 3;

        private GameSaveProfile _farm;
        private string _selected = NeighbourHelpUtils.FERTILIZE;
        private int _actionsLeft, _fuelLeft = -1, _fuelMax = 7;
        private bool _statusLoaded, _sending;
        private string _refillAt;
        private readonly Dictionary<string, Button> _buttons = new();
        private TextMeshProUGUI _status, _hint;

        public static void Show(GameSaveProfile farm) {
            if (UIHud.Instance == null || UIHud.Instance.OtherFarmUI == null) {
                return;
            }

            if (Instance == null) {
                var go = new GameObject("NeighbourHelpPanel", typeof(RectTransform));
                go.layer = 5;
                go.transform.SetParent(UIHud.Instance.OtherFarmUI.transform, false);
                Instance = go.AddComponent<NeighbourHelpPanel>();
                Instance.Build();
            }

            Instance.gameObject.SetActive(true);
            Instance.SetFarm(farm);
        }

        public static void Hide() {
            if (Instance != null) {
                Instance.gameObject.SetActive(false);
            }
        }

        private static string MyId => SaveLoadManager.CurrentSave.UserId;
        private bool CanHelpThisFarm => !string.IsNullOrEmpty(_farm?.UserId) && !string.IsNullOrEmpty(MyId) && _farm.UserId != MyId;
        private bool AlreadyHelping => _actionsLeft < ACTIONS_PER_FARM;

        private void Build() {
            var rect = ((RectTransform)transform).Place(new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(200, 44));
            transform.Snap();
            Image back = Image("Back", rect, ExpeditionsArt.Instance.Cell, new Color(0.08f, 0.08f, 0.16f, 0.92f), true);
            back.rectTransform.Stretch();
            back.raycastTarget = true;

            _status = Text("Status", rect, "", 0, Accent);
            _status.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -7), new Vector2(192, 8));

            const int width = 44, gap = 2;
            int count = NeighbourHelpUtils.Actions.Length;
            float left = -(count * width + (count - 1) * gap) / 2f;
            for (int i = 0; i < count; i++) {
                string action = NeighbourHelpUtils.Actions[i];
                (Button button, _) = TextButton("Action_" + action, rect, NeighbourHelpUtils.ActionName(action), Grey, () => Select(action));
                ((RectTransform)button.transform).Place(new Vector2(0.5f, 1), new Vector2(left + width / 2f + i * (width + gap), -18),
                    new Vector2(width, 11));
                _buttons[action] = button;
            }

            _hint = Text("Hint", rect, "", 0, Paper, TextAlignmentOptions.Top);
            _hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 11), new Vector2(192, 16));
        }

        private void SetFarm(GameSaveProfile farm) {
            _farm = farm;
            _actionsLeft = ACTIONS_PER_FARM;
            _statusLoaded = false;
            Redraw();
            LoadStatusAsync(farm).Forget();
        }

        private async UniTaskVoid LoadStatusAsync(GameSaveProfile farm) {
            if (!CanHelpThisFarm) {
                return;
            }

            NeighbourHelpApi.Status status = await NeighbourHelpApi.GetStatusAsync(MyId, farm.UserId);
            if (farm != _farm || this == null) {
                return;
            }

            if (status != null) {
                _fuelLeft = status.fuelLeft;
                _fuelMax = status.fuelMax;
                _actionsLeft = Math.Max(0, status.actionsPerFarm - status.actionsOnTarget);
                _refillAt = status.refillAt;
            }

            _statusLoaded = true;
            Redraw();
        }

        private void Select(string action) {
            _selected = action;
            Redraw();
        }

        private void Redraw() {
            foreach (var pair in _buttons) {
                ((Image)pair.Value.targetGraphic).color = pair.Key == _selected ? Accent : Grey;
            }

            if (!CanHelpThisFarm) {
                _status.text = ExpeditionsUtils.L("Этой ферме пока нельзя помочь", "This farm can't be helped yet");
                _hint.text = "";
                return;
            }

            if (!_statusLoaded) {
                _status.text = ExpeditionsUtils.L("Связываемся с соседом...", "Reaching the neighbour...");
                _hint.text = NeighbourHelpUtils.ActionHint(_selected);
                return;
            }

            string fuel = _fuelLeft >= 0 ? $"{_fuelLeft}/{_fuelMax}" : "?";
            _status.text = ExpeditionsUtils.L($"Помощь: {_actionsLeft}/{ACTIONS_PER_FARM} · Топливо: {fuel}",
                $"Help: {_actionsLeft}/{ACTIONS_PER_FARM} · Fuel: {fuel}");

            if (_actionsLeft <= 0) {
                _hint.text = ExpeditionsUtils.L("Ты уже помог этой ферме. Загляни к другим соседям!",
                    "You've helped this farm. Visit other neighbours!");
            } else if (!AlreadyHelping && _fuelLeft == 0) {
                _hint.text = ExpeditionsUtils.L($"Топливо кончилось. Полный бак через 12 ч{RefillTime()}",
                    $"Out of fuel. It refills in 12 h{RefillTime()}");
            } else {
                _hint.text = NeighbourHelpUtils.ActionHint(_selected);
            }
        }

        private string RefillTime() {
            if (string.IsNullOrEmpty(_refillAt) || !DateTime.TryParse(_refillAt, out DateTime at)) {
                return "";
            }

            return ExpeditionsUtils.L($" (в {at.ToLocalTime():HH:mm})", $" (at {at.ToLocalTime():HH:mm})");
        }

        /// <summary>A tap on the visited farm's field.</summary>
        public void OnFarmClick() {
            if (_sending || !CanHelpThisFarm || !_statusLoaded) {
                return;
            }

            if (_actionsLeft <= 0 || (!AlreadyHelping && _fuelLeft == 0)) {
                Shake();
                return;
            }

            SmartTile tile = SmartTilemap.Instance.GetPlayerTile();
            if (!NeighbourHelpUtils.Fits(_selected, tile)) {
                HudToast.Show(NeighbourHelpUtils.ActionHint(_selected));
                return;
            }

            SendAsync(tile, SmartTilemap.Instance.Playercoord).Forget();
        }

        private async UniTaskVoid SendAsync(SmartTile tile, Vector2Int position) {
            _sending = true;
            string action = _selected;
            GameSaveProfile farm = _farm;
            string error = await NeighbourHelpApi.PostHelpAsync(farm.UserId, MyId, SaveLoadManager.CurrentSave.Nickname,
                new NeighbourHelpApi.HelpAction { type = action, x = position.x, y = position.y });
            _sending = false;
            if (farm != _farm || this == null) {
                return;
            }

            if (error != null) {
                HudToast.Show(error == "limit"
                    ? ExpeditionsUtils.L("Лимит помощи исчерпан", "Help limit reached")
                    : ExpeditionsUtils.L("Не получилось связаться с соседом", "Couldn't reach the neighbour"));
                LoadStatusAsync(farm).Forget();
                return;
            }

            if (!AlreadyHelping && _fuelLeft > 0) {
                _fuelLeft--;
            }

            _actionsLeft--;
            ShowOnVisitedFarm(action, tile);
            InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
            ExpeditionsUtils.Log("help_given", action);
            FlowerShop.CountHelpGiven();
            Gen.Sfx("help");
            SaveLoadManager.SaveGame();
            Redraw();
        }

        /// <summary>Show the result on the visited farm. Nothing here reaches the own save.</summary>
        private static void ShowOnVisitedFarm(string action, SmartTile tile) {
            switch (action) {
                case NeighbourHelpUtils.FLOWER:
                case NeighbourHelpUtils.FLOWER_SCYTHE:
                    tile.SwitchType(TileType.BeautyflowerSibling, AnimationType.Hoe);
                    HudToast.Show(ExpeditionsUtils.L("Цветок дружбы вырос!", "A friendship flower grew!"));
                    break;
                case NeighbourHelpUtils.TREASURE:
                    HudToast.Show(ExpeditionsUtils.L("Клад закопан. Хозяин найдёт его", "Treasure buried. The owner will find it"));
                    break;
                case NeighbourHelpUtils.FERTILIZE:
                    HudToast.Show(ExpeditionsUtils.L("Удобрено: урожай будет вдвое больше", "Fertilized: double harvest"));
                    break;
            }
        }

        private void Shake() {
            var rect = (RectTransform)transform;
            rect.DOKill(true);
            rect.DOShakeAnchorPos(0.3f, new Vector2(3, 0), 20).SetSnapping(true).SetLink(gameObject);
        }

        private void OnDestroy() {
            if (Instance == this) {
                Instance = null;
            }
        }
    }
}
