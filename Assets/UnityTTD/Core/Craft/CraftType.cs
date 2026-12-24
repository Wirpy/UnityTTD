using System;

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

        /// <summary>A fast jet, which needs a long runway.</summary>
        public bool jet;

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

        public static CraftType[] Ships() => new[]
        {
            new CraftType("Harbour ferry", 1925, 10000, 900, 0.9f, 100, 0, 3669),
            new CraftType("Coaster", 1925, 14000, 1100, 0.7f, 0, 120, 3677),
            new CraftType("Hovercraft", 1968, 22000, 2400, 2.4f, 100, 0, 3685),
            new CraftType("Motor freighter", 1975, 30000, 2000, 1.3f, 0, 250, 3693),
        };

        public static CraftType[] Planes() => new[]
        {
            new CraftType("Twin-prop", 1930, 24000, 2600, 2.6f, 25, 18, 3733),
            new CraftType("Prop airliner", 1950, 33000, 3800, 3.2f, 70, 40, 3741),
            new CraftType("Helicopter", 1958, 14000, 2200, 2.2f, 20, 12, 3805, true),
            new CraftType("Jet airliner", 1962, 52000, 6500, 4.8f, 130, 80, 3749, jet: true),
        };
    }
}
