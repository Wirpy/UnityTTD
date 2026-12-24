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
        /// <summary>
        /// The climates it is sold in, with commas between, as in "arctic,tropic". Empty means all,
        /// which is what an engine of your own in settings.json gets.
        /// </summary>
        public string climates = "";

        public EngineType()
        {
        }

        public EngineType(string name, int year, int price, int runningCostPerYear, float tilesPerSecond,
            int power = 0, int weight = 0, RailType railType = RailType.Rail, string climates = "")
        {
            this.climates = climates;
            this.power = power;
            this.weight = weight;
            this.railType = railType;
            this.name = name;
            this.year = year;
            this.price = price;
            this.runningCostPerYear = runningCostPerYear;
            this.tilesPerSecond = tilesPerSecond;
        }

        public bool SoldIn(string climate) => string.IsNullOrEmpty(climates) || Array.IndexOf(climates.Split(','), climate) >= 0;

        private const string Temperate = "temperate";
        private const string Cold = "arctic,tropic";
        private const string Toyland = "toyland";
        private const string AllButToyland = "temperate,arctic,tropic";

        /// <summary>OpenTTD's engines. Arctic and tropic share theirs, and have none for electric rail.</summary>
        public static EngineType[] Defaults() => new[]
        {
            new EngineType("Kirby Paul Tank (Steam)", 1925, 8203, 820, 1.14f, 300, 47, RailType.Rail, Temperate),
            new EngineType("Chaney 'Jubilee' (Steam)", 1934, 15234, 1968, 2f, 1000, 131, RailType.Rail, Temperate),
            new EngineType("Ginzu 'A4' (Steam)", 1935, 22265, 2296, 2.29f, 1200, 162, RailType.Rail, Temperate),
            new EngineType("SH '8P' (Steam)", 1954, 25781, 2132, 2.57f, 1600, 170, RailType.Rail, Temperate),
            new EngineType("UU '37' (Diesel)", 1959, 19921, 1828, 2.57f, 1750, 101, RailType.Rail, Temperate),
            new EngineType("SH/Hendry '25' (Diesel)", 1961, 17578, 1447, 2.29f, 1250, 72, RailType.Rail, Temperate),
            new EngineType("Floss '47' (Diesel)", 1962, 21093, 2132, 2.86f, 2580, 112, RailType.Rail, Temperate),
            new EngineType("SH '30' (Electric)", 1965, 30469, 2531, 2.86f, 3600, 84, RailType.Electric, Temperate),
            new EngineType("SH '40' (Electric)", 1973, 35156, 2882, 3.14f, 5000, 82, RailType.Electric, Temperate),
            new EngineType("'T.I.M.' (Electric)", 1995, 46875, 3375, 4.29f, 7000, 90, RailType.Electric, Temperate),
            new EngineType("'AsiaStar' (Electric)", 1997, 50391, 3515, 4.71f, 8000, 95, RailType.Electric, Temperate),
            new EngineType("Wills 2-8-0 (Steam)", 1944, 16406, 2132, 1.57f, 1100, 145, RailType.Rail, Cold),
            new EngineType("MJS 250 (Diesel)", 1955, 9375, 990, 1.43f, 600, 65, RailType.Rail, Cold),
            new EngineType("Kelling 3100 (Diesel)", 1958, 21094, 1599, 1.86f, 1500, 110, RailType.Rail, Cold),
            new EngineType("CS 4000 (Diesel)", 1961, 26953, 2056, 1.71f, 4000, 150, RailType.Rail, Cold),
            new EngineType("MJS 1000 (Diesel)", 1964, 24609, 2208, 1.86f, 2200, 120, RailType.Rail, Cold),
            new EngineType("CS 2400 (Diesel)", 1965, 18750, 1599, 2f, 2400, 120, RailType.Rail, Cold),
            new EngineType("Centennial (Diesel)", 1972, 35156, 2361, 2f, 6600, 207, RailType.Rail, Cold),
            new EngineType("Turner Turbo (Diesel)", 1976, 41016, 3122, 2.86f, 3500, 95, RailType.Rail, Cold),
            new EngineType("Ploddyphut Choo-Choo", 1946, 11719, 1476, 1.29f, 400, 85, RailType.Rail, Toyland),
            new EngineType("Powernaut Choo-Choo", 1952, 17578, 2132, 1.71f, 900, 130, RailType.Rail, Toyland),
            new EngineType("MightyMover Choo-Choo", 1966, 22266, 2378, 2f, 1000, 140, RailType.Rail, Toyland),
            new EngineType("Ploddyphut Diesel", 1972, 18750, 1904, 2.14f, 1400, 95, RailType.Rail, Toyland),
            new EngineType("Powernaut Diesel", 1977, 23438, 2056, 2.71f, 2000, 120, RailType.Rail, Toyland),
            new EngineType("Wizzowow Z99", 1999, 62109, 3234, 5.71f, 5000, 95, RailType.Monorail, Toyland),
            new EngineType("'X2001' (Electric)", 1998, 60938, 3200, 5.43f, 9000, 95, RailType.Monorail, AllButToyland),
            new EngineType("'Millennium Z1' (Electric)", 2005, 70313, 3800, 6f, 10000, 85, RailType.Monorail, AllButToyland),
            new EngineType("Lev1 'Leviathan' (Electric)", 2020, 82031, 4400, 7.14f, 10000, 105, RailType.Maglev, AllButToyland),
            new EngineType("Lev2 'Cyclops' (Electric)", 2028, 86719, 4800, 8f, 12000, 120, RailType.Maglev, AllButToyland),
            new EngineType("Lev3 'Pegasus' (Electric)", 2035, 96094, 5200, 8.57f, 15000, 130, RailType.Maglev, AllButToyland),
            new EngineType("Wizzowow Rocketeer", 2021, 82031, 3516, 8.57f, 10000, 120, RailType.Maglev, Toyland),
        };
    }
}
