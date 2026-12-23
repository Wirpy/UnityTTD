using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The cargo side of any stop (truck stop, and later rail station or dock): what is waiting
    /// there and how well the station is rated. Make one with CargoNetwork.AddStation.
    /// </summary>
    public class CargoStation
    {
        public const int StartRating = 175;
        public const int TopRating = 255;
        private const int ForgetAfterPeriods = 255;
        private const int MostWaiting = 4096;

        private class Goods
        {
            public int Waiting;
            public int Fraction;
            public float AgeSeconds;
            public int Rating = StartRating;
            /// <summary>Set once a vehicle has tried to load here. Until then nothing is sent here.</summary>
            public bool Served;
            public int PeriodsSincePickup;
            public float VehicleAgeYears;
        }

        private readonly Dictionary<string, Goods> goods = new Dictionary<string, Goods>();

        public TileCoord Tile { get; }
        public int Reach { get; }

        internal CargoStation(TileCoord tile, int reach)
        {
            Tile = tile;
            Reach = reach;
        }

        public int Waiting(string cargoId) => goods.TryGetValue(cargoId, out var g) ? g.Waiting : 0;

        /// <summary>0 to 255. Better rated stations are sent more of what is produced nearby.</summary>
        public int Rating(string cargoId) => goods.TryGetValue(cargoId, out var g) ? g.Rating : StartRating;

        public bool Serves(string cargoId) => goods.TryGetValue(cargoId, out var g) && g.Served;

        public IEnumerable<string> ServedCargo
        {
            get
            {
                foreach (var pair in goods)
                {
                    if (pair.Value.Served) yield return pair.Key;
                }
            }
        }

        /// <summary>
        /// A vehicle collects up to this many units. Returns how many it got, and how old they are.
        /// Call it even when nothing is waiting, so the station counts as visited.
        /// </summary>
        public int Load(string cargoId, int most, float vehicleAgeYears, out float ageSeconds)
        {
            var g = Entry(cargoId);
            g.Served = true;
            g.PeriodsSincePickup = 0;
            g.VehicleAgeYears = vehicleAgeYears;

            int taken = Math.Max(0, Math.Min(most, g.Waiting));
            g.Waiting -= taken;
            ageSeconds = g.AgeSeconds;
            return taken;
        }

        /// <summary>Adds produced cargo, counted in 256ths of a unit so small shares add up.</summary>
        internal void Supply(string cargoId, int amountIn256ths)
        {
            var g = Entry(cargoId);
            int total = amountIn256ths + g.Fraction;
            g.Fraction = total % 256;
            int units = Math.Min(total / 256, MostWaiting - g.Waiting);
            if (units <= 0) return;

            g.AgeSeconds = g.AgeSeconds * g.Waiting / (g.Waiting + units);
            g.Waiting += units;
        }

        internal void Age(float seconds)
        {
            foreach (var g in goods.Values)
            {
                if (g.Waiting > 0) g.AgeSeconds += seconds;
            }
        }

        /// <summary>Moves each rating a little towards what the service deserves, and loses neglected cargo.</summary>
        internal void UpdateRatings(Random random)
        {
            foreach (var g in goods.Values)
            {
                if (!g.Served) continue;

                if (++g.PeriodsSincePickup >= ForgetAfterPeriods)
                {
                    g.Served = false;
                    g.Waiting = 0;
                    continue;
                }

                g.Rating += Math.Max(-2, Math.Min(2, Deserved(g) - g.Rating));
                g.Rating = Math.Max(0, Math.Min(TopRating, g.Rating));

                if (g.Rating <= 64 && g.Waiting >= 100)
                {
                    g.Waiting -= 1 + random.Next(g.Waiting < 200 ? 8 : 32);
                }
                if (g.Rating <= 127 && g.Waiting > 0 && g.Rating <= random.Next(128))
                {
                    g.Waiting = Math.Max(0, g.Waiting - 1 - random.Next(4));
                }
            }
        }

        private static int Deserved(Goods g)
        {
            int rating = -90;

            // Recent visits.
            int since = g.PeriodsSincePickup;
            if (since <= 21) rating += 25;
            if (since <= 12) rating += 25;
            if (since <= 6) rating += 45;
            if (since <= 3) rating += 35;

            // Little cargo left waiting.
            if (g.Waiting <= 1500) rating += 55;
            if (g.Waiting <= 1000) rating += 35;
            if (g.Waiting <= 600) rating += 10;
            if (g.Waiting <= 300) rating += 20;
            if (g.Waiting <= 100) rating += 10;

            // New vehicles.
            if (g.VehicleAgeYears < 3f) rating += 10;
            if (g.VehicleAgeYears < 2f) rating += 10;
            if (g.VehicleAgeYears < 1f) rating += 13;

            return rating;
        }

        private Goods Entry(string cargoId)
        {
            if (!goods.TryGetValue(cargoId, out var g))
            {
                g = new Goods();
                goods.Add(cargoId, g);
            }
            return g;
        }
    }
}
