using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Carries passengers between the bus stops in its orders.</summary>
    public partial class Bus : RoadVehicle
    {
        private readonly Func<TileCoord, BusStop> stopAt;
        private readonly List<CargoPacket> aboard = new List<CargoPacket>();
        private float untilLoad;
        private float age;
        /// <summary>Set when passengers were put off on this call, so they are not taken straight back.</summary>
        private bool transferred;

        /// <summary>What it was bought as. Trams have their own figures and ignore this.</summary>
        public RoadVehicleType Type { get; internal set; } = RoadVehicleType.FirstBus;

        public int Passengers => (int)CargoPacket.Total(aboard);

        public Bus(List<TileCoord> way, Func<TileCoord, BusStop> stopAt, double value = 0) : base(way, value)
        {
            this.stopAt = stopAt;
        }

        protected override float TilesPerSecond(GameSettings settings) => Type.tilesPerSecond;

        protected override float LoadShare(GameSettings settings) => Math.Min(1f, Passengers / (float)Capacity(settings));

        internal virtual int Capacity(GameSettings settings) => Type.capacity;

        protected override void Age(float seconds)
        {
            age += seconds;
            CargoPacket.Age(aboard, seconds);
        }

        private int Years(GameSettings settings) => (int)(age / (settings.daySeconds * 365f));

        private int Speed(GameSettings settings) =>
            (int)Math.Min(255f, TilesPerSecond(settings) * settings.speedPerTilePerSecond);

        /// <summary>Takes people on a few at a time, and leaves when full or nobody is left.</summary>
        protected override bool Busy(float seconds, Order order, GameSettings settings, ref double earned)
        {
            var stop = stopAt(order.Tile);
            if (stop == null || order.Load == LoadChoice.None) return false;
            bool full = order.FullLoad;
            if (untilLoad < 0f) return false;

            untilLoad -= seconds;
            if (untilLoad > 0f) return true;
            untilLoad += settings.busLoadStepSeconds;

            int space = Math.Min(settings.busLoadAmount, Capacity(settings) - Passengers);
            var plan = PlanCall?.Invoke(order) ?? CallPlan.Plain;
            bool transfersToo = plan.Routed ? order.Unload != UnloadChoice.Transfer : !transferred;
            int boarded = stop.Board(aboard, space, Years(settings), Speed(settings), transfersToo, plan.Boards);

            // A negative time marks that loading is over, to leave on the next step.
            if (Passengers >= Capacity(settings) || (!full && (stop.Waiting == 0 || (plan.Routed && boarded < space)))) untilLoad = -1f;
            return true;
        }

        protected override double Arrive(Order order, GameSettings settings)
        {
            untilLoad = settings.busLoadStepSeconds;
            transferred = false;
            var stop = stopAt(order.Tile);
            if (stop == null || order.Unload == UnloadChoice.None) return 0;

            var plan = PlanCall?.Invoke(order) ?? CallPlan.Plain;
            double fare = 0;
            for (int i = 0; i < aboard.Count; i++)
            {
                var packet = aboard[i];
                var move = plan.Unloading(packet, stop.Tile, order.Unload, plan.Accepted);
                if (move == PacketMove.Keep) continue;
                stop.Visit(Years(settings), Speed(settings));
                if (move == PacketMove.Transfer)
                {
                    FeederCredit += HandedOn(packet.Transfer(Fares.ForPassengers((int)packet.Units,
                        packet.Origin.ManhattanDistance(stop.Tile), packet.Seconds, settings), settings));
                    stop.Receive(packet);
                    transferred = true;
                }
                else
                {
                    double paid = Fares.ForPassengers((int)packet.Units, packet.Origin.ManhattanDistance(stop.Tile), packet.Seconds, settings);
                    Delivered.Add(new Delivery(Delivery.Passengers, packet.Origin, stop.Tile, (int)packet.Units, paid));
                    fare += paid;
                    FeederCredit -= packet.FeederShare;
                }
                aboard.RemoveAt(i--);
            }
            return fare;
        }
    }
}
