using System;

namespace UnityTTD.Core
{
    /// <summary>Tunable numbers. The game reads them from Assets/Resources/settings.json.</summary>
    [Serializable]
    public class GameSettings
    {
        public int mapSize = 48;
        public int seed = 1;
        public int startMoney = 10000;
        public int housesPerTown = 24;
        public int busCapacity = 30;
        public float busTilesPerSecond = 3f;
        public float busLoadSeconds = 1.5f;
        public float farePerPassengerPerTile = 0.5f;
        public float busRunningCostPerSecond = 2f;
        public float passengersPerHousePerSecond = 0.05f;
        public int maxWaitingPassengers = 120;
    }
}
