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
        public int truckCapacity = 20;
        public float truckTilesPerSecond = 0.87f;
        public float truckRunningCostPerYear = 421f;
        public int truckStopCost = 150;
        public int roadDepotCost = 375;
        /// <summary>0 off, 1 reduced, 2 normal.</summary>
        public int vehicleBreakdowns = 1;
        /// <summary>Days between visits to a depot for servicing. 0 turns servicing off.</summary>
        public int serviceIntervalDays = 90;
        public float newIndustriesPerDecade = 3.5f;
        public int truckCost = 4429;
    }
}
