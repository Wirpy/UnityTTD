using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>One vehicle's orders: what to do at each, conditions, the timetable and sharing.</summary>
    public partial class GameRunner
    {
        /// <summary>The id of the vehicle whose orders are shown.</summary>
        private int orderVehicle;
        /// <summary>Which other vehicle the share and copy buttons take orders from.</summary>
        private int sourcePick;
        private bool showTimetable;

        private static int IdOf(IVehicle vehicle) => vehicle is Train train ? train.Id : vehicle is Craft craft ? craft.Id : ((RoadVehicle)vehicle).Id;

        private static OrderList OrdersOf(IVehicle vehicle) => ((IHasOrders)vehicle).Orders;

        private void OpenOrders(IVehicle vehicle)
        {
            orderVehicle = IdOf(vehicle);
            window = Window.Orders;
            windowScroll = Vector2.zero;
        }

        private IVehicle OrderVehicle()
        {
            foreach (var vehicle in simulation.Vehicles)
            {
                if (IdOf(vehicle) == orderVehicle && vehicle.Owner == localCompany) return vehicle;
            }
            return null;
        }

        private string TownNear(TileCoord tile)
        {
            var nearest = simulation.Towns[0];
            foreach (var town in simulation.Towns)
            {
                if (town.Centre.ManhattanDistance(tile) < nearest.Centre.ManhattanDistance(tile)) nearest = town;
            }
            return nearest.Name;
        }

        /// <summary>The towns a vehicle calls at, in order.</summary>
        private string Route(IVehicle vehicle)
        {
            var names = new List<string>();
            foreach (var order in OrdersOf(vehicle).All)
            {
                if (order.Kind != OrderKind.Station) continue;
                var name = TownNear(order.Tile);
                if (!names.Contains(name)) names.Add(name);
            }
            return names.Count == 0 ? "no stops" : string.Join(" and ", names);
        }

        private string PlaceName(IVehicle vehicle, Order order)
        {
            if (vehicle is Craft) return CraftPlace(vehicle, order);
            if (order.Kind == OrderKind.Waypoint) return $"Waypoint {order.Tile}";
            if (order.IsDepot) return $"Depot {order.Tile}";
            if (vehicle is Train)
            {
                var station = simulation.RailStationAt(order.Tile);
                return station != null ? $"{station.Town.Name} {order.Tile}" : "(removed)";
            }
            if (vehicle is Bus)
            {
                var stop = simulation.StopAt(order.Tile);
                return stop != null ? $"{stop.Town.Name} {order.Tile}" : "(removed)";
            }
            return simulation.TruckStopAt(order.Tile) != null ? $"Truck stop {order.Tile}" : "(removed)";
        }

        private string CraftPlace(IVehicle vehicle, Order order)
        {
            if (order.IsDepot) return $"{(vehicle is Ship ? "Depot" : "Hangar")} {order.Tile}";
            var station = vehicle is Ship ? (HubStation)simulation.DockAt(order.Tile) : simulation.AirportAt(order.Tile);
            if (station != null) return $"{station.Town.Name} {order.Tile}";
            foreach (var buoy in simulation.Buoys)
            {
                if (buoy.Equals(order.Tile)) return $"Buoy {order.Tile}";
            }
            return "(removed)";
        }

        private static string Words(ConditionVariable variable)
        {
            switch (variable)
            {
                case ConditionVariable.LoadPercentage: return "load %";
                case ConditionVariable.Reliability: return "reliability";
                case ConditionVariable.AgeYears: return "age in years";
                case ConditionVariable.RequiresService: return "service";
                default: return "always";
            }
        }

        private static readonly string[] ComparatorSigns = { "=", "not", "<", "<=", ">", ">=" };

        private static T Next<T>(T value) where T : Enum
        {
            var all = (T[])Enum.GetValues(typeof(T));
            return all[(Array.IndexOf(all, value) + 1) % all.Length];
        }

        private void DrawOrdersWindow()
        {
            var vehicle = OrderVehicle();
            if (vehicle == null) GUILayout.Label("That vehicle is gone.");
            else DrawOrderList(vehicle, true);
        }

        /// <summary>
        /// One vehicle's order list, in its own window or inside the train and Orders tool panels,
        /// which have their own buttons for adding places and starting.
        /// </summary>
        private void DrawOrderList(IVehicle vehicle, bool inWindow)
        {
            int id = IdOf(vehicle);
            var follower = (IHasOrders)vehicle;
            var orders = follower.Orders;
            int sharing = 0;
            foreach (var _ in simulation.Sharing(follower)) sharing++;

            GUILayout.Label($"{vehicle.Kind} {vehicle.Number}{(sharing > 1 ? $": {sharing} vehicles share these orders" : "")}");
            if (orders.LateSeconds != 0f)
            {
                float days = orders.LateSeconds / simulation.Settings.daySeconds;
                GUILayout.Label($"{Mathf.Abs(days):0} days {(days > 0f ? "late" : "early")}");
            }

            // Sent after the list is drawn, so that it does not change under the loop.
            Command act = null;
            if (orders.All.Count == 0) GUILayout.Label("No orders yet.");
            for (int i = 0; i < orders.All.Count; i++)
            {
                var order = orders.All[i];
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                var mark = i == orders.Index ? "> " : "";
                GUILayout.Label($"{mark}{i + 1}. {(order.Kind == OrderKind.Conditional ? $"Jump to {order.JumpTo + 1} if" : PlaceName(vehicle, order))}");
                if (Small("Go")) act = new SkipToOrderCommand(id, i);
                if (Small("x")) act = new RemoveOrderCommand(id, i);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (order.Kind == OrderKind.Station)
                {
                    string load = order.Load == LoadChoice.IfPossible ? "Load" : order.Load == LoadChoice.Full ? "Full load" : "No loading";
                    string unload = order.Unload == UnloadChoice.IfAccepted ? "Deliver" : order.Unload == UnloadChoice.Unload ? "Unload all"
                        : order.Unload == UnloadChoice.Transfer ? "Transfer" : "No unloading";
                    if (Small(load)) act = new SetOrderLoadCommand(id, i, Next(order.Load));
                    // Ships and aircraft deliver or keep what they have; they cannot transfer yet.
                    var after = vehicle is Craft ? (order.Unload == UnloadChoice.None ? UnloadChoice.IfAccepted : UnloadChoice.None) : Next(order.Unload);
                    if (Small(unload)) act = new SetOrderUnloadCommand(id, i, after);
                }
                else if (order.IsDepot)
                {
                    string depot = order.Depot == DepotChoice.Go ? "Call and carry on"
                        : order.Depot == DepotChoice.ServiceIfNeeded ? "Only if a service is due" : "Stop there";
                    var then = vehicle is Craft ? (order.Depot == DepotChoice.Stop ? DepotChoice.Go : DepotChoice.Stop) : Next(order.Depot);
                    if (Small(depot)) act = new SetOrderDepotCommand(id, i, then);
                }
                else if (order.Kind == OrderKind.Conditional) act = DrawCondition(follower, i, order) ?? act;
                GUILayout.EndHorizontal();

                if (showTimetable && order.Kind != OrderKind.Conditional) act = DrawTimes(follower, i, order) ?? act;
                GUILayout.EndVertical();
            }

            GUILayout.BeginHorizontal();
            if (inWindow)
            {
                bool adding = placing != null && placing(default) is AddOrderCommand;
                if (Small(adding ? "Done adding" : "Add places"))
                {
                    if (adding) placing = null;
                    else placing = tile => new AddOrderCommand(id, tile);
                    message = adding ? "" : "Click stops, stations, depots or waypoints in order.";
                }
            }
            if (Small("Add condition")) act = new AddConditionalOrderCommand(follower);
            if (inWindow && vehicle is RoadVehicle road && road.Parked && Small("Start")) act = new StartVehicleCommand(road.Id);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            showTimetable = GUILayout.Toggle(showTimetable, "Timetable");
            if (showTimetable)
            {
                if (Small(orders.Autofilling ? "Stop timing" : "Time the next round")) act = new AutofillTimetableCommand(follower, !orders.Autofilling);
                if (Small("Reset lateness")) act = new ResetLatenessCommand(follower);
            }
            GUILayout.EndHorizontal();

            act = DrawSharing(vehicle, sharing) ?? act;
            if (act != null) Do(act, r => message = r.Error ?? "");
        }

        private Command DrawCondition(IHasOrders follower, int i, Order order)
        {
            var variable = order.Variable;
            var compare = order.Compare;
            int value = order.Value, jump = order.JumpTo;
            bool changed = false;
            if (Small(Words(variable)))
            {
                variable = Next(variable);
                changed = true;
            }
            if (variable == ConditionVariable.RequiresService)
            {
                if (Small(compare == Comparator.NotEqual ? "not due" : "due"))
                {
                    compare = compare == Comparator.NotEqual ? Comparator.Equal : Comparator.NotEqual;
                    changed = true;
                }
            }
            else if (variable != ConditionVariable.Always)
            {
                if (Small(ComparatorSigns[(int)compare]))
                {
                    compare = Next(compare);
                    changed = true;
                }
                int step = variable == ConditionVariable.AgeYears ? 1 : 10;
                if (Small("-"))
                {
                    value -= step;
                    changed = true;
                }
                GUILayout.Label(value.ToString(), GUILayout.ExpandWidth(false));
                if (Small("+"))
                {
                    value += step;
                    changed = true;
                }
            }
            if (Small("Target"))
            {
                jump = (jump + 1) % follower.Orders.All.Count;
                if (jump == i) jump = (jump + 1) % follower.Orders.All.Count;
                changed = true;
            }
            return changed ? new SetOrderConditionCommand(follower, i, variable, compare, value, jump) : null;
        }

        private Command DrawTimes(IHasOrders follower, int i, Order order)
        {
            int wait = order.WaitDays, travel = order.TravelDays;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Travel {travel} d", GUILayout.ExpandWidth(false));
            if (Small("-")) travel--;
            if (Small("+")) travel++;
            if (order.Kind == OrderKind.Station)
            {
                GUILayout.Label($"Stay {wait} d", GUILayout.ExpandWidth(false));
                if (Small("-")) wait--;
                if (Small("+")) wait++;
            }
            GUILayout.EndHorizontal();
            return wait != order.WaitDays || travel != order.TravelDays ? new SetTimetableCommand(follower, i, wait, travel) : null;
        }

        private Command DrawSharing(IVehicle vehicle, int sharing)
        {
            var follower = (IHasOrders)vehicle;
            var others = new List<IVehicle>();
            foreach (var other in simulation.Vehicles)
            {
                if (other != vehicle && other.Owner == vehicle.Owner && other.Kind == vehicle.Kind) others.Add(other);
            }

            Command act = null;
            GUILayout.BeginHorizontal();
            if (others.Count > 0)
            {
                var source = others[sourcePick % others.Count];
                if (Small($"From {source.Kind} {source.Number}")) sourcePick++;
                if (Small("Share its orders")) act = new ShareOrdersCommand(follower, (IHasOrders)source);
                if (Small("Copy them")) act = new CopyOrdersCommand(follower, (IHasOrders)source);
            }
            if (sharing > 1 && Small("Stop sharing")) act = new StopSharingCommand(follower);
            GUILayout.EndHorizontal();
            return act;
        }
    }
}
