using System;
using System.Collections;
using System.Collections.Generic;
using Dialogs;
using Lofelt.NiceVibrations;
using Tables;
using UI;
using UnityEngine;
using ZhukovskyGamesPlugin;
using ZG_Localization;

namespace Managers {
    public class Clock : Singleton<Clock> {
        public const int MAX_ENERGY = 7;
        private string RefilledEnergiesText => ZG_Localization.LocalizationManager.Instance.GetText("energy_refill");
        private string RefilledEnergyText => LocalizationManager.Instance.GetText("energy_refill_one");

        private TimeSpan TimespanForRefillOneEnergy => TimeSpan.FromMinutes(ConfigsManager.Instance.CostsConfig.MunitesForOneChargeRefill);

        private GameSaveProfile Save => SaveLoadManager.CurrentSave;

        private bool _isAlreadyClicked;
        private Coroutine _realtimeClockCoroutine;

        
        public void TryAddDay() {
            if (!PlayerController.CanInteract) {
                return;
            }

            if (!HasEnergy && !RealShopUtils.IsGoldenClockActive(SaveLoadManager.CurrentSave.RealShopData)) {
                ShowNoEnergyAnimation();
                return;
            }

            if (SaveLoadManager.CurrentSave.Energy > 0 && !_isAlreadyClicked && !Onboarding.OnboardingFlow.IsRunning) {
                UIHud.Instance.BatteryView.ShowHasEnergyAnimation();
                _isAlreadyClicked = true;
                return;
            }

            _isAlreadyClicked = false;
            // Days in the onboarding are free: the first harvest should not cost the first evening's charges.
            if (!Onboarding.OnboardingFlow.IsRunning) {
                LoseOneEnergy();
            }

            VibrationsUtils.Vibrate(HapticPatterns.PresetType.LightImpact);
            TimeManager.Instance.AddDay();
        }

        private void ShowNoEnergyAnimation() {
            UIHud.Instance.ClockView.ShowZeroTimeAnimation();
            Audio.Instance.PlaySound(Sounds.ZeroEnergy);

            if (SaveLoadManager.CurrentSave.ToolBuffsStored.SafeGet(ToolBuff.WeekBattery, 0) > 0) {
                UIHud.Instance.BackpackAttention.ShowAttention();
            }
        }

        private IEnumerator ClockRealtimeCoroutine(float timeLeft) {
            float cur = 0;
            while (cur < timeLeft) {
                if (KnowledgeUtils.HasKnowledge(Knowledge.Training)) {
                    cur += Time.deltaTime;
                }

                // The HUD is rebuilt when the scene reloads (admin snapshots): skip the frame without one
                if (UIHud.Instance != null && UIHud.Instance.ClockView != null) {
                    UIHud.Instance.ClockView.SetClockArrowRotation(-360 * (cur / timeLeft));
                }

                yield return new WaitForEndOfFrame();
            }

            _realtimeClockCoroutine = null;

            if (Save.ClockEnergy < MAX_ENERGY && !RealShopUtils.IsGoldenClockActive(SaveLoadManager.CurrentSave.RealShopData)) {
                TryRefillForRealtimePassed();
            }
        }

        private void LoseOneEnergy() {
            if (Save.ClockEnergy == MAX_ENERGY) {
                Save.LastClockRefilledTimestamp = NowTotalMilliseconds;
            }

            if (RealShopUtils.IsGoldenClockActive(SaveLoadManager.CurrentSave.RealShopData)) {
                Save.ClockEnergy = MAX_ENERGY;
            } else {
                if (_realtimeClockCoroutine == null) {
                    _realtimeClockCoroutine = StartCoroutine(ClockRealtimeCoroutine((float)TimespanForRefillOneEnergy.TotalSeconds));
                }

                Save.ClockEnergy--;
            }

            UIHud.Instance.ClockView.SetAmountWithWasteAnimation(Save.ClockEnergy);
            UIHud.Instance.ClockView.SetInteractable(false);

            SaveLoadManager.SaveGame();
        }

        public int SecondsToRefillMaxEnergy() {
            long now = NowTotalMilliseconds;
            long last = Save.LastClockRefilledTimestamp;

            int missing = MAX_ENERGY - Save.ClockEnergy;

            if (missing == 0) {
                return 0;
            }

            return (int)TimeSpan.FromHours(2).TotalSeconds;

            return (int)TimespanForRefillOneEnergy.TotalSeconds * missing;
        }

        public static void GenerateEnergy() {
            SaveLoadManager.CurrentSave.ClockEnergy = MAX_ENERGY;
        }

        public void RefillToMaxEnergy() {
            if (_realtimeClockCoroutine != null) {
                StopCoroutine(_realtimeClockCoroutine);
                _realtimeClockCoroutine = null;
            }

            SetEnergy(MAX_ENERGY);
            UIHud.Instance.ClockView.SetFullAmount(Save.ClockEnergy);
        }

        public void TryRefillForRealtimePassed() {
            if (Save.ClockEnergy == MAX_ENERGY) {
                return;
            }

            if (_realtimeClockCoroutine != null) {
                StopCoroutine(_realtimeClockCoroutine);
            }

            long now = NowTotalMilliseconds;
            long last = Save.LastClockRefilledTimestamp;
            TimeSpan timeSpan = TimeSpan.FromMilliseconds(now - last);

            int refillAmount = Mathf.FloorToInt((float)(timeSpan / TimespanForRefillOneEnergy));
            if (refillAmount <= 0) {
                _realtimeClockCoroutine =
                    StartCoroutine(ClockRealtimeCoroutine((float)(TimespanForRefillOneEnergy.TotalSeconds - timeSpan.TotalSeconds)));
                return;
            }

            Save.ClockEnergy += refillAmount;
            int newEnergy = Mathf.Min(Save.ClockEnergy, MAX_ENERGY);
            SetEnergy(newEnergy);
            Save.LastClockRefilledTimestamp += (long)TimespanForRefillOneEnergy.TotalMilliseconds * refillAmount;
            SaveLoadManager.SaveGame();
            DialogsManager.Instance.ShowDialogWithData(typeof(EnergyRefillDialog),
                refillAmount > 1 ? RefilledEnergiesText : RefilledEnergyText);
            if (Save.ClockEnergy != MAX_ENERGY) {
                _realtimeClockCoroutine = StartCoroutine(ClockRealtimeCoroutine((float)TimespanForRefillOneEnergy.TotalSeconds));
            }
        }

        public static long NowTotalMilliseconds => (long)(DateTime.UtcNow - DateTime.MinValue).TotalMilliseconds + DebugOffsetMs;

        private const string DEBUG_OFFSET_KEY = "debug_time_offset_ms";
        private static long? _debugOffsetMs;

        /// <summary>Admin panel time travel: shifts the game's real time forward to test waiting without waiting.</summary>
        public static long DebugOffsetMs {
            get {
                _debugOffsetMs ??= long.TryParse(UnityEngine.PlayerPrefs.GetString(DEBUG_OFFSET_KEY, "0"), out long v) ? v : 0;
                return _debugOffsetMs.Value;
            }
            set {
                _debugOffsetMs = value;
                UnityEngine.PlayerPrefs.SetString(DEBUG_OFFSET_KEY, value.ToString());
            }
        }

        public void SetEnergy(int newEnergy) {
            Save.ClockEnergy = newEnergy;
            UIHud.Instance.ClockView.SetAmount(Save.ClockEnergy);
        }

        public void AddEnergy(int amount) {
            Save.ClockEnergy += amount;
            if (Save.ClockEnergy > MAX_ENERGY) {
                Save.ClockEnergy = MAX_ENERGY;
            }

            SaveLoadManager.SaveGame();
            UIHud.Instance.ClockView.SetAmount(Save.ClockEnergy);
        }

        public bool HasEnergy => Save.ClockEnergy > 0;
    }
}