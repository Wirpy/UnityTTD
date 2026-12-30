using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The Orders tool for buses and trucks, and the choices that go with the building tools.</summary>
    public partial class GameRunner
    {
        /// <summary>In the order of <see cref="SignalType"/>.</summary>
        private static readonly string[] SignalNames = { "Path", "Block", "Entry", "Exit", "Combo" };

        private RailType railType;
        private SignalType signalType;
        private RoadVehicle vehicle;
        private bool addingRoadOrders;
        private Vector2 ordersScroll;

        private bool UsesRailType => tool == Tool.Rail || tool == Tool.Station || tool == Tool.Curve || tool == Tool.Depot
            || tool == Tool.RailBridge || tool == Tool.RailTunnel || tool == Tool.Convert;

        private bool HasBuildOptions => UsesRailType && MoreThanOneRail || tool == Tool.Signal || tool == Tool.Trees;

        /// <summary>Whether there is a kind of rail to choose between yet.</summary>
        private bool MoreThanOneRail
        {
            get
            {
                int kinds = 0;
                foreach (RailType kind in System.Enum.GetValues(typeof(RailType))) if (simulation.Available(kind)) kinds++;
                return kinds > 1;
            }
        }

        private SignalLook signalLook;
        /// <summary>Tiles between dragged signals, or 0 for the setting.</summary>
        private int signalSpacing;
        private static readonly string[] SignalLookNames = { "By the year", "Lights", "Semaphores" };
        /// <summary>The kind of tree to plant, or -1 for a mixed wood.</summary>
        private int treeSpecies = -1;
        private bool scatterForest;

        private void ResetOrdersPanel()
        {
            vehicle = null;
            addingRoadOrders = false;
        }

        /// <summary>Which kind of rail or signal to build.</summary>
        private void DrawBuildOptions()
        {
            if (tool == Tool.Signal)
            {
                GUILayout.Label($"{T("Kind of signal")}: {T(SignalNames[(int)signalType])}");
                var row = GUILayoutUtility.GetRect(10f, 34f, GUILayout.ExpandWidth(true));
                float width = Mathf.Floor(row.width / SignalNames.Length);
                for (int i = 0; i < SignalNames.Length; i++)
                {
                    var button = new Rect(row.x + i * width, row.y, width, row.height);
                    if (IconButtonAt(button, "signal:" + i, T(SignalNames[i]), (int)signalType == i, barButtons[(int)Tint.Green])) signalType = (SignalType)i;
                }
                signalLook = (SignalLook)GUILayout.SelectionGrid((int)signalLook, Translated(SignalLookNames), 3);
                int spacing = signalSpacing > 0 ? signalSpacing : simulation.Settings.dragSignalSpacing;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{T("Tiles between dragged signals")}: {spacing}");
                if (GUILayout.Button("-", GUILayout.Width(30f))) signalSpacing = Mathf.Max(1, spacing - 1);
                if (GUILayout.Button("+", GUILayout.Width(30f))) signalSpacing = Mathf.Min(20, spacing + 1);
                GUILayout.EndHorizontal();
            }
            else if (tool == Tool.Trees)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(treeSpecies < 0 ? T("Mixed trees") : $"{T("Tree kind")} {treeSpecies + 1}");
                if (GUILayout.Button("<", GUILayout.Width(30f))) treeSpecies = treeSpecies < 0 ? GameMap.TreeSpecies - 1 : treeSpecies - 1;
                if (GUILayout.Button(">", GUILayout.Width(30f))) treeSpecies = treeSpecies == GameMap.TreeSpecies - 1 ? -1 : treeSpecies + 1;
                GUILayout.EndHorizontal();
                scatterForest = GUILayout.Toggle(scatterForest, T("Scatter a forest around a click"));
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
        }

        /// <summary>The window for buses and trucks, shown with the Orders tool.</summary>
        private void DrawOrdersPanel()
        {
            ordersScroll = GUILayout.BeginScrollView(ordersScroll);

            var mine = new List<RoadVehicle>();
            var names = new List<string>();
            int buses = 0, trucks = 0, trams = 0;
            foreach (var bus in simulation.Buses)
            {
                if (bus.Owner != localCompany) continue;
                mine.Add(bus);
                names.Add($"Bus {++buses}");
            }
            foreach (var tram in simulation.Trams)
            {
                if (tram.Owner != localCompany) continue;
                mine.Add(tram);
                names.Add($"Tram {++trams}");
            }
            foreach (var truck in simulation.Trucks)
            {
                if (truck.Owner != localCompany) continue;
                mine.Add(truck);
                names.Add($"Truck {++trucks}");
            }
            // Sold or destroyed.
            if (vehicle != null && !mine.Contains(vehicle)) vehicle = null;

            if (mine.Count == 0) GUILayout.Label("You have no buses, trams or trucks.");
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
        }

        private void DrawRoadVehicle()
        {
            string doing = vehicle.BrokenDown ? "Broken down" : vehicle.Parked ? "Stopped in a depot"
                : vehicle.GoingToDepot ? "Going to be sold" : vehicle.AtStop ? "Waiting" : "Driving";
            GUILayout.Label($"{doing}, reliability {vehicle.ReliabilityPercent}%");
            DrawOrderList(vehicle, false);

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
            all.AddRange(simulation.Trams);
            foreach (var other in all)
            {
                if (other.Owner != localCompany) continue;
                other.GetSegment(out var from, out var to, out var fraction);
                if ((fraction < 0.5f ? from : to).Equals(tile)) vehicle = other;
            }
        }
    }
}
