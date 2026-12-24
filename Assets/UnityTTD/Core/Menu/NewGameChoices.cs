using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// What the player picks on the new game screen. It starts from the values in settings.json
    /// and content.json, and only what is offered here replaces them.
    /// </summary>
    public class NewGameChoices
    {
        public static readonly int[] MapSizes = { 48, 64, 96, 128 };
        public static readonly string[] MapSizeNames = { "48 x 48", "64 x 64", "96 x 96", "128 x 128" };
        public static readonly int[] HillHeights = { 0, 2, 4, 8 };
        public static readonly string[] TerrainNames = { "Flat", "Low", "Hilly", "Mountainous" };
        public static readonly float[] IndustryAmounts = { 0f, 0.5f, 1f, 2f };
        public static readonly string[] IndustryNames = { "None", "Few", "Normal", "Many" };
        public static readonly int[] StartYears = { 1930, 1950, 1970, 1990 };
        public static readonly string[] BreakdownNames = { "Off", "Reduced", "Normal" };

        public int MapSize;
        public int Terrain;
        public int Industries = 2;
        public int StartYear;
        public int Breakdowns;
        public int Seed;

        /// <summary>The choices closest to what the settings file says.</summary>
        public static NewGameChoices From(GameSettings settings) => new NewGameChoices
        {
            MapSize = Closest(MapSizes, settings.mapSize),
            Terrain = Closest(HillHeights, settings.hillHeight),
            StartYear = Closest(StartYears, settings.startYear),
            Breakdowns = Math.Max(0, Math.Min(2, settings.vehicleBreakdowns)),
            Seed = settings.seed,
        };

        /// <summary>Puts the choices into the settings and content of the game about to start.</summary>
        public void Apply(GameSettings settings, Content content)
        {
            settings.mapSize = MapSizes[MapSize];
            settings.hillHeight = HillHeights[Terrain];
            settings.startYear = StartYears[StartYear];
            settings.vehicleBreakdowns = Breakdowns;
            settings.seed = Seed;

            float amount = IndustryAmounts[Industries];
            // A bigger map gets more industries, and more open later to keep it that way.
            float area = settings.mapSize / 48f;
            float scale = amount * area * area;
            settings.newIndustriesPerDecade *= scale;
            foreach (var industry in content.industries)
            {
                // Banks stay at one a town. There are many kinds, so each gets only half its share of the room.
                if (scale <= 0f) industry.count = 0;
                else if (industry.place != "town") industry.count = Math.Max(1, (int)Math.Round(industry.count * scale / 2f));
            }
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
