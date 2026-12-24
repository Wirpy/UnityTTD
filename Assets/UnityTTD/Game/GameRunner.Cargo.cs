using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The parts of the screen and controls that deal with cargo.</summary>
    public partial class GameRunner
    {
        private TruckStop truckFrom;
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
                Do(new BuyTruckCommand(truckFrom.Tile, stop.Tile, fullLoad), r => message = r.Error ?? "Truck bought.");
                truckFrom = null;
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

            foreach (var stop in simulation.TruckStops)
            {
                var text = "";
                foreach (var cargoId in stop.Cargo.ServedCargo)
                {
                    var name = simulation.Cargo.Content.Cargo(cargoId).name.ToLowerInvariant();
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
                var load = $"{truck.Load} {simulation.Cargo.Content.Cargo(truck.CargoId).name.ToLowerInvariant()}";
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
