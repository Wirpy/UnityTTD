using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The parts of the screen and controls that deal with cargo.</summary>
    public partial class GameRunner
    {
        private TruckStop truckFrom;
        /// <summary>Set while the player chooses which of several cargoes a new truck carries.</summary>
        private TruckStop truckTo;
        private bool fullLoad;
        /// <summary>The bus picked to buy; null for the newest there is.</summary>
        private string busModel;

        /// <summary>A button for each bus on sale, while the bus tool is picked.</summary>
        private void DrawBusChoice()
        {
            if (tool != Tool.Bus) return;
            var buses = simulation.RoadTypesOnSale(null, localCompany);
            if (buses.Count == 0) GUILayout.Label("No bus is on sale yet.");
            // One that has gone off sale is forgotten.
            if (busModel != null && !buses.Exists(t => t.name == busModel)) busModel = null;
            var picked = busModel ?? simulation.NewestRoadType(null, localCompany)?.name;
            foreach (var type in buses)
            {
                string mark = type.name == picked ? "> " : "";
                if (LongButton($"{mark}{type.name}: {Offer(type)}")) busModel = type.name;
            }
        }

        private string Offer(RoadVehicleType type) =>
            $"{Money(simulation.Price(type.price))}, {type.capacity} aboard, speed {Mathf.RoundToInt(type.tilesPerSecond * simulation.Settings.speedPerTilePerSecond)}";

        private void PickTruckStop(TileCoord tile)
        {
            var stop = simulation.TruckStopAt(tile);
            if (stop == null) message = "Click on a truck stop.";
            else if (truckFrom == null)
            {
                truckFrom = stop;
                message = "Now click where to deliver.";
            }
            else
            {
                var cargoes = simulation.CargoBetween(truckFrom, stop);
                if (cargoes.Count > 1 || (cargoes.Count == 1 && simulation.RoadTypesOnSale(cargoes[0], localCompany).Count > 1))
                {
                    truckTo = stop;
                    message = "Pick a truck.";
                }
                else BuyTruckFor(stop, null);
            }
        }

        private void BuyTruckFor(TruckStop to, string cargoId, string model = null)
        {
            Do(new BuyTruckCommand(truckFrom.Tile, to.Tile, fullLoad, cargoId, model), r => message = r.Error ?? "Truck bought.");
            truckFrom = null;
            truckTo = null;
        }

        /// <summary>A button for each truck that can carry something between the two chosen stops.</summary>
        private void DrawCargoChoice()
        {
            if (truckTo == null) return;
            if (tool != Tool.Truck || truckFrom == null)
            {
                truckTo = null;
                return;
            }
            foreach (var cargoId in simulation.CargoBetween(truckFrom, truckTo))
            {
                var name = simulation.Cargo.Content.Cargo(cargoId).name;
                foreach (var type in simulation.RoadTypesOnSale(cargoId, localCompany))
                {
                    if (!LongButton($"{name}: {type.name}, {Offer(type)}")) continue;
                    BuyTruckFor(truckTo, cargoId, type.name);
                    return;
                }
            }
        }

        /// <summary>Writes industry names, what waits at each truck stop, and each truck's load.</summary>
        private void DrawCargoLabels()
        {
            if (Event.current.type != EventType.Repaint) return;
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (!playerOptions.industryNames) break;
                if (!world.IsDrawn(industry.Tile)) continue;
                var at = new Vector3(industry.Tile.X + industry.Width / 2f, industry.Type.height + 0.6f, industry.Tile.Y + industry.Depth / 2f);
                var text = industry.Rate > 0 ? $"{industry.Type.name} ({industry.Rate})" : industry.Type.name;
                Label(at, text);
            }

            if (!playerOptions.cargoLabels) return;
            foreach (var stop in simulation.TruckStops) LabelWaiting(stop.Cargo);
            foreach (var station in simulation.RailStations) LabelWaiting(station.Cargo);

            foreach (var bus in simulation.Buses)
            {
                if (!bus.BrokenDown) continue;
                bus.GetSegment(out var from, out var to, out var fraction);
                Label(new Vector3(Mathf.Lerp(from.X, to.X, fraction) + 0.5f, 0.8f, Mathf.Lerp(from.Y, to.Y, fraction) + 0.5f), "Broken down");
            }

            foreach (var truck in simulation.Trucks)
            {
                truck.GetSegment(out var from, out var to, out var fraction);
                var x = Mathf.Lerp(from.X, to.X, fraction) + 0.5f;
                var z = Mathf.Lerp(from.Y, to.Y, fraction) + 0.5f;
                var load = $"{truck.Load} {simulation.Cargo.Content.Cargo(truck.CargoId).name.ToLowerInvariant()}";
                Label(new Vector3(x, 0.8f, z), truck.BrokenDown ? "Broken down" : load);
            }
        }

        private void LabelWaiting(CargoStation station)
        {
            var lines = new List<string>();
            foreach (var cargoId in station.ServedCargo)
            {
                var name = simulation.Cargo.Content.Cargo(cargoId).name.ToLowerInvariant();
                lines.Add($"{station.Waiting(cargoId)} {name} ({station.Rating(cargoId) * 100 / StationRating.Maximum}%)");
            }
            if (lines.Count == 0) return;
            Label(new Vector3(station.Tile.X + 0.1f, 1.1f, station.Tile.Y + 0.1f), string.Join("\n", lines), 18f * lines.Count);
        }

        private void Label(Vector3 world, string text, float height = 36f)
        {
            var point = Camera.main.WorldToScreenPoint(world);
            if (point.z <= 0f) return;
            var area = new Rect(point.x / uiScale - 60f, (Screen.height - point.y) / uiScale + 2f - height, 120f, height);
            if (OverBars(area)) return;
            GUI.Label(area, text, mapText);
        }
    }
}
