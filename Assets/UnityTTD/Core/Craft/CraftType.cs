using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A ship or aircraft that can be bought. The lists are in settings.json.</summary>
    [Serializable]
    public class CraftType
    {
        public string name;
        /// <summary>First year it can be bought.</summary>
        public int year;
        public int price;
        public int runningCostPerYear;
        public float tilesPerSecond;
        /// <summary>How many people it carries; 0 if it cannot carry any.</summary>
        public int passengers;
        /// <summary>How many units of cargo it carries instead; 0 if it cannot.</summary>
        public int cargo;
        /// <summary>Takes off and lands straight up and down, with no runway.</summary>
        public bool helicopter;
        /// <summary>The number of the model drawn for it.</summary>
        public int model;

        /// <summary>Bags of mail a passenger aircraft carries besides its people.</summary>
        public int mail;
        /// <summary>Years the model stays at its best, which decides when it is withdrawn; 0 is for ever.</summary>
        public int life;

        /// <summary>A fast jet, which needs a long runway.</summary>
        public bool jet;
        /// <summary>The one cargo it can be fitted for, as a tanker's oil; empty for any.</summary>
        public string onlyCargo;

        /// <summary>Whether it can be fitted for this: a cargo id, or null for passengers.</summary>
        public bool Carries(string cargoId) => cargoId == null
            ? passengers > 0
            : cargo > 0 && (string.IsNullOrEmpty(onlyCargo) || onlyCargo == cargoId);

        public CraftType()
        {
        }

        public CraftType(string name, int year, int price, int runningCostPerYear, float tilesPerSecond,
            int passengers, int cargo, int model, bool helicopter = false, bool jet = false)
        {
            this.jet = jet;
            this.name = name;
            this.year = year;
            this.price = price;
            this.runningCostPerYear = runningCostPerYear;
            this.tilesPerSecond = tilesPerSecond;
            this.passengers = passengers;
            this.cargo = cargo;
            this.model = model;
            this.helicopter = helicopter;
        }

        /// <summary>
        /// OpenTTD's ships in the temperate climate, with their price, running cost, speed and
        /// space at its low-cost prices.
        /// </summary>
        public static CraftType[] Ships() => WithFigures(new[]
        {
            new CraftType("MPS Passenger Ferry", 1926, 18281, 1477, 0.57f, 100, 0, 3685),
            new CraftType("Yate Cargo Ship", 1927, 24375, 2461, 0.43f, 0, 160, 3677),
            new CraftType("MPS Oil Tanker", 1928, 30469, 2297, 0.43f, 0, 220, 3669) { onlyCargo = "oil" },
            new CraftType("Bakewell 300 Hovercraft", 1967, 28184, 3117, 2f, 100, 0, 3693),
            new CraftType("CS-Inc. Oil Tanker", 1967, 33516, 2051, 0.71f, 0, 350, 3669) { onlyCargo = "oil" },
            new CraftType("FFP Passenger Ferry", 1971, 21328, 1313, 1.14f, 130, 0, 3685),
            new CraftType("Bakewell Cargo Ship", 1974, 27422, 1854, 0.71f, 0, 190, 3677),
        });

        /// <summary>
        /// The same for aircraft and helicopters, at OpenTTD's usual quarter plane speed. Planes
        /// that OpenTTD draws alike share a model. Cargo capacities are our own.
        /// </summary>
        public static CraftType[] Planes() => WithFigures(new[]
        {
            new CraftType("Sampson U52", 1928, 28711, 2391, 2.1f, 25, 18, 3773),
            new CraftType("Bakewell Cotswald LB-3", 1933, 30762, 2757, 2.1f, 30, 18, 3805),
            new CraftType("Coleman Count", 1947, 30762, 2813, 2.1f, 65, 40, 3765),
            new CraftType("FFP Dart", 1954, 32813, 3657, 4.2f, 90, 54, 3781, jet: true),
            new CraftType("Bakewell Luckett LB-8", 1957, 36914, 6751, 4.2f, 200, 120, 3741, jet: true),
            new CraftType("Tricario Helicopter", 1957, 30762, 2279, 1.43f, 40, 25, 3813, true),
            new CraftType("Yate Aerospace YAC 1-11", 1962, 32813, 3798, 4.2f, 95, 57, 3781, jet: true),
            new CraftType("Darwin 100", 1962, 36914, 6751, 4.2f, 170, 102, 3781, jet: true),
            new CraftType("Bakewell Luckett LB-9", 1964, 34864, 4220, 4.2f, 100, 60, 3781),
            new CraftType("Darwin 200", 1966, 34864, 4360, 4.2f, 110, 66, 3797, jet: true),
            new CraftType("Darwin 300", 1967, 61524, 7117, 4.2f, 300, 180, 3749, jet: true),
            new CraftType("Yate Haugan", 1968, 153810, 7032, 10.3f, 100, 60, 3757, jet: true),
            new CraftType("Guru Galaxy", 1969, 51270, 6329, 4.2f, 240, 144, 3789, jet: true),
            new CraftType("Bakewell Luckett LB-10", 1970, 38965, 5401, 4.2f, 220, 132, 3789, jet: true),
            new CraftType("Airtaxi A21", 1972, 41016, 6611, 4.2f, 260, 156, 3797, jet: true),
            new CraftType("Bakewell Luckett LB80", 1978, 36914, 6892, 4.2f, 150, 90, 3781, jet: true),
            new CraftType("Yate Aerospace YAe46", 1980, 32813, 3516, 4.2f, 80, 48, 3741),
            new CraftType("Darwin 400", 1981, 36914, 5907, 4.2f, 200, 120, 3797, jet: true),
            new CraftType("Darwin 500", 1981, 38965, 6189, 4.2f, 240, 144, 3797, jet: true),
            new CraftType("Airtaxi A31", 1981, 38965, 6189, 4.2f, 210, 126, 3797, jet: true),
            new CraftType("Dinger 100", 1986, 34864, 4079, 4.2f, 85, 51, 3781),
            new CraftType("Airtaxi A32", 1987, 36914, 4782, 4.2f, 160, 96, 3797, jet: true),
            new CraftType("Bakewell Luckett LB-11", 1989, 41016, 5345, 4.2f, 230, 138, 3789, jet: true),
            new CraftType("Airtaxi A33", 1993, 53321, 5907, 4.2f, 220, 132, 3797, jet: true),
            new CraftType("Darwin 600", 1994, 55372, 6470, 4.2f, 260, 156, 3797, jet: true),
            new CraftType("Guru X2 Helicopter", 1997, 34864, 2166, 2.29f, 55, 33, 3893, true),
            new CraftType("AirTaxi A34-1000", 2000, 32813, 3657, 4.2f, 75, 45, 3853),
            new CraftType("Dinger 1000", 2010, 164064, 7061, 10.3f, 130, 78, 3837, jet: true),
            new CraftType("Dinger 200", 2012, 49219, 6976, 4.2f, 400, 240, 3829, jet: true),
            new CraftType("Yate Z-Shuttle", 2017, 32813, 4191, 4.2f, 85, 51, 3845),
            new CraftType("Kelling K1", 2021, 34864, 4782, 4.2f, 65, 39, 3861),
            new CraftType("Kelling K6", 2026, 36914, 5907, 4.2f, 110, 66, 3869, jet: true),
            new CraftType("FFP Hyperdart 2", 2030, 38965, 4501, 10.3f, 85, 51, 3821, jet: true),
            new CraftType("Kelling K7", 2035, 41016, 6470, 4.2f, 180, 108, 3877, jet: true),
            new CraftType("Darwin 700", 2042, 43067, 6189, 4.2f, 150, 90, 3885, jet: true),
        });

        /// <summary>How long each model lasts and the mail it takes besides passengers, as in OpenTTD.</summary>
        private static readonly Dictionary<string, (int life, int mail)> Figures = new Dictionary<string, (int, int)>
        {
            { "MPS Passenger Ferry", (55, 0) },
            { "Yate Cargo Ship", (55, 0) },
            { "MPS Oil Tanker", (50, 0) },
            { "Bakewell 300 Hovercraft", (90, 0) },
            { "CS-Inc. Oil Tanker", (90, 0) },
            { "FFP Passenger Ferry", (90, 0) },
            { "Bakewell Cargo Ship", (98, 0) },
            { "Sampson U52", (20, 4) },
            { "Coleman Count", (20, 8) },
            { "FFP Dart", (20, 10) },
            { "Yate Haugan", (35, 20) },
            { "Bakewell Cotswald LB-3", (30, 6) },
            { "Bakewell Luckett LB-8", (25, 30) },
            { "Bakewell Luckett LB-9", (30, 15) },
            { "Bakewell Luckett LB80", (30, 30) },
            { "Bakewell Luckett LB-10", (30, 40) },
            { "Bakewell Luckett LB-11", (30, 25) },
            { "Yate Aerospace YAC 1-11", (25, 10) },
            { "Darwin 100", (25, 35) },
            { "Darwin 200", (25, 15) },
            { "Darwin 300", (30, 50) },
            { "Darwin 400", (35, 25) },
            { "Darwin 500", (30, 25) },
            { "Darwin 600", (30, 40) },
            { "Guru Galaxy", (30, 35) },
            { "Airtaxi A21", (35, 30) },
            { "Airtaxi A31", (30, 25) },
            { "Airtaxi A32", (30, 20) },
            { "Airtaxi A33", (30, 20) },
            { "Yate Aerospace YAe46", (30, 10) },
            { "Dinger 100", (35, 10) },
            { "AirTaxi A34-1000", (60, 10) },
            { "Yate Z-Shuttle", (30, 10) },
            { "Kelling K1", (30, 18) },
            { "Kelling K6", (50, 25) },
            { "Kelling K7", (30, 60) },
            { "Darwin 700", (30, 65) },
            { "FFP Hyperdart 2", (30, 45) },
            { "Dinger 200", (50, 80) },
            { "Dinger 1000", (60, 45) },
            { "Tricario Helicopter", (40, 15) },
            { "Guru X2 Helicopter", (50, 20) },
        };

        private static CraftType[] WithFigures(CraftType[] types)
        {
            foreach (var type in types)
            {
                if (Figures.TryGetValue(type.name, out var figures)) (type.life, type.mail) = figures;
            }
            return types;
        }

        /// <summary>What the first ships and aircraft were called, for saves and rules that use those names.</summary>
        private static readonly Dictionary<string, string> Renamed = new Dictionary<string, string>
        {
            { "Harbour ferry", "MPS Passenger Ferry" },
            { "Coaster", "Yate Cargo Ship" },
            { "Hovercraft", "Bakewell 300 Hovercraft" },
            { "Motor freighter", "Bakewell Cargo Ship" },
            { "Twin-prop", "Sampson U52" },
            { "Prop airliner", "Coleman Count" },
            { "Helicopter", "Tricario Helicopter" },
            { "Jet airliner", "Bakewell Luckett LB80" },
        };

        public static string CurrentName(string name) =>
            name != null && Renamed.TryGetValue(name, out var now) ? now : name;

        /// <summary>
        /// A saved game's list, brought up to date: one that still has the first four becomes
        /// today's whole list. Any other list is the player's own and is kept.
        /// </summary>
        internal static CraftType[] UpToDate(CraftType[] saved, CraftType[] current) =>
            saved.Length == 4 && Array.TrueForAll(saved, t => Renamed.ContainsKey(t.name)) ? current : saved;
    }
}
