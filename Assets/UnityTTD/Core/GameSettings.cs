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
        public int startLoan = 10000;
        public int maxLoan = 30000;
        public int loanStep = 1000;
        public float loanInterestPercentPerYear = 2f;
        public int startYear = 1950;
        public float secondsPerDay = 2f;
        public int housesPerTown = 24;
        public int busCapacity = 30;
        public float busTilesPerSecond = 3f;
        public float busLoadSeconds = 1.5f;
        public float farePerPassengerPerTile = 0.5f;
        public float busRunningCostPerSecond = 2f;
        public float passengersPerHousePerSecond = 0.05f;
        public int maxWaitingPassengers = 120;
        public int stopCatchmentTiles = 3;
        public int roadCost = 100;
        public int clearTreesCost = 20;
        public int removeRoadCost = 50;
        public int stopCost = 200;
        public int busCost = 1500;
        public int busSaleValue = 750;
    }
}
