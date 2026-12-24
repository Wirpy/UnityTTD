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

    /// <summary>One vehicle behind the engine: a passenger carriage, or a wagon for one cargo.</summary>
    public partial class Wagon
    {
        /// <summary>The cargo it carries. Empty for a passenger carriage.</summary>
        public string CargoId { get; }
        /// <summary>What is aboard. A passenger carriage's people are counted by its train.</summary>
        internal readonly List<CargoPacket> Aboard = new List<CargoPacket>();
        /// <summary>Units of cargo aboard.</summary>
        public int Load => (int)CargoPacket.Total(Aboard);
        internal bool Unloading;
        /// <summary>Set when cargo was put off to wait on this call, so it is not taken straight back.</summary>
        internal bool Transferred;

        public bool IsCarriage => CargoId.Length == 0;

        internal Wagon(string cargoId) => CargoId = cargoId ?? "";
    }

    /// <summary>
    /// An engine and its carriages and wagons. It works through its orders, holding the track it stands on
    /// and the path it has reserved ahead, so that no other train can use them.
    /// </summary>
    public partial class Train : IHasOrders
    {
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
        /// <summary>How fast it is going while it runs, in tiles a second. Climbs take it down.</summary>
        internal float Pace;
        /// <summary>Set when the player has told it to pass the next signal whatever it shows.</summary>
        internal bool Forced;
        /// <summary>Set while it may be on track that another train has too.</summary>
        internal bool Reckless;
        /// <summary>Set while off to a depot only to be serviced.</summary>
        internal bool Servicing;
        /// <summary>How much longer a wreck stays.</summary>
        internal float Wreck;
        /// <summary>Set when the player has sent the train to a depot to stop there.</summary>
        internal TileCoord? HeadingToDepot;

        public EngineType Engine { get; internal set; }
        /// <summary>The carriages and wagons, from the engine backwards.</summary>
        public IReadOnlyList<Wagon> Wagons => wagons;
        private readonly List<Wagon> wagons;
        /// <summary>How many carriages and wagons it has.</summary>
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
        public int Cars => 1 + Carriages;
        public float Length => Cars * CarLength;
        /// <summary>Price when new.</summary>
        public int Price { get; internal set; }

        internal Train(EngineType engine, IEnumerable<string> cargo, int price, TileCoord depot)
        {
            Engine = engine;
            wagons = new List<Wagon>();
            foreach (var id in cargo) wagons.Add(new Wagon(id));
            Price = price;
            Depot = depot;
        }

        internal void Refit(IReadOnlyList<string> cargo, int carriageCapacity)
        {
            for (int i = 0; i < wagons.Count; i++)
            {
                if ((cargo[i] ?? "") != wagons[i].CargoId) wagons[i] = new Wagon(cargo[i]);
            }
            // Those who no longer have a seat leave.
            float standing = CargoPacket.Total(Riding) - PassengerCarriages * carriageCapacity;
            if (standing > 0f) CargoPacket.Move(Riding, null, standing);
        }

        public int AgeYears(GameSettings settings) => (int)(Age / (settings.daySeconds * 365f));

        /// <summary>Whether the train stands on this tile or has reserved it.</summary>
        public bool Uses(TileCoord tile) => Path.Exists(leg => leg.Span == null && leg.Tile.Equals(tile));

        /// <summary>Whether the train has yet to pass this tile, going this way, on the path it has reserved.</summary>
        public bool WillPass(TileCoord tile, Side going)
        {
            for (int i = Math.Max(0, (int)(Head + 0.5f)); i < Path.Count; i++)
            {
                if (Path[i].Span == null && Path[i].Out == going && Path[i].Tile.Equals(tile)) return true;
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
                if (Path[i].Span == null && Path[i].Tile.Equals(tile)) return true;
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
            for (int i = 0; i < Path.Count; i++) Path[i] = new RailLeg(Path[i].Tile, Path[i].Out, Path[i].In, Path[i].Span);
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
