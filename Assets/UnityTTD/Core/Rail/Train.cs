using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum TrainState
    {
        InDepot,
        Running,
        /// <summary>Loading at a station.</summary>
        Loading,
        /// <summary>Held at a signal or station until the track ahead is free.</summary>
        Waiting,
        /// <summary>Stopped by the player, or with nowhere it can go.</summary>
        Stopped,
        /// <summary>Wrecked. It blocks the line until it has been cleared away.</summary>
        Crashed,
    }

    /// <summary>
    /// One vehicle behind the leading engine, or one left loose in a depot: a passenger carriage,
    /// a wagon for one cargo, or a further engine.
    /// </summary>
    public partial class Wagon
    {
        /// <summary>The cargo it carries. Empty for a passenger carriage and for an engine.</summary>
        public string CargoId { get; internal set; }
        /// <summary>Set if this is an engine, and null for a carriage or wagon.</summary>
        public EngineType Engine { get; internal set; }
        /// <summary>Price when new.</summary>
        public int Price { get; internal set; }
        /// <summary>Seconds since it was bought.</summary>
        internal float Age;
        /// <summary>What is aboard. A passenger carriage's people are counted by its train.</summary>
        internal readonly List<CargoPacket> Aboard = new List<CargoPacket>();
        /// <summary>Units of cargo aboard.</summary>
        public int Load => (int)CargoPacket.Total(Aboard);
        internal bool Unloading;
        /// <summary>Set when cargo was put off to wait on this call, so it is not taken straight back.</summary>
        internal bool Transferred;

        public bool IsEngine => Engine != null;
        /// <summary>Set while it has been turned to face the other way in a depot.</summary>
        public bool Flipped { get; internal set; }
        public bool IsCarriage => Engine == null && CargoId.Length == 0;

        internal Wagon(string cargoId, int price = 0) : this(null, cargoId, price)
        {
        }

        internal Wagon(EngineType engine, string cargoId, int price)
        {
            Engine = engine;
            CargoId = cargoId ?? "";
            Price = price;
        }
    }

    /// <summary>
    /// Engines, carriages and wagons in any mix, led by an engine. It works through its orders, holding the track it stands on
    /// and the path it has reserved ahead, so that no other train can use them.
    /// </summary>
    public partial class Train : IHasOrders
    {
        /// <summary>Everything it has been credited with for handing cargo on, for the sum shown on the map.</summary>
        public double HandedOnTotal { get; private set; }

        internal double HandedOn(double share)
        {
            HandedOnTotal += share;
            return share;
        }

        /// <summary>Each vehicle is half a tile long, as in OpenTTD.</summary>
        public const float CarLength = 0.5f;

        /// <summary>From behind the train to the end of the reserved path, one tile each.</summary>
        internal readonly List<RailLeg> Path = new List<RailLeg>();
        /// <summary>Where the front of the engine is, in tiles along the path.</summary>
        /// <summary>Stays the same while the train exists. Commands name trains by it.</summary>
        public int Id { get; internal set; }
        /// <summary>The id of the company that owns it.</summary>
        public int Owner { get; internal set; }
        internal float Head;
        internal float Age;
        internal float UntilLoad;
        internal readonly List<CargoPacket> Riding = new List<CargoPacket>();
        /// <summary>Set when people were put off to wait on this call.</summary>
        internal bool Transferred;
        internal readonly Upkeep Upkeep = new Upkeep();
        /// <summary>How fast it is going, in tiles a second. It starts from 0 and climbs and bends take it down.</summary>
        internal float Pace;
        /// <summary>Set when the player has told it to pass the next signal whatever it shows.</summary>
        internal bool Forced;
        /// <summary>Set while it may be on track that another train has too.</summary>
        internal bool Reckless;
        /// <summary>How long it has stood waiting for the way ahead.</summary>
        internal float StuckSeconds;
        /// <summary>Set while it cannot leave its depot because other trains hold the way.</summary>
        internal bool Held;
        /// <summary>Set from turning back out of a jam, or losing its way, until it finds it again.</summary>
        internal bool BackingOff;
        /// <summary>Set while off to a depot only to be serviced.</summary>
        internal bool Servicing;
        /// <summary>How much longer a wreck stays.</summary>
        internal float Wreck;
        /// <summary>Set when the player has sent the train to a depot to stop there.</summary>
        internal TileCoord? HeadingToDepot;
        /// <summary>On its way to a depot, by order of the player or to be serviced.</summary>
        public bool OnWayToDepot => HeadingToDepot.HasValue;
        /// <summary>Started, but kept in its depot by other trains on the way out.</summary>
        public bool HeldInDepot => Held && Started && State == TrainState.InDepot;

        /// <summary>The leading engine.</summary>
        public EngineType Engine { get; internal set; }
        /// <summary>What the leading engine cost when new.</summary>
        internal int LeadPrice;
        /// <summary>Whether the leading engine faces backwards.</summary>
        public bool LeadFlipped { get; internal set; }
        /// <summary>Everything behind the leading engine, from the front backwards.</summary>
        public IReadOnlyList<Wagon> Wagons => wagons;
        private readonly List<Wagon> wagons;
        /// <summary>How many vehicles follow the leading engine, further engines included.</summary>
        public int Carriages => wagons.Count;
        /// <summary>How many of them carry passengers.</summary>
        public int PassengerCarriages => wagons.FindAll(w => w.IsCarriage).Count;
        public OrderList Orders { get; } = new OrderList();
        /// <summary>A tile of the station last called at, so it is not called at twice in passing.</summary>
        internal TileCoord? CalledAt;
        /// <summary>Set while calling at a station that is only on the way to the order's.</summary>
        internal bool OnTheWayCall;
        public TrainState State { get; internal set; } = TrainState.InDepot;
        /// <summary>Whether the player has started the train.</summary>
        public bool Started { get; internal set; }
        /// <summary>The depot the train is in, while <see cref="State"/> says it is in one.</summary>
        public TileCoord Depot { get; internal set; }
        public int Passengers => (int)CargoPacket.Total(Riding);
        public bool BrokenDown => Upkeep.BrokenDown;
        /// <summary>0 to 100. Falls with use; a visit to a depot restores it.</summary>
        public int ReliabilityPercent => Upkeep.ReliabilityPercent;
        /// <summary>How many vehicles it is made of, a two-headed engine counting once.</summary>
        public int Cars => 1 + Carriages;
        /// <summary>How many pieces stand on the track: the vehicles, and the far end of each two-headed engine.</summary>
        public int Units
        {
            get
            {
                int units = Cars;
                foreach (var engine in Engines)
                {
                    if (engine.dualHeaded) units++;
                }
                return units;
            }
        }
        public float Length => Units * CarLength;

        /// <summary>The far ends of the two-headed engines, which stand last in the train, the leading engine's at the very back.</summary>
        public IEnumerable<EngineType> RearHeads
        {
            get
            {
                for (int i = wagons.Count - 1; i >= 0; i--)
                {
                    if (wagons[i].IsEngine && wagons[i].Engine.dualHeaded) yield return wagons[i].Engine;
                }
                if (Engine.dualHeaded) yield return Engine;
            }
        }

        /// <summary>Mail carried by the engines themselves, as an SH '125' does.</summary>
        internal readonly Wagon EngineMail = new Wagon("mail");

        /// <summary>Seats in the engines.</summary>
        public int EngineSeats
        {
            get
            {
                int seats = 0;
                foreach (var engine in Engines) seats += engine.passengers;
                return seats;
            }
        }

        /// <summary>Bags of mail its engines have room for.</summary>
        public int EngineMailRoom
        {
            get
            {
                int room = 0;
                foreach (var engine in Engines) room += engine.mail;
                return room;
            }
        }

        /// <summary>Bags of mail its engines have aboard.</summary>
        public int EngineMailLoad => EngineMail.Load;
        /// <summary>Price when new of all its vehicles together.</summary>
        public int Price
        {
            get
            {
                int price = LeadPrice;
                foreach (var wagon in wagons) price += wagon.Price;
                return price;
            }
        }

        /// <summary>Every engine, the leading one first.</summary>
        public IEnumerable<EngineType> Engines
        {
            get
            {
                yield return Engine;
                foreach (var wagon in wagons)
                {
                    if (wagon.IsEngine) yield return wagon.Engine;
                }
            }
        }

        /// <summary>
        /// The kind of rail it needs. One engine for plain rail is enough to take electric
        /// engines along where there are no wires, as in OpenTTD.
        /// </summary>
        public RailType RailType
        {
            get
            {
                foreach (var engine in Engines)
                {
                    if (engine.railType == RailType.Rail) return RailType.Rail;
                }
                return Engine.railType;
            }
        }

        /// <summary>Its slowest engine sets how fast it may go, in tiles a second.</summary>
        public float TopSpeed
        {
            get
            {
                float speed = Engine.tilesPerSecond;
                foreach (var wagon in wagons)
                {
                    if (wagon.IsEngine) speed = Math.Min(speed, wagon.Engine.tilesPerSecond);
                }
                return speed;
            }
        }

        /// <summary>Horsepower on this kind of rail. An electric engine gives none without wires.</summary>
        public int PowerOn(RailType track)
        {
            int power = 0;
            foreach (var engine in Engines)
            {
                if (RailTypes.Runs(engine.railType, track)) power += engine.power;
            }
            return power;
        }

        /// <summary>
        /// The hardest its engines can pull on this rail, in kilonewtons: as in OpenTTD, a share of
        /// the weight that rests on the driven wheels, so wagons add nothing.
        /// </summary>
        public float TractiveEffortOn(RailType track)
        {
            float effort = 0f;
            foreach (var engine in Engines)
            {
                if (RailTypes.Runs(engine.railType, track)) effort += engine.weight * engine.tractiveEffort;
            }
            return effort * 9.8f / 256f;
        }

        internal Train(EngineType engine, int price, TileCoord depot)
        {
            Engine = engine;
            wagons = new List<Wagon>();
            LeadPrice = price;
            Depot = depot;
        }

        /// <summary>All its vehicles from the front, the leading engine as one of them.</summary>
        internal List<Wagon> Vehicles()
        {
            var vehicles = new List<Wagon> { new Wagon(Engine, "", LeadPrice) { Age = Age, Flipped = LeadFlipped } };
            vehicles.AddRange(wagons);
            return vehicles;
        }

        /// <summary>Puts it together from these vehicles. The first must be an engine.</summary>
        internal void Arrange(List<Wagon> vehicles)
        {
            Engine = vehicles[0].Engine;
            LeadPrice = vehicles[0].Price;
            Age = vehicles[0].Age;
            LeadFlipped = vehicles[0].Flipped;
            wagons.Clear();
            wagons.AddRange(vehicles.GetRange(1, vehicles.Count - 1));
        }

        internal void Add(Wagon wagon) => wagons.Add(wagon);

        /// <summary>Those who no longer have a seat leave.</summary>
        internal void TrimRiders(int seats)
        {
            float standing = CargoPacket.Total(Riding) - seats;
            if (standing > 0f) CargoPacket.Move(Riding, null, standing);
            float spare = CargoPacket.Total(EngineMail.Aboard) - EngineMailRoom;
            if (spare > 0f) CargoPacket.Move(EngineMail.Aboard, null, spare);
        }

        internal void Refit(IReadOnlyList<string> cargo)
        {
            for (int i = 0; i < wagons.Count; i++)
            {
                var wagon = wagons[i];
                if (wagon.IsEngine || (cargo[i] ?? "") == wagon.CargoId) continue;
                wagon.CargoId = cargo[i] ?? "";
                wagon.Aboard.Clear();
                wagon.Unloading = wagon.Transferred = false;
            }
        }

        public int AgeYears(GameSettings settings) => (int)(Age / (settings.daySeconds * 365f));

        /// <summary>Whether the train stands on this tile or has reserved it.</summary>
        public bool Uses(TileCoord tile) => Path.Exists(leg => leg.OnGround && leg.Tile.Equals(tile));

        /// <summary>Whether the train has yet to pass this tile, going this way, on the path it has reserved.</summary>
        public bool WillPass(TileCoord tile, Side going, FreeTrack free = null)
        {
            for (int i = Math.Max(0, (int)(Head + 0.5f)); i < Path.Count; i++)
            {
                if (Path[i].Span == null && Path[i].Free == free && Path[i].Out == going && Path[i].Tile.Equals(tile)) return true;
            }
            return false;
        }

        /// <summary>Whether the train is on this tile or about to reach it.</summary>
        internal bool IsNear(TileCoord tile, int tilesAhead)
        {
            int rear = Math.Max(0, (int)(Head - Length));
            int front = Math.Min(Path.Count - 1, (int)Head + tilesAhead);
            for (int i = rear; i <= front; i++)
            {
                if (Path[i].OnGround && Path[i].Tile.Equals(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// Where the middle of one car is: on a tile, this far (0 to 1) from the side it comes in
        /// by to the side it leaves by. Car 0 is the engine. False while the car is in a depot.
        /// </summary>
        public bool GetCar(int car, out RailLeg leg, out float fraction)
        {
            float at = Head - (car + 0.5f) * CarLength;
            leg = default;
            fraction = 0f;
            if (State == TrainState.InDepot || Path.Count == 0 || at < 0f) return false;
            int index = Math.Min(Path.Count - 1, (int)at);
            leg = Path[index];
            fraction = at - index;
            return true;
        }

        /// <summary>Turns the train round where it stands. The engine moves to the other end and leads.</summary>
        internal void Reverse()
        {
            // Drop what is reserved beyond the front.
            int front = Math.Min(Path.Count - 1, (int)Math.Ceiling(Head) - 1);
            Path.RemoveRange(front + 1, Path.Count - front - 1);
            float rear = Math.Max(0f, Head - Length);
            Head = Path.Count - rear;
            Path.Reverse();
            for (int i = 0; i < Path.Count; i++) Path[i] = Path[i].Backwards();
        }

        /// <summary>Lets go of the track the last car has left behind.</summary>
        internal void ReleaseBehind()
        {
            while (Path.Count > 1 && Head - Length >= 1f)
            {
                Path.RemoveAt(0);
                Head -= 1f;
            }
        }
    }
}
