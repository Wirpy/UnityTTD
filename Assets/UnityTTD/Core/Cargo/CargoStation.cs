using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The cargo side of any stop (truck stop, and later rail station or dock): what is waiting
    /// there and how well the station is rated. Make one with CargoNetwork.AddStation.
    /// </summary>
    public partial class CargoStation
    {
        private const int ForgetAfterPeriods = 255;
        private const int MostWaiting = 4096;

        private class Goods
        {
            public int Waiting;
            public int Fraction;
            public float AgeSeconds;
            public int Rating = StationRating.Initial;
            /// <summary>Set once a vehicle has tried to load here. Until then nothing is sent here.</summary>
            public bool Served;
            public int PeriodsSincePickup;
            public float VehicleAgeYears;
            /// <summary>Cargo put off here to wait for another vehicle, on top of Waiting.</summary>
            public List<CargoPacket> Transfers = new List<CargoPacket>();
            public int VehicleSpeed;
            /// <summary>Whether the vehicle that loaded last was a ship.</summary>
            public bool ByShip;
            /// <summary>By month: waiting at its end, and picked up.</summary>
            public MonthLog History = new MonthLog(2);
        }

        /// <summary>
        /// What the parts of one station have in common: truck stops, platforms, docks and airports
        /// built side by side share their waiting cargo and ratings.
        /// </summary>
        private sealed class Shared
        {
            public readonly Dictionary<string, Goods> Goods = new Dictionary<string, Goods>();
            public readonly List<CargoStation> Parts = new List<CargoStation>();
            public int PeriodsSinceUnload = ForgetAfterPeriods;
            public string Name;
            public TileCoord? NamePlace;
            /// <summary>The cargo it was last seen to accept, to tell of changes. Null until looked at.</summary>
            public string Accepted;
        }

        private Shared shared = new Shared();
        private Dictionary<string, Goods> goods => shared.Goods;

        /// <summary>Stands for the whole station: the tile of its oldest part.</summary>
        public TileCoord Place => shared.Parts[0].Tile;
        /// <summary>The name the player gave the station, or null.</summary>
        public string CustomName { get => shared.Name; internal set => shared.Name = value; }
        internal TileCoord? NamePlace { get => shared.NamePlace; set => shared.NamePlace = value; }
        /// <summary>Whether it is the oldest part, which acts for the whole station where it must count once.</summary>
        internal bool IsFirst => shared.Parts[0] == this;
        internal string Accepted { get => shared.Accepted; set => shared.Accepted = value; }
        public bool SameStationAs(CargoStation other) => shared == other.shared;
        /// <summary>The same object for all parts of one station, to group them by.</summary>
        public object Whole => shared;

        /// <summary>Makes this part, and any already joined to it, part of another station.</summary>
        internal void Join(CargoStation existing)
        {
            if (shared == existing.shared) return;
            var mine = shared;
            var theirs = existing.shared;
            foreach (var pair in mine.Goods)
            {
                if (!theirs.Goods.TryGetValue(pair.Key, out var g))
                {
                    theirs.Goods.Add(pair.Key, pair.Value);
                    continue;
                }
                g.Waiting = Math.Min(MostWaiting, g.Waiting + pair.Value.Waiting);
                g.Served |= pair.Value.Served;
                g.ByShip |= pair.Value.ByShip;
                g.Transfers.AddRange(pair.Value.Transfers);
                g.History.Absorb(pair.Value.History);
            }
            theirs.Name ??= mine.Name;
            theirs.NamePlace ??= mine.NamePlace;
            theirs.PeriodsSinceUnload = Math.Min(theirs.PeriodsSinceUnload, mine.PeriodsSinceUnload);
            foreach (var part in mine.Parts)
            {
                part.shared = theirs;
                theirs.Parts.Add(part);
            }
        }

        /// <summary>Takes this part away from its station, which the others keep.</summary>
        internal void Leave()
        {
            if (shared.Parts.Count > 1) shared.Parts.Remove(this);
        }

        /// <summary>Where it is, which payment measures distances from.</summary>
        public TileCoord Tile { get; private set; }
        public int Reach { get; }
        /// <summary>The corners of the ground it stands on: one tile, or all of a train station.</summary>
        public TileCoord Low { get; private set; }
        public TileCoord High { get; private set; }

        internal CargoStation(TileCoord tile, int reach)
        {
            Tile = Low = High = tile;
            Reach = reach;
            shared.Parts.Add(this);
        }

        /// <summary>Takes in another tile of the station, widening what it reaches.</summary>
        internal void Cover(TileCoord tile)
        {
            Low = new TileCoord(Math.Min(Low.X, tile.X), Math.Min(Low.Y, tile.Y));
            High = new TileCoord(Math.Max(High.X, tile.X), Math.Max(High.Y, tile.Y));
        }

        /// <summary>Takes in exactly these tiles, after part of the station has been pulled down.</summary>
        internal void Recover(IEnumerable<TileCoord> tiles)
        {
            bool first = true, kept = false;
            var start = Tile;
            foreach (var tile in tiles)
            {
                if (first) Low = High = start = tile;
                first = false;
                kept |= tile.Equals(Tile);
                Cover(tile);
            }
            if (!kept) Tile = start;
        }

        /// <summary>After a disaster: the cargo waiting is lost and every rating collapses.</summary>
        internal void Wipe()
        {
            foreach (var g in goods.Values)
            {
                g.Waiting = 0;
                g.Transfers.Clear();
                g.Rating = 1;
            }
        }

        /// <summary>Every tile close enough to use the station. Some may be off the map.</summary>
        public IEnumerable<TileCoord> Catchment
        {
            get
            {
                if (shared.Parts.Count == 1) return Around;
                var seen = new HashSet<TileCoord>();
                var tiles = new List<TileCoord>();
                foreach (var part in shared.Parts)
                {
                    foreach (var tile in part.Around)
                    {
                        if (seen.Add(tile)) tiles.Add(tile);
                    }
                }
                return tiles;
            }
        }

        private IEnumerable<TileCoord> Around
        {
            get
            {
                for (int y = Low.Y - Reach; y <= High.Y + Reach; y++)
                {
                    for (int x = Low.X - Reach; x <= High.X + Reach; x++) yield return new TileCoord(x, y);
                }
            }
        }

        public bool Reaches(Industry industry) => shared.Parts.Exists(part => part.Touches(industry));

        private bool Touches(Industry industry)
        {
            foreach (var cell in industry.Cells)
            {
                if (cell.X >= Low.X - Reach && cell.X <= High.X + Reach && cell.Y >= Low.Y - Reach && cell.Y <= High.Y + Reach) return true;
            }
            return false;
        }

        public int Waiting(string cargoId) =>
            goods.TryGetValue(cargoId, out var g) ? g.Waiting + (int)CargoPacket.Total(g.Transfers) : 0;

        /// <summary>0 to 255, as for bus stops. Better rated stations are sent more of what is produced nearby.</summary>
        public int Rating(string cargoId) => goods.TryGetValue(cargoId, out var g) ? g.Rating : StationRating.Initial;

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

        /// <summary>False while another company holds the town's transport rights.</summary>
        internal Func<bool> MayLoad = () => true;

        /// <summary>
        /// A vehicle collects up to this many units. Returns how many it got, and how old they are.
        /// Call it even when nothing is waiting, so the station counts as visited.
        /// </summary>
        public int Load(string cargoId, int most, float vehicleAgeYears, out float ageSeconds, int vehicleSpeed = 0)
        {
            var g = Entry(cargoId);
            g.Served = true;
            g.PeriodsSincePickup = 0;
            g.VehicleAgeYears = vehicleAgeYears;
            g.VehicleSpeed = vehicleSpeed;
            g.ByShip = false;
            if (!MayLoad()) { ageSeconds = 0f; return 0; }

            int taken = Math.Max(0, Math.Min(most, g.Waiting));
            g.Waiting -= taken;
            g.History.Add(1, taken);
            ageSeconds = g.AgeSeconds;
            return taken;
        }

        /// <summary>
        /// A vehicle collects up to this many units into its packets: first what another vehicle
        /// put off here, then what was made nearby. Returns how many it got.
        /// </summary>
        internal int Load(string cargoId, List<CargoPacket> aboard, int most, float vehicleAgeYears, bool transfersToo, int vehicleSpeed = 0,
            Func<CargoPacket, bool> boards = null)
        {
            var g = Entry(cargoId);
            int moved = transfersToo && MayLoad() ? (int)CargoPacket.Move(g.Transfers, aboard, Math.Max(0, most), boards) : 0;
            g.History.Add(1, moved);
            int fresh = Load(cargoId, most - moved, vehicleAgeYears, out float age, vehicleSpeed);
            CargoPacket.Add(aboard, fresh, Place, age);
            return moved + fresh;
        }

        /// <summary>Call after a ship has loaded, for the longer wait this cargo then puts up with.</summary>
        internal void CalledByShip(string cargoId) => Entry(cargoId).ByShip = true;

        internal IReadOnlyList<CargoPacket> Transfers(string cargoId) =>
            goods.TryGetValue(cargoId, out var g) ? g.Transfers : (IReadOnlyList<CargoPacket>)Array.Empty<CargoPacket>();

        internal delegate void Chooser(List<CargoPacket> waiting, ref float fresh, float freshSeconds);

        /// <summary>Lets what waits here pick destinations. It all waits as packets from then on.</summary>
        internal void ChooseDestinations(string cargoId, Chooser choose)
        {
            var g = Entry(cargoId);
            float fresh = g.Waiting;
            choose(g.Transfers, ref fresh, g.AgeSeconds);
            g.Waiting = (int)fresh;
        }

        internal void Unbind(string cargoId)
        {
            if (!goods.TryGetValue(cargoId, out var g)) return;
            foreach (var packet in g.Transfers) packet.Bound = false;
        }

        /// <summary>Cargo put off by a vehicle, to wait here for another.</summary>
        internal void Receive(string cargoId, CargoPacket packet)
        {
            var g = Entry(cargoId);
            g.Served = true;
            CargoPacket.Add(g.Transfers, packet.Units, packet.Origin, packet.Seconds, packet.Bound ? packet.Destination : (TileCoord?)null, packet.FeederShare);
        }

        /// <summary>What waited and was picked up, month by month, or null for a cargo never seen here.</summary>
        public MonthLog HistoryOf(string cargoId) => goods.TryGetValue(cargoId, out var g) ? g.History : null;

        /// <summary>Call once a month for each station, not for each of its parts.</summary>
        internal void CloseMonth()
        {
            foreach (var pair in goods)
            {
                pair.Value.History.Set(0, Waiting(pair.Key));
                pair.Value.History.Close();
            }
        }

        /// <summary>Lowers every rating, as after an accident nearby.</summary>
        internal void Punish(int points)
        {
            foreach (var g in goods.Values) g.Rating = Math.Max(0, g.Rating - points);
        }

        internal void Unloaded() => shared.PeriodsSinceUnload = 0;

        /// <summary>Whether a vehicle has loaded or unloaded here in the last so many rating periods.</summary>
        internal bool UsedWithin(int periods)
        {
            if (shared.PeriodsSinceUnload < periods) return true;
            foreach (var g in goods.Values)
            {
                if (g.Served && g.PeriodsSincePickup < periods) return true;
            }
            return false;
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
                CargoPacket.Age(g.Transfers, seconds);
            }
        }

        /// <summary>Moves each rating a little towards what the service deserves, and loses neglected cargo.</summary>
        internal void UpdateRatings(Random random, int bonus = 0, bool perfect = false)
        {
            if (shared.PeriodsSinceUnload < ForgetAfterPeriods) shared.PeriodsSinceUnload++;
            foreach (var g in goods.Values)
            {
                if (!g.Served) continue;

                if (++g.PeriodsSincePickup >= ForgetAfterPeriods)
                {
                    g.Served = false;
                    g.Waiting = 0;
                    g.Transfers.Clear();
                    continue;
                }

                int bound = 0;
                foreach (var packet in g.Transfers)
                {
                    if (packet.Bound) bound += (int)packet.Units;
                }
                int waiting = g.Waiting + bound;
                g.Rating = perfect ? StationRating.Maximum
                    : StationRating.Next(g.Rating, g.PeriodsSincePickup, waiting, (int)g.VehicleAgeYears, g.VehicleSpeed, bonus, g.ByShip);

                int lost = 0;
                if (g.Rating <= 64 && waiting >= 100) lost += 1 + random.Next(waiting < 200 ? 8 : 32);
                if (g.Rating <= 127 && waiting > lost && g.Rating <= random.Next(128)) lost += 1 + random.Next(4);
                int fresh = Math.Min(lost, g.Waiting);
                g.Waiting -= fresh;
                if (bound > 0) CargoPacket.Move(g.Transfers, null, lost - fresh, p => p.Bound);
            }
        }

        /// <summary>Advertising lifts each rating for a while.</summary>
        internal void Boost(int amount)
        {
            foreach (var g in goods.Values)
            {
                if (g.Served) g.Rating = Math.Min(StationRating.Maximum, g.Rating + amount);
            }
        }

        internal void Disgrace()
        {
            foreach (var g in goods.Values) g.Rating = 0;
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
