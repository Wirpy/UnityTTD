using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The parts of the screen and controls that deal with cargo.</summary>
    public partial class GameRunner
    {
        private TruckStop truckFrom;
        private TruckStop truckTo;
        private bool fullLoad;
        private string contentProblem = "";

        /// <summary>Reads content.json. If it has a mistake, the game starts without industries and says why.</summary>
        private Content LoadContent(string economy)
        {
            contentProblem = "";
            var name = string.IsNullOrEmpty(economy) ? "content" : "content_" + economy;
            var file = Resources.Load<TextAsset>(name);
            if (file == null)
            {
                contentProblem = $"There is no {name}.json in Assets/Resources.";
                return new Content();
            }

            try
            {
                var content = JsonUtility.FromJson<Content>(file.text);
                var problems = content.Problems();
                if (problems.Count == 0) return content;
                contentProblem = name + ".json: " + string.Join(" ", problems);
            }
            catch (System.ArgumentException error)
            {
                contentProblem = name + ".json could not be read: " + error.Message;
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
                truckTo = null;
                message = "Now click where to deliver.";
            }
            else if (stop != truckFrom && simulation.CargoBetween(truckFrom, stop).Count > 1)
            {
                truckTo = stop;
                message = "Pick what to carry.";
            }
            else BuyTruck(stop, null);
        }

        private void BuyTruck(TruckStop to, string cargoId)
        {
            message = simulation.BuyTruck(truckFrom, to, fullLoad, cargoId).Error ?? "Truck bought.";
            truckFrom = null;
            truckTo = null;
        }

        /// <summary>A button for each cargo, when the two stops could trade more than one.</summary>
        private void DrawCargoChoice()
        {
            if (tool != Tool.Truck || truckFrom == null || truckTo == null) return;
            foreach (var cargoId in simulation.CargoBetween(truckFrom, truckTo))
            {
                if (!GUILayout.Button($"Carry {CargoName(cargoId)}")) continue;
                BuyTruck(truckTo, cargoId);
                return;
            }
        }

        /// <summary>What the industry on this tile takes and makes, for the Look tool.</summary>
        private void LookAt(TileCoord tile)
        {
            var industry = simulation.Cargo.At(tile);
            if (industry == null) return;

            var type = industry.Type;
            var text = type.name + ".";
            if (type.accepts.Length > 0)
            {
                var names = new List<string>();
                foreach (var input in type.accepts) names.Add(CargoName(input.cargo) + (industry.Supplied(input.cargo) ? " (supplied)" : ""));
                text += (type.boost ? " Makes more when supplied with " : type.needsAll ? " Needs all of " : " Accepts ") + string.Join(", ", names) + ".";
            }
            if (type.Produces)
            {
                var names = new List<string>();
                foreach (var output in type.produces) names.Add(CargoName(output.cargo));
                text += " Makes " + string.Join(", ", names) + ".";
            }
            message = text;
        }

        private string CargoName(string cargoId)
        {
            var name = simulation.Cargo.Content.Cargo(cargoId).name;
            return name == "LNG" || name == "LPG" ? name : name.ToLowerInvariant();
        }

        /// <summary>Writes industry names, what waits at each truck stop, and each truck's load.</summary>
        private void DrawCargoLabels()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                var at = new Vector3(industry.Tile.X + industry.Width / 2f, industry.Type.height + 0.6f, industry.Tile.Y + industry.Depth / 2f);
                var text = industry.Rate > 0 ? $"{industry.Type.name} ({industry.Rate * industry.BoostPercent / 100})" : industry.Type.name;
                Label(at, text);
            }

            foreach (var stop in simulation.TruckStops)
            {
                var text = "";
                foreach (var cargoId in stop.Cargo.ServedCargo)
                {
                    var name = CargoName(cargoId);
                    text += $"{stop.Cargo.Waiting(cargoId)} {name} ({stop.Cargo.Rating(cargoId) * 100 / StationRating.Maximum}%)\n";
                }
                if (text != "") Label(new Vector3(stop.Tile.X + 0.1f, 1.1f, stop.Tile.Y + 0.1f), text.TrimEnd());
            }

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
                var load = $"{truck.Load} {CargoName(truck.CargoId)}";
                Label(new Vector3(x, 0.8f, z), truck.BrokenDown ? "Broken down" : load);
            }
        }

        private static void Label(Vector3 world, string text)
        {
            var point = Camera.main.WorldToScreenPoint(world);
            if (point.z <= 0f) return;
            var area = new Rect(point.x - 60f, Screen.height - point.y - 34f, 120f, 36f);
            if (area.Overlaps(Panel)) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter };
            GUI.Label(area, text, style);
        }
    }
}
