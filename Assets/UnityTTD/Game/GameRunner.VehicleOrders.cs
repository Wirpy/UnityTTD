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
            int count = orders.All.Count;
            if (current.Picked >= count) current.Picked = -1;
            for (int i = 0; i < count; i++)
            {
                var order = orders.All[i];
                var row = GUILayoutUtility.GetRect(100f, 17f, GUILayout.ExpandWidth(true));
                DrawOrderRow(row, vehicle, i, order, orders.Index);
                act = DragOrder(id, i, order, row) ?? act;
                if (dates != null && i < dates.Length) DrawDates(dates[i]);
            }
            var end = GUILayoutUtility.GetRect(100f, 17f, GUILayout.ExpandWidth(true));
            GUI.Label(end, T(count == 0 ? "- - No orders - -" : sharing > 1 ? "- - End of shared orders - -" : "- - End of orders - -"), oneLine);
            // A drag let go anywhere else moves nothing.
            if (Event.current.rawType == EventType.MouseUp && draggedOrderOf == id) draggedOrder = -1;
            GUILayout.FlexibleSpace();

            // What can be done with the picked order, then with the list, along the bottom as in OpenTTD.
            int picked = current.Picked;
            if (picked >= 0) act = DrawPicked(vehicle, picked, orders.All[picked], inWindow) ?? act;

            GUILayout.BeginHorizontal();
            // Skip goes to the picked order, or past the one under way.
            GUI.enabled = count > 0;
            if (Wide("Skip")) act = new SkipToOrderCommand(id, picked >= 0 ? picked : (orders.Index + 1) % count);
            GUI.enabled = picked >= 0;
            if (Wide("Delete"))
            {
                act = new RemoveOrderCommand(id, picked);
                current.Picked = -1;
            }
            GUI.enabled = true;
            if (inWindow)
            {
                bool adding = placing != null && placing(default) is AddOrderCommand;
                if (GUILayout.Toggle(adding, T("Go to"), GUI.skin.button, GUILayout.ExpandWidth(true)) != adding)
                {
                    if (adding) placing = null;
                    else placing = tile => new AddOrderCommand(id, tile);
                    message = adding ? "" : vehicle is Aircraft ? "Click airports in order; a hangar to stop there. Helicopters can use oil rigs."
                        : "Click stops, stations, depots or waypoints in order.";
                }
            }
            if (Wide(vehicle is Aircraft ? "Nearest hangar" : "Nearest depot")) act = new AddNearestDepotOrderCommand(id);
            if (Wide("Add condition")) act = new AddConditionalOrderCommand(follower);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            showTimetable = GUILayout.Toggle(showTimetable, T("Timetable"), GUI.skin.button, GUILayout.ExpandWidth(false));
            if (showTimetable)
            {
                if (Small(orders.Autofilling ? "Stop timing" : "Time the next round")) act = new AutofillTimetableCommand(follower, !orders.Autofilling);
                if (Small("Reset lateness")) act = new ResetLatenessCommand(follower);
                if (Small(expectedDates ? "Expected" : "Scheduled")) expectedDates = !expectedDates;
            }
            GUILayout.EndHorizontal();

            if (showTimetable && count > 0)
            {
                int starts = orders.StartsInDays ?? 0;
                GUILayout.BeginHorizontal();
                GUILayout.Label(starts > 0 ? $"Starts in {simulation.Duration(starts)}" : "No start date", GUILayout.ExpandWidth(false));
                if (starts > 0 && Small("-")) act = new SetTimetableStartCommand(id, starts - 10);
                if (Small("+")) act = new SetTimetableStartCommand(id, starts + 10);
                GUILayout.EndHorizontal();
                DrawTimetableTools(follower);
            }

            act = DrawSharing(vehicle, sharing) ?? act;
            if (sharing > 1) DrawSharers(follower);
            if (act != null) Do(act, r => message = r.Error ?? "");
        }

        private static bool Wide(string text) => GUILayout.Button(T(text), GUILayout.ExpandWidth(true));

        /// <summary>An order in one line, worded as OpenTTD words it.</summary>
        private string OrderText(IVehicle vehicle, Order order)
        {
            if (order.Kind == OrderKind.Conditional)
            {
                string test = order.Variable == ConditionVariable.Always ? T("always")
                    : order.Variable == ConditionVariable.RequiresService ? T(order.Compare == Comparator.NotEqual ? "when no service is due" : "when service is due")
                    : $"{T("when")} {T(Words(order.Variable))} {T(ComparatorSigns[(int)order.Compare])} {order.Value}";
                return $"{T("Jump to order")} {order.JumpTo + 1} {test}";
            }
            string place = PlaceName(vehicle, order);
            bool nonStop = !(vehicle is Craft) && !order.CallsOnTheWay;
            string go = T(order.Kind == OrderKind.Waypoint ? (nonStop ? "Go non-stop via" : "Go via") : nonStop ? "Go non-stop to" : "Go to");
            var notes = new List<string>();
            if (order.IsDepot)
            {
                if (order.Depot == DepotChoice.ServiceIfNeeded) go = T("Service at");
                if (order.Depot == DepotChoice.Stop) notes.Add(T("stop"));
                if (order.Depot == DepotChoice.Unbunch) notes.Add(T("unbunch"));
            }
            else if (order.Kind == OrderKind.Station)
            {
                if (order.Load == LoadChoice.Full) notes.Add(T(vehicle is Train ? "Full load all" : "Full load"));
                else if (order.Load == LoadChoice.FullAny) notes.Add(T("Full load any"));
                else if (order.Load == LoadChoice.None) notes.Add(T("No loading"));
                if (order.Unload == UnloadChoice.Unload) notes.Add(T("Unload all"));
                else if (order.Unload == UnloadChoice.Transfer) notes.Add(T("Transfer"));
                else if (order.Unload == UnloadChoice.None) notes.Add(T("No unloading"));
            }
            if (order.Refit.Length > 0) notes.Add(RefitName(order));
            if (showTimetable && order.TravelDays > 0) notes.Add($"{T("travel")} {simulation.Duration(order.TravelDays)}");
            if (showTimetable && order.WaitDays > 0) notes.Add($"{T("stay")} {simulation.Duration(order.WaitDays)}");
            if (showTimetable && order.SpeedLimit > 0) notes.Add($"{T("at most")} {order.SpeedLimit} km/h");
            return $"{go} {place}{(notes.Count > 0 ? $" ({string.Join(", ", notes)})" : "")}";
        }

        private string RefitName(Order order) => order.Refit.Length == 0 ? T("No refit") : order.Refit == Order.AnyCargo ? T("Refit to what waits")
            : $"{T("Refit to")} {simulation.Cargo.Content.Cargo(order.Refit)?.name ?? order.Refit}";

        /// <summary>
        /// A row of the list. The one picked is white on dark; while one is dragged, it and the
        /// place it would go to stand out.
        /// </summary>
        private void DrawOrderRow(Rect row, IVehicle vehicle, int i, Order order, int under)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool dragging = draggedOrderOf == IdOf(vehicle) && draggedOrder >= 0;
            bool target = dragging && draggedOrder != i && row.Contains(Event.current.mousePosition);
            bool lit = current.Picked == i || dragging && draggedOrder == i;
            var was = GUI.color;
            if (lit || target)
            {
                GUI.color = target ? new Color(1f, 0.82f, 0.1f, 0.45f) : new Color(0f, 0f, 0f, 0.4f);
                GUI.DrawTexture(row, Texture2D.whiteTexture);
            }
            if (target)
            {
                // A line on the side of the row that the dragged order would end up.
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(row.x, draggedOrder < i ? row.yMax - 2f : row.y, row.width, 2f), Texture2D.whiteTexture);
            }
            GUI.color = was;
            string text = $"{(i == under ? "▶" : "   ")} {i + 1}: {OrderText(vehicle, order)}";
            if (lit && !target) Shadowed(row, text, Color.white, oneLine, false);
            else GUI.Label(row, text, oneLine);
        }

        /// <summary>The buttons of the picked order.</summary>
        private Command DrawPicked(IVehicle vehicle, int i, Order order, bool inWindow)
        {
            int id = IdOf(vehicle);
            var follower = (IHasOrders)vehicle;
            Command act = null;
            GUILayout.BeginHorizontal();
            if (order.Kind == OrderKind.Station)
            {
                bool train = vehicle is Train;
                string load = order.Load == LoadChoice.IfPossible ? "Load if possible" : order.Load == LoadChoice.None ? "No loading"
                    : !train ? "Full load" : order.Load == LoadChoice.Full ? "Full load all" : "Full load any";
                string unload = order.Unload == UnloadChoice.IfAccepted ? "Unload if accepted" : order.Unload == UnloadChoice.Unload ? "Unload all"
                    : order.Unload == UnloadChoice.Transfer ? "Transfer" : "No unloading";
                if (Wide(T(load))) act = new SetOrderLoadCommand(id, i, NextLoad(order.Load, train));
                if (Wide(T(unload))) act = new SetOrderUnloadCommand(id, i, Next(order.Unload));
            }
            else if (order.IsDepot)
            {
                string depot = order.Depot == DepotChoice.Go ? "Call and carry on"
                    : order.Depot == DepotChoice.ServiceIfNeeded ? "Only if a service is due"
                    : order.Depot == DepotChoice.Unbunch ? "Wait to unbunch" : "Stop there";
                var then = Next(order.Depot);
                if (vehicle is Craft && then == DepotChoice.ServiceIfNeeded) then = Next(then);
                if (then == DepotChoice.Unbunch && !MayUnbunch(follower)) then = DepotChoice.Go;
                if (Wide(T(depot))) act = new SetOrderDepotCommand(id, i, then);
            }
            else if (order.Kind == OrderKind.Conditional) act = DrawCondition(follower, i, order) ?? act;
            act = DrawChoices(vehicle, i, order) ?? act;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (Wide(T("Show")) && order.Kind != OrderKind.Conditional && !order.Nearest) Look(order.Tile);
            GUI.enabled = i > 0;
            if (Wide(T("Up")))
            {
                act = new MoveOrderCommand(id, i, i - 1);
                current.Picked = i - 1;
            }
            GUI.enabled = i < follower.Orders.All.Count - 1;
            if (Wide(T("Down")))
            {
                act = new MoveOrderCommand(id, i, i + 1);
                current.Picked = i + 1;
            }
            GUI.enabled = true;
            // Like adding places, this needs the window: the panels take map clicks themselves.
            if (inWindow && Wide(T("Insert before")))
            {
                placing = tile => new InsertOrderCommand(id, i, tile);
                message = $"Click the place to call at before order {i + 1}.";
            }
            GUILayout.EndHorizontal();
            if (showTimetable && order.Kind != OrderKind.Conditional) act = DrawTimes(follower, i, order) ?? act;
            return act;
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

        /// <summary>Refitting, calling on the way and where to stop along a platform.</summary>
        private Command DrawChoices(IVehicle vehicle, int i, Order order)
        {
            int id = IdOf(vehicle);
            Command act = null;
            if (order.Kind == OrderKind.Conditional) return act;
            bool carriesCargo = vehicle is Truck || vehicle is Craft craft && craft.CargoId != null
                || vehicle is Train train && train.Carriages > train.PassengerCarriages;
            if (carriesCargo && (order.Kind == OrderKind.Station || order.IsDepot))
            {
                var choices = new List<string> { "" };
                if (order.Kind == OrderKind.Station) choices.Add(Order.AnyCargo);
                foreach (var type in simulation.Cargo.Content.cargo) choices.Add(type.id);
                if (Wide(RefitName(order))) act = new SetOrderRefitCommand(id, i, choices[(choices.IndexOf(order.Refit) + 1) % choices.Count]);
            }
            if (!(vehicle is Craft) && Wide(T(order.CallsOnTheWay ? "Calls on the way" : "Non-stop")))
                act = new SetOrderCallsOnTheWayCommand(id, i, !order.CallsOnTheWay);
            if (vehicle is Train && order.Kind == OrderKind.Station)
            {
                string at = order.StopAt == PlatformStop.FarEnd ? "Stop at far end" : order.StopAt == PlatformStop.Middle ? "Stop in middle" : "Stop at near end";
                if (Wide(T(at))) act = new SetOrderStopAtCommand(id, i, Next(order.StopAt));
            }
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
                if (Small($"{T("From")} {T(source.Kind.ToString())} {source.Number}")) sourcePick++;
                if (Small("Share its orders")) act = new ShareOrdersCommand(follower, (IHasOrders)source);
                if (Small("Copy them")) act = new CopyOrdersCommand(follower, (IHasOrders)source);
            }
            if (sharing > 1 && Small("Stop sharing")) act = new StopSharingCommand(follower);
            GUILayout.EndHorizontal();
            return act;
        }
    }
}
