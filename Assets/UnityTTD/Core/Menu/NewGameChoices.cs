using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// What the player picks on the new game screen. It starts from the values in settings.json
    /// and content.json, and only what is offered here replaces them.
    /// </summary>
    public class NewGameChoices
    {
        /// <summary>The lengths a side can have, the same as in OpenTTD.</summary>
        public static readonly int[] MapSizes = { 64, 128, 256, 512, 1024, 2048, 4096 };
        public static readonly string[] MapSizeNames = { "64", "128", "256", "512", "1024", "2048", "4096" };
        public static readonly string[] TownNumberNames = { "Very few", "Few", "Normal", "Many", "Custom" };
        public static readonly int[] HillHeights = { 0, 2, 4, 8, 24 };
        public static readonly string[] TerrainNames = { "Flat", "Low", "Hilly", "Mountainous", "Alpine", "Custom" };
        public static readonly string[] SeaNames = { "None", "One coast", "Two coasts", "Island", "Random", "Choose" };
        /// <summary>By bit of the chosen water edges.</summary>
        public static readonly string[] EdgeNames = { "South", "West", "East", "North" };
        public static readonly string[] SeaLevelNames = { "Auto", "Very low", "Low", "Medium", "High", "Custom" };
        /// <summary>The percentages of water OpenTTD's levels stand for. Auto is 0; Custom is typed in.</summary>
        public static readonly int[] SeaLevelPercents = { 0, 7, 17, 27, 42 };
        public static readonly string[] SmoothnessNames = { "Very smooth", "Smooth", "Rough", "Very rough" };
        public static readonly string[] VarietyNames = { "None", "Very low", "Low", "Medium", "High", "Very high" };
        public static readonly string[] RiverNames = { "None", "Few", "Medium", "Many" };
        /// <summary>What GameSettings.rivers is for each name.</summary>
        public static readonly int[] RiverAmounts = { 0, 1, 3, 2 };
        /// <summary>Classic is land as OpenTTD makes it. Natural adds the features below.</summary>
        public static readonly string[] LandscapeNames = { "Classic (OpenTTD)", "Natural" };
        public const int NaturalLandscape = 1;
        /// <summary>For mountain ranges, large lakes, forests, fjords, valleys and moors.</summary>
        public static readonly string[] FeatureNames = { "None", "Few", "Some", "Many" };
        public static readonly string[] ForestNames = { "Scattered trees", "Few", "Some", "Many" };
        public static readonly string[] HeightmapTurnNames = { "Not turned", "Quarter right", "Half turn", "Quarter left" };
        public static readonly string[] EconomyNames = { "Original", "Smooth", "Frozen" };
        /// <summary>What GameSettings.economyType is for each name.</summary>
        public static readonly int[] EconomyTypes = { CargoNetwork.OriginalEconomy, CargoNetwork.SmoothEconomy, CargoNetwork.FrozenEconomy };
        public static readonly string[] TimeNames = { "Days and years", "Minutes" };
        public static readonly string[] YearLengthNames = { "Date stands still", "12 min", "24 min", "60 min", "120 min" };
        public static readonly int[] YearLengths = { 0, 12, 24, 60, 120 };
        public static readonly string[] RivalNames = { "None", "1", "2", "3", "5", "7", "10", "14" };
        public static readonly int[] RivalCounts = { 0, 1, 2, 3, 5, 7, 10, 14 };
        public static readonly string[] RivalIntervalNames = { "All at once", "5 min", "10 min", "20 min", "40 min", "60 min" };
        public static readonly int[] RivalIntervals = { 0, 5, 10, 20, 40, 60 };
        /// <summary>The most the bank can be set to lend. The first loan is no larger.</summary>
        public static readonly int[] MaxLoans = { 100000, 200000, 300000, 500000, 1000000 };
        public static readonly int[] InterestRates = { 2, 3, 4 };
        public static readonly string[] InterestNames = { "2%", "3%", "4%" };
        public static readonly string[] CostNames = { "Low", "Medium", "High" };
        public static readonly string[] Climates = { "temperate", "arctic", "tropic", "toyland" };
        public static readonly string[] ClimateNames = { "Temperate", "Arctic", "Tropical", "Toyland" };
        // Custom builds up as many new ones over the years as Normal.
        public static readonly float[] IndustryAmounts = { 0f, 0.5f, 1f, 2f, 1f };
        public static readonly string[] IndustryNames = { "None", "Few", "Normal", "Many", "Custom" };
        public const int CustomTowns = 4, CustomTerrain = 5, ChosenEdges = 5, CustomSeaLevel = 5, CustomIndustries = 4;
        public const int MostTowns = 5000, MostIndustries = 5000;
        public const int FirstStartYear = 1920;
        public const int LastStartYear = 2090;
        /// <summary>Every year a new game can start in.</summary>
        public static readonly int[] StartYears = Years();
        public static readonly string[] TownRoadNames = { "Original", "Better roads", "2x2 grid", "3x3 grid", "Random" };
        public static readonly string[] BreakdownNames = { "Off", "Reduced", "Normal" };

        /// <summary>Index into MapSizes: the side from west to east.</summary>
        public int MapSize;
        /// <summary>Index into MapSizes: the side from south to north.</summary>
        public int MapHeight;
        public bool PassengerDestinations;
        public bool MailDestinations;
        public bool CargoDestinations;
        /// <summary>Index into Climates.</summary>
        public int Climate;
        public int Terrain;
        public int Sea;
        public int Rivers;
        /// <summary>Index into LandscapeNames.</summary>
        public int Landscape;
        /// <summary>
        /// Indexes into FeatureNames, and ForestNames for the forests. They count only for a natural
        /// landscape, so the player can switch to classic and back without losing them.
        /// </summary>
        public int Ranges = 2, Lakes = 2, Forests = 2, Fjords = 2, Valleys = 2, Moors = 2;
        /// <summary>Quarter turns clockwise for a heightmap.</summary>
        public int HeightmapTurn;
        /// <summary>Index into EconomyNames.</summary>
        public int Economy = 1;
        public bool TimeInMinutes;
        /// <summary>Index into YearLengths.</summary>
        public int YearLength = 1;
        public int Industries = 2;
        /// <summary>Index into TownNumberNames.</summary>
        public int Towns;
        /// <summary>The number of towns when Towns is custom.</summary>
        public int TownCount = 20;
        /// <summary>The number of industries when Industries is custom.</summary>
        public int IndustryCount = 40;
        /// <summary>The height of the mountains when Terrain is custom.</summary>
        public int MountainHeight = 40;
        /// <summary>The chosen water edges, one bit each as in GameSettings, when Sea is Choose.</summary>
        public int WaterEdges = 1;
        /// <summary>Index into SeaLevelNames.</summary>
        public int SeaLevel;
        /// <summary>The percentage of water when SeaLevel is custom.</summary>
        public int SeaPercent = 30;
        /// <summary>Index into SmoothnessNames.</summary>
        public int Smoothness = 1;
        /// <summary>Index into VarietyNames.</summary>
        public int Variety;
        public int StartYear;
        /// <summary>Index into TownRoadNames.</summary>
        public int TownRoads = 1;
        public int Breakdowns;
        public int Seed;
        /// <summary>Index into RivalCounts.</summary>
        public int Rivals;
        /// <summary>Index into TownNames.Languages.</summary>
        public int TownNameLanguage;
        /// <summary>Index into RivalIntervals.</summary>
        public int RivalInterval;
        /// <summary>Index into MaxLoans.</summary>
        public int MaxLoan = 2;
        /// <summary>Index into InterestRates.</summary>
        public int Interest;
        /// <summary>Index into CostNames.</summary>
        public int BuildingCosts;
        public int RunningCosts;
        public bool Inflation;
        public bool Recessions;
        public bool Disasters;
        public bool LeftHandTraffic;

        /// <summary>The choices closest to what the settings file says.</summary>
        public static NewGameChoices From(GameSettings settings) => new NewGameChoices
        {
            MapSize = Closest(MapSizes, settings.mapSize),
            // The screen does not offer -1, so it shows Normal.
            Towns = settings.townCount > 0 ? CustomTowns : settings.townNumber < 0 ? 2 : Math.Min(CustomTowns - 1, settings.townNumber),
            TownCount = settings.townCount > 0 ? Math.Max(2, Math.Min(MostTowns, settings.townCount)) : 20,
            Industries = settings.industryCount > 0 ? CustomIndustries : 2,
            IndustryCount = settings.industryCount > 0 ? Math.Min(MostIndustries, settings.industryCount) : 40,
            MountainHeight = Array.IndexOf(HillHeights, settings.hillHeight) < 0 && settings.hillHeight > 0
                ? Math.Min(GameMap.MaxHeight, settings.hillHeight) : 40,
            WaterEdges = settings.seaCoasts == ChosenEdges ? settings.waterEdges & 15 : 1,
            SeaLevel = settings.seaPercent <= 0 ? 0
                : Array.IndexOf(SeaLevelPercents, settings.seaPercent) > 0 ? Array.IndexOf(SeaLevelPercents, settings.seaPercent) : CustomSeaLevel,
            SeaPercent = settings.seaPercent > 0 ? Math.Min(90, settings.seaPercent) : 30,
            Smoothness = Math.Max(0, Math.Min(SmoothnessNames.Length - 1, settings.smoothness)),
            Variety = Math.Max(0, Math.Min(VarietyNames.Length - 1, settings.variety)),
            MapHeight = Closest(MapSizes, settings.mapHeight > 0 ? settings.mapHeight : settings.mapSize),
            Terrain = settings.hillHeight > 0 && Array.IndexOf(HillHeights, settings.hillHeight) < 0
                ? CustomTerrain : Closest(HillHeights, settings.hillHeight),
            Sea = Math.Max(0, Math.Min(SeaNames.Length - 1, settings.seaCoasts)),
            Rivers = Math.Max(0, Array.IndexOf(RiverAmounts, settings.rivers)),
            Landscape = IsNatural(settings) ? NaturalLandscape : 0,
            Ranges = Feature(settings, settings.mountainRanges),
            Lakes = Feature(settings, settings.largeLakes),
            Forests = Feature(settings, settings.forests),
            Fjords = Feature(settings, settings.fjords),
            Valleys = Feature(settings, settings.valleys),
            Moors = Feature(settings, settings.moors),
            HeightmapTurn = settings.heightmapTurn & 3,
            Economy = Math.Max(0, Array.IndexOf(EconomyTypes, settings.economyType)),
            TimeInMinutes = settings.timeInMinutes,
            YearLength = Closest(YearLengths, settings.minutesPerYear),
            StartYear = Closest(StartYears, settings.startYear),
            Breakdowns = Math.Max(0, Math.Min(2, settings.vehicleBreakdowns)),
            TownRoads = Math.Max(0, Math.Min(TownRoadNames.Length - 1, settings.townRoadLayout)),
            Seed = settings.seed,
            PassengerDestinations = settings.passengerDestinations,
            MailDestinations = settings.mailDestinations,
            CargoDestinations = settings.cargoDestinations,
            Climate = Math.Max(0, Array.IndexOf(Climates, settings.climate)),
            Rivals = Closest(RivalCounts, settings.rivals),
            TownNameLanguage = Math.Max(0, Array.IndexOf(TownNames.Languages, settings.townNames)),
            RivalInterval = Closest(RivalIntervals, settings.rivalStartInterval),
            MaxLoan = Closest(MaxLoans, settings.maxLoan),
            Interest = Closest(InterestRates, (int)Math.Round(settings.loanInterestPercentPerYear)),
            BuildingCosts = Math.Max(0, Math.Min(CostNames.Length - 1, settings.buildingCosts)),
            RunningCosts = Math.Max(0, Math.Min(CostNames.Length - 1, settings.runningCosts)),
            Inflation = settings.inflation,
            Recessions = settings.recessions,
            Disasters = settings.disasters,
            LeftHandTraffic = settings.leftHandTraffic,
        };

        /// <summary>Puts the choices into the settings and content of the game about to start.</summary>
        public void Apply(GameSettings settings, Content content)
        {
            settings.mapSize = MapSizes[MapSize];
            settings.townNumber = Math.Min(Towns, CustomTowns - 1);
            settings.townCount = Towns == CustomTowns ? Math.Max(2, Math.Min(MostTowns, TownCount)) : 0;
            settings.industryCount = Industries == CustomIndustries ? Math.Max(1, Math.Min(MostIndustries, IndustryCount)) : 0;
            settings.mapHeight = MapSizes[MapHeight];
            settings.hillHeight = Terrain == CustomTerrain ? Math.Max(1, Math.Min(GameMap.MaxHeight, MountainHeight)) : HillHeights[Terrain];
            settings.smoothness = Smoothness;
            settings.variety = Variety;
            settings.seaCoasts = Sea;
            settings.waterEdges = WaterEdges;
            settings.seaPercent = SeaLevel == CustomSeaLevel ? Math.Max(1, Math.Min(90, SeaPercent)) : SeaLevelPercents[SeaLevel];
            settings.rivers = RiverAmounts[Rivers];
            bool natural = Landscape == NaturalLandscape;
            settings.mountainRanges = natural ? Ranges : 0;
            settings.largeLakes = natural ? Lakes : 0;
            settings.forests = natural ? Forests : 0;
            settings.fjords = natural ? Fjords : 0;
            settings.valleys = natural ? Valleys : 0;
            settings.moors = natural ? Moors : 0;
            settings.heightmapTurn = HeightmapTurn;
            settings.economyType = EconomyTypes[Economy];
            settings.timeInMinutes = TimeInMinutes;
            settings.minutesPerYear = YearLengths[YearLength];
            settings.startYear = StartYears[StartYear];
            settings.townRoadLayout = TownRoads;
            settings.vehicleBreakdowns = Breakdowns;
            settings.seed = Seed;
            settings.passengerDestinations = PassengerDestinations;
            settings.mailDestinations = MailDestinations;
            settings.cargoDestinations = CargoDestinations;
            settings.climate = Climates[Climate];
            settings.rivals = RivalCounts[Rivals];
            settings.townNames = TownNames.Languages[TownNameLanguage];
            settings.rivalStartInterval = RivalIntervals[RivalInterval];
            settings.maxLoan = MaxLoans[MaxLoan];
            settings.startLoan = Math.Min(settings.startLoan, settings.maxLoan);
            settings.startMoney = Math.Min(settings.startMoney, settings.maxLoan);
            settings.loanInterestPercentPerYear = InterestRates[Interest];
            settings.buildingCosts = BuildingCosts;
            settings.runningCosts = RunningCosts;
            settings.inflation = Inflation;
            settings.recessions = Recessions;
            settings.disasters = Disasters;
            settings.leftHandTraffic = LeftHandTraffic;

            float amount = IndustryAmounts[Industries];
            // A bigger map gets more industries, and more open later to keep it that way.
            // An exact number is shared out by the content's own counts, so those stay as they are.
            bool exact = Industries == CustomIndustries;
            float scale = amount * MapGenerator.IndustryArea(settings.mapSize * settings.mapHeight) / (48f * 48f);
            settings.newIndustriesPerDecade *= scale;
            foreach (var industry in content.industries)
            {
                // Banks stay at one a town. There are many kinds, so each gets only half its share of the room.
                if (exact) continue;
                if (scale <= 0f) industry.count = 0;
                else if (industry.place != "town") industry.count = Math.Max(1, (int)Math.Round(industry.count * scale / 2f));
            }
        }

        private static bool IsNatural(GameSettings settings) =>
            settings.mountainRanges > 0 || settings.largeLakes > 0 || settings.forests > 0 || settings.fjords > 0
            || settings.valleys > 0 || settings.moors > 0;

        /// <summary>What the file says, or "Some" to start from if it asks for a classic landscape.</summary>
        private static int Feature(GameSettings settings, int amount) =>
            IsNatural(settings) ? Math.Max(0, Math.Min(FeatureNames.Length - 1, amount)) : 2;

        private static int[] Years()
        {
            var years = new int[LastStartYear - FirstStartYear + 1];
            for (int i = 0; i < years.Length; i++) years[i] = FirstStartYear + i;
            return years;
        }

        private static int Closest(int[] offered, int wanted)
        {
            int best = 0;
            for (int i = 1; i < offered.Length; i++)
            {
                if (Math.Abs(offered[i] - wanted) < Math.Abs(offered[best] - wanted)) best = i;
            }
            return best;
        }
    }
}
