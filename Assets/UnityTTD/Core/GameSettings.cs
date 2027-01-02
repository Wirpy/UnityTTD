using System;

namespace UnityTTD.Core
{
    /// <summary>Tunable numbers. The game reads them from Assets/Resources/settings.json.</summary>
    [Serializable]
    public class GameSettings
    {
        /// <summary>Tiles from west to east.</summary>
        public int mapSize = 48;
        /// <summary>Tiles from south to north, or 0 for a square map.</summary>
        public int mapHeight = 0;
        /// <summary>How high hills can get, in levels. 0 is a flat map, which the tests use.</summary>
        public int hillHeight = 0;
        /// <summary>
        /// Sea along the edges of a new map: 0 none, 1 one coast, 2 two coasts, 3 all round,
        /// 4 edges picked by the map number, 5 the edges in waterEdges.
        /// </summary>
        public int seaCoasts = 0;
        /// <summary>The water edges when seaCoasts is 5, added up: 1 south, 2 west, 4 east, 8 north.</summary>
        public int waterEdges = 0;
        /// <summary>
        /// The share of a new map that is sea and lakes, in percent from 1 to 90. 0 leaves it to
        /// seaCoasts: a strip of sea along those edges and one lake.
        /// </summary>
        public int seaPercent = 0;
        /// <summary>How rough new hills are: 0 very smooth, 1 smooth, 2 rough, 3 very rough.</summary>
        public int smoothness = 1;
        /// <summary>From 0, hills all over, to 5, a new map with both plains and mountains.</summary>
        public int variety = 0;
        /// <summary>Rivers on a new map: 0 none, 1 few, 2 many, 3 a medium number.</summary>
        public int rivers = 0;
        /// <summary>
        /// Mountain ranges on a new map: 0 none, 1 few, 2 some, 3 many. With any, the land is
        /// shaped before the towns are placed, and the ranges grow higher with the map.
        /// </summary>
        public int mountainRanges = 0;
        /// <summary>Large lakes on a new map: 0 none, 1 few, 2 some, 3 many.</summary>
        public int largeLakes = 0;
        /// <summary>Forests on a new map: 0 for trees scattered all over, 1 few, 2 some, 3 many.</summary>
        public int forests = 0;
        /// <summary>
        /// Fjords, bays and islands along the sea of a new map: 0 none, 1 few, 2 some, 3 many.
        /// They add water on top of seaPercent.
        /// </summary>
        public int fjords = 0;
        /// <summary>
        /// Great rivers on a new map that wind through broad flat valleys: 0 none, 1 few, 2 some,
        /// 3 many. The valleys are flat only on a map with mountain ranges.
        /// </summary>
        public int valleys = 0;
        /// <summary>
        /// Bogs on a new map: 0 none, 1 few, 2 some, 3 many. Only for the temperate and
        /// arctic climates.
        /// </summary>
        public int moors = 0;
        /// <summary>Heath on a new map, in the same amounts as the bogs.</summary>
        public int heaths = 0;
        /// <summary>Whether the map is a natural landscape and not one in OpenTTD's manner.</summary>
        public bool NaturalLand => mountainRanges > 0 || largeLakes > 0 || forests > 0 || fjords > 0 || valleys > 0 || moors > 0 || heaths > 0;
        /// <summary>Quarter turns clockwise that a heightmap's picture is given, 0 to 3.</summary>
        public int heightmapTurn;
        /// <summary>
        /// How industries change, as OpenTTD's economy types: 0 smooth (small changes, often),
        /// 1 original (output doubles or halves, rarely), 2 frozen (no changes and no closures).
        /// </summary>
        public int economyType;
        /// <summary>
        /// A new map with nothing built by the company: no road between the first two towns, no road
        /// depot, stops or bus, as in OpenTTD. The game sets it; the demo behind the title screen does not.
        /// </summary>
        public bool emptyStart;
        /// <summary>What the cargo in a freight wagon weighs against its usual weight, 1 to 255.</summary>
        public int freightWeight = 1;
        /// <summary>The most vehicles of a kind a company may have. 0 allows none.</summary>
        public int maxTrains = 500;
        /// <summary>Buses, trucks and trams together.</summary>
        public int maxRoadVehicles = 500;
        public int maxShips = 300;
        public int maxAircraft = 200;
        /// <summary>What towns send, in percent of the usual, 15 to 300.</summary>
        public int townCargoScale = 100;
        /// <summary>What industries make, in percent of the usual, 15 to 300.</summary>
        public int industryCargoScale = 100;
        /// <summary>How fast cargo on the way loses value, in percent, 0 to 250. 0 never does.</summary>
        public int cargoAgeing = 100;
        /// <summary>
        /// As OpenTTD's wallclock timekeeping: the economy keeps its own pace, times are told in
        /// minutes and seconds, and minutesPerYear decides how fast the date moves.
        /// </summary>
        public bool timeInMinutes;
        /// <summary>Minutes of play a calendar year takes when timeInMinutes is set. 0 stops the date.</summary>
        public int minutesPerYear = 12;
        /// <summary>Sandbox: Remove also takes down industries, and councils do not object to anything.</summary>
        public bool magicBulldozer;
        /// <summary>Sandbox: every station rating is held at its highest.</summary>
        public bool perfectRatings;
        /// <summary>Sandbox: the output of an industry that makes its own goods can be set.</summary>
        public bool setProduction;
        /// <summary>Prices and payments creep up from 1920 to 2090.</summary>
        /// <summary>Whether people, mail and other cargo travel to chosen destinations.</summary>
        public bool passengerDestinations;
        public bool mailDestinations;
        public bool cargoDestinations;
        /// <summary>People pick from all takers alike, not by how many come back.</summary>
        public bool passengerAsymmetric;
        /// <summary>As much mail, or cargo, comes back as is sent.</summary>
        public bool mailSymmetric;
        public bool cargoSymmetric;
        /// <summary>Valuables' own sharing: 0 as other cargo, 1 manual, 2 asymmetric, 3 symmetric.</summary>
        public int valuablesSharing;
        /// <summary>How much being far away counts against a destination, in percent.</summary>
        public int distanceEffect = 100;
        /// <summary>With symmetric sharing, how much a destination's own output counts, in percent.</summary>
        public int returnSize = 100;
        /// <summary>From 1 to 64: the higher, the fewer units choose a destination together.</summary>
        public int destinationAccuracy = 16;
        /// <summary>The language town names are made in; see TownNames.Languages.</summary>
        public string townNames = "english";
        public bool inflation;
        /// <summary>Now and then a year of recession halves what industries send out.</summary>
        public bool recessions;
        public bool disasters;
        /// <summary>True in the scenario editor and in saved scenarios.</summary>
        public bool editing;
        /// <summary>Sandbox: players' companies never run out of money.</summary>
        public bool unlimitedMoney;
        /// <summary>Sandbox: every vehicle, bridge and airport can be had whatever the year.</summary>
        public bool allVehicles;
        /// <summary>Set once a sandbox option has been used. Such a game keeps no high score.</summary>
        public bool sandbox;
        /// <summary>Computer companies, up to 14.</summary>
        public int rivals;
        /// <summary>Real minutes from one computer company starting to the next. 0 starts them all at once.</summary>
        public int rivalStartInterval;
        /// <summary>"temperate", "arctic", "tropic" or "toyland".</summary>
        public string climate = "temperate";
        /// <summary>Arctic land this high is under snow. 0 picks half the height of the hills.</summary>
        public int snowLine;
        public Goal[] goals = new Goal[0];
        /// <summary>The texts of the scenario's scripts, which watch the game and set goals.</summary>
        public string[] gameScripts = new string[0];
        /// <summary>The texts of scripts that play the computer companies, in turn.</summary>
        public string[] aiScripts = new string[0];
        /// <summary>What it costs to move one corner of the ground by one level.</summary>
        public int terraformCost = 187;
        /// <summary>What a bridge's price factor applies to, for each tile.</summary>
        public int bridgeBasePrice = 206;
        public int tunnelCostPerTile = 337;
        public int maxBridgeLength = 64;
        public int maxTunnelLength = 64;
        public int seed = 1;
        public int startMoney = 100000;
        public int startLoan = 100000;
        public int maxLoan = 300000;
        public int loanStep = 10000;
        public float loanInterestPercentPerYear = 2f;
        /// <summary>What building and buying costs: 0 low, 1 medium, 2 high, as in OpenTTD.</summary>
        public int buildingCosts;
        /// <summary>What running vehicles and upkeep cost: 0 low, 1 medium, 2 high.</summary>
        public int runningCosts;
        public int companyFeePerMonth = 25;
        /// <summary>Whether owning track, road, stations and canals costs money each month. OpenTTD's default is off.</summary>
        public bool infrastructureMaintenance;
        /// <summary>How much of what a journey is worth so far a vehicle that hands it on is credited with.</summary>
        public int feederSharePercent = 75;
        public int startYear = 1950;
        /// <summary>Game days are this long.</summary>
        public float daySeconds = 2f;
        public int housesPerTown = 24;
        /// <summary>
        /// How many towns a new map gets: 0 very few, 1 few, 2 normal, 3 many. A bigger map gets more.
        /// -1 is only the two the game starts with. settings.json sets the game's own choice.
        /// </summary>
        public int townNumber = -1;
        /// <summary>Exactly this many towns on a new map, at least 2, as far as there is room. 0 goes by townNumber.</summary>
        public int townCount = 0;
        /// <summary>Exactly this many industries on a new map, as far as there is room. 0 goes by the content's counts.</summary>
        public int industryCount = 0;
        /// <summary>One town in this many is a city, which starts larger and grows twice as fast. 0 none.</summary>
        public int largerTowns;
        /// <summary>How many times a town's houses a city starts with.</summary>
        public int initialCitySize = 2;
        /// <summary>Town streets: 0 original, 1 better roads, 2 2x2 grid, 3 3x3 grid, 4 one of these at random.</summary>
        public int townRoadLayout = 0;
        /// <summary>0 towns never grow, 1 slow, 2 normal, 3 fast, 4 very fast.</summary>
        public int townGrowthRate = 2;
        /// <summary>How strict councils are: 0 lenient, 1 neutral, 2 hostile, 3 they allow everything.</summary>
        public int townCouncilTolerance = 0;
        public int clearHouseCost = 375;
        /// <summary>The rating a council needs before a house may go, and what pulling it down costs in rating.</summary>
        public int houseRemovalRating = 80;
        /// <summary>OpenTTD's speed number for a bus that moves one tile a second.</summary>
        public float speedPerTilePerSecond = 112f;
        public int busLoadAmount = 5;
        public float busLoadStepSeconds = 0.54f;
        public float passengerPayment = 3185f;
        /// <summary>One cargo ageing period. Station ratings also update this often.</summary>
        public float periodSeconds = 5f;
        public float passengersPerHousePerSecond = 0.036f;
        public int maxWaitingPassengers = 4096;
        /// <summary>How much a subsidy pays: 0 is 1.5 times, 1 twice, 2 three times, 3 four times.</summary>
        public int subsidyMultiplier = 2;
        /// <summary>How long a won subsidy lasts. 0 turns subsidies off.</summary>
        public int subsidyYears = 1;
        public bool foundingTowns = false;
        /// <summary>Whether a company can pay to prospect for mines, farms and wells. Off, as in OpenTTD.</summary>
        public bool prospecting;
        /// <summary>Whether a company can buy a town's exclusive transport rights.</summary>
        public bool exclusiveRights = true;
        /// <summary>Whether a company can pay for road works in a town.</summary>
        public bool fundRoads = true;
        /// <summary>A small town; a large one costs two thirds more. OpenTTD's price.</summary>
        public int foundTownCost = 11250000;
        /// <summary>Replace vehicles that are getting old when they visit a depot.</summary>
        public bool autorenew = true;
        public int autorenewMonthsBefore = 6;
        /// <summary>Money that replacing a vehicle must leave in the bank.</summary>
        public int autorenewMoney = 10000;
        public int trainLifeYears = 20;
        public int roadVehicleLifeYears = 12;
        public int shipLifeYears = 30;
        public int aircraftLifeYears = 20;
        public int stopCatchmentTiles = 3;
        public int roadCost = 142;
        public int clearGrassCost = 15;
        public int clearRoughCost = 30;
        public int clearRocksCost = 150;
        /// <summary>A new map has patches of rough and rocky ground.</summary>
        public bool roughAndRocks;
        /// <summary>Farms plant fields round them.</summary>
        public bool farmFields;
        /// <summary>A new map has lighthouses by the sea and transmitters on the heights.</summary>
        public bool landmarks;
        /// <summary>Trees start young, grow, spread and die.</summary>
        public bool treeGrowth;
        public int clearTreesCost = 15;
        public int plantTreesCost = 15;
        public int buyLandCost = 300;
        public int sellLandRefund = 60;
        public int foundationCost = 187;
        public int removeRoadCost = 60;
        public int stopCost = 150;
        public int removeStopCost = 37;
        /// <summary>Tiles from one signal to the next when a line of them is dragged.</summary>
        public int dragSignalSpacing = 4;
        public int aqueductTileCost = 7500;
        public int removeAqueductTileCost = 1500;
        /// <summary>Seconds for the sea to take each further ring of lowered land.</summary>
        public float floodSeconds = 3f;
        public int truckStopCost = 150;
        public int roadDepotCost = 375;
        /// <summary>0 off, 1 reduced, 2 normal.</summary>
        public int vehicleBreakdowns = 1;
        /// <summary>
        /// As OpenTTD's airport noise setting: towns limit the noise of their airports by their
        /// size, and no longer just count them.
        /// </summary>
        public bool airportNoise;
        /// <summary>How often aircraft crash landing: 0 never, 1 reduced, 2 normal. Jets on short runways always risk it.</summary>
        public int planeCrashes = 1;
        /// <summary>Planes fly at their speed divided by this, 1 to 4.</summary>
        public int planeSpeedDivisor = 1;
        /// <summary>No wires: electric engines run on plain rail, and electric rail cannot be built.</summary>
        public bool noElectricRail;
        /// <summary>Whether each game shifts the dates of new models, draws how reliable they are and offers them to one company first.</summary>
        public bool modelVariation = true;
        /// <summary>Old models stay on sale for ever.</summary>
        public bool neverExpireVehicles;
        /// <summary>Days between visits to a depot for servicing. 0 turns servicing off.</summary>
        /// <summary>Days between services of trains and road vehicles; 0 turns servicing off for all.</summary>
        public int serviceIntervalDays = 150;
        public int shipServiceDays = 360;
        public int aircraftServiceDays = 100;
        /// <summary>
        /// The three intervals above are how much of its best reliability a vehicle may lose, in
        /// percent, before it goes to be serviced, and not days.
        /// </summary>
        public bool serviceIntervalsArePercent;
        public float newIndustriesPerDecade = 3.5f;
        /// <summary>What it costs to change the cargo a truck carries.</summary>
        public int truckRefitCost = 82;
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
        public int waypointCost = 450;
        /// <summary>Signals put up before this year are semaphores, as in OpenTTD.</summary>
        public int semaphoreBuildBefore = 1950;
        /// <summary>Road vehicles keep to the left, and signals stand on that side of the track.</summary>
        public bool leftHandTraffic = false;

        /// <summary>A train that cannot get on turns round after a while. OpenTTD ships with this off.</summary>
        public bool reverseAtSignals = true;
        /// <summary>Days a train waits before turning round: at a one-way block signal, at a two-way
        /// one, and for a path to come free.</summary>
        public int waitOneWaySignalDays = 15, waitTwoWaySignalDays = 41, waitForPathDays = 30;
        /// <summary>Whether drive-through stops may go on another company's road.</summary>
        public bool roadStopOnCompetitorRoad = true;
        /// <summary>Whether road and track of different companies may cross.</summary>
        public bool crossingWithCompetitor = true;
        public int oneWayCost = 150;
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
        /// <summary>Trains on bridges and in tunnels with signals keep this many tiles apart.</summary>
        public int spanSignalSpacing = 4;
        /// <summary>How far a train will go out of its way, in tiles, to be serviced.</summary>
        public int serviceSearchTiles = 40;
        /// <summary>Stations this close to an accident lose rating.</summary>
        public int accidentReachTiles = 22;
        public int tramCost = 100;
        public int removeTramCost = 60;
        public int tramDepotCost = 375;
        public int tramVehicleCost = 7500;
        public int tramRunningCostPerYear = 600;
        public int tramCapacity = 45;
        public float tramTilesPerSecond = 1.2f;
        public int canalCost = 3750;
        public int removeCanalCost = 3750;
        /// <summary>What filling in a tile of sea costs, besides moving its corners.</summary>
        public int clearWaterCost = 7500;
        public int lockCost = 5625;
        public int removeLockCost = 1500;
        public int dockCost = 262;
        public int removeDockCost = 41;
        public int shipDepotCost = 525;
        public int removeShipDepotCost = 67;
        public int buoyCost = 262;
        public int removeBuoyCost = 37;
        public int dockCatchmentTiles = 5;
        /// <summary>For each tile an airport covers.</summary>
        public int airportTileCost = 450;
        public int removeAirportTileCost = 22;
        /// <summary>As in OpenTTD with noise control off, a town takes no more than this many airports.</summary>
        public int airportsPerTown = 2;
        public CraftType[] ships = CraftType.Ships();
        public CraftType[] planes = CraftType.Planes();
        public EngineType[] engines = EngineType.Defaults();
        public RoadVehicleType[] roadVehicles = RoadVehicleType.Defaults();
    }
}
