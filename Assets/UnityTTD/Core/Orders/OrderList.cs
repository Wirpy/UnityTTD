using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>One line in a vehicle's timetable, as in OpenTTD: a place to call at.</summary>
    public class Order
    {
        /// <summary>A tile of the station, stop or depot to go to.</summary>
        public TileCoord Tile { get; }
        public bool IsDepot { get; }
        /// <summary>Wait at the station until the vehicle is full.</summary>
        public bool FullLoad { get; set; }

        public Order(TileCoord tile, bool isDepot = false)
        {
            Tile = tile;
            IsDepot = isDepot;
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
    }
}
