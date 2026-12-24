using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Orders, for every kind of vehicle, and the choices that go with the building tools.</summary>
    public partial class GameRunner
    {
        private static readonly Rect BuildOptions = new Rect(320, 10, 340, 80);
        private RailType railType;
        private SignalType signalType;
        private RoadVehicle vehicle;
        private bool addingRoadOrders;
        private Vector2 ordersScroll;

        private bool UsesRailType => tool == Tool.Rail || tool == Tool.Station || tool == Tool.Curve || tool == Tool.Depot
            || tool == Tool.RailBridge || tool == Tool.RailTunnel || tool == Tool.Convert;

        private bool HasBuildOptions => UsesRailType || tool == Tool.Signal;

        private void ResetOrdersPanel()
        {
            vehicle = null;
            addingRoadOrders = false;
        }

        /// <summary>Which kind of rail or signal to build.</summary>
        private void DrawBuildOptions()
        {
            if (!HasBuildOptions || showFinances) return;
            GUILayout.BeginArea(BuildOptions, GUI.skin.box);
            if (tool == Tool.Signal)
            {
                GUILayout.Label("Kind of signal");
                signalType = (SignalType)GUILayout.SelectionGrid((int)signalType, new[] { "Path", "Block", "Entry", "Exit", "Combo" }, 5);
            }
            else
            {
                GUILayout.Label("Kind of rail");
                var kinds = new List<RailType>();
                foreach (RailType kind in System.Enum.GetValues(typeof(RailType)))
                {
                    if (simulation.Available(kind)) kinds.Add(kind);
                }
                // A newly loaded game may be from before the chosen kind.
                if (!kinds.Contains(railType)) railType = RailType.Rail;
                var names = kinds.ConvertAll(kind => kind.ToString()).ToArray();
                railType = kinds[GUILayout.SelectionGrid(kinds.IndexOf(railType), names, 4)];
            }
            GUILayout.EndArea();
        }

        /// <summary>The window for buses and trucks, shown with the Orders tool.</summary>
        private void DrawOrdersPanel()
        {
            if (tool != Tool.Orders || showFinances) return;
            GUILayout.BeginArea(TrainPanel, GUI.skin.box);
            ordersScroll = GUILayout.BeginScrollView(ordersScroll);

            var mine = new List<RoadVehicle>();
            var names = new List<string>();
            int buses = 0, trucks = 0;
            foreach (var bus in simulation.Buses)
            {
                if (bus.Owner != localCompany) continue;
                mine.Add(bus);
                names.Add($"Bus {++buses}");
            }
            foreach (var truck in simulation.Trucks)
            {
                if (truck.Owner != localCompany) continue;
                mine.Add(truck);
                names.Add($"Truck {++trucks}");
            }
            // Sold or destroyed.
            if (vehicle != null && !mine.Contains(vehicle)) vehicle = null;

            if (mine.Count == 0) GUILayout.Label("You have no buses or trucks.");
            else
            {
                int selected = mine.IndexOf(vehicle);
                int picked = GUILayout.SelectionGrid(selected, names.ToArray(), 4);
                if (picked >= 0 && picked != selected)
                {
                    vehicle = mine[picked];
                    addingRoadOrders = false;
                }
            }
            if (vehicle != null) DrawRoadVehicle();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawRoadVehicle()
        {
            string doing = vehicle.BrokenDown ? "Broken down" : vehicle.Parked ? "Stopped in a depot"
                : vehicle.GoingToDepot ? "Going to be sold" : vehicle.AtStop ? "Waiting" : "Driving";
            GUILayout.Label($"{doing}, reliability {vehicle.ReliabilityPercent}%");
            DrawOrders(vehicle, vehicle.Id);

            if (GUILayout.Button(addingRoadOrders ? "Done adding orders" : "Add orders"))
            {
                addingRoadOrders = !addingRoadOrders;
                message = addingRoadOrders ? "Click stops, road depots or road waypoints in order." : "";
            }
            if (vehicle.Parked && GUILayout.Button("Start")) Do(new StartVehicleCommand(vehicle.Id), r => message = r.Error ?? "");
        }

        private void ClickWithOrdersTool(TileCoord tile)
        {
            if (addingRoadOrders && vehicle != null)
            {
                Do(new AddOrderCommand(vehicle.Id, tile), r => message = r.Error ?? "Order added.");
                return;
            }
            var all = new List<RoadVehicle>();
            all.AddRange(simulation.Buses);
            all.AddRange(simulation.Trucks);
            foreach (var other in all)
            {
                if (other.Owner != localCompany) continue;
                other.GetSegment(out var from, out var to, out var fraction);
                if ((fraction < 0.5f ? from : to).Equals(tile)) vehicle = other;
            }
        }

        /// <summary>The order list: click a place to head there now, or a choice to change it.</summary>
        private void DrawOrders(IHasOrders owner, int id)
        {
            var orders = owner.Orders.All;
            Command command = null;
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i];
                GUILayout.BeginHorizontal();
                string current = i == owner.Orders.Index ? "> " : "";
                if (GUILayout.Button($"{current}{i + 1}. {PlaceName(owner, order)}")) command = new SkipToOrderCommand(id, i);
                if (GUILayout.Button("x", GUILayout.Width(24f))) command = new RemoveOrderCommand(id, i);
                GUILayout.EndHorizontal();

                if (order.Kind == OrderKind.Waypoint) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Space(20f);
                if (order.IsDepot)
                {
                    string depot = order.Depot == DepotChoice.Go ? "Call and carry on"
                        : order.Depot == DepotChoice.ServiceIfNeeded ? "Only if a service is due" : "Stop there";
                    if (GUILayout.Button(depot)) command = new SetOrderDepotCommand(id, i, (DepotChoice)(((int)order.Depot + 1) % 3));
                }
                else
                {
                    string load = order.Load == LoadChoice.IfPossible ? "Load" : order.Load == LoadChoice.Full ? "Full load" : "No loading";
                    string unload = order.Unload == UnloadChoice.IfAccepted ? "Deliver" : order.Unload == UnloadChoice.Unload ? "Unload all"
                        : order.Unload == UnloadChoice.Transfer ? "Transfer" : "No unloading";
                    if (GUILayout.Button(load)) command = new SetOrderLoadCommand(id, i, (LoadChoice)(((int)order.Load + 1) % 3));
                    if (GUILayout.Button(unload)) command = new SetOrderUnloadCommand(id, i, (UnloadChoice)(((int)order.Unload + 1) % 4));
                }
                GUILayout.EndHorizontal();
            }
            // Done after the loop, since it can change the list being drawn.
            if (command != null) Do(command, r => message = r.Error ?? "");
        }

        private string PlaceName(IHasOrders owner, Order order)
        {
            if (order.Kind == OrderKind.Waypoint) return $"Waypoint {order.Tile}";
            if (order.IsDepot) return $"Depot {order.Tile}";
            if (owner is Train)
            {
                var station = simulation.RailStationAt(order.Tile);
                return station != null ? $"{station.Town.Name} {order.Tile}" : "(removed)";
            }
            if (owner is Bus)
            {
                var stop = simulation.StopAt(order.Tile);
                return stop != null ? $"{stop.Town.Name} {order.Tile}" : "(removed)";
            }
            return simulation.TruckStopAt(order.Tile) != null ? $"Truck stop {order.Tile}" : "(removed)";
        }
    }
}
