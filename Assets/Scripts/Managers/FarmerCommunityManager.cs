using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Managers;
using UI;
using UnityEngine;

public class FarmerCommunityManager : MonoBehaviour {
    public static FarmerCommunityManager Instance { get; private set; }
    private readonly FarmerCommunityApi _api = new();
    private GameSaveProfile _nextLoadedFarm;
    private bool _isLoading;
    private bool _isHomeLoading;
    public bool IsNextFarmLoaded => _nextLoadedFarm != null && !_isLoading;
    public bool IsUnlocked => UnlockableUtils.HasUnlockable(nameof(Unlockable.FarmerCommunity));

    /// <summary>The farm being visited right now, null at home.</summary>
    public GameSaveProfile VisitedFarm { get; private set; }

    private void Awake() {
        Instance = this;
    }

    public async UniTask GoToNextFarmer() {
        await AnimatedFarmBackground.Instance.DisappearAndReappear();
        UIHud.Instance.HomeFarmUi.SetActive(false);
        VisitedFarm = _nextLoadedFarm;
        SmartTilemap.IsShowingOtherFarm = true;
        UIHud.Instance.OtherFarmUI.SetData(_nextLoadedFarm);
        SmartTilemap.Instance.BrobotAnimTilemap.Clear();
        SmartTilemap.Instance.GenerateTilesWithData(_nextLoadedFarm.TilesData);
        Neighbours.NeighbourHelpPanel.Show(VisitedFarm);

        PreloadNextFarm().Forget();

        await AnimatedFarmBackground.Instance.SetAppear();
    }

    public async UniTask PreloadNextFarm() {
        if (_isLoading) {
            return;
        }

        _isLoading = true;
        List<string> excludedFarmers = new() { SaveLoadManager.CurrentSave.UserId };
        if (_nextLoadedFarm != null) {
            excludedFarmers.Add(_nextLoadedFarm.UserId);
        }

        GameSaveProfile previous = _nextLoadedFarm;
        GameSaveProfile farm = await _api.GetRandomPlayerAsync(excludedFarmers, this.GetCancellationTokenOnDestroy());
        if (farm == null && previous != null) {
            // few players (a playtest): allow visiting the same neighbour again
            farm = await _api.GetRandomPlayerAsync(new List<string> { SaveLoadManager.CurrentSave.UserId }, this.GetCancellationTokenOnDestroy());
        }

        if (farm != null && (farm.TilesData?.Tiles == null || farm.TilesData.Tiles.Count == 0)) {
            farm = null;
        }

        _nextLoadedFarm = farm;
        _isLoading = false;
        if (farm == null) {
            RetryPreloadLater().Forget();
        }

        UIHud.Instance.FarmerCommunityBadgeView.gameObject.SetActive(IsNextFarmLoaded && IsUnlocked);
        UIHud.Instance.OtherFarmUI.SetNextFarmLoaded();
    }

    private async UniTaskVoid RetryPreloadLater() {
        await UniTask.Delay(TimeSpan.FromMinutes(2), cancellationToken: this.GetCancellationTokenOnDestroy());
        if (_nextLoadedFarm == null) {
            PreloadNextFarm().Forget();
        }
    }

    public void GoToHomeFarm() {
        if (_isHomeLoading) {
            return;
        }

        _isHomeLoading = true;
        GoHome().Forget();
    }

    private async UniTask GoHome() {
        await AnimatedFarmBackground.Instance.DisappearAndReappear();
        ActivateHomeFarm();
        await AnimatedFarmBackground.Instance.SetAppear();
        _isHomeLoading = false;
    }

    private void ActivateHomeFarm() {
        UIHud.Instance.HomeFarmUi.SetActive(true);
        UIHud.Instance.OtherFarmUI.Close();
        Neighbours.NeighbourHelpPanel.Hide();
        VisitedFarm = null;
        SmartTilemap.IsShowingOtherFarm = false;
        SmartTilemap.Instance.GenerateTilesWithData(SaveLoadManager.CurrentSave.TilesData);
        SmartTilemap.Instance.BrobotAnimTilemap.ShowLandAnimation();
        UIHud.Instance.FarmerCommunityBadgeView.gameObject.SetActive(IsNextFarmLoaded && IsUnlocked);
    }
}