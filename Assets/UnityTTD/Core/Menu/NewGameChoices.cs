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
        public static readonly string[] TownNumberNames = { "Very few", "Few", "Normal", "Many" };
        public static readonly int[] HillHeights = { 0, 2, 4, 8, 24 };
        public static readonly string[] TerrainNames = { "Flat", "Low", "Hilly", "Mountainous", "Alpine" };
        public static readonly string[] SeaNames = { "None", "One coast", "Two coasts", "Island" };
        public static readonly string[] RiverNames = { "None", "Few", "Many" };
        public static readonly string[] RivalNames = { "None", "1", "2", "3", "5", "7" };
        public static readonly int[] RivalCounts = { 0, 1, 2, 3, 5, 7 };
        public static readonly string[] Climates = { "temperate", "arctic", "tropic", "toyland" };
        public static readonly string[] ClimateNames = { "Temperate", "Arctic", "Tropical", "Toyland" };
        public static readonly float[] IndustryAmounts = { 0f, 0.5f, 1f, 2f };
        public static readonly string[] IndustryNames = { "None", "Few", "Normal", "Many" };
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
        public int Industries = 2;
        /// <summary>Index into TownNumberNames.</summary>
        public int Towns;
        public int StartYear;
        /// <summary>Index into TownRoadNames.</summary>
        public int TownRoads = 1;
        public int Breakdowns;
        public int Seed;
        /// <summary>Index into RivalCounts.</summary>
        public int Rivals;
        /// <summary>Index into TownNames.Languages.</summary>
        public int TownNameLanguage;
        public bool Inflation;
        public bool Recessions;
        public bool Disasters;

        /// <summary>The choices closest to what the settings file says.</summary>
        public static NewGameChoices From(GameSettings settings) => new NewGameChoices
        {
            MapSize = Closest(MapSizes, settings.mapSize),
            // The screen does not offer -1, so it shows Normal.
            Towns = settings.townNumber < 0 ? 2 : Math.Min(TownNumberNames.Length - 1, settings.townNumber),
            MapHeight = Closest(MapSizes, settings.mapHeight > 0 ? settings.mapHeight : settings.mapSize),
            Terrain = Closest(HillHeights, settings.hillHeight),
            Sea = Math.Max(0, Math.Min(SeaNames.Length - 1, settings.seaCoasts)),
            Rivers = Math.Max(0, Math.Min(RiverNames.Length - 1, settings.rivers)),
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
            Inflation = settings.inflation,
            Recessions = settings.recessions,
            Disasters = settings.disasters,
        };

        /// <summary>Puts the choices into the settings and content of the game about to start.</summary>
        public void Apply(GameSettings settings, Content content)
        {
            settings.mapSize = MapSizes[MapSize];
            settings.townNumber = Towns;
            settings.mapHeight = MapSizes[MapHeight];
            settings.hillHeight = HillHeights[Terrain];
            settings.seaCoasts = Sea;
            settings.rivers = Rivers;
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
            settings.inflation = Inflation;
            settings.recessions = Recessions;
            settings.disasters = Disasters;

            float amount = IndustryAmounts[Industries];
            // A bigger map gets more industries, and more open later to keep it that way.
            float scale = amount * MapGenerator.IndustryArea(settings.mapSize * settings.mapHeight) / (48f * 48f);
            settings.newIndustriesPerDecade *= scale;
            foreach (var industry in content.industries)
            {
                // Banks stay at one a town. There are many kinds, so each gets only half its share of the room.
                if (scale <= 0f) industry.count = 0;
                else if (industry.place != "town") industry.count = Math.Max(1, (int)Math.Round(industry.count * scale / 2f));
            }
        }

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
