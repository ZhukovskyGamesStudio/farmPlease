using Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using Dialogs;
using Expeditions;
using UnityEngine;

namespace Story {
    [Serializable]
    public class StoryConfig {
        public List<SpeakerConfig> Speakers = new();
        public List<BeatConfig> Beats = new();

        private static StoryConfig _instance;

        public static StoryConfig Instance =>
            _instance ??= JsonUtility.FromJson<StoryConfig>(Resources.Load<TextAsset>("Configs/Story").text);

        public SpeakerConfig Speaker(string id) => Speakers.Find(s => s.Id == id) ?? new SpeakerConfig { Id = id, NameRu = id, NameEn = id };
        public BeatConfig Beat(string id) => Beats.Find(b => b.Id == id);
    }

    [Serializable]
    public class SpeakerConfig {
        public string Id, NameRu, NameEn, Sprite;
    }

    [Serializable]
    public class BeatConfig {
        public string Id;

        /// <summary>trips>=N, level>=N (shown level), notes>=N, bases>=N, flowers>=N, visited:region, base:region.</summary>
        public string When;

        public string Speaker;
        public List<string> Ru = new();
        public List<string> En = new();
    }

    [Serializable]
    public class StorySaveData {
        public List<string> Seen = new();
        public int Notes;
    }

    /// <summary>
    /// The Vegetablian story: short scenes that play once their condition is met, in config order.
    /// Checked on a timer at home, so a scene never interrupts a dialog, a visit or the tutorial.
    /// </summary>
    public static class StoryManager {
        public static event Action OnChanged;

        private static StorySaveData Save {
            get {
                GameSaveProfile save = SaveLoadManager.CurrentSave;
                save.Story ??= new StorySaveData();
                return save.Story;
            }
        }

        public static int Notes => Save.Notes;
        public static IReadOnlyList<string> Seen => Save.Seen;

        public static void AddNotes(int count) {
            if (count <= 0) {
                return;
            }

            Save.Notes += count;
            ExpeditionsUtils.Log("story_note", Save.Notes.ToString());
            OnChanged?.Invoke();
        }

        /// <summary>An event happened that may unlock a scene; it shows at the next quiet moment.</summary>
        public static void Trigger(string _) => _dirty = true;

        private static bool _dirty = true;

        public static BeatConfig NextReady() {
            foreach (BeatConfig beat in StoryConfig.Instance.Beats) {
                if (Save.Seen.Contains(beat.Id)) {
                    continue;
                }

                if (IsMet(beat.When)) {
                    return beat;
                }
            }

            return null;
        }

        public static bool IsMet(string when) {
            if (string.IsNullOrEmpty(when)) {
                return true;
            }

            GameSaveProfile save = SaveLoadManager.CurrentSave;
            ExpeditionsSaveData exp = ExpeditionsUtils.Save;
            if (when.StartsWith("visited:")) {
                return exp.RegionsVisited.Contains(when.Substring(8));
            }

            if (when.StartsWith("base:")) {
                return ExpeditionBases.Level(when.Substring(5)) > 0;
            }

            string[] parts = when.Split(new[] { ">=" }, StringSplitOptions.None);
            if (parts.Length != 2 || !int.TryParse(parts[1], out int n)) {
                return false;
            }

            return parts[0] switch {
                "trips" => exp.TripsCompleted >= n,
                "level" => ExpeditionsUtils.ShownLevel(save.CurrentLevel) >= n,
                "notes" => Save.Notes >= n,
                "bases" => exp.Bases.Count(b => b.Level > 0) >= n,
                "flowers" => Neighbours.FlowerShop.TotalFlowers >= n,
                _ => false
            };
        }

        public static bool CanShowNow =>
            SaveLoadManager.CurrentSave != null &&
            KnowledgeUtils.HasKnowledge(Knowledge.Training) &&
            !Onboarding.OnboardingFlow.IsRunning &&
            !SmartTilemap.IsShowingOtherFarm && !Admin.AdminPanel.IsOpen &&
            DialogsManager.Instance != null && !DialogsManager.Instance.IsDialogShown &&
            PlayerController.CanInteract;

        /// <summary>Shows the next unlocked scene if the game is quiet. Returns true if one was shown.</summary>
        public static bool ShowPending() {
            if (!CanShowNow) {
                _dirty = true;
                return false;
            }

            BeatConfig beat = NextReady();
            _dirty = false;
            if (beat == null) {
                return false;
            }

            Play(beat, true);
            return true;
        }

        public static void Play(BeatConfig beat, bool markSeen) {
            if (markSeen && !Save.Seen.Contains(beat.Id)) {
                Save.Seen.Add(beat.Id);
                ExpeditionsUtils.Log("story_beat", beat.Id);
                SaveLoadManager.SaveGame();
                OnChanged?.Invoke();
            }

            DialogsManager.Instance.ShowDialogWithData(typeof(StoryDialog), beat);
        }

        public static void Poll() {
            if (_dirty || Time.frameCount % 120 == 0) {
                ShowPending();
            }
        }

        public static void ResetAll() {
            Save.Seen.Clear();
            Save.Notes = 0;
            OnChanged?.Invoke();
            SaveLoadManager.SaveGame();
        }
    }
}
