using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// All industries and cargo stations, and how cargo moves between them. Industries send what
    /// they make to stations in reach; vehicles load there and deliver to whatever accepts it.
    /// </summary>
    public class CargoNetwork
    {
        /// <summary>One OpenTTD game tick. Its industry and station timings are counted in these.</summary>
        public const float TickSeconds = 0.027f;
        public const float SecondsPerDay = 74 * TickSeconds;
        public const float ProductionSeconds = 256 * TickSeconds;
        public const float RatingSeconds = 185 * TickSeconds;

        private readonly List<Industry> industries = new List<Industry>();
        private readonly List<CargoStation> stations = new List<CargoStation>();
        private readonly Func<TileCoord, int, int> housesNear;
        private readonly Random random;
        private float untilProduction = ProductionSeconds;
        private float untilRating = RatingSeconds;

        public Content Content { get; }
        public IReadOnlyList<Industry> Industries => industries;
        public IReadOnlyList<CargoStation> Stations => stations;

        public CargoNetwork(Content content, Func<TileCoord, int, int> housesNear, int seed)
        {
            Content = content;
            this.housesNear = housesNear;
            random = new Random(seed);
        }

        internal void Add(IndustryType type, TileCoord tile) => industries.Add(new Industry(type, tile));

        public CargoStation AddStation(TileCoord tile, int reach)
        {
            var station = new CargoStation(tile, reach);
            stations.Add(station);
            return station;
        }

        public Industry At(TileCoord tile) => industries.Find(i => i.Tile.Equals(tile));

        /// <summary>The industries within this many tiles, counting diagonals.</summary>
        public IEnumerable<Industry> Near(TileCoord tile, int reach)
        {
            foreach (var industry in industries)
            {
                if (InReach(industry.Tile, tile, reach)) yield return industry;
            }
        }

        /// <summary>Whether cargo can be delivered at this tile, to an industry or to a town.</summary>
        public bool Accepts(TileCoord tile, int reach, string cargoId)
        {
            foreach (var industry in Near(tile, reach))
            {
                if (industry.Accepts(cargoId)) return true;
            }
            return TownAccepts(tile, reach, cargoId);
        }

        /// <summary>Hands cargo over at this tile. Returns how many units were taken.</summary>
        public int Deliver(TileCoord tile, int reach, string cargoId, int amount)
        {
            foreach (var industry in Near(tile, reach))
            {
                if (!industry.Accepts(cargoId)) continue;
                industry.Receive(amount);
                return amount;
            }
            return TownAccepts(tile, reach, cargoId) ? amount : 0;
        }

        internal void Step(float seconds)
        {
            foreach (var station in stations) station.Age(seconds);

            untilRating -= seconds;
            if (untilRating <= 0f)
            {
                untilRating += RatingSeconds;
                foreach (var station in stations) station.UpdateRatings(random);
            }

            untilProduction -= seconds;
            if (untilProduction <= 0f)
            {
                untilProduction += ProductionSeconds;
                foreach (var industry in industries) Send(industry);
            }
        }

        /// <summary>
        /// Shares a batch between the stations in reach that have been visited. How much arrives
        /// depends on the best rating; the split depends on each rating. With no station, it is lost.
        /// </summary>
        private void Send(Industry industry)
        {
            int amount = industry.Produce();
            if (amount == 0) return;

            string cargoId = industry.Type.produces;
            int best = 0, sum = 0;
            foreach (var station in stations)
            {
                if (!Takes(station, industry, cargoId)) continue;
                best = Math.Max(best, station.Rating(cargoId));
                sum += station.Rating(cargoId);
            }
            if (sum == 0) return;

            int total = amount * (best + 1);
            foreach (var station in stations)
            {
                if (Takes(station, industry, cargoId)) station.Supply(cargoId, total * station.Rating(cargoId) / sum);
            }
        }

        private static bool Takes(CargoStation station, Industry industry, string cargoId) =>
            station.Serves(cargoId) && station.Rating(cargoId) > 0 && InReach(industry.Tile, station.Tile, station.Reach);

        private bool TownAccepts(TileCoord tile, int reach, string cargoId)
        {
            int needed = Content.Cargo(cargoId)?.townHousesNeeded ?? 0;
            return needed > 0 && housesNear(tile, reach) >= needed;
        }

        private static bool InReach(TileCoord a, TileCoord b, int reach) =>
            Math.Abs(a.X - b.X) <= reach && Math.Abs(a.Y - b.Y) <= reach;
    }
}
