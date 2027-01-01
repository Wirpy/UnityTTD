using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A vehicle on the road. It drives out of a depot and works through its orders: stops to load
    /// and unload at, depots, and waypoints to pass through. It queues behind vehicles that are
    /// standing, and passes them or slower ones where there is room.
    /// </summary>
    public abstract partial class RoadVehicle : IHasOrders
    {
        /// <summary>How close two vehicles in a queue stand, in tiles.</summary>
        private const float QueueGap = 0.5f;
        /// <summary>Looked beyond what matters when asking for vehicles nearby, for rounding.</summary>
        private const float Margin = 0.1f;
        /// <summary>A vehicle stuck this long drives through, so that nothing jams for ever.</summary>
        private const float GiveUpSeconds = 40f;
        /// <summary>How often a vehicle with no way to go looks again.</summary>
        private const float RetrySeconds = 1f;

        private enum Phase
        {
            Driving,
            /// <summary>Standing at the end of its path, at a stop or with nowhere to go.</summary>
            AtStop,
            GoingHome,
            /// <summary>Back in a depot to be sold.</summary>
            InDepot,
            /// <summary>Stopped in a depot until the player starts it.</summary>
            Parked,
        }

        /// <summary>The way being driven, or just driven: each tile in turn.</summary>
        private List<TileCoord> path;
        private Phase phase = Phase.Driving;
        /// <summary>Set while doing business at a stop.</summary>
        private bool calling;
        /// <summary>Set until the vehicle has finished the path that starts in a depot.</summary>
        private bool leaving;
        /// <summary>Set while off to a depot to be serviced, between orders.</summary>
        private bool servicing;
        /// <summary>Set when the orders have changed and the way must be found again.</summary>
        private bool replan;
        private float blocked;
        private float retry;

        private readonly Upkeep upkeep = new Upkeep();
        internal Upkeep OwnUpkeep => upkeep;
        private int daysOwned;

        public OrderList Orders { get; } = new OrderList();
        /// <summary>A stop it is calling at on the way to the current order.</summary>
        private TileCoord? passing;
        /// <summary>Whether a stop on this tile is one it may call at. Set by the game.</summary>
        internal Func<TileCoord, bool> CallsAt { get; set; }
        /// <summary>The nearest of its depots by road from a tile. Set by the game.</summary>
        internal Func<TileCoord, TileCoord?> FindNearestDepot { get; set; }
        public bool BrokenDown => upkeep.BrokenDown;
        /// <summary>0 to 100. Falls with use; a visit to a depot restores it.</summary>
        public int ReliabilityPercent => upkeep.ReliabilityPercent;
        /// <summary>What the vehicle can be sold for. It falls as it ages.</summary>
        public double Value { get; private set; }
        /// <summary>Its number, by which commands name it. No other vehicle has it.</summary>
        public int Id { get; internal set; }
        /// <summary>The id of the company that owns it.</summary>
        public int Owner { get; internal set; }

        /// <summary>How destinations bear on a call for an order. Set by the game.</summary>
        internal Func<Order, CallPlan> PlanCall;

        /// <summary>Says whether a conditional order's condition holds for this vehicle.</summary>
        internal Func<Order, bool> Condition { get; set; }
        internal bool ServiceDue(GameSettings settings) => upkeep.Due(settings);

        /// <summary>Says a tile may not be driven onto, such as a level crossing with a train coming.</summary>
        public Func<TileCoord, bool> TileClosed { get; set; }
        /// <summary>Finds the way by road from one tile to another, either of which may be a depot.</summary>
        internal Func<TileCoord, TileCoord, List<TileCoord>> Route { get; set; }

        /// <summary>The way over raised or sunken road between two tiles of its path, or null. Set by the game.</summary>
        internal Func<TileCoord, TileCoord, FreeRoadRoute> Over { get; set; }
        /// <summary>The map, to place it on such a way. Set by the game.</summary>
        internal GameMap Ground { get; set; }

        /// <summary>The fastest it may go from one tile of its path to the next, such as over a bridge.</summary>
        public Func<TileCoord, TileCoord, float> SpeedLimit { get; set; }

        /// <summary>Says whether the way from one tile of its path to the next goes uphill.</summary>
        internal Func<TileCoord, TileCoord, bool> Uphill { get; set; }
        /// <summary>The share of its speed it is making: it starts from 0, and climbs take it down.</summary>
        private float pace;
        /// <summary>How much of its top speed it has gathered, from 0 to 1.</summary>
        internal float Share => pace;
        /// <summary>Set from a standstill until it is up to speed. Those behind wait for it.</summary>
        private bool pullingAway = true;
        /// <summary>Speed lost going uphill empty, and the more a full load costs.</summary>
        private const float ClimbLoss = 0.25f, LoadedClimbLoss = 0.25f;
        /// <summary>How fast speed goes on a climb and comes back, in shares of top speed a second.</summary>
        private const float Losing = 1f, Gaining = 0.5f;
        /// <summary>How much longer a full load takes to get up to speed, as a share of the gain.</summary>
        private const float LoadedDrag = 0.4f;

        /// <summary>How full it is, from 0 to 1.</summary>
        protected abstract float LoadShare(GameSettings settings);

        /// <summary>
        /// As in OpenTTD, a road vehicle gathers speed from a standstill and slows on a climb, the
        /// heavier it is the more so.
        /// </summary>
        private float Climb(TileCoord from, TileCoord to, float seconds, GameSettings settings)
        {
            var over = Over?.Invoke(from, to);
            bool climbing = over != null ? Climbing(over) : Uphill != null && Uphill(from, to);
            float wanted = climbing ? 1f - ClimbLoss - LoadedClimbLoss * LoadShare(settings) : 1f;
            float gain = Gaining * (1f - LoadedDrag * LoadShare(settings));
            pace = pace > wanted ? Math.Max(wanted, pace - Losing * seconds) : Math.Min(wanted, pace + gain * seconds);
            if (pace >= wanted) pullingAway = false;
            return pace;
        }

        private bool Climbing(FreeRoadRoute over)
        {
            PathSegment(out _, out _, out var fraction);
            int leg = over.LegAt(fraction * over.Length);
            return leg >= 0 && over.Legs[leg].HeightOut > over.Legs[leg].HeightIn;
        }

        private void Halt()
        {
            passingLeft = 0f;
            pace = 0f;
            pullingAway = true;
        }

        /// <summary>Distance travelled along the current path, in tiles.</summary>
        public float Position { get; private set; }
        /// <summary>Standing still, loading or queueing.</summary>
        public bool Stopped { get; private set; }
        /// <summary>Set while the player has it stopped out on the road.</summary>
        public bool Halted { get; private set; }
        /// <summary>Set while the player has sent it to a depot to stop there.</summary>
        public bool StoppingAtDepot { get; private set; }

        public bool AtStop => phase == Phase.AtStop && calling;

        /// <summary>Another stop of the station in the order, taken because the one named was busy, and that order's tile.</summary>
        private TileCoord? bay;
        private TileCoord bayFor;
        /// <summary>Set by the game: a free stop of the same station, where the one on this tile is taken. Else null.</summary>
        internal Func<TileCoord, TileCoord?> FreeStop { get; set; }

        private TileCoord CallTile(Order order) => bay.HasValue && bayFor.Equals(order.Tile) ? bay.Value : order.Tile;
        private Order AsCalled(Order order) => CallTile(order).Equals(order.Tile) ? order : order.At(CallTile(order));
        /// <summary>The stop it is calling at or making for at the end of its way.</summary>
        internal TileCoord? HeadedFor => path == null || path.Count == 0 ? (TileCoord?)null : End;
        public bool GoingToDepot => phase == Phase.GoingHome || phase == Phase.InDepot;
        /// <summary>Stopped in a depot by an order, until started again.</summary>
        public bool Parked => phase == Phase.Parked;
        internal bool InDepot => phase == Phase.InDepot;
        /// <summary>Out of sight in a depot, whether it is stopped there or only calling.</summary>
        public bool IsInDepot => phase == Phase.InDepot || phase == Phase.Parked;
        private bool Waiting => leaving && Position <= 0f;
        private bool Indoors => phase == Phase.InDepot || phase == Phase.Parked || Waiting;
        private TileCoord End => path[path.Count - 1];

        protected RoadVehicle(List<TileCoord> way, double value)
        {
            Value = value;
            if (way == null || way.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(way));
            path = way;
        }

        /// <summary>Starts the vehicle in a depot; the path leads from there to the first stop.</summary>
        internal void StartFrom(List<TileCoord> fromDepot)
        {
            path = fromDepot;
            phase = Phase.Driving;
            leaving = true;
            Position = 0f;
        }

        /// <summary>Leaves the vehicle standing in a depot until it is started. The path ends there.</summary>
        internal void StandInDepot(List<TileCoord> intoDepot)
        {
            path = intoDepot;
            phase = Phase.Parked;
            leaving = false;
            Position = path.Count - 1;
        }

        /// <summary>Puts the vehicle at the stop of its first order, ready to load. The path ends there.</summary>
        internal void StartAtStop(List<TileCoord> arrivingBy)
        {
            path = arrivingBy;
            phase = Phase.AtStop;
            calling = true;
            Position = path.Count - 1;
        }

        /// <summary>Turns for home. The path starts with the two tiles the vehicle is between.</summary>
        internal void GoHome(List<TileCoord> toDepot, float fraction)
        {
            path = toDepot;
            phase = Phase.GoingHome;
            upkeep.Repair();
            calling = false;
            servicing = false;
            Halted = StoppingAtDepot = false;
            leaving = false;
            passing = null;
            Position = fraction;
        }

        /// <summary>Stops where it is, or sets off again.</summary>
        internal void ToggleHalt() => Halted = !Halted;

        /// <summary>
        /// Turns back the way it came as far as the last tile, and finds its way again from there.
        /// False if it is not somewhere it can turn.
        /// </summary>
        internal bool TurnRound()
        {
            if (phase != Phase.Driving || leaving || servicing || BrokenDown) return false;
            PathSegment(out var from, out var to, out var fraction);
            path = new List<TileCoord> { to, from };
            passingLeft = 0f;
            Position = 1f - fraction;
            replan = false;
            return true;
        }

        /// <summary>Drives to a depot and stops there until started again.</summary>
        internal void StopInDepot(List<TileCoord> toDepot, float fraction)
        {
            GoForService(toDepot, fraction);
            phase = Phase.Driving;
            calling = false;
            leaving = false;
            Halted = false;
            StoppingAtDepot = true;
        }

        /// <summary>Calls off the trip to the depot.</summary>
        internal void CarryOn()
        {
            StoppingAtDepot = false;
            servicing = false;
            // The path leads to the depot: find the way on to the next order.
            replan = true;
        }

        /// <summary>A vehicle that is stopped in a depot is sold on the spot.</summary>
        internal void SellParked() => phase = Phase.InDepot;

        /// <summary>Sends a vehicle stopped in a depot on its way again.</summary>
        internal void Unpark()
        {
            if (phase != Phase.Parked) return;
            phase = Phase.AtStop;
            retry = 0f;
            Orders.RestartClock();
        }

        /// <summary>Finds the way again if the one being driven goes over this tile, further on.</summary>
        internal void Reroute(TileCoord tile)
        {
            int at = path.IndexOf(tile);
            if (at > Position + 1f) replan = true;
        }

        /// <summary>Breaks down, unless it is inside a depot.</summary>
        internal void Break(float seconds)
        {
            if (!Indoors) upkeep.Break(seconds);
        }

        /// <summary>Notes that the orders have changed.</summary>
        internal void OrdersChanged()
        {
            replan = true;
            retry = 0f;
            // Loading ends if the order for this stop has gone. A call on the way has no order.
            if (calling && !passing.HasValue && (Orders.Current == null || !Orders.Current.Tile.Equals(End))) calling = false;
        }

        /// <summary>Out on its round, so that it can be sent to a depot and carry on afterwards.</summary>
        internal bool CanBeCalledIn => phase == Phase.Driving && !servicing && !leaving && !BrokenDown;

        internal bool WantsService(GameSettings settings) => CanBeCalledIn && upkeep.Due(settings);

        /// <summary>The last day no road led from here to a depot, so that it looks just once a day.</summary>
        internal long NoDepotDay;

        /// <summary>Drives to a depot, to carry on with its orders from there.</summary>
        internal void GoForService(List<TileCoord> toDepot, float fraction)
        {
            path = toDepot;
            servicing = true;
            Position = fraction;
        }

        /// <summary>Whether the way it is driving, or has just driven, goes over this piece of road.</summary>
        internal bool Crosses(FreeRoad free)
        {
            for (int i = 1; i < path.Count; i++)
            {
                var over = Over?.Invoke(path[i - 1], path[i]);
                if (over == null) continue;
                foreach (var leg in over.Legs)
                {
                    if (!leg.Tile.Equals(free.Tile)) continue;
                    if (free.Has(leg.In) && free.HeightAt(leg.In) == leg.HeightIn || free.Has(leg.Out) && free.HeightAt(leg.Out) == leg.HeightOut) return true;
                }
            }
            return false;
        }

        public bool Uses(TileCoord tile)
        {
            if (path.Contains(tile)) return true;
            if (GoingToDepot) return false;
            foreach (var order in Orders.All)
            {
                if (order.Kind != OrderKind.Conditional && !order.Nearest && order.Tile.Equals(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// Where the vehicle is now: between two neighbouring tiles (or the ends of a bridge or
        /// tunnel), this far (0 to 1) from the first of them.
        /// </summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            PathSegment(out from, out to, out fraction);
            var over = Over?.Invoke(from, to);
            if (over == null) return;
            float along = fraction * over.Length;
            int index = Math.Min((int)along, over.Legs.Count);
            from = over.Node(index);
            to = over.Node(index + 1);
            fraction = along - index;
        }

        /// <summary>
        /// The two tiles of its path that it is between. Over raised or sunken road they can be far
        /// apart; finding a way again goes by these.
        /// </summary>
        public void PathSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = Math.Min((int)Position, path.Count - 2);
            fraction = Position - index;
            from = path[index];
            to = path[index + 1];
        }

        /// <summary>Called once a game day. Every eighth day the vehicle loses 1/256 of its value.</summary>
        internal void AgeOneDay()
        {
            if (++daysOwned % 8 == 0) Value -= Value / 256;
        }

        protected abstract float TilesPerSecond(GameSettings settings);
        internal float CruiseSpeed(GameSettings settings) => TilesPerSecond(settings);

        /// <summary>Has just driven up to the stop of this order. Returns the money earned.</summary>
        protected abstract double Arrive(Order order, GameSettings settings);

        /// <summary>
        /// Asked every step while at a stop. Returning true keeps the vehicle there, for example
        /// while it loads. Money earned meanwhile goes in <paramref name="earned"/>.
        /// </summary>
        protected abstract bool Busy(float seconds, Order order, GameSettings settings, ref double earned);

        protected virtual void Age(float seconds) { }

        /// <summary>Advances the vehicle and returns the money earned during this step.</summary>
        internal double Tick(float seconds, GameSettings settings, Traffic traffic, Random random)
        {
            Age(seconds);
            speedNow = 0f;
            if (phase == Phase.InDepot || phase == Phase.Parked)
            {
                Stopped = true;
                return 0;
            }
            Orders.Clock(seconds);
            if (Halted)
            {
                passingLeft = 0f;
                Stopped = true;
                return 0;
            }
            if (!Waiting) upkeep.Wear(seconds, settings, random, calling, Stopped,
                Upkeep.DeclineAt(AgeDays, settings.roadVehicleLifeYears));

            double earned = 0;
            if (BrokenDown)
            {
                upkeep.Mend(seconds);
                Halt();
                Stopped = true;
                return earned;
            }

            if (phase == Phase.AtStop)
            {
                Halt();
                Stopped = true;
                if (passing.HasValue)
                {
                    if (Busy(seconds, new Order(passing.Value), settings, ref earned)) return earned;
                    calling = false;
                    passing = null;
                    phase = Phase.Driving;
                    return earned;
                }
                if (calling)
                {
                    if (Busy(seconds, AsCalled(Orders.Current), settings, ref earned)) return earned;
                    // Early for its timetable, it waits.
                    if (!Orders.MayLeave(settings.daySeconds)) return earned;
                    calling = false;
                    Orders.Leaving(settings.daySeconds);
                    Orders.Advance();
                }
                retry -= seconds;
                if (retry <= 0f) earned += Depart(settings);
                return earned;
            }

            // One leaves the depot at a time.
            if (Waiting && DoorBlocked(traffic))
            {
                Halt();
                Stopped = true;
                return earned;
            }
            var bound = Orders.Current;
            if (phase == Phase.Driving && !servicing && !leaving && !replan && bound != null && bound.Kind == OrderKind.Station
                && CallTile(bound).Equals(End) && path.Count - 1 - Position <= LooksForBay)
            {
                var free = FreeStop?.Invoke(End);
                if (free.HasValue)
                {
                    bay = free;
                    bayFor = bound.Tile;
                    replan = true;
                }
            }
            if (replan && phase == Phase.Driving && !servicing && !leaving) Replan();

            PathSegment(out var here, out var next, out var fraction);
            float speed = TilesPerSecond(settings);
            if (SpeedLimit != null) speed = Math.Min(speed, SpeedLimit(here, next));
            var order = Orders.Current;
            if (phase == Phase.Driving && !servicing && order != null && order.SpeedLimit > 0)
                speed = Math.Min(speed, order.SpeedLimit / Simulation.KmhPerTilePerSecond);
            float step = speed * Climb(here, next, seconds, settings) * seconds;
            float room = step;
            if (blocked < GiveUpSeconds)
            {
                ConsiderPassing(traffic, speed, settings);
                room = RoomAhead(traffic, step);
            }
            // Never give up on a closed tile: wait at its edge. A vehicle already on it drives off.
            float stretch = Length(here, next);
            // Over raised or sunken road, the edge is at the far end.
            float edge = Over?.Invoke(here, next) != null ? stretch - 0.5f : stretch / 2f;
            float gone = fraction * stretch;
            if (TileClosed != null && gone <= edge && TileClosed(next))
                room = Math.Min(room, edge - 0.01f * stretch - gone);
            Stopped = room < step;
            if (Stopped)
            {
                blocked += seconds;
                // Brought to a stand it starts again from 0; closing up, it goes no faster than it did.
                if (room <= 0f) Halt();
                else
                {
                    pace *= room / step;
                    pullingAway = true;
                }
                step = Math.Max(0f, room);
            }
            else blocked = 0f;
            if (blocked < GiveUpSeconds) step = Following(traffic, step, seconds);
            speedNow = step / seconds;

            float end = path.Count - 1;
            var stopping = StopOnTheWay(order, step);
            Drive(step, stopping ?? end);
            if (stopping.HasValue && Position >= stopping.Value)
            {
                passing = path[stopping.Value];
                phase = Phase.AtStop;
                calling = true;
                earned += Arrive(new Order(passing.Value), settings);
            }
            else if (Position >= end) earned += Reached(settings);
            KeepPassing(traffic, step);
            return earned;
        }

        /// <summary>The place on the path, within this step, of a stop to call at on the way.</summary>
        private int? StopOnTheWay(Order order, float step)
        {
            if (phase != Phase.Driving || servicing || order == null || !order.CallsOnTheWay || CallsAt == null) return null;
            for (int i = (int)Position + 1; i < path.Count - 1 && i <= Position + step + 1f; i++)
            {
                if (!path[i].Equals(order.Tile) && CallsAt(path[i])) return i;
            }
            return null;
        }

        /// <summary>At the end of the path.</summary>
        private double Reached(GameSettings settings)
        {
            leaving = false;
            if (phase == Phase.GoingHome)
            {
                phase = Phase.InDepot;
                return 0;
            }
            if (servicing)
            {
                servicing = false;
                Halt();
                upkeep.Service(settings);
                JustServiced = true;
                if (!StoppingAtDepot) return Depart(settings);
                StoppingAtDepot = false;
                phase = Phase.Parked;
                upkeep.NewlyParked = true;
                return 0;
            }

            Orders.Resolve(Condition);
            SettleNearest();
            var order = Orders.Current;
            if (order == null)
            {
                phase = Phase.AtStop;
                return 0;
            }
            if (order.Kind == OrderKind.Conditional || !CallTile(order).Equals(End)) return Depart(settings);
            Orders.Arrived(settings.daySeconds);

            if (order.Kind == OrderKind.Station)
            {
                phase = Phase.AtStop;
                calling = true;
                return Arrive(AsCalled(order), settings);
            }

            if (order.Kind == OrderKind.Depot)
            {
                Halt();
                upkeep.Service(settings);
                JustServiced = true;
            }
            if (order.Kind == OrderKind.Depot) RefitInDepot(order);
            Orders.Leaving(settings.daySeconds);
            Orders.Advance();
            if (order.Kind == OrderKind.Depot && (order.Depot == DepotChoice.Stop || order.Depot == DepotChoice.Unbunch))
            {
                phase = Phase.Parked;
                if (order.Depot == DepotChoice.Unbunch) Orders.StartUnbunching();
                else upkeep.NewlyParked = true;
                return 0;
            }
            return Depart(settings);
        }

        /// <summary>Sets off from the end of the path towards the current order.</summary>
        private double Depart(GameSettings settings)
        {
            phase = Phase.AtStop;
            retry = RetrySeconds;
            bay = null;
            // A depot only wanted for a service that is not due is passed by.
            for (int i = 0; i < Orders.All.Count; i++)
            {
                Orders.Resolve(Condition);
                var skip = Orders.Current;
                if (skip.Kind != OrderKind.Depot || skip.Depot != DepotChoice.ServiceIfNeeded || upkeep.Due(settings)) break;
                Orders.Advance();
            }

            Orders.Resolve(Condition);
            SettleNearest();
            var order = Orders.Current;
            if (order == null || order.Kind == OrderKind.Conditional) return 0;
            var here = End;
            if (order.Tile.Equals(here))
            {
                // Already in the nearest depot, so that order is done.
                if (order.Nearest)
                {
                    Orders.Advance();
                    return 0;
                }
                // Nowhere else to go: carry on loading where it is.
                if (order.Kind != OrderKind.Station) return 0;
                calling = true;
                return Arrive(order, settings);
            }

            var way = Route?.Invoke(here, order.Tile);
            upkeep.Lost = way == null;
            if (way == null) return 0;
            path = way;
            phase = Phase.Driving;
            replan = false;
            leaving = way[0].Equals(here) && StartsIndoors(here, order.Tile);
            Position = 0f;
            return 0;
        }

        /// <summary>Picks the depot for a nearest depot order, passing over one that leads nowhere.</summary>
        private void SettleNearest()
        {
            if (path == null) return;
            // One picked earlier may since have been removed.
            if (Orders.Current?.Nearest == true && IsRoadDepot != null && !IsRoadDepot(Orders.Current.Tile)) Orders.Unsettle();
            if (Orders.Settle(() => FindNearestDepot?.Invoke(phase == Phase.Driving ? path[Math.Min(path.Count - 1, (int)Position + 1)] : End))) return;
            Orders.Advance();
            Orders.Resolve(Condition);
        }

        /// <summary>Has driven into the depot of an order that may ask for a refit.</summary>
        protected virtual void RefitInDepot(Order order) { }

        /// <summary>Set by the game to say whether a tile is a road depot.</summary>
        internal Func<TileCoord, bool> IsRoadDepot { get; set; }

        private bool StartsIndoors(TileCoord from, TileCoord to) => IsRoadDepot != null && IsRoadDepot(from);

        /// <summary>How many tiles short of a stop a driver looks whether it is free.</summary>
        private const float LooksForBay = 3f;

        /// <summary>Turns towards a new destination from between two tiles.</summary>
        private void Replan()
        {
            replan = false;
            Orders.Resolve(Condition);
            SettleNearest();
            var order = Orders.Current;
            if (order == null || order.Kind == OrderKind.Conditional || order.Nearest && !IsRoadDepot(order.Tile)) return;
            PathSegment(out var from, out var to, out var fraction);
            List<TileCoord> way;
            var goal = CallTile(order);
            if (to.Equals(goal)) way = new List<TileCoord> { to };
            else way = Route?.Invoke(to, goal);
            if (way == null && !goal.Equals(order.Tile))
            {
                // No way to the free stop: make for the one in the orders after all, not skip the call.
                bay = null;
                goal = order.Tile;
                way = to.Equals(goal) ? new List<TileCoord> { to } : Route?.Invoke(to, goal);
            }
            upkeep.Lost = way == null;
            if (way == null) return;

            if (way.Count > 1 && way[1].Equals(from))
            {
                // Turn round on the spot.
                Halt();
                way.Insert(0, to);
                way.RemoveAt(1);
                way.Insert(1, from);
                if (way.Count > 2 && way[2].Equals(from)) way.RemoveAt(2);
                Position = 1f - fraction;
            }
            else
            {
                way.Insert(0, from);
                Position = fraction;
            }
            path = way;
        }

        /// <summary>Moves along the path. A diagonal step is longer, so it takes longer.</summary>
        private void Drive(float distance, float end)
        {
            while (distance > 0f && Position < end)
            {
                int index = (int)Position;
                float length = Length(path[index], path[index + 1]);
                float boundary = index + 1;
                float left = (boundary - Position) * length;
                if (distance >= left)
                {
                    Position = boundary;
                    distance -= left;
                }
                else
                {
                    Position += distance / length;
                    distance = 0f;
                }
            }
        }

        /// <summary>How far it is from one tile of its path to the next.</summary>
        private float Length(TileCoord a, TileCoord b) => Over?.Invoke(a, b)?.Length ?? PathFinder.StepLength(a, b);

        /// <summary>
        /// Where it is while on its way over or under, in tiles and levels, and which way it heads
        /// and climbs. False on ordinary road, where <see cref="GetSegment"/> says enough.
        /// </summary>
        public bool PointOver(out float x, out float y, out float level, out float dx, out float dy, out float climb)
        {
            x = y = level = dx = dy = climb = 0f;
            PathSegment(out var from, out var to, out var fraction);
            var over = Over?.Invoke(from, to);
            if (over == null) return false;
            float along = fraction * over.Length;
            over.Point(Ground, along, out x, out y, out level, out dx, out dy);
            int leg = over.LegAt(along);
            if (leg >= 0) climb = over.Legs[leg].HeightOut - over.Legs[leg].HeightIn;
            return true;
        }

        /// <summary>Whether it is up on a bridge or down in a tunnel built piece by piece, clear of the ground.</summary>
        public bool OffTheGround => Deck(out _);

        private bool Deck(out float level)
        {
            level = 0f;
            PathSegment(out var from, out var to, out var fraction);
            var over = Over?.Invoke(from, to);
            if (over == null) return false;
            float along = fraction * over.Length;
            int leg = over.LegAt(along);
            if (leg < 0 || Ground[over.Legs[leg].Tile] == TileType.RoadRamp) return false;
            over.Point(Ground, along, out _, out _, out level, out _, out _);
            return true;
        }

        /// <summary>Whether another vehicle is high enough above or below to pass clear.</summary>
        private bool Clear(RoadVehicle other)
        {
            bool mine = Deck(out float level), theirs = other.Deck(out float otherLevel);
            return mine != theirs || mine && Math.Abs(level - otherLevel) > 0.6f;
        }

        /// <summary>
        /// How far ahead another is on the same way over or under, which may bend. False if the two
        /// are not on the same stretch of one.
        /// </summary>
        private bool AheadOver(RoadVehicle other, out float ahead)
        {
            ahead = 0f;
            PathSegment(out var from, out var to, out var fraction);
            var over = Over?.Invoke(from, to);
            if (over == null) return false;
            other.PathSegment(out var otherFrom, out var otherTo, out var otherFraction);
            if (!from.Equals(otherFrom) || !to.Equals(otherTo)) return false;
            ahead = (otherFraction - fraction) * over.Length;
            return true;
        }

        private bool DoorBlocked(Traffic traffic)
        {
            Locate(out float x, out float y, out _, out _);
            foreach (var other in traffic.Within(x - QueueGap, x + QueueGap, y - QueueGap, y + QueueGap))
            {
                if (other == this || other.Indoors || Clear(other)) continue;
                other.Locate(out float otherX, out float otherY, out _, out _);
                if (Math.Abs(otherX - x) + Math.Abs(otherY - y) < QueueGap) return true;
            }
            return false;
        }

        /// <summary>
        /// How far it can drive before reaching the tail of a queue going the same way. A queue
        /// further off than this step reaches is of no account.
        /// </summary>
        private float RoomAhead(Traffic traffic, float step)
        {
            Locate(out float x, out float y, out int dx, out int dy);
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            float room = float.MaxValue;
            foreach (var other in Around(traffic, step + QueueGap + Margin))
            {
                if (other == this || !(other.Stopped || other.pullingAway) || other.Indoors || other.Overtaking) continue;
                if (Overtaking && other.Id == passingId) continue;
                if (AheadOver(other, out float along))
                {
                    if (along > 0.01f) room = Math.Min(room, along - QueueGap);
                    continue;
                }
                if (Clear(other)) continue;
                other.Locate(out float otherX, out float otherY, out int otherDx, out int otherDy);
                if (dx != otherDx || dy != otherDy) continue;

                float ahead = ((otherX - x) * dx + (otherY - y) * dy) / length;
                float aside = Math.Abs((otherX - x) * dy - (otherY - y) * dx) / length;
                if (aside < 0.01f && ahead > 0.01f) room = Math.Min(room, ahead - QueueGap);
            }
            return room;
        }

        /// <summary>Position and heading. A vehicle held at a stop still faces the way it arrived.</summary>
        private void Locate(out float x, out float y, out int dx, out int dy)
        {
            PathSegment(out var from, out var to, out var fraction);
            var over = Over?.Invoke(from, to);
            if (over != null)
            {
                over.Point(Ground, fraction * over.Length, out x, out y, out _, out float headingX, out float headingY);
                dx = Math.Abs(headingX) < 0.25f ? 0 : Math.Sign(headingX);
                dy = Math.Abs(headingY) < 0.25f ? 0 : Math.Sign(headingY);
                return;
            }
            x = from.X + (to.X - from.X) * fraction;
            y = from.Y + (to.Y - from.Y) * fraction;
            dx = Math.Sign(to.X - from.X);
            dy = Math.Sign(to.Y - from.Y);
        }
    }
}
