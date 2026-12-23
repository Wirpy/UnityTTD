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
        public int busCapacity = 31;
        public float busTilesPerSecond = 1f;
        public int busLoadAmount = 5;
        public float busLoadStepSeconds = 0.54f;
        public float passengerPayment = 3185f;
        /// <summary>One cargo ageing period. Station ratings also update this often.</summary>
        public float periodSeconds = 5f;
        /// <summary>Game days are this long, so a year is 365 of them.</summary>
        public float daySeconds = 2f;
        public float busRunningCostPerSecond = 2f;
        public float passengersPerHousePerSecond = 0.036f;
        public int maxWaitingPassengers = 4096;
        public int stopCatchmentTiles = 3;
        public int roadCost = 100;
        public int clearTreesCost = 20;
        public int removeRoadCost = 50;
        public int stopCost = 200;
        public int busCost = 1500;
        public int busSaleValue = 750;
        public int railCost = 75;
        public int railRefund = 52;
        public int stationCost = 150;
        public int platformCost = 135;
        public int removeStationCost = 37;
        public int maxPlatformLength = 12;
        public int stationCatchmentTiles = 4;
        /// <summary>An engine and two carriages.</summary>
        public int trainCost = 11097;
        public int trainCapacity = 80;
        public float trainTilesPerSecond = 1.15f;
        public int trainLoadAmount = 10;
        public float trainLoadStepSeconds = 0.54f;
        public float trainRunningCostPerSecond = 1.12f;
    }
}
