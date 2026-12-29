using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The controls for trams, ships and aircraft.</summary>
    public partial class GameRunner
    {
        private BusStop tramFrom;
        private int airportType;

        private bool ShowsTransportPanel => tool == Tool.Airport;

        private void ResetTransportPanel()
        {
            tramFrom = null;
        }

        private static string TransportHint(Tool picked)
        {
            switch (picked)
            {
                case Tool.Tramway: return "Click or drag to lay tramway.";
                case Tool.TramDepot: return "Click next to tramway.";
                case Tool.Tram: return "Click the first stop on tramway.";
                case Tool.Canal: return "Click or drag to dig a canal.";
                case Tool.Lock: return "Click a slope between two stretches of water.";
                case Tool.Dock: return "Click land beside water.";
                case Tool.ShipDepot: return "Click water.";
                case Tool.Buoy: return "Click water.";
                case Tool.Airport: return "Pick a kind, then click the corner of flat ground.";
                default: return null;
            }
        }

        /// <summary>What the Remove tool does to tramway, water works and airports; null for anything else.</summary>
        private Command TransportRemoval(TileCoord tile)
        {
            var map = simulation.Map;
            if (simulation.DockAt(tile) != null) return new RemoveWaterWorkCommand(tile);
            foreach (var buoy in simulation.Buoys)
            {
                if (buoy.Equals(tile)) return new RemoveWaterWorkCommand(tile);
            }
            switch (map[tile])
            {
                case TileType.Airport: return new RemoveAirportCommand(tile);
                case TileType.ShipDepot:
                case TileType.Aqueduct:
                case TileType.Lock:
                case TileType.Water: return new RemoveWaterWorkCommand(tile);
                case TileType.TramDepot:
                case TileType.Tramway: return new RemoveTramCommand(tile);
                default:
                    // Rails on a road come up first, and the road with a second click.
                    return map.HasTram(tile) ? new RemoveTramCommand(tile) : null;
            }
        }

        /// <summary>Handles a click or drag with one of these tools. False if the tool is another.</summary>
        private bool ApplyTransport(TileCoord tile)
        {
            Command command;
            switch (tool)
            {
                case Tool.Tramway: command = new BuildTramCommand(tile); break;
                case Tool.TramDepot: command = new BuildTramDepotCommand(tile); break;
                case Tool.Canal: command = new BuildCanalCommand(tile); break;
                case Tool.Lock: command = new BuildLockCommand(tile); break;
                case Tool.Dock: command = new BuildDockCommand(tile); break;
                case Tool.ShipDepot: command = new BuildShipDepotCommand(tile); break;
                case Tool.Buoy: command = new BuildBuoyCommand(tile); break;
                case Tool.Airport: command = new BuildAirportCommand(tile, AirportType.All[airportType].Id); break;
                case Tool.Tram:
                    PickTramStop(tile);
                    return true;
                default: return false;
            }

            bool clicked = Event.current.type == EventType.MouseDown;
            Do(command, result =>
            {
                message = result.Error ?? "";
                if (result.Ok || clicked) PlayResult(result, SoundId.Build);
                if (result.Ok) world.DrawAround(tile);
            });
            return true;
        }

        private void PickTramStop(TileCoord tile)
        {
            var stop = simulation.StopAt(tile);
            if (stop == null) message = "Click on a stop.";
            else if (tramFrom == null)
            {
                tramFrom = stop;
                message = "Now click the second stop.";
            }
            else
            {
                Do(new BuyTramCommand(tramFrom.Tile, stop.Tile), bought =>
                {
                    PlayResult(bought, SoundId.Click);
                    message = bought.Error ?? "Tram bought.";
                });
                tramFrom = null;
            }
        }

        private void DrawAirportChoice()
        {
            for (int i = 0; i < AirportType.All.Length; i++)
            {
                var type = AirportType.All[i];
                if (!simulation.CanBuild(type)) continue;
                // The kind picked may not be built this year.
                if (!simulation.CanBuild(AirportType.All[airportType])) airportType = i;
                string mark = i == airportType ? "> " : "";
                if (GUILayout.Button($"{mark}{type.Name} {type.Width}x{type.Depth}: {Money(simulation.AirportPrice(type))}")) airportType = i;
            }
        }

        /// <summary>What waits at each dock and airport.</summary>
        private void DrawTransportLabels()
        {
            var stations = new List<HubStation>();
            foreach (var dock in simulation.Docks) stations.Add(dock);
            foreach (var airport in simulation.Airports) stations.Add(airport);
            foreach (var station in stations)
            {
                string text = station.Served ? $"{station.Waiting} people\n" : "";
                foreach (var cargoId in station.Cargo.ServedCargo)
                {
                    text += $"{station.Cargo.Waiting(cargoId)} {simulation.Cargo.Content.Cargo(cargoId).name.ToLowerInvariant()}\n";
                }
                if (text == "") continue;
                var at = new Vector3(station.Corner.X + station.Width / 2f, simulation.Map.TileHeight(station.Corner) * WorldView.LevelHeight + 0.9f, station.Corner.Y + station.Depth / 2f);
                Label(at, text.TrimEnd());
            }
        }
    }
}
