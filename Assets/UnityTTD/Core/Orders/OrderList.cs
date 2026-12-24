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
    }

    /// <summary>What to take on at a stop.</summary>
    public enum LoadChoice
    {
        IfPossible,
        /// <summary>Wait until the vehicle is full.</summary>
        Full,
        None,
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
    }

    /// <summary>One line in a vehicle's orders, as in OpenTTD: a place to call at, and what to do there.</summary>
    public class Order
    {
        /// <summary>A tile of the station, stop, depot or waypoint to go to.</summary>
        public TileCoord Tile { get; }
        public OrderKind Kind { get; }
        public LoadChoice Load { get; set; }
        public UnloadChoice Unload { get; set; }
        public DepotChoice Depot { get; set; }

        public bool IsDepot => Kind == OrderKind.Depot;

        /// <summary>Shorthand for <see cref="Load"/> being a full load.</summary>
        public bool FullLoad
        {
            get => Load == LoadChoice.Full;
            set => Load = value ? LoadChoice.Full : LoadChoice.IfPossible;
        }

        public Order(TileCoord tile, OrderKind kind = OrderKind.Station)
        {
            Tile = tile;
            Kind = kind;
        }
    }

    /// <summary>A vehicle works through its orders and then starts again from the top.</summary>
    public partial class OrderList
    {
        private readonly List<Order> orders = new List<Order>();

        public IReadOnlyList<Order> All => orders;
        public int Index { get; private set; }
        public Order Current => orders.Count == 0 ? null : orders[Index];

        public void Add(Order order) => orders.Add(order);

        public void Remove(int index)
        {
            if (index < 0 || index >= orders.Count) return;
            orders.RemoveAt(index);
            if (index < Index) Index--;
            if (Index >= orders.Count) Index = 0;
        }

        /// <summary>Moves on to the next order.</summary>
        public void Advance()
        {
            if (orders.Count > 0) Index = (Index + 1) % orders.Count;
        }

        /// <summary>Makes this order the one being followed.</summary>
        public void SkipTo(int index)
        {
            if (index >= 0 && index < orders.Count) Index = index;
        }
    }

    /// <summary>Anything that follows orders: a bus, a truck or a train.</summary>
    public interface IHasOrders
    {
        OrderList Orders { get; }
    }
}
