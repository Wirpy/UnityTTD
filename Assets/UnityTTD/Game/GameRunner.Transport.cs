using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The controls for trams, ships and aircraft.</summary>
    public partial class GameRunner
    {
        private BusStop tramFrom;
        private Vector2Int? depotTile;
        private int craftId;
        private int craftType;
        private int craftCargo;
        private int airportType;
        private bool addingCraftOrders;

        private bool ShowsTransportPanel => tool == Tool.Ship || tool == Tool.Aircraft || tool == Tool.Airport;

        private void ResetTransportPanel()
        {
            tramFrom = null;
            depotTile = null;
            craftId = 0;
            craftType = 0;
            craftCargo = 0;
            addingCraftOrders = false;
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
                case Tool.Ship: return "Click a ship depot, or a ship.";
                case Tool.Airport: return "Pick a kind, then click the corner of flat ground.";
                case Tool.Aircraft: return "Click an airport to buy, or pick an aircraft.";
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
                case Tool.Ship:
                case Tool.Aircraft:
                    ClickWithCraftTool(tile);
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

        private Craft Chosen()
        {
            if (tool == Tool.Ship)
            {
                foreach (var ship in simulation.Ships)
                {
                    if (ship.Id == craftId) return ship;
                }
            }
            else
            {
                foreach (var plane in simulation.Aircraft)
                {
                    if (plane.Id == craftId) return plane;
                }
            }
            return null;
        }

        private List<Craft> Fleet()
        {
            var fleet = new List<Craft>();
            if (tool == Tool.Ship)
            {
                foreach (var ship in simulation.Ships)
                {
                    if (ship.Owner == localCompany) fleet.Add(ship);
                }
            }
            else
            {
                foreach (var plane in simulation.Aircraft)
                {
                    if (plane.Owner == localCompany) fleet.Add(plane);
                }
            }
            return fleet;
        }

        private void ClickWithCraftTool(TileCoord tile)
        {
            var craft = Chosen();
            if (addingCraftOrders && craft != null)
            {
                Do(new AddCraftOrderCommand(craft.Id, tile), r => message = r.Error ?? "Order added.");
                return;
            }

            if (tool == Tool.Ship)
            {
                foreach (var depot in simulation.ShipDepots)
                {
                    if (depot.Equals(tile)) depotTile = new Vector2Int(tile.X, tile.Y);
                }
                foreach (var ship in simulation.Ships)
                {
                    if (ship.Owner == localCompany && ship.State != CraftState.InDepot && ship.Tile.Equals(tile)) craftId = ship.Id;
                }
            }
            else
            {
                var airport = simulation.AirportAt(tile);
                if (airport != null && !airport.Type.HelicoptersOnly) depotTile = new Vector2Int(tile.X, tile.Y);
            }
        }

        private void DrawTransportPanel()
        {
            if (!ShowsTransportPanel || showFinances) return;
            GUILayout.BeginArea(TrainPanel, GUI.skin.box);
            if (tool == Tool.Airport) DrawAirportChoice();
            else
            {
                DrawCraftShop();
                DrawFleet();
            }
            GUILayout.EndArea();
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
                if (GUILayout.Button($"{mark}{type.Name} {type.Width}x{type.Depth}: {simulation.AirportPrice(type):N0}")) airportType = i;
            }
        }

        private void DrawCraftShop()
        {
            bool ship = tool == Tool.Ship;
            if (!depotTile.HasValue)
            {
                GUILayout.Label(ship ? "Click a ship depot to buy a ship." : "Click an airport to buy an aircraft.");
                return;
            }

            var types = ship ? simulation.Settings.ships : simulation.Settings.planes;
            for (int i = 0; i < types.Length; i++)
            {
                if (!simulation.CanBuy(types[i])) continue;
                string mark = i == craftType ? "> " : "";
                if (GUILayout.Button($"{mark}{types[i].name}: {types[i].price:N0}")) craftType = i;
            }
            var type = types[Mathf.Min(craftType, types.Length - 1)];

            // What it can be fitted for.
            var ids = new List<string>();
            var names = new List<string>();
            if (type.passengers > 0)
            {
                ids.Add("");
                names.Add("Passengers");
            }
            if (type.cargo > 0)
            {
                foreach (var cargo in simulation.Cargo.Content.cargo)
                {
                    ids.Add(cargo.id);
                    names.Add(cargo.name);
                }
            }
            if (ids.Count == 0) return;
            craftCargo = GUILayout.SelectionGrid(Mathf.Min(craftCargo, ids.Count - 1), names.ToArray(), 3);
            int capacity = ids[craftCargo] == "" ? type.passengers : type.cargo;
            if (GUILayout.Button($"Buy {type.name.ToLowerInvariant()} ({capacity} aboard)"))
            {
                var at = new TileCoord(depotTile.Value.x, depotTile.Value.y);
                Do(new BuyCraftCommand(ship, at, type.name, ids[craftCargo]), result =>
                {
                    message = result.Error ?? "Give it orders, then start it.";
                    if (!result.Ok) return;
                    var fleet = Fleet();
                    if (fleet.Count > 0) craftId = fleet[fleet.Count - 1].Id;
                });
            }
        }

        private void DrawFleet()
        {
            var fleet = Fleet();
            var names = new string[fleet.Count];
            int selected = -1;
            for (int i = 0; i < fleet.Count; i++)
            {
                names[i] = $"{(tool == Tool.Ship ? "Ship" : "Plane")} {i + 1}";
                if (fleet[i].Id == craftId) selected = i;
            }
            if (fleet.Count > 0)
            {
                int picked = GUILayout.SelectionGrid(selected, names, 4);
                if (picked >= 0 && picked != selected)
                {
                    craftId = fleet[picked].Id;
                    addingCraftOrders = false;
                }
            }

            var craft = Chosen();
            if (craft == null) return;
            string aboard = craft.CargoId == null ? "people" : simulation.Cargo.Content.Cargo(craft.CargoId).name.ToLowerInvariant();
            GUILayout.Label($"{craft.Type.name}, {(craft.State == CraftState.InDepot ? "in depot" : craft.State == CraftState.Lost ? "lost" : craft.State == CraftState.AtStation ? "loading" : "on the way")}, {craft.Load} {aboard}");

            var orders = craft.Orders.All;
            int remove = -1;
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{(i == craft.Orders.Index ? "> " : "")}{i + 1}. {OrderPlace(order)} {order.Tile}");
                if (!order.IsDepot && GUILayout.Button(order.FullLoad ? "Full load" : "Load")) Do(new SetCraftFullLoadCommand(craft.Id, i, !order.FullLoad));
                if (GUILayout.Button("x")) remove = i;
                GUILayout.EndHorizontal();
            }
            if (remove >= 0) Do(new RemoveCraftOrderCommand(craft.Id, remove));

            if (GUILayout.Button(addingCraftOrders ? "Done adding orders" : "Add orders"))
            {
                addingCraftOrders = !addingCraftOrders;
                message = !addingCraftOrders ? "" : tool == Tool.Ship ? "Click docks, buoys or depots in order." : "Click airports in order; a hangar to stop there.";
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(craft.Started ? "Stop" : "Start")) Do(new StartStopCraftCommand(craft.Id), r => message = r.Error ?? "");
            if (GUILayout.Button("Go to depot")) Do(new SendCraftToDepotCommand(craft.Id), r => message = r.Error ?? "On its way.");
            if (GUILayout.Button("Sell")) Do(new SellCraftCommand(craft.Id), r => message = r.Error ?? "Sold.");
            GUILayout.EndHorizontal();
        }

        private string OrderPlace(Order order)
        {
            if (order.IsDepot) return tool == Tool.Ship ? "Depot" : "Hangar";
            var station = tool == Tool.Ship ? (HubStation)simulation.DockAt(order.Tile) : simulation.AirportAt(order.Tile);
            if (station != null) return station.Town.Name;
            foreach (var buoy in simulation.Buoys)
            {
                if (buoy.Equals(order.Tile)) return "Buoy";
            }
            return "(removed)";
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
