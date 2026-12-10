using System;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using ZG_Localization;
using Managers;
using TMPro;
using UI;
using UnityEngine;

public class QuestsDialog :  Dialogs.DialogWithData<QuestsDialogData> {
    [SerializeField]
    private QuestView _mainQuestView, _firstQuestView, _secondQuestView;

    [SerializeField]
    private MainQuestLockedView _mainQuestLockedView;

    [SerializeField]
    private GameObject _mainTab, _secondaryTab;

    [SerializeField]
    private TextMeshProUGUI _timerText;

    [SerializeField]
    private TextMeshProUGUI _dailyQuestsText, _dailyQuestsLockedText;

    [SerializeField]
    private GameObject _dailyLocked;

    public override void SetData(QuestsDialogData data) {
        SetMainQuestData(data.MainQuest);
        _firstQuestView.SetData(data.FirstQuest);
        _secondQuestView.SetData(data.SecondQuest);
        QuestsUpdateTimer(this.GetCancellationTokenOnDestroy()).Forget();

        SetDailyLockedState(!QuestsManager.Instance.IsDailyUnlocked, ConfigsManager.Instance.CostsConfig.LevelToUnlockDaily);

        if (SaveLoadManager.CurrentSave.QuestsData.IsUnseenMainUpdate) {
            SaveLoadManager.CurrentSave.QuestsData.IsUnseenMainUpdate = false;
        } else if (QuestsManager.Instance.IsDailyUnlocked && SaveLoadManager.CurrentSave.QuestsData.IsUnseenDailyUpdate) {
            OpenOther(true);
            SaveLoadManager.CurrentSave.QuestsData.IsUnseenDailyUpdate = false;
        }
    }

    public override UniTask Show(Action onClose, Action<bool> onHideUI) {
        UIHud.Instance.QuestsAttention.Hide();
        return base.Show(onClose, onHideUI);
    }
    
    

    private void SetDailyLockedState(bool isLocked, int lvlToUnlock) {
        _dailyLocked.gameObject.SetActive(isLocked);
        _dailyQuestsText.gameObject.SetActive(!isLocked);
        _dailyQuestsLockedText.text = $"{lvlToUnlock}";
    }

    private async UniTaskVoid QuestsUpdateTimer(CancellationToken cancellationToken) {
        while (true) {
            _timerText.text = $"{LocalizationUtils.L("quests_refresh")} {TimeUtils.ToShortString(QuestsManager.Instance.TimeToQuestsUpdate)}";

            await UniTask.Delay(1, cancellationToken: cancellationToken);
        }
    }

    private void SetMainQuestData(QuestData data) {
        if (SaveLoadManager.CurrentSave.CurrentLevel < data.MinLevelToUnlock - 1) {
            _mainQuestLockedView.gameObject.SetActive(true);
            _mainQuestView.gameObject.SetActive(false);
            _mainQuestLockedView.SetData(data.MinLevelToUnlock, XpUtils.CurrentLevelProgress());
        } else {
            _mainQuestLockedView.gameObject.SetActive(false);
            _mainQuestView.gameObject.SetActive(true);
            _mainQuestView.SetData(data);
        }
    }

    public void ShowMainQuestChange(QuestData newQuest) {
        _mainQuestView.ShowChangeToNextQuest(newQuest);
        SetMainQuestData(newQuest);
    }

    public void ShowSideQuestChange(QuestData newQuest, QuestData newQuest1) {
        _firstQuestView.SetData(newQuest);
        _secondQuestView.SetData(newQuest1);
    }

    public void OpenMain(bool isOn) {
        _mainTab.gameObject.SetActive(isOn);
        _secondaryTab.gameObject.SetActive(!isOn);
        SaveLoadManager.CurrentSave.QuestsData.IsUnseenMainUpdate = false;
    }

    public void OpenOther(bool isOn) {
        if (!QuestsManager.Instance.IsDailyUnlocked) {
            return;
        }
        SaveLoadManager.CurrentSave.QuestsData.IsUnseenDailyUpdate = false;
        _secondaryTab.gameObject.SetActive(isOn);
        _mainTab.gameObject.SetActive(!isOn);
    }

    protected override UniTask Close() {
        QuestsUtils.ChangeTileView(SaveLoadManager.CurrentSave.QuestsData);
        SmartTilemap.Instance.BrobotAnimTilemap.ShowLandAnimation();
        return base.Close();
    }
}

[Serializable]
public class QuestsDialogData {
    public int MainQuestProgressIndex;
    public QuestData MainQuest;
    public QuestData FirstQuest, SecondQuest;
    public string LastTimeQuestsUpdated = DateTime.MinValue.ToString(CultureInfo.InvariantCulture);
    public DateTime LastTimeQuestsUpdatedDateTime => DateTime.Parse(LastTimeQuestsUpdated, CultureInfo.InvariantCulture);
    public bool IsUnseenMainUpdate;
    public bool IsUnseenDailyUpdate;
}