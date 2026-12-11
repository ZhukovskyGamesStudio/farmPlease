using System;
using System.Collections.Generic;
using UnityEngine;

namespace Expeditions {
    /// <summary>
    /// Expedition regions, trips, backpack layouts and loot tables.
    /// Loaded from Resources/Configs/Expeditions.json so the numbers can be tuned without touching code.
    /// </summary>
    [Serializable]
    public class ExpeditionsConfig {
        public int FirstTripMinutes = 1;
        public int UnlockLevel = 1;
        public HudButtonPlacement HudButton = new();
        public List<RegionConfig> Regions = new();
        public List<MaterialConfig> Materials = new();

        private static ExpeditionsConfig _instance;

        public static ExpeditionsConfig Instance {
            get {
                if (_instance == null) {
                    TextAsset json = Resources.Load<TextAsset>("Configs/Expeditions");
                    _instance = JsonUtility.FromJson<ExpeditionsConfig>(json.text);
                }

                return _instance;
            }
        }

        public RegionConfig Region(string id) => Regions.Find(r => r.Id == id);
        public MaterialConfig Material(string id) => Materials.Find(m => m.Id == id);
    }

    [Serializable]
    public class HudButtonPlacement {
        public float AnchorX = 1, AnchorY = 1;
        public float X = -20, Y = -40;
    }

    [Serializable]
    public class RegionConfig {
        public string Id;
        public string NameRu, NameEn;
        public string DescRu, DescEn;
        public int MinLevel;
        public string Biome;
        public float MapX, MapY;
        public List<TripConfig> Trips = new();
        public List<string> JournalRu = new();
        public List<string> JournalEn = new();

        /// <summary>Crop needed for every trip here besides the backpack locks, e.g. a pumpkin boat for the ocean.</summary>
        public string Supply;

        public int SupplyAmount;
        public BaseConfig Base = new();

        public TripConfig Trip(string id) => Trips.Find(t => t.Id == id);
    }

    [Serializable]
    public class TripConfig {
        public string Id;
        public int Minutes;
        public int Xp;

        /// <summary>
        /// Rows of the backpack, top row first. '#' is an open cell, '.' is no cell,
        /// a letter is a locked cell of the group with that letter.
        /// </summary>
        public List<string> Layout = new();

        public List<LockConfig> Locks = new();
        public List<LootConfig> Loot = new();

        public int Width => Layout.Count == 0 ? 0 : Layout[0].Length;
        public int Height => Layout.Count;

        public char Cell(int x, int y) {
            string row = Layout[y];
            return x < row.Length ? row[x] : '.';
        }

        public int GroupSize(char group) {
            int size = 0;
            foreach (string row in Layout) {
                foreach (char c in row) {
                    if (c == group) {
                        size++;
                    }
                }
            }

            return size;
        }
    }

    [Serializable]
    public class LockConfig {
        public string Group;
        public string Crop;
        public char Letter => Group[0];
    }

    [Serializable]
    public class LootConfig {
        /// <summary>
        /// Coins, a ToolBuff name (WeekBattery), a Crop name, or one of the random kinds:
        /// Seed (random unlocked crop), RareSeed (rarest unlocked crop), Tool (random unlocked tool).
        /// </summary>
        public string Type;

        public int Amount = 1;
        public int W = 1, H = 1;
        public int Weight = 10;
    }

    [Serializable]
    public class MaterialConfig {
        public string Id;
        public string NameRu, NameEn;
        public string Sprite;
    }

    [Serializable]
    public class BaseConfig {
        public string Id;
        public string NameRu, NameEn;
        public string DescRu, DescEn;
        public string Sprite;

        /// <summary>Each trip to the region hands the base Input and brings back Output x OutputAmount of the base level.</summary>
        public List<ItemAmount> Input = new();

        public string Output;
        public List<BaseLevelConfig> Levels = new();
    }

    [Serializable]
    public class BaseLevelConfig {
        public List<ItemAmount> Cost = new();
        public int OutputAmount = 1;
    }
}
