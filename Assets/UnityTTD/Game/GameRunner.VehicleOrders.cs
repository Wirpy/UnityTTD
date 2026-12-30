using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>One vehicle's orders: what to do at each, conditions, the timetable and sharing.</summary>
    public partial class GameRunner
    {
        /// <summary>The id of the vehicle whose orders are in the window being drawn.</summary>
        private int orderVehicle => current.Id;
        /// <summary>Which other vehicle the share and copy buttons take orders from.</summary>
        private int sourcePick;
        private bool showTimetable;
        /// <summary>Whether the dates shown are when it will be there, or when it was meant to be.</summary>
        private bool expectedDates = true;

        private static int IdOf(IVehicle vehicle) => vehicle is Train train ? train.Id : vehicle is Craft craft ? craft.Id : ((RoadVehicle)vehicle).Id;

        private static OrderList OrdersOf(IVehicle vehicle) => ((IHasOrders)vehicle).Orders;

        private void OpenOrders(IVehicle vehicle)
        {
            Open(Window.Orders, id: IdOf(vehicle));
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
            if (simulation.Towns.Count == 0) return "";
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
            if (vehicle is Craft && !order.Nearest) return CraftPlace(vehicle, order);
            if (order.Nearest) return vehicle is Aircraft ? "Nearest hangar" : "Nearest depot";
            if (order.Kind == OrderKind.Waypoint || order.IsDepot) return simulation.PlaceNameAt(order.Tile) ?? "(removed)";
            if (vehicle is Train)
            {
                var station = simulation.RailStationAt(order.Tile);
                return station != null ? simulation.StationName(station) : "(removed)";
            }
            if (vehicle is Bus)
            {
                var stop = simulation.StopAt(order.Tile);
                return stop != null ? simulation.StationName(stop) : "(removed)";
            }
            var loading = simulation.TruckStopAt(order.Tile);
            return loading != null ? simulation.TruckStopName(loading) : "(removed)";
        }

        private string CraftPlace(IVehicle vehicle, Order order)
        {
            if (order.IsDepot) return vehicle is Ship ? simulation.PlaceNameAt(order.Tile) ?? "(removed)" : $"Hangar {order.Tile}";
            var station = vehicle is Ship ? (HubStation)simulation.DockAt(order.Tile) : simulation.LandingPlaceAt(order.Tile);
            if (station != null) return simulation.StationName(station);
            foreach (var buoy in simulation.Buoys)
            {
                if (buoy.Equals(order.Tile)) return simulation.PlaceNameAt(order.Tile);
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
                case ConditionVariable.MaxSpeed: return "top speed km/h";
                case ConditionVariable.RemainingLifetime: return "years of life left";
                case ConditionVariable.MaxReliability: return "best reliability";
                default: return "always";
            }
        }

        private static readonly string[] ComparatorSigns = { "=", "not", "<", "<=", ">", ">=" };

        private static bool MayUnbunch(IHasOrders vehicle)
        {
            foreach (var order in vehicle.Orders.All)
            {
                if (order.Kind == OrderKind.Conditional || order.FullLoad || order.IsDepot && order.Depot == DepotChoice.Unbunch) return false;
            }
            return true;
        }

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

            GUILayout.Label($"{Titled(vehicle)}{(sharing > 1 ? $": {sharing} vehicles share these orders" : "")}");
            if (orders.LateSeconds != 0f)
            {
                float days = orders.LateSeconds / simulation.Settings.daySeconds;
                GUILayout.Label($"{simulation.Duration(days)} {(days > 0f ? "late" : "early")}");
            }

            var dates = showTimetable ? simulation.TimetableDates(follower, expectedDates) : null;
            // Sent after the list is drawn, so that it does not change under the loop.
            Command act = null;
            if (orders.All.Count == 0) GUILayout.Label("No orders yet.");
            for (int i = 0; i < orders.All.Count; i++)
            {
                var order = orders.All[i];
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                var mark = i == orders.Index ? "> " : "";
                // A click shows where it is; dragged onto another, it moves there.
                GUILayout.Label($"{mark}{i + 1}. {(order.Kind == OrderKind.Conditional ? $"Jump to {order.JumpTo + 1} if" : PlaceName(vehicle, order))}");
                if (Small("Go")) act = new SkipToOrderCommand(id, i);
                if (Small("x")) act = new RemoveOrderCommand(id, i);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (order.Kind == OrderKind.Station)
                {
                    bool train = vehicle is Train;
                    string load = order.Load == LoadChoice.IfPossible ? "Load" : order.Load == LoadChoice.None ? "No loading"
                        : !train ? "Full load" : order.Load == LoadChoice.Full ? "Full load all" : "Full load any";
                    string unload = order.Unload == UnloadChoice.IfAccepted ? "Deliver" : order.Unload == UnloadChoice.Unload ? "Unload all"
                        : order.Unload == UnloadChoice.Transfer ? "Transfer" : "No unloading";
                    if (Small(load)) act = new SetOrderLoadCommand(id, i, NextLoad(order.Load, train));
                    if (Small(unload)) act = new SetOrderUnloadCommand(id, i, Next(order.Unload));
                }
                else if (order.IsDepot)
                {
                    string depot = order.Depot == DepotChoice.Go ? "Call and carry on"
                        : order.Depot == DepotChoice.ServiceIfNeeded ? "Only if a service is due"
                        : order.Depot == DepotChoice.Unbunch ? "Wait to unbunch" : "Stop there";
                    var then = Next(order.Depot);
                    if (vehicle is Craft && then == DepotChoice.ServiceIfNeeded) then = Next(then);
                    if (then == DepotChoice.Unbunch && !MayUnbunch((IHasOrders)vehicle)) then = DepotChoice.Go;
                    if (Small(depot)) act = new SetOrderDepotCommand(id, i, then);
                }
                else if (order.Kind == OrderKind.Conditional) act = DrawCondition(follower, i, order) ?? act;
                GUILayout.EndHorizontal();

                if (dates != null && i < dates.Length) DrawDates(dates[i]);
                act = DrawChoices(vehicle, i, order, inWindow) ?? act;
                if (showTimetable && order.Kind != OrderKind.Conditional) act = DrawTimes(follower, i, order) ?? act;
                GUILayout.EndVertical();
                act = DragOrder(id, i, order, GUILayoutUtility.GetLastRect()) ?? act;
            }

            GUILayout.BeginHorizontal();
            if (inWindow)
            {
                bool adding = placing != null && placing(default) is AddOrderCommand;
                if (Small(adding ? "Done adding" : "Add places"))
                {
                    if (adding) placing = null;
                    else placing = tile => new AddOrderCommand(id, tile);
                    message = adding ? "" : vehicle is Aircraft ? "Click airports in order; a hangar to stop there. Helicopters can use oil rigs."
                        : "Click stops, stations, depots or waypoints in order.";
                }
            }
            if (Small(vehicle is Aircraft ? "Nearest hangar" : "Nearest depot")) act = new AddNearestDepotOrderCommand(id);
            if (Small("Add condition")) act = new AddConditionalOrderCommand(follower);
            if (inWindow && vehicle is RoadVehicle road) DrawRoadButtons(road);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            showTimetable = GUILayout.Toggle(showTimetable, "Timetable");
            if (showTimetable)
            {
                if (Small(orders.Autofilling ? "Stop timing" : "Time the next round")) act = new AutofillTimetableCommand(follower, !orders.Autofilling);
                if (Small("Reset lateness")) act = new ResetLatenessCommand(follower);
                if (Small(expectedDates ? "Expected" : "Scheduled")) expectedDates = !expectedDates;
            }
            GUILayout.EndHorizontal();

            if (showTimetable && orders.All.Count > 0)
            {
                int starts = orders.StartsInDays ?? 0;
                GUILayout.BeginHorizontal();
                GUILayout.Label(starts > 0 ? $"Starts in {simulation.Duration(starts)}" : "No start date", GUILayout.ExpandWidth(false));
                if (starts > 0 && Small("-")) act = new SetTimetableStartCommand(id, starts - 10);
                if (Small("+")) act = new SetTimetableStartCommand(id, starts + 10);
                GUILayout.EndHorizontal();
            }

            if (showTimetable && orders.All.Count > 0) DrawTimetableTools(follower);
            act = DrawSharing(vehicle, sharing) ?? act;
            if (sharing > 1) DrawSharers(follower);
            if (act != null) Do(act, r => message = r.Error ?? "");
        }

        /// <summary>The loading choice after this one. Only a train can hold more than one cargo.</summary>
        private static LoadChoice NextLoad(LoadChoice load, bool train)
        {
            switch (load)
            {
                case LoadChoice.IfPossible: return LoadChoice.Full;
                case LoadChoice.Full: return train ? LoadChoice.FullAny : LoadChoice.None;
                case LoadChoice.FullAny: return LoadChoice.None;
                default: return LoadChoice.IfPossible;
            }
        }

        /// <summary>Moving the order, refitting, calling on the way and where to stop along a platform.</summary>
        private Command DrawChoices(IVehicle vehicle, int i, Order order, bool inWindow)
        {
            int id = IdOf(vehicle);
            Command act = null;
            GUILayout.BeginHorizontal();
            if (i > 0 && Small("Up")) act = new MoveOrderCommand(id, i, i - 1);
            if (i < OrdersOf(vehicle).All.Count - 1 && Small("Down")) act = new MoveOrderCommand(id, i, i + 1);
            // Like adding places, this needs the window: the panels take map clicks themselves.
            if (inWindow && Small("Insert"))
            {
                placing = tile => new InsertOrderCommand(id, i, tile);
                message = $"Click the place to call at before order {i + 1}.";
            }
            GUILayout.EndHorizontal();
            if (order.Kind == OrderKind.Conditional) return act;

            GUILayout.BeginHorizontal();
            bool carriesCargo = vehicle is Truck || vehicle is Craft craft && craft.CargoId != null
                || vehicle is Train train && train.Carriages > train.PassengerCarriages;
            if (carriesCargo && (order.Kind == OrderKind.Station || order.IsDepot))
            {
                var choices = new List<string> { "" };
                if (order.Kind == OrderKind.Station) choices.Add(Order.AnyCargo);
                foreach (var type in simulation.Cargo.Content.cargo) choices.Add(type.id);
                string name = order.Refit.Length == 0 ? "No refit" : order.Refit == Order.AnyCargo ? "Refit to what waits"
                    : $"Refit to {simulation.Cargo.Content.Cargo(order.Refit)?.name ?? order.Refit}";
                if (Small(name)) act = new SetOrderRefitCommand(id, i, choices[(choices.IndexOf(order.Refit) + 1) % choices.Count]);
            }
            if (!(vehicle is Craft) && Small(order.CallsOnTheWay ? "Calls on the way" : "Non-stop"))
                act = new SetOrderCallsOnTheWayCommand(id, i, !order.CallsOnTheWay);
            if (vehicle is Train && order.Kind == OrderKind.Station)
            {
                string at = order.StopAt == PlatformStop.FarEnd ? "Stop at far end" : order.StopAt == PlatformStop.Middle ? "Stop in middle" : "Stop at near end";
                if (Small(at)) act = new SetOrderStopAtCommand(id, i, Next(order.StopAt));
            }
            GUILayout.EndHorizontal();
            return act;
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
                int step = variable == ConditionVariable.AgeYears || variable == ConditionVariable.RemainingLifetime ? 1 : 10;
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

        private void DrawDates(ExpectedCall call)
        {
            if (!call.Arrives.HasValue && !call.Leaves.HasValue) return;
            string When(DateTime date, double days) =>
                simulation.Settings.timeInMinutes ? simulation.FromNow(days) : date.ToString("d MMM yyyy");
            var text = call.Arrives.HasValue ? $"{T("Arrives")} {When(call.Arrives.Value, call.ArrivesIn.Value)}" : "";
            if (call.Leaves.HasValue) text += $"{(text == "" ? "" : ", ")}{T("leaves")} {When(call.Leaves.Value, call.LeavesIn.Value)}";
            GUILayout.Label(text);
        }

        private Command DrawTimes(IHasOrders follower, int i, Order order)
        {
            int wait = order.WaitDays, travel = order.TravelDays;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Travel {simulation.Duration(travel)}", GUILayout.ExpandWidth(false));
            travel = DaysBox($"text travel {current.Serial} {i}", travel);
            if (Small("-")) travel--;
            if (Small("+")) travel++;
            if (order.Kind == OrderKind.Station)
            {
                GUILayout.Label($"Stay {simulation.Duration(wait)}", GUILayout.ExpandWidth(false));
                wait = DaysBox($"text stay {current.Serial} {i}", wait);
                if (Small("-")) wait--;
                if (Small("+")) wait++;
            }
            GUILayout.EndHorizontal();
            // With Ctrl, the change is made to every order.
            bool everywhere = Event.current.control || Event.current.command;
            if (everywhere && (wait != order.WaitDays || travel != order.TravelDays))
            {
                var all = OrdersOf((IVehicle)follower).All;
                for (int n = 0; n < all.Count; n++)
                {
                    if (n == i || all[n].Kind == OrderKind.Conditional) continue;
                    Do(new SetTimetableCommand(follower, n, wait != order.WaitDays ? wait : all[n].WaitDays,
                        travel != order.TravelDays ? travel : all[n].TravelDays), r => message = r.Error ?? "");
                }
            }

            int limit = order.SpeedLimit;
            GUILayout.BeginHorizontal();
            GUILayout.Label(limit > 0 ? $"At most {limit} km/h" : "No speed limit", GUILayout.ExpandWidth(false));
            if (limit > 0 && Small("-")) limit -= 8;
            if (Small("+")) limit += 8;
            GUILayout.EndHorizontal();
            if (limit != order.SpeedLimit) return new SetOrderSpeedLimitCommand(IdOf((IVehicle)follower), i, limit);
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
