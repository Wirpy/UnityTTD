using System;
using System.Collections.Generic;
using System.Linq;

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
        /// <summary>Which industry stands on each tile, so that finding it does not mean searching them all.</summary>
        private readonly Dictionary<TileCoord, Industry> industryTiles = new Dictionary<TileCoord, Industry>();

        /// <summary>Goes up whenever an industry opens or closes, so that whoever draws them can tell.</summary>
        public int IndustryChanges { get; private set; }

        private void Stand(Industry industry)
        {
            IndustryChanges++;
            industries.Add(industry);
            foreach (var cell in industry.Cells) industryTiles[cell] = industry;
        }

        private void TakeAway(Industry industry)
        {
            IndustryChanges++;
            industries.Remove(industry);
            foreach (var cell in industry.Cells) industryTiles.Remove(cell);
        }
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

        public const int SmoothEconomy = 0, OriginalEconomy = 1, FrozenEconomy = 2;
        private readonly GameSettings settings;
        /// <summary>Set by the game: how many industry changes the original economy makes a month.</summary>
        internal float OriginalChanges;

        public Content Content { get; }
        /// <summary>Extra liking for a station at this tile, such as from a town's statue.</summary>
        internal Func<TileCoord, int> RatingBonus;
        /// <summary>Set by the game. Industries send out half as much during a recession.</summary>
        internal Func<bool> InRecession = () => false;
        /// <summary>Set by the game: false for a station shut out by another company's exclusive rights.</summary>
        internal Func<CargoStation, bool> MayReceive = station => true;
        /// <summary>Set by the game, to hear of cargo handed to a town.</summary>
        internal Action<TileCoord, string> TownSupplied = (tile, cargo) => { };
        /// <summary>Set by the game: how much of a house's mail or goods acceptance a tile has, in eighths, or -1 to count houses.</summary>
        internal Func<TileCoord, string, int> HouseAccepts = (tile, cargo) => -1;
        /// <summary>Set by the game: how much a house sends, against an ordinary one.</summary>
        internal Func<TileCoord, float> HouseSends = tile => 1f;
        /// <summary>Set by the game, to count what all houses make each time they send.</summary>
        internal Action<CargoType> HousesSent = type => { };
        /// <summary>Set by the game, to count what a house handed to stations, in 256ths of a unit.</summary>
        internal Action<TileCoord, CargoType, int> HouseCarried = (house, type, amount) => { };
        /// <summary>Whether the people of a house tile have moved in, and so send cargo.</summary>
        internal Func<TileCoord, bool> MovedIn = tile => true;
        /// <summary>Set by the game: the tiles of each headquarters that sends mail, with what it sends each time, in 256ths of a unit.</summary>
        internal Func<IEnumerable<(TileCoord Corner, int Mail)>> Headquarters = () => Array.Empty<(TileCoord, int)>();
        /// <summary>Set by the game: how much of the acceptance of a cargo a headquarters tile adds, in eighths.</summary>
        internal Func<TileCoord, string, int> HeadquartersAccepts = (tile, cargo) => 0;
        public IReadOnlyList<Industry> Industries => industries;
        public IReadOnlyList<CargoStation> Stations => stations;
        /// <summary>Changes in production and closures, newest last.</summary>
        public IReadOnlyList<string> News => news;

        public CargoNetwork(Content content, Func<TileCoord, int, int> housesNear, GameSettings settings)
        {
            Content = content;
            this.housesNear = housesNear;
            this.settings = settings;
            random = new GameRandom(settings.seed);
            ratingSeconds = untilRating = settings.periodSeconds;
            monthSeconds = untilMonth = 30f * settings.daySeconds;
        }

        internal void Add(IndustryType type, TileCoord tile, IReadOnlyList<TileCoord> shape)
        {
            var industry = new Industry(type, tile, shape);
            // As in OpenTTD, in the original economy every new industry starts at its usual rate.
            if (settings.economyType != OriginalEconomy) industry.RandomiseRate(random);
            Stand(industry);
        }

        private readonly List<Industry> closing = new List<Industry>();

        /// <summary>Industries that have announced closing since this was last called.</summary>
        internal List<Industry> TakeClosing()
        {
            var result = new List<Industry>(closing);
            closing.Clear();
            return result;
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
            station.MayLoad = () => MayReceive(station);
            stations.Add(station);
            return station;
        }

        public CargoStation StationAt(TileCoord tile) => stations.Find(s => s.Tile.Equals(tile));

        /// <summary>The cargo there is most of at a station, or null if nothing waits.</summary>
        internal string MostWaiting(CargoStation station)
        {
            string best = null;
            int most = 0;
            foreach (var type in Content.cargo)
            {
                int waiting = station.Waiting(type.id);
                if (waiting <= most) continue;
                most = waiting;
                best = type.id;
            }
            return best;
        }

        /// <summary>Whether anything in reach of the station, an industry or a house, makes this cargo.</summary>
        public bool Supplies(CargoStation station, string cargoId)
        {
            foreach (var industry in Near(station))
            {
                foreach (var output in industry.Type.Outputs)
                {
                    if (output == cargoId) return true;
                }
            }
            if ((Content.Cargo(cargoId)?.perHouse ?? 0) <= 0) return false;
            foreach (var tile in station.Catchment)
            {
                if (housesNear(tile, 0) > 0) return true;
            }
            return false;
        }

        /// <summary>A station that is pulled down takes what was waiting there with it.</summary>
        internal void Remove(CargoStation station)
        {
            station.Leave();
            stations.Remove(station);
        }

        /// <summary>The industries within a station's reach.</summary>
        public IEnumerable<Industry> Near(CargoStation station)
        {
            foreach (var industry in industries)
            {
                if (station.Reaches(industry)) yield return industry;
            }
        }

        /// <summary>Whether cargo can be delivered to this station, to an industry or to a town.</summary>
        public bool Accepts(CargoStation station, string cargoId)
        {
            foreach (var industry in Near(station))
            {
                if (industry.Accepts(cargoId)) return true;
            }
            return TownAccepts(station, cargoId);
        }

        /// <summary>Hands cargo over at a station. Returns how many units were taken.</summary>
        public int Deliver(CargoStation station, string cargoId, int amount)
        {
            if (amount > 0) station.Unloaded();
            foreach (var industry in Near(station))
            {
                if (!industry.Accepts(cargoId)) continue;
                industry.Receive(amount);
                return amount;
            }
            if (!TownAccepts(station, cargoId)) return 0;
            if (amount > 0) TownSupplied(station.Tile, cargoId);
            return amount;
        }
        internal void Remove(Industry industry) => TakeAway(industry);

        public Industry At(TileCoord tile) => industryTiles.TryGetValue(tile, out var industry) ? industry : null;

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
            // Where there are more industries than tiles in reach, look at the tiles instead.
            if (industries.Count > (reach * 2 + 1) * (reach * 2 + 1))
            {
                for (int y = -reach; y <= reach; y++)
                {
                    for (int x = -reach; x <= reach; x++)
                    {
                        if (At(tile.Offset(x, y))?.Accepts(cargoId) == true) return true;
                    }
                }
            }
            else
            {
                foreach (var industry in Near(tile, reach))
                {
                    if (industry.Accepts(cargoId)) return true;
                }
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
            foreach (var station in stations)
            {
                if (station.IsFirst) station.Age(seconds);
            }

            untilRating -= seconds;
            if (untilRating <= 0f)
            {
                untilRating += ratingSeconds;
                foreach (var station in stations)
                {
                    if (station.IsFirst) station.UpdateRatings(random, RatingBonus?.Invoke(station.Tile) ?? 0, settings.perfectRatings);
                }
            }

            float before = 1f - untilMonth / monthSeconds;
            untilMonth -= seconds;
            if (untilMonth <= 0f)
            {
                IndustryDays(before, 1f);
                untilMonth += monthSeconds;
                EndMonth();
                IndustryDays(0f, 1f - untilMonth / monthSeconds);
            }
            else IndustryDays(before, 1f - untilMonth / monthSeconds);

            untilProduction -= seconds;
            if (untilProduction <= 0f)
            {
                untilProduction += ProductionSeconds;
                foreach (var industry in industries)
                {
                    Send(industry, industry.Type.produces, industry.Produce(ScaleIndustry));
                    Send(industry, industry.Type.producesAlso, industry.ProduceAlso(ScaleIndustry));
                }
                SendTownCargo();
                SendHeadquartersMail();
            }
        }

        /// <summary>
        /// Shares a batch between the stations in reach that have been visited. How much arrives
        /// depends on the best rating; the split depends on each rating. With no station, it is lost.
        /// </summary>
        private void Send(Industry industry, string cargoId, int amount)
        {
            if (amount == 0) return;
            if (InRecession()) amount = (amount + 1) / 2;

            int best = 0, sum = 0;
            foreach (var station in stations)
            {
                if (!Takes(station, industry, cargoId)) continue;
                best = Math.Max(best, station.Rating(cargoId));
                sum += station.Rating(cargoId);
            }
            if (sum == 0)
            {
                industry.NoteLeft(cargoId, 1f);
                return;
            }

            int total = amount * (best + 1);
            int sent = 0;
            foreach (var station in stations)
            {
                if (!Takes(station, industry, cargoId)) continue;
                int share = total * station.Rating(cargoId) / sum;
                station.Supply(cargoId, share);
                industry.Sent(cargoId, share / 256);
                sent += share;
            }
            industry.NoteLeft(cargoId, Math.Max(0f, 1f - sent / (256f * amount)));
        }

        /// <summary>
        /// Mail, and any other cargo that houses send, shared like an industry's batch between the
        /// stations that reach each house.
        /// </summary>
        private void SendTownCargo()
        {
            foreach (var type in Content.cargo)
            {
                if (type.perHouse <= 0) continue;
                HousesSent(type);
                var serving = stations.FindAll(s => s.IsFirst && s.Serves(type.id) && s.Rating(type.id) > 0 && MayReceive(s));
                if (serving.Count == 0) continue;

                // A house within reach of several stations is counted once, and split between them.
                var reaching = new Dictionary<TileCoord, List<CargoStation>>();
                var order = new List<TileCoord>();
                foreach (var station in serving)
                {
                    foreach (var house in station.Catchment)
                    {
                        if (housesNear(house, 0) == 0 || !MovedIn(house)) continue;
                        if (!reaching.TryGetValue(house, out var list))
                        {
                            reaching.Add(house, list = new List<CargoStation>());
                            order.Add(house);
                        }
                        list.Add(station);
                    }
                }

                var shares = new Dictionary<CargoStation, int>();
                foreach (var house in order)
                {
                    int best = 0, sum = 0;
                    foreach (var station in reaching[house])
                    {
                        best = Math.Max(best, station.Rating(type.id));
                        sum += station.Rating(type.id);
                    }
                    int total = (int)(type.perHouse * HouseSends(house) * (settings.townCargoScale / 100f) * (best + 1) / 256);
                    if (InRecession()) total = (total + 1) / 2;
                    foreach (var station in reaching[house])
                    {
                        shares.TryGetValue(station, out int share);
                        shares[station] = share + total * station.Rating(type.id) / sum;
                    }
                    HouseCarried(house, type, total);
                }
                foreach (var station in serving)
                {
                    if (shares.TryGetValue(station, out int share)) station.Supply(type.id, share);
                }
            }
        }

        private void SendHeadquartersMail()
        {
            const string mail = "mail";
            if (Content.Cargo(mail) == null) return;
            foreach (var (corner, amount) in Headquarters())
            {
                var serving = stations.FindAll(s => s.IsFirst && s.Serves(mail) && s.Rating(mail) > 0 && MayReceive(s)
                    && Simulation.HeadquartersTiles(corner).Any(tile => s.Catchment.Contains(tile)));
                int best = 0, sum = 0;
                foreach (var station in serving)
                {
                    best = Math.Max(best, station.Rating(mail));
                    sum += station.Rating(mail);
                }
                if (sum == 0) continue;
                int total = (InRecession() ? amount / 2 : amount) * (best + 1) / 256;
                foreach (var station in serving) station.Supply(mail, total * station.Rating(mail) / sum);
            }
        }

        /// <summary>Months finished since this was last called.</summary>
        internal int TakeMonths()
        {
            int result = months;
            months = 0;
            return result;
        }

        internal void Announce(string text, NewsKind kind = NewsKind.Industry, TileCoord? tile = null)
        {
            about[news.Count] = (kind, tile);
            news.Add(text);
            Announced?.Invoke();
        }

        /// <summary>Told of each line, so that it is collected at once and what it is about is never left to be saved.</summary>
        internal Action Announced;

        /// <summary>
        /// What each line of news is about and where. Not saved, as every line is collected in the step it is written.
        /// </summary>
        private readonly Dictionary<int, (NewsKind, TileCoord?)> about = new Dictionary<int, (NewsKind, TileCoord?)>();

        internal (NewsKind, TileCoord?) About(int line) => about.Remove(line, out var found) ? found : (NewsKind.Industry, null);

        /// <summary>The name of the town nearest a place, or null.</summary>
        internal Func<TileCoord, string> TownNear = _ => null;

        private string Named(Industry industry)
        {
            var town = TownNear(industry.Tile);
            var name = industry.Type.name.ToLowerInvariant();
            return town == null ? name : $"{name} near {town}";
        }

        /// <summary>
        /// A batch at the game's industry cargo amount. What is left over after the division
        /// becomes one more unit by chance, so that a small batch is not always rounded away.
        /// </summary>
        private int ScaleIndustry(int amount)
        {
            int percent = settings.industryCargoScale;
            return percent == 100 || amount <= 0 ? amount : (amount * percent + random.Next(100)) / 100;
        }

        private void EndMonth()
        {
            months++;
            foreach (var industry in industries)
            {
                industry.Figures.Close();
                industry.CloseMonth();
            }
        }

        /// <summary>
        /// Where in the month an industry has its day, from 0 to 1. It comes from where it stands, so
        /// that it stays the same through saves, and changes and their news are spread over the month.
        /// </summary>
        private static float DayOf(Industry industry) =>
            (unchecked((uint)(industry.Tile.X * 73856093) ^ (uint)(industry.Tile.Y * 19349663)) >> 7) % 1000 / 1000f;

        /// <summary>Gives the industries whose day falls in this part of the month their monthly change.</summary>
        private void IndustryDays(float from, float to)
        {
            List<Industry> due = null;
            foreach (var industry in industries)
            {
                float day = DayOf(industry);
                if (day >= from && day < to) (due ??= new List<Industry>()).Add(industry);
            }
            if (due == null) return;
            foreach (var industry in due)
            {
                if (industry.Closing)
                {
                    TakeAway(industry);
                    closed.Add(industry);
                    Announce($"The {Named(industry)} has closed.", NewsKind.Industry, industry.Tile);
                    continue;
                }
                int before = industry.Rate;
                if (!industry.Change(random, settings.economyType == SmoothEconomy)
                    || settings.economyType == OriginalEconomy && random.NextDouble() * industries.Count < OriginalChanges
                        && !industry.ChangeAsOriginal(random)) Close(industry);
                else ReportChange(industry, before);
            }
        }

        // As in OpenTTD, a month's warning comes before it goes.
        private void Close(Industry industry)
        {
            industry.AnnounceClosure();
            closing.Add(industry);
        }

        private void ReportChange(Industry industry, int before)
        {
            // As OpenTTD by default: only changes of a tenth or more, and only where a station could serve it.
            int change = industry.Rate - before;
            if (change == 0 || Math.Abs(change) * 10 < before || !stations.Any(s => s.IsFirst && s.Reaches(industry))) return;
            int percent = before == 0 ? 100 : (int)Math.Round(Math.Abs(change) * 100.0 / before);
            Announce($"Production at the {Named(industry)} {(change > 0 ? "rose" : "fell")} by {percent}%.", NewsKind.Industry, industry.Tile);
        }

        private bool Takes(CargoStation station, Industry industry, string cargoId) =>
            station.IsFirst && MayReceive(station) && station.Serves(cargoId) && station.Rating(cargoId) > 0 && station.Reaches(industry);

        /// <summary>Whether an industry on any of these tiles, or the houses on them, accept cargo.</summary>
        internal bool AcceptsAmong(IReadOnlyList<TileCoord> tiles, string cargoId)
        {
            foreach (var tile in tiles)
            {
                if (At(tile)?.Accepts(cargoId) == true) return true;
            }
            return TownAccepts(tiles, cargoId);
        }

        private bool TownAccepts(CargoStation station, string cargoId) => TownAccepts(station.Catchment, cargoId);

        private bool TownAccepts(TileCoord tile, int reach, string cargoId) => TownAccepts(Square(tile, reach), cargoId);

        private static IEnumerable<TileCoord> Square(TileCoord centre, int reach)
        {
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++) yield return centre.Offset(x, y);
            }
        }

        /// <summary>
        /// Enough houses, or for mail and goods, as in OpenTTD, enough eighths of acceptance
        /// among the houses in reach to make a whole.
        /// </summary>
        private bool TownAccepts(IEnumerable<TileCoord> tiles, string cargoId)
        {
            int needed = Content.Cargo(cargoId)?.townHousesNeeded ?? 0;
            if (needed <= 0) return false;
            int houses = 0, eighths = 0;
            foreach (var tile in tiles)
            {
                eighths += HeadquartersAccepts(tile, cargoId);
                if (housesNear(tile, 0) == 0) continue;
                int accepts = HouseAccepts(tile, cargoId);
                if (accepts < 0) houses++;
                else eighths += accepts;
            }
            return houses >= needed || eighths >= 8;
        }
    }
}
