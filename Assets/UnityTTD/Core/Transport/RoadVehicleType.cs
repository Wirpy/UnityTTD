using System;

namespace UnityTTD.Core
{
    /// <summary>A bus or truck that can be bought. The list is in the settings.</summary>
    [Serializable]
    public class RoadVehicleType
    {
        public string name;
        /// <summary>The cargo a truck of this line is built for; empty for a bus.</summary>
        public string cargo;
        /// <summary>First year it can be bought.</summary>
        public int year;
        /// <summary>Years the model stays at its best, which decides when it is withdrawn; 0 is for ever.</summary>
        public int life;
        public int price;
        public int runningCostPerYear;
        public float tilesPerSecond;
        /// <summary>People for a bus, units of cargo for a truck.</summary>
        public int capacity;
        /// <summary>Which of the three shapes is drawn for it: 1 the oldest, 3 the newest.</summary>
        public int shape;

        public RoadVehicleType()
        {
        }

        public RoadVehicleType(string name, string cargo, int shape, int year, int life, int price,
            int runningCostPerYear, float tilesPerSecond, int capacity)
        {
            this.name = name;
            this.cargo = cargo;
            this.shape = shape;
            this.year = year;
            this.life = life;
            this.price = price;
            this.runningCostPerYear = runningCostPerYear;
            this.tilesPerSecond = tilesPerSecond;
            this.capacity = capacity;
        }

        public bool IsBus => string.IsNullOrEmpty(cargo);

        /// <summary>The first bus, which also stands in where no list is at hand.</summary>
        internal static readonly RoadVehicleType FirstBus = Bus("MPS Regal Bus", 1, 1929, 40, 120, 91, 112, 31);
        /// <summary>The first coal truck, likewise.</summary>
        internal static readonly RoadVehicleType FirstTruck = Truck("Balogh Coal Truck", "coal", 1, 1935, 108, 96, 20);

        // Price, running cost and speed are worked out from OpenTTD's factors for each vehicle,
        // at its low-cost prices; a speed of 112 is one tile a second.
        private static RoadVehicleType Make(string name, string cargo, int shape, int year, int life,
            int cost, int running, int speed, int capacity) =>
            new RoadVehicleType(name, cargo, shape, year, life, cost * 10500 / 256, running * 1200 / 256, speed / 112f, capacity);

        private static RoadVehicleType Bus(string name, int shape, int year, int life, int cost, int running, int speed, int capacity) =>
            Make(name, "", shape, year, life, cost, running, speed, capacity);

        /// <summary>Every line of trucks has three, which cost the same to run and drive at the same speeds.</summary>
        private static RoadVehicleType Truck(string name, string cargo, int shape, int year, int cost, int speed, int capacity)
        {
            int running = shape == 1 ? 90 : shape == 2 ? 168 : 240;
            // The first two stay at their best for 55 years and the last for 85.
            return Make(name, cargo, shape, year, shape == 3 ? 85 : 55, cost, running, speed, capacity);
        }

        /// <summary>OpenTTD's buses and trucks in the temperate climate.</summary>
        public static RoadVehicleType[] Defaults() => new[]
        {
            FirstBus,
            Bus("Hereford Leopard Bus", 2, 1964, 30, 140, 128, 176, 35),
            Bus("Foster Bus", 2, 1986, 40, 150, 178, 224, 37),
            Bus("Foster MkII Superbus", 3, 2008, 80, 160, 240, 255, 40),

            FirstTruck,
            Truck("Uhl Coal Truck", "coal", 2, 1975, 128, 176, 25),
            Truck("DW Coal Truck", "coal", 3, 2013, 138, 224, 28),
            Truck("MPS Mail Truck", "mail", 1, 1935, 115, 96, 22),
            Truck("Reynard Mail Truck", "mail", 2, 1979, 135, 176, 28),
            Truck("Perry Mail Truck", "mail", 3, 2018, 145, 224, 30),
            Truck("Witcombe Oil Tanker", "oil", 1, 1935, 110, 96, 21),
            Truck("Foster Oil Tanker", "oil", 2, 1973, 140, 176, 25),
            Truck("Perry Oil Tanker", "oil", 3, 2005, 150, 224, 27),
            Truck("Talbott Livestock Van", "livestock", 1, 1935, 105, 96, 14),
            Truck("Uhl Livestock Van", "livestock", 2, 1980, 130, 176, 16),
            Truck("Foster Livestock Van", "livestock", 3, 2022, 140, 224, 18),
            Truck("Balogh Goods Truck", "goods", 1, 1935, 107, 96, 14),
            Truck("Craighead Goods Truck", "goods", 2, 1974, 130, 176, 16),
            Truck("Goss Goods Truck", "goods", 3, 2005, 140, 224, 18),
            Truck("Hereford Grain Truck", "grain", 1, 1935, 114, 96, 20),
            Truck("Thomas Grain Truck", "grain", 2, 1978, 133, 176, 25),
            Truck("Goss Grain Truck", "grain", 3, 2010, 143, 224, 30),
            Truck("Witcombe Wood Truck", "wood", 1, 1935, 118, 96, 20),
            Truck("Foster Wood Truck", "wood", 2, 1974, 137, 176, 22),
            Truck("Moreland Wood Truck", "wood", 3, 2017, 147, 224, 24),
            Truck("MPS Iron Ore Truck", "iron_ore", 1, 1935, 121, 96, 22),
            Truck("Uhl Iron Ore Truck", "iron_ore", 2, 1977, 140, 176, 25),
            Truck("Chippy Iron Ore Truck", "iron_ore", 3, 2011, 150, 224, 27),
            Truck("Balogh Steel Truck", "steel", 1, 1935, 112, 96, 15),
            Truck("Uhl Steel Truck", "steel", 2, 1978, 135, 176, 18),
            Truck("Kelling Steel Truck", "steel", 3, 2007, 145, 224, 20),
            Truck("Balogh Armoured Truck", "valuables", 1, 1935, 145, 96, 12),
            Truck("Uhl Armoured Truck", "valuables", 2, 1981, 170, 176, 15),
            Truck("Foster Armoured Truck", "valuables", 3, 2012, 180, 224, 16),
        };
    }
}
