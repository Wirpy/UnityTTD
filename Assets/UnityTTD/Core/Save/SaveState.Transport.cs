using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // Saving trams, ships and aircraft, and what they call at. The same rules as SaveState.cs.

    public partial class Simulation
    {
        private void SaveTransport(SaveNode node, Func<Station, SaveNode> part)
        {
            var cargoStations = new List<CargoStation>(Cargo.Stations);
            node.SetNodes("docks", docks, dock =>
            {
                var saved = part(dock);
                saved.Set("cargo", cargoStations.IndexOf(dock.Cargo));
                saved.Set("berth", dock.Berth);
                // A rig's dock reaches no houses.
                saved.Set("catchment", dock.Tile.Equals(dock.Berth) ? 0 : Settings.dockCatchmentTiles);
                return saved;
            });
            node.SetNodes("airports", airports, airport =>
            {
                var saved = part(airport);
                saved.Set("cargo", cargoStations.IndexOf(airport.Cargo));
                saved.Set("type", airport.Type.Id);
                saved.Set("corner", airport.Corner);
                saved.Set("closedDays", airport.ClosedDays);
                saved.Set("closed", airport.Closed);
                return saved;
            });
            node.SetTiles("shipDepots", shipDepots);
            node.SetTiles("buoys", buoys);
            node.SetTiles("tramDepots", tramDepots);
            node.SetNodes("trams", trams, tram =>
            {
                var saved = new SaveNode();
                tram.ToSave(saved);
                return saved;
            });
            node.SetNodes("ships", ships, ship =>
            {
                var saved = ship.ToSave();
                saved.SetTiles("path", ship.Path);
                saved.Set("position", ship.Position);
                saved.Set("retry", ship.Retry);
                return saved;
            });
            node.SetNodes("aircraft", aircraft, plane =>
            {
                var saved = plane.ToSave();
                saved.Set("phase", plane.Phase.ToString());
                saved.Set("wreck", plane.Wreck);
                saved.Set("x", plane.X);
                saved.Set("y", plane.Y);
                saved.Set("altitude", plane.Altitude);
                saved.Set("headingX", plane.HeadingX);
                saved.Set("headingY", plane.HeadingY);
                saved.Set("at", plane.At);
                saved.Set("gate", plane.Gate);
                saved.Set("onRunway", plane.OnRunway);
                saved.Set("runway", plane.Runway);
                saved.Set("circle", plane.Circle);
                return saved;
            });
        }

        /// <summary>A save from before there were any of these has none of the lists.</summary>
        private void RestoreTransport(SaveNode node, List<Town> towns, Action<Station, SaveNode> join)
        {
            foreach (var saved in node.GetNodes("docks"))
            {
                var dock = new Dock(towns[saved.GetInt("town")], Cargo.Stations[saved.GetInt("cargo")],
                    saved.GetTile("berth"), saved.GetInt("catchment"));
                dock.Owner = saved.GetInt("owner");
                join(dock, saved);
                docks.Add(dock);
            }
            foreach (var saved in node.GetNodes("airports"))
            {
                var airport = new Airport(towns[saved.GetInt("town")], Cargo.Stations[saved.GetInt("cargo")],
                    AirportType.Get(saved.GetString("type")), saved.GetTile("corner"));
                airport.Owner = saved.GetInt("owner");
                airport.ClosedDays = saved.GetInt("closedDays");
                airport.Closed = saved.GetBool("closed");
                join(airport, saved);
                airports.Add(airport);
            }
            shipDepots.AddRange(node.GetTiles("shipDepots"));
            buoys.AddRange(node.GetTiles("buoys"));
            tramDepots.AddRange(node.GetTiles("tramDepots"));
            foreach (var saved in node.GetNodes("trams"))
            {
                var tram = new Tram(Path(saved), StopAt);
                tram.Restore(saved);
                Connect(tram);
                trams.Add(tram);
            }
            foreach (var saved in node.GetNodes("ships"))
            {
                var ship = new Ship(Listed(Settings.ships, saved), saved.GetString("cargo"), saved.GetTile("depot"), saved.GetInt("price"));
                ship.Restore(saved);
                ship.Path.Clear();
                ship.Path.AddRange(saved.GetTiles("path"));
                ship.Position = saved.GetFloat("position");
                ship.Retry = saved.GetFloat("retry");
                ships.Add(ship);
            }
            foreach (var saved in node.GetNodes("aircraft"))
            {
                var plane = new Aircraft(Listed(Settings.planes, saved), saved.GetString("cargo"), saved.GetTile("depot"), saved.GetInt("price"));
                plane.Restore(saved);
                plane.Phase = saved.GetEnum("phase", FlightPhase.Hangar);
                plane.Wreck = saved.GetFloat("wreck");
                plane.X = saved.GetFloat("x");
                plane.Y = saved.GetFloat("y");
                plane.Altitude = saved.GetFloat("altitude");
                plane.HeadingX = saved.GetFloat("headingX", 1f);
                plane.HeadingY = saved.GetFloat("headingY");
                plane.At = saved.GetTile("at");
                plane.Gate = saved.GetInt("gate", -1);
                plane.OnRunway = saved.GetBool("onRunway");
                plane.Runway = saved.GetInt("runway");
                plane.Circle = saved.GetFloat("circle");
                aircraft.Add(plane);
            }
        }

        /// <summary>The kind in the game's list, or the saved copy if the list no longer has it.</summary>
        private static CraftType Listed(CraftType[] list, SaveNode node)
        {
            var saved = SaveFields.Read<CraftType>(node.GetNode("type"));
            var name = CraftType.CurrentName(saved.name);
            return Array.Find(list, t => t.name == name) ?? saved;
        }
    }

    public abstract partial class Craft
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("id", Id);
            node.Set("owner", Owner);
            node.Set("type", SaveFields.Write(Type));
            node.Set("cargo", CargoId);
            node.Set("price", Price);
            node.Set("value", Value);
            node.Set("depot", Depot);
            node.Set("state", State.ToString());
            node.Set("started", Started);
            node.Set("age", Age);
            node.SetPackets("hold", Hold);
            node.SetPackets("mailHold", MailHold);
            node.Set("mailTransferred", mailTransferred);
            node.Set("transferred", transferred);
            node.Set("untilSlice", UntilSlice);
            node.Set("daysOwned", DaysOwned);
            if (HeadingToDepot.HasValue) node.Set("headingToDepot", HeadingToDepot.Value);
            node.Set("orders", Orders.ToSave());
            node.Set("number", Number);
            node.Set("group", GroupId);
            node.Set("profit", ProfitThisYear);
            node.Set("lastProfit", ProfitLastYear);
            node.Set("servicing", Servicing);
            Upkeep.ToSave(node);
            return node;
        }

        internal void Restore(SaveNode node)
        {
            Id = node.GetInt("id");
            Owner = node.GetInt("owner");
            Value = node.GetDouble("value");
            Number = node.GetInt("number");
            GroupId = node.GetInt("group");
            ProfitThisYear = node.GetDouble("profit");
            ProfitLastYear = node.GetDouble("lastProfit");
            Servicing = node.GetBool("servicing");
            Upkeep.Restore(node);
            State = node.GetEnum("state", CraftState.InDepot);
            Started = node.GetBool("started");
            Age = node.GetFloat("age");
            if (node.Has("hold")) node.GetPackets("hold", Hold);
            // Saves from before destinations kept only one origin.
            else CargoPacket.Add(Hold, node.GetInt("load"), node.GetTile("loadedAt"), node.GetFloat("aboard"));
            if (node.Has("mailHold")) node.GetPackets("mailHold", MailHold);
            mailTransferred = node.GetBool("mailTransferred");
            transferred = node.GetBool("transferred");
            UntilSlice = node.GetFloat("untilSlice");
            DaysOwned = node.GetInt("daysOwned");
            HeadingToDepot = node.Has("headingToDepot") ? node.GetTile("headingToDepot") : (TileCoord?)null;
            Orders.Restore(node.GetNode("orders"));
        }
    }
}
