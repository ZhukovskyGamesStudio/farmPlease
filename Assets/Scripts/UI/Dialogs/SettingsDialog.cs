using System;
using Abstract;
using Cysharp.Threading.Tasks;
using Dialogs;
using Lofelt.NiceVibrations;
using ZG_Localization;
using Managers;
using ScriptableObjects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZhukovskyGamesPlugin;
using ZhukovskyGames.DebugBridge;

namespace UI {
    public class SettingsDialog : Dialogs.DialogWithData<CheatCodeConfigList>, ISoundStarter {
        public Slider masterSoundSlider, musicSoundSlider, effectsSoundSlider;
        public GameObject ResetButton;
        public DevlogManager Devlog;

        [SerializeField]
        private SettingsCheatCodeView _settingsCheatCodeView;

        [SerializeField]
        private TextMeshProUGUI _versionText;

        [SerializeField]
        private Image _countryImage;
        
        [SerializeField]
        
        private SerializableDictionary<string, Sprite> _languageSprites;
        
        
        private SettingsData SettingsData => SaveLoadManager.CurrentSave.SettingsData;
        private SettingsData _unchangedData;

        public override UniTask Show(Action onClose, Action<bool> onHideUI) {
            UIHud.Instance.ProfileView.Hide();
            _countryImage.sprite = _languageSprites[LocalizationManager.Instance.CurrentLanguage];
            return base.Show(onClose, onHideUI);
        }

        public override void SetData(CheatCodeConfigList data) {
            Initialize(data);
            UpdateSettingsPanel(SettingsData);
        }

        public void Initialize(CheatCodeConfigList cheatCodeConfigList) {
            _settingsCheatCodeView.Init(cheatCodeConfigList);
            Devlog.Init();
        }

        public void UpdateSettingsPanel(SettingsData data) {
            _unchangedData = data;
            masterSoundSlider.SetValueWithoutNotify(data.MasterVolume);
            musicSoundSlider.SetValueWithoutNotify(data.MusicVolume);
            effectsSoundSlider.SetValueWithoutNotify(data.EffectsVolume);
            _versionText.text = "v"+Application.version;
            ResetButton.SetActive(false);
        }

        public void OnVolumeChanged() {
            ResetButton.SetActive(true);

            SettingsData.MasterVolume = masterSoundSlider.value;
            SettingsData.MusicVolume = musicSoundSlider.value;
            SettingsData.EffectsVolume = effectsSoundSlider.value;
            Settings.Instance.ChangeSettings(SettingsData);
            Audio.Instance.ChangeVolume(SettingsData.MasterVolume, SettingsData.MusicVolume, SettingsData.EffectsVolume);
        }

        public void ResetChanges() {
            SaveLoadManager.CurrentSave.SettingsData = _unchangedData;
            UpdateSettingsPanel(SettingsData);
            Settings.Instance.ChangeSettings(SettingsData);
            Audio.Instance.ChangeVolume(SettingsData.MasterVolume, SettingsData.MusicVolume, SettingsData.EffectsVolume);
        }

        public void ShowDevlog() {
            Devlog.gameObject.SetActive(true);
        }

        public void ClearSettings() {
            SaveLoadManager.CurrentSave.SettingsData = new SettingsData();
            UpdateSettingsPanel(SettingsData);
            Settings.Instance.ChangeSettings(SettingsData);
            Audio.Instance.ChangeVolume(SettingsData.MasterVolume, SettingsData.MusicVolume, SettingsData.EffectsVolume);
            SaveLoadManager.SaveGame();
        }

        public void SetVibrations(bool isOn) {
            SaveLoadManager.CurrentSave.SettingsData.Vibrations = isOn;
            VibrationsUtils.SetVibrations(isOn);
            
        }

        public void ClearSave() {
            // Под отладочным мостом стираем только его сохранение, а не настоящее
            if (DebugBridge.IsActive) {
                SaveLoadManager.ClearSave();
            } else {
                PlayerPrefs.DeleteAll();
            }

            Application.Quit();
        }

        protected override async UniTask Close() {
            await base.Close();
            UIHud.Instance.ProfileView.Show();
        }

        public void ChangeLanguage() {
            LocalizationManager.Instance.ChangeLanguageToNext();
            _countryImage.sprite = _languageSprites[LocalizationManager.Instance.CurrentLanguage];
            SaveLoadManager.SaveGame();
        }
    }
}