using System;

namespace UnityTTD.Core
{
    /// <summary>Tunable numbers. The game reads them from Assets/Resources/settings.json.</summary>
    [Serializable]
    public class GameSettings
    {
        public int mapSize = 48;
        /// <summary>How high hills can get, in levels. 0 is a flat map, which the tests use.</summary>
        public int hillHeight = 0;
        /// <summary>Sea along the edges of a new map: 0 none, 1 one coast, 2 two coasts, 3 all round.</summary>
        public int seaCoasts = 0;
        /// <summary>Rivers on a new map: 0 none, 1 few, 2 many.</summary>
        public int rivers = 0;
        /// <summary>Prices and payments creep up from 1920 to 2090.</summary>
        public bool inflation;
        /// <summary>Now and then a year of recession halves what industries send out.</summary>
        public bool recessions;
        public bool disasters;
        /// <summary>True in the scenario editor and in saved scenarios.</summary>
        public bool editing;
        /// <summary>Computer companies, up to 7.</summary>
        public int rivals;
        /// <summary>"temperate", "arctic", "tropic" or "toyland".</summary>
        public string climate = "temperate";
        /// <summary>Arctic land this high is under snow. 0 picks half the height of the hills.</summary>
        public int snowLine;
        public Goal[] goals = new Goal[0];
        /// <summary>What it costs to move one corner of the ground by one level.</summary>
        public int terraformCost = 187;
        public int bridgeCostPerTile = 300;
        public int tunnelCostPerTile = 450;
        public int maxBridgeLength = 64;
        public int maxTunnelLength = 64;
        public int seed = 1;
        public int startMoney = 100000;
        public int startLoan = 100000;
        public int maxLoan = 300000;
        public int loanStep = 10000;
        public float loanInterestPercentPerYear = 2f;
        public int companyFeePerMonth = 25;
        public int startYear = 1950;
        /// <summary>Game days are this long.</summary>
        public float daySeconds = 2f;
        public int housesPerTown = 24;
        /// <summary>0 towns never grow, 1 slow, 2 normal, 3 fast, 4 very fast.</summary>
        public int townGrowthRate = 2;
        /// <summary>How strict councils are: 0 lenient, 1 neutral, 2 hostile, 3 they allow everything.</summary>
        public int townCouncilTolerance = 0;
        public int clearHouseCost = 375;
        /// <summary>The rating a council needs before a house may go, and what pulling it down costs in rating.</summary>
        public int houseRemovalRating = 80;
        public int busCapacity = 31;
        public float busTilesPerSecond = 1f;
        /// <summary>OpenTTD's speed number for a bus that moves one tile a second.</summary>
        public float speedPerTilePerSecond = 112f;
        public int busLoadAmount = 5;
        public float busLoadStepSeconds = 0.54f;
        public float passengerPayment = 3185f;
        /// <summary>One cargo ageing period. Station ratings also update this often.</summary>
        public float periodSeconds = 5f;
        public int busRunningCostPerYear = 426;
        public float passengersPerHousePerSecond = 0.036f;
        public int maxWaitingPassengers = 4096;
        public int stopCatchmentTiles = 3;
        public int roadCost = 142;
        public int clearGrassCost = 15;
        public int clearTreesCost = 15;
        public int removeRoadCost = 60;
        public int stopCost = 150;
        public int busCost = 4921;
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
        public int railCost = 75;
        public int railRefund = 52;
        public int stationCost = 150;
        public int platformCost = 135;
        public int removeStationCost = 37;
        public int maxPlatformLength = 12;
        public int stationCatchmentTiles = 4;
        public int stationSpread = 12;
        public int depotCost = 450;
        public int removeDepotCost = 60;
        public int signalCost = 49;
        public int removeSignalCost = 7;
        public int carriagePrice = 1447;
        public int carriageCapacity = 40;
        public int maxCarriages = 13;
        /// <summary>Top speeds through bends, in tiles a second.</summary>
        public float tightBendSpeed = 1.2f;
        public float shortBendSpeed = 2f;
        public float smallCurveSpeed = 1.4f;
        public float mediumCurveSpeed = 2f;
        public float wideCurveSpeed = 2.7f;
        public int trainLoadAmount = 5;
        public float trainLoadStepSeconds = 0.54f;
        /// <summary>Road traffic stops when a train is this close to a level crossing.</summary>
        public int crossingClosesTilesAhead = 4;
        public EngineType[] engines = EngineType.Defaults();
    }
}
