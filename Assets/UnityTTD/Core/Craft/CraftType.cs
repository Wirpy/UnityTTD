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

        /// <summary>
        /// Price, running cost, speed and passengers are those of the OpenTTD ship each stands
        /// for, at its low-cost prices: MPS ferry, Yate cargo ship, Bakewell 300 hovercraft and
        /// Bakewell cargo ship.
        /// </summary>
        public static CraftType[] Ships() => new[]
        {
            new CraftType("Harbour ferry", 1926, 18281, 1477, 0.57f, 100, 0, 3669),
            new CraftType("Coaster", 1927, 24375, 2461, 0.43f, 0, 160, 3677),
            new CraftType("Hovercraft", 1967, 28184, 3117, 2f, 100, 0, 3685),
            new CraftType("Motor freighter", 1974, 27422, 1854, 0.71f, 0, 190, 3693),
        };

        /// <summary>
        /// The same for aircraft: Sampson U52, Coleman Count, Tricario helicopter and Bakewell
        /// Luckett LB80, at OpenTTD's usual quarter plane speed. Cargo capacities are our own.
        /// </summary>
        public static CraftType[] Planes() => new[]
        {
            new CraftType("Twin-prop", 1930, 28711, 2391, 2.1f, 25, 18, 3733),
            new CraftType("Prop airliner", 1950, 30762, 2813, 2.1f, 65, 40, 3741),
            new CraftType("Helicopter", 1958, 30762, 2278, 1.43f, 40, 25, 3805, true),
            new CraftType("Jet airliner", 1962, 36914, 6891, 4.2f, 150, 90, 3749, jet: true),
        };
    }
}
