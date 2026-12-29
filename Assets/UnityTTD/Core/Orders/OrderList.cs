using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum OrderKind
    {
        /// <summary>A stop or station, where the vehicle loads and unloads.</summary>
        Station,
        Depot,
        /// <summary>A place to pass through without stopping.</summary>
        Waypoint,
        /// <summary>Not a place: jumps to another order when its condition holds.</summary>
        Conditional,
    }

    /// <summary>What a conditional order looks at.</summary>
    public enum ConditionVariable
    {
        /// <summary>How full the vehicle is, 0 to 100.</summary>
        LoadPercentage,
        /// <summary>0 to 100.</summary>
        Reliability,
        AgeYears,
        /// <summary>Whether a service is due. The value is not used; "not equal" asks for not due.</summary>
        RequiresService,
        /// <summary>Jumps every time.</summary>
        Always,
        /// <summary>In the game's km/h.</summary>
        MaxSpeed,
        /// <summary>Years of its design life still to run.</summary>
        RemainingLifetime,
        /// <summary>The reliability a service puts it back to, 0 to 100.</summary>
        MaxReliability,
    }

    public enum Comparator { Equal, NotEqual, Less, LessOrEqual, More, MoreOrEqual }

    /// <summary>What to take on at a stop.</summary>
    public enum LoadChoice
    {
        IfPossible,
        /// <summary>Wait until the vehicle is full.</summary>
        Full,
        None,
        /// <summary>Wait until any one of the cargoes it carries is full.</summary>
        FullAny,
    }

    /// <summary>Where along a platform a train comes to a stop.</summary>
    public enum PlatformStop
    {
        FarEnd,
        Middle,
        NearEnd,
    }

    /// <summary>What to put off at a stop.</summary>
    public enum UnloadChoice
    {
        /// <summary>Deliver what the stop accepts and keep the rest.</summary>
        IfAccepted,
        /// <summary>Put everything off; what is not accepted waits there for another vehicle.</summary>
        Unload,
        /// <summary>Put everything off to wait for another vehicle, even if the stop accepts it.</summary>
        Transfer,
        None,
    }

    /// <summary>What an order for a depot asks of the vehicle.</summary>
    public enum DepotChoice
    {
        /// <summary>Call, be serviced and carry on.</summary>
        Go,
        /// <summary>Call only if a service is due.</summary>
        ServiceIfNeeded,
        /// <summary>Stop in the depot until the player starts the vehicle again.</summary>
        Stop,
        /// <summary>Wait in the depot until it is well spaced from the others with these orders.</summary>
        Unbunch,
    }

    /// <summary>One line in a vehicle's orders, as in OpenTTD: a place to call at, and what to do there.</summary>
    public class Order
    {
        /// <summary>A tile of the station, stop, depot or waypoint to go to.</summary>
        public TileCoord Tile { get; internal set; }
        public OrderKind Kind { get; }
        public LoadChoice Load { get; set; }
        public UnloadChoice Unload { get; set; }
        public DepotChoice Depot { get; set; }
        /// <summary>For a depot order: whichever depot is nearest when the vehicle sets out, not one in particular.</summary>
        public bool Nearest { get; set; }
        /// <summary>A cargo to refit to here, <see cref="AnyCargo"/> for whatever waits, or empty to leave it.</summary>
        public string Refit { get; set; } = "";
        public const string AnyCargo = "any";
        /// <summary>Calls at every station or stop passed on the way here.</summary>
        public bool CallsOnTheWay { get; set; }
        /// <summary>For a train's call at a station.</summary>
        public PlatformStop StopAt { get; set; }
        /// <summary>The most it may do on the way here, in km/h. Zero is no limit.</summary>
        public int SpeedLimit { get; set; }

        // For a conditional order.
        public ConditionVariable Variable { get; set; }
        public Comparator Compare { get; set; }
        public int Value { get; set; }
        /// <summary>The place in the list of the order to jump to.</summary>
        public int JumpTo { get; set; }

        // The timetable, in days. Zero leaves that part out.
        /// <summary>How long to stay at the stop.</summary>
        public int WaitDays { get; set; }
        /// <summary>How long the way here from the order before should take.</summary>
        public int TravelDays { get; set; }

        public bool IsDepot => Kind == OrderKind.Depot;

        /// <summary>Shorthand for <see cref="Load"/> being a full load of either sort.</summary>
        public bool FullLoad
        {
            get => Load == LoadChoice.Full || Load == LoadChoice.FullAny;
            set => Load = value ? LoadChoice.Full : LoadChoice.IfPossible;
        }

        public Order(TileCoord tile, OrderKind kind = OrderKind.Station)
        {
            Tile = tile;
            Kind = kind;
        }

        internal Order Copy() => (Order)MemberwiseClone();

        internal Order At(TileCoord tile)
        {
            var copy = Copy();
            copy.Tile = tile;
            return copy;
        }
    }

    /// <summary>
    /// A vehicle works through its orders and then starts again from the top. Vehicles can share
    /// one set of orders: each keeps its own place in it, and a change shows in all of them.
    /// </summary>
    public partial class OrderList
    {
        private List<Order> orders = new List<Order>();

        public IReadOnlyList<Order> All => orders;
        public int Index { get; private set; }
        /// <summary>The order being followed. One for the nearest depot names the depot picked, once it is.</summary>
        public Order Current
        {
            get
            {
                if (orders.Count == 0) return null;
                var order = orders[Index];
                return order.Nearest && nearest.HasValue ? order.At(nearest.Value) : order;
            }
        }

        /// <summary>Set while this vehicle waits in a depot to be spaced out.</summary>
        internal bool Unbunching;
        /// <summary>The day it leaves, or left. Zero before its first wait, and while that is not yet settled.</summary>
        internal long UnbunchDay;
        /// <summary>How many days its last round trip took.</summary>
        internal int RoundTripDays;
        internal bool UnbunchSettled;

        internal void StartUnbunching()
        {
            Unbunching = true;
            UnbunchSettled = false;
        }

        /// <summary>The depot this vehicle picked for a nearest depot order it is following.</summary>
        private TileCoord? nearest;

        /// <summary>
        /// Picks the depot for a nearest depot order. False if the current order is one and none
        /// can be reached; true for any other order.
        /// </summary>
        internal bool Settle(Func<TileCoord?> find)
        {
            if (orders.Count == 0 || !orders[Index].Nearest || nearest.HasValue) return true;
            nearest = find?.Invoke();
            return nearest.HasValue;
        }

        /// <summary>Forgets the depot picked, as when it has gone.</summary>
        internal void Unsettle() => nearest = null;

        public void Add(Order order) => orders.Add(order);

        public void Remove(int index)
        {
            if (index < 0 || index >= orders.Count) return;
            orders.RemoveAt(index);
            foreach (var order in orders)
            {
                if (order.Kind != OrderKind.Conditional) continue;
                if (order.JumpTo > index) order.JumpTo--;
                if (order.JumpTo >= orders.Count) order.JumpTo = 0;
            }
            Removed(index);
        }

        /// <summary>Keeps this vehicle's place after an order it shares was removed.</summary>
        internal void Removed(int index)
        {
            if (index == Index)
            {
                nearest = null;
                atPlace = false;
            }
            if (index < Index) Index--;
            if (Index >= orders.Count || Index < 0) Index = 0;
        }

        /// <summary>Where the order in one place goes to when another is moved.</summary>
        private static int MovedPlace(int place, int from, int to)
        {
            if (place == from) return to;
            if (from < place && place <= to) return place - 1;
            if (to <= place && place < from) return place + 1;
            return place;
        }

        /// <summary>Moves an order to another place in the list.</summary>
        internal void Move(int from, int to)
        {
            var order = orders[from];
            orders.RemoveAt(from);
            orders.Insert(to, order);
            foreach (var other in orders)
            {
                if (other.Kind == OrderKind.Conditional) other.JumpTo = MovedPlace(other.JumpTo, from, to);
            }
        }

        /// <summary>Keeps this vehicle on the same order after one it shares was moved.</summary>
        internal void Moved(int from, int to) => Index = MovedPlace(Index, from, to);

        /// <summary>Moves on to the next order.</summary>
        public void Advance()
        {
            if (orders.Count > 0) Index = (Index + 1) % orders.Count;
            nearest = null;
            atPlace = false;
        }

        /// <summary>Makes this order the one being followed.</summary>
        public void SkipTo(int index)
        {
            if (index < 0 || index >= orders.Count) return;
            Index = index;
            nearest = null;
            atPlace = false;
        }

        /// <summary>Works through conditional orders until the current one is a place to go.</summary>
        internal void Resolve(Func<Order, bool> holds)
        {
            // Never more jumps than there are orders, so that conditions cannot loop for ever.
            for (int i = 0; i < orders.Count && Current.Kind == OrderKind.Conditional; i++)
            {
                if (holds != null && Current.JumpTo < orders.Count && holds(Current)) Index = Current.JumpTo;
                else Advance();
            }
        }

        internal bool SharesWith(OrderList other) => ReferenceEquals(orders, other.orders);

        /// <summary>Uses the same orders as another vehicle from now on.</summary>
        internal void ShareWith(OrderList other, bool keepPlace = false)
        {
            orders = other.orders;
            // Kept when a loaded game joins them up again, and with it the depot each one picked.
            if (!keepPlace) nearest = null;
            if (!keepPlace || Index >= orders.Count) Index = 0;
        }

        /// <summary>Takes its own copy of another vehicle's orders.</summary>
        internal void CopyFrom(OrderList other)
        {
            orders = other.orders.ConvertAll(o => o.Copy());
            Index = 0;
            nearest = null;
        }

        /// <summary>Stops sharing, keeping a copy of the orders and the place in them.</summary>
        internal void Unshare() => orders = orders.ConvertAll(o => o.Copy());

        // ---- The vehicle's own progress through the timetable.

        /// <summary>How far behind the timetable it is. Below zero it is early.</summary>
        public float LateSeconds { get; private set; }
        /// <summary>Time spent on the present leg or call.</summary>
        private float elapsed;
        /// <summary>Calls still to be timed to fill in the timetable.</summary>
        private int autofill;

        public bool Autofilling => autofill > 0;

        /// <summary>Days until the timetable starts, or null if no start date is set.</summary>
        public int? StartsInDays => startPending ? startIn : (int?)null;
        private bool startPending;
        private int startIn;

        /// <summary>Holds the vehicle at its next stop until this many days from now.</summary>
        internal void StartOn(int days)
        {
            startPending = days > 0;
            startIn = days;
        }

        internal void DayPassed()
        {
            if (startPending) startIn--;
        }

        internal void Clock(float seconds) => elapsed += seconds;

        /// <summary>Forgets the time passed, as after standing in a depot.</summary>
        internal void RestartClock() => elapsed = 0f;

        /// <summary>Times the next round and writes it into the orders.</summary>
        internal void StartAutofill()
        {
            autofill = 0;
            foreach (var order in orders)
            {
                if (order.Kind != OrderKind.Conditional) autofill++;
            }
            // The leg under way is only partly seen, so it is timed again at the end.
            if (autofill > 0) autofill++;
            elapsed = 0f;
            LateSeconds = 0f;
        }

        internal void StopAutofill() => autofill = 0;

        internal void ResetLateness() => LateSeconds = 0f;

        private static int Days(float seconds, float daySeconds) => Math.Max(1, (int)Math.Ceiling(seconds / daySeconds));

        /// <summary>Has reached the place of the current order.</summary>
        internal void Arrived(float daySeconds)
        {
            var order = Current;
            if (order == null) return;
            atPlace = true;
            if (autofill > 0) orders[Index].TravelDays = Days(elapsed, daySeconds);
            else if (order.TravelDays > 0) LateSeconds += elapsed - order.TravelDays * daySeconds;
            elapsed = 0f;
        }

        /// <summary>Whether the timetable lets it leave. A late vehicle cuts its wait short.</summary>
        internal bool MayLeave(float daySeconds)
        {
            var order = Current;
            if (order == null) return true;
            if (startPending && startIn > 0 && order.Kind == OrderKind.Station) return false;
            if (autofill > 0 || (order.WaitDays <= 0 && order.TravelDays <= 0)) return true;
            return elapsed >= order.WaitDays * daySeconds - LateSeconds;
        }

        /// <summary>Is done with the place of the current order.</summary>
        internal void Leaving(float daySeconds)
        {
            var order = Current;
            if (order == null) return;
            atPlace = false;
            if (startPending && order.Kind == OrderKind.Station)
            {
                // The timetable counts from here. Leaving after the date is running late.
                startPending = false;
                LateSeconds = Math.Max(0, -startIn) * daySeconds;
                if (autofill == 0)
                {
                    elapsed = 0f;
                    return;
                }
            }
            if (autofill > 0)
            {
                // Current may be a copy naming the nearest depot; the times go in the list.
                order = orders[Index];
                order.WaitDays = order.Kind == OrderKind.Station ? Days(elapsed, daySeconds) : 0;
                if (--autofill == 0) LateSeconds = 0f;
            }
            else if (order.WaitDays > 0 || (order.TravelDays > 0 && LateSeconds < 0f)) LateSeconds += elapsed - order.WaitDays * daySeconds;
            elapsed = 0f;
        }
    }

    /// <summary>Anything that follows orders: a bus, a truck or a train.</summary>
    public interface IHasOrders
    {
        OrderList Orders { get; }
    }
}
