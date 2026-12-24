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
        private string contentProblem = "";

        /// <summary>Reads content.json. If it has a mistake, the game starts without industries and says why.</summary>
        private Content LoadContent()
        {
            contentProblem = "";
            var file = Resources.Load<TextAsset>("content");
            if (file == null) return new Content();

            try
            {
                var content = JsonUtility.FromJson<Content>(file.text);
                var problems = content.Problems();
                if (problems.Count == 0) return content;
                contentProblem = "content.json: " + string.Join(" ", problems);
            }
            catch (System.ArgumentException error)
            {
                contentProblem = "content.json could not be read: " + error.Message;
            }
            return new Content();
        }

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
                if (simulation.CargoBetween(truckFrom, stop).Count > 1)
                {
                    truckTo = stop;
                    message = "Pick what it carries.";
                }
                else BuyTruckFor(stop, null);
            }
        }

        private void BuyTruckFor(TruckStop to, string cargoId)
        {
            Do(new BuyTruckCommand(truckFrom.Tile, to.Tile, fullLoad, cargoId), r => message = r.Error ?? "Truck bought.");
            truckFrom = null;
            truckTo = null;
        }

        /// <summary>A button for each cargo the two chosen stops can trade, in the main panel.</summary>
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
                if (!GUILayout.Button(simulation.Cargo.Content.Cargo(cargoId).name)) continue;
                BuyTruckFor(truckTo, cargoId);
                break;
            }
        }

        /// <summary>Writes industry names, what waits at each truck stop, and each truck's load.</summary>
        private void DrawCargoLabels()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                var at = new Vector3(industry.Tile.X + industry.Width / 2f, industry.Type.height + 0.6f, industry.Tile.Y + industry.Depth / 2f);
                var text = industry.Rate > 0 ? $"{industry.Type.name} ({industry.Rate})" : industry.Type.name;
                Label(at, text);
            }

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

        private static void Label(Vector3 world, string text, float height = 36f)
        {
            var point = Camera.main.WorldToScreenPoint(world);
            if (point.z <= 0f) return;
            var area = new Rect(point.x - 60f, Screen.height - point.y + 2f - height, 120f, height);
            if (area.Overlaps(Panel)) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter };
            GUI.Label(area, text, style);
        }
    }
}
