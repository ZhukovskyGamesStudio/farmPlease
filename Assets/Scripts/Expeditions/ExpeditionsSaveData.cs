using System;
using System.Collections.Generic;

namespace Expeditions {
    [Serializable]
    public class ExpeditionsSaveData {
        public bool IntroShown;
        public bool FirstTripDone;
        public int TripsCompleted;
        public ActiveExpedition Active = new();

        /// <summary>Materials brought from trips: stone, metal, wood... They feed the region bases.</summary>
        public List<ItemAmount> Materials = new();

        public List<BaseState> Bases = new();

        /// <summary>Regions the bot has visited at least once.</summary>
        public List<string> RegionsVisited = new();

        /// <summary>Trips completed per region, "rocks:3".</summary>
        public List<ItemAmount> RegionTrips = new();
    }

    [Serializable]
    public class ItemAmount {
        public string Id;
        public int Amount;
    }

    [Serializable]
    public class BaseState {
        public string Region;
        public int Level;

        /// <summary>How many products the base has made in total.</summary>
        public int Produced;
    }

    [Serializable]
    public class ActiveExpedition {
        public bool IsActive;
        public string Region;
        public string Trip;
        public long StartMs;
        public long EndMs;

        /// <summary>Open cells as "x,y" so the return screen can draw the same backpack.</summary>
        public List<string> OpenCells = new();

        public int Width, Height;
        public List<PackedLoot> Loot = new();
        public List<string> Journal = new();
    }

    [Serializable]
    public class PackedLoot {
        public string Type;
        public int Amount;
        public int X, Y, W, H;
    }
}
