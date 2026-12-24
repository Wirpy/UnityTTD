using System;

namespace UnityTTD.Core
{
    /// <summary>A locomotive that can be bought. The list is in settings.json.</summary>
    [Serializable]
    public class EngineType
    {
        public string name;
        /// <summary>First year it can be bought.</summary>
        public int year;
        public int price;
        public int runningCostPerYear;
        public float tilesPerSecond;
        /// <summary>The kind of rail it is made for.</summary>
        public RailType railType;
        /// <summary>In horsepower, and its own weight in tonnes. They decide how fast it climbs.</summary>
        public int power;
        public int weight;

        public EngineType()
        {
        }

        public EngineType(string name, int year, int price, int runningCostPerYear, float tilesPerSecond,
            int power = 0, int weight = 0, RailType railType = RailType.Rail)
        {
            this.power = power;
            this.weight = weight;
            this.railType = railType;
            this.name = name;
            this.year = year;
            this.price = price;
            this.runningCostPerYear = runningCostPerYear;
            this.tilesPerSecond = tilesPerSecond;
        }

        /// <summary>OpenTTD's engines in the temperate climate.</summary>
        public static EngineType[] Defaults() => new[]
        {
            new EngineType("Kirby Paul Tank (Steam)", 1925, 8203, 820, 1.14f, 300, 47),
            new EngineType("Chaney 'Jubilee' (Steam)", 1934, 15234, 1968, 2f, 1000, 131),
            new EngineType("Ginzu 'A4' (Steam)", 1935, 22265, 2296, 2.29f, 1200, 162),
            new EngineType("SH '8P' (Steam)", 1954, 25781, 2132, 2.57f, 1600, 170),
            new EngineType("UU '37' (Diesel)", 1959, 19921, 1828, 2.57f, 1750, 101),
            new EngineType("SH/Hendry '25' (Diesel)", 1961, 17578, 1447, 2.29f, 1250, 72),
            new EngineType("Floss '47' (Diesel)", 1962, 21093, 2132, 2.86f, 2580, 112),
            new EngineType("SH '30' (Electric)", 1965, 30469, 2531, 2.86f, 3600, 84, RailType.Electric),
            new EngineType("SH '40' (Electric)", 1973, 35156, 2882, 3.14f, 5000, 82, RailType.Electric),
            new EngineType("'T.I.M.' (Electric)", 1995, 46875, 3375, 4.29f, 7000, 90, RailType.Electric),
            new EngineType("'AsiaStar' (Electric)", 1997, 50391, 3515, 4.71f, 8000, 95, RailType.Electric),
            new EngineType("'X2001' (Electric)", 1998, 60938, 3200, 5.43f, 9000, 95, RailType.Monorail),
            new EngineType("'Millennium Z1' (Electric)", 2005, 70313, 3800, 6f, 10000, 85, RailType.Monorail),
            new EngineType("Lev1 'Leviathan' (Electric)", 2020, 82031, 4400, 7.14f, 10000, 105, RailType.Maglev),
            new EngineType("Lev2 'Cyclops' (Electric)", 2028, 86719, 4800, 8f, 12000, 120, RailType.Maglev),
            new EngineType("Lev3 'Pegasus' (Electric)", 2035, 96094, 5200, 8.57f, 15000, 130, RailType.Maglev),
        };
    }
}
