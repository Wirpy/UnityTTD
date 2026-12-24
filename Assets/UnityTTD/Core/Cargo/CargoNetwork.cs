using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// All industries and cargo stations, and how cargo moves between them. Industries send what
    /// they make to stations in reach; vehicles load there and deliver to whatever accepts it.
    /// </summary>
    public partial class CargoNetwork
    {
        /// <summary>One OpenTTD game tick. Its industry and station timings are counted in these.</summary>
        public const float TickSeconds = 0.027f;
        public const float ProductionSeconds = 256 * TickSeconds;

        private readonly List<Industry> industries = new List<Industry>();
        private readonly List<CargoStation> stations = new List<CargoStation>();
        private readonly Func<TileCoord, int, int> housesNear;
        private readonly GameRandom random;
        private float untilProduction = ProductionSeconds;
        private readonly float ratingSeconds;
        private float untilRating;
        private readonly float monthSeconds;
        private float untilMonth;
        private int months;
        private readonly List<string> news = new List<string>();
        private readonly List<Industry> closed = new List<Industry>();

        public Content Content { get; }
        /// <summary>Set by the game. Industries send out half as much during a recession.</summary>
        internal Func<bool> InRecession = () => false;
        /// <summary>Set by the game, to hear of cargo handed to a town.</summary>
        internal Action<TileCoord, string> TownSupplied = (tile, cargo) => { };
        public IReadOnlyList<Industry> Industries => industries;
        public IReadOnlyList<CargoStation> Stations => stations;
        /// <summary>Changes in production and closures, newest last.</summary>
        public IReadOnlyList<string> News => news;

        public CargoNetwork(Content content, Func<TileCoord, int, int> housesNear, GameSettings settings)
        {
            Content = content;
            this.housesNear = housesNear;
            random = new GameRandom(settings.seed);
            ratingSeconds = untilRating = settings.periodSeconds;
            monthSeconds = untilMonth = 30f * settings.daySeconds;
        }

        internal void Add(IndustryType type, TileCoord tile, IReadOnlyList<TileCoord> shape)
        {
            var industry = new Industry(type, tile, shape);
            industry.RandomiseRate(random);
            industries.Add(industry);
        }

        /// <summary>Industries that have closed since this was last called.</summary>
        internal List<Industry> TakeClosed()
        {
            var result = new List<Industry>(closed);
            closed.Clear();
            return result;
        }

        public CargoStation AddStation(TileCoord tile, int reach)
        {
            var station = new CargoStation(tile, reach);
            stations.Add(station);
            return station;
        }

        internal void Remove(Industry industry) => industries.Remove(industry);

        public Industry At(TileCoord tile) => industries.Find(i => i.Covers(tile));

        /// <summary>The industries within this many tiles, counting diagonals.</summary>
        public IEnumerable<Industry> Near(TileCoord tile, int reach)
        {
            foreach (var industry in industries)
            {
                if (industry.Within(tile, reach)) yield return industry;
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
            foreach (var station in stations)
            {
                if (amount > 0 && station.Tile.Equals(tile)) station.Unloaded();
            }
            foreach (var industry in Near(tile, reach))
            {
                if (!industry.Accepts(cargoId)) continue;
                industry.Receive(amount);
                return amount;
            }
            if (!TownAccepts(tile, reach, cargoId)) return 0;
            if (amount > 0) TownSupplied(tile, cargoId);
            return amount;
        }

        internal void Step(float seconds)
        {
            foreach (var station in stations) station.Age(seconds);

            untilRating -= seconds;
            if (untilRating <= 0f)
            {
                untilRating += ratingSeconds;
                foreach (var station in stations) station.UpdateRatings(random);
            }

            untilMonth -= seconds;
            if (untilMonth <= 0f)
            {
                untilMonth += monthSeconds;
                EndMonth();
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
            if (InRecession()) amount = (amount + 1) / 2;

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
                if (!Takes(station, industry, cargoId)) continue;
                int share = total * station.Rating(cargoId) / sum;
                station.Supply(cargoId, share);
                industry.Sent(share / 256);
            }
        }

        /// <summary>Months finished since this was last called.</summary>
        internal int TakeMonths()
        {
            int result = months;
            months = 0;
            return result;
        }

        internal void Announce(string text) => news.Add(text);

        private void EndMonth()
        {
            months++;
            foreach (var industry in industries.ToArray())
            {
                int before = industry.Rate;
                if (!industry.EndMonth(random))
                {
                    industries.Remove(industry);
                    closed.Add(industry);
                    news.Add($"The {industry.Type.name.ToLowerInvariant()} has closed.");
                }
                else if (industry.Rate != before)
                {
                    news.Add($"{industry.Type.name} production {(industry.Rate > before ? "rose" : "fell")}.");
                }
            }
        }

        private static bool Takes(CargoStation station, Industry industry, string cargoId) =>
            station.Serves(cargoId) && station.Rating(cargoId) > 0 && industry.Within(station.Tile, station.Reach);

        private bool TownAccepts(TileCoord tile, int reach, string cargoId)
        {
            int needed = Content.Cargo(cargoId)?.townHousesNeeded ?? 0;
            return needed > 0 && housesNear(tile, reach) >= needed;
        }
    }
}
