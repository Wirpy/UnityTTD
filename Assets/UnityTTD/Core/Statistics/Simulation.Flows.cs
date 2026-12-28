using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What vehicles have really carried between their calls, for the cargo flow map. Each time a
    /// vehicle comes to load or unload somewhere new, the leg behind it is credited with what was
    /// aboard and with the room there was.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Where each vehicle last called, by its id.</summary>
        private readonly SortedDictionary<int, TileCoord> lastCalls = new SortedDictionary<int, TileCoord>();
        /// <summary>By month: units carried and room offered on each leg, one way and for one company.</summary>
        private readonly SortedDictionary<(int company, int fromX, int fromY, int toX, int toY), MonthLog> legs =
            new SortedDictionary<(int, int, int, int, int), MonthLog>();

        private const int LegCarried = 0, LegRoom = 1;

        /// <summary>A vehicle is at a station, about to unload or load there.</summary>
        private void NoteCall(object vehicle, OrderList orders)
        {
            var here = orders.Current;
            if (here == null || here.Kind != OrderKind.Station || !(vehicle is IVehicle carrier)) return;
            int id = IdOfVehicle(vehicle);
            if (lastCalls.TryGetValue(id, out var from))
            {
                if (from.Equals(here.Tile)) return;
                var key = (carrier.Owner, from.X, from.Y, here.Tile.X, here.Tile.Y);
                if (!legs.TryGetValue(key, out var log)) legs.Add(key, log = new MonthLog(2));
                log.Add(LegCarried, Aboard(vehicle));
                log.Add(LegRoom, CapacityOf(carrier));
            }
            lastCalls[id] = here.Tile;
        }

        private static int IdOfVehicle(object vehicle)
        {
            switch (vehicle)
            {
                case RoadVehicle road: return road.Id;
                case Train train: return train.Id;
                default: return ((Craft)vehicle).Id;
            }
        }

        private static int Aboard(object vehicle)
        {
            switch (vehicle)
            {
                case Truck truck: return truck.Load;
                case Bus bus: return bus.Passengers;
                case Train train:
                    int load = train.Passengers + train.EngineMail.Load;
                    foreach (var wagon in train.Wagons)
                    {
                        if (!wagon.IsCarriage && !wagon.IsEngine) load += wagon.Load;
                    }
                    return load;
                default:
                    var craft = (Craft)vehicle;
                    return craft.Load + craft.MailLoad;
            }
        }

        private void CloseFlows()
        {
            var idle = new List<(int, int, int, int, int)>();
            foreach (var pair in legs)
            {
                pair.Value.Close();
                if (pair.Value.Last(LegRoom) == 0) idle.Add(pair.Key);
            }
            foreach (var key in idle) legs.Remove(key);

            // Vehicles that are gone are forgotten.
            var here = new HashSet<int>();
            foreach (var vehicle in Vehicles) here.Add(IdOfVehicle(vehicle));
            var gone = new List<int>();
            foreach (var id in lastCalls.Keys)
            {
                if (!here.Contains(id)) gone.Add(id);
            }
            foreach (var id in gone) lastCalls.Remove(id);
        }

        /// <summary>Adds to each link what has been carried along it, last month and so far this one.</summary>
        private void AddCarried(int company, Dictionary<(TileCoord, TileCoord), FlowLink> links, List<FlowLink> order)
        {
            foreach (var pair in legs)
            {
                if (pair.Key.company != company) continue;
                TileCoord from = new TileCoord(pair.Key.fromX, pair.Key.fromY), to = new TileCoord(pair.Key.toX, pair.Key.toY);
                var key = LinkKey(from, to);
                if (!links.TryGetValue(key, out var link))
                {
                    link = new FlowLink { From = key.Item1, To = key.Item2 };
                    links.Add(key, link);
                    order.Add(link);
                }
                link.Carried += pair.Value.Last(LegCarried) + (int)pair.Value.Running(LegCarried);
                link.Room += pair.Value.Last(LegRoom) + (int)pair.Value.Running(LegRoom);
            }
        }

        private static (TileCoord, TileCoord) LinkKey(TileCoord a, TileCoord b) =>
            a.Y < b.Y || a.Y == b.Y && a.X < b.X ? (a, b) : (b, a);
    }
}
