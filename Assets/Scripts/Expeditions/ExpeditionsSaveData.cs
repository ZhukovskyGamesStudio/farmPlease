using System;
using System.Collections.Generic;

namespace Expeditions {
    [Serializable]
    public class ExpeditionsSaveData {
        public bool IntroShown;
        public bool FirstTripDone;
        public int TripsCompleted;
        public ActiveExpedition Active = new();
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
