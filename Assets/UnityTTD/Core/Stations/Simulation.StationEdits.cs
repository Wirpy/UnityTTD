using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Bay stops, removing part of a station, renaming and joining stations.</summary>
    public partial class Simulation
    {
        public const int MaxStationNameLength = 31;

        private bool HasRoadBeside(TileCoord tile)
        {
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.Road && !Map.IsBay(next)) return true;
            }
            return false;
        }

        private bool IsBayDoor(TileCoord road)
        {
            foreach (var next in Map.Neighbours(road))
            {
                if (Map.Bays.TryGetValue(next, out var door) && Track.Next(next, door).Equals(road)) return true;
            }
            return false;
        }

        private CommandResult BuildBayStop(TileCoord tile, Side? wanted, bool forTrucks)
        {
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (!ClearsBridges(tile) || Map.FreeRoadAt(tile).Count > 0 || Map.FreeTrackAt(tile).Count > 0) return CommandResult.Fail("A bridge or tunnel is in the way.");
            if (forTrucks && !CargoInReach(tile)) return CommandResult.Fail("No industry or big enough group of houses is close enough.");
            var allowed = AllowsNewStation(tile);
            if (!allowed.Ok) return allowed;

            var sides = new List<Side>(Track.Sides);
            if (wanted.HasValue && sides.Remove(wanted.Value)) sides.Insert(0, wanted.Value);
            foreach (var side in sides)
            {
                if (!BayFits(tile, side)) continue;
                var type = Map[tile];
                var result = Pay(ClearCost(tile) + Settings.roadCost + (forTrucks ? Settings.truckStopCost : Settings.stopCost));
                if (!result.Ok) return result;
                if (type == TileType.Trees) TreesCleared(tile);
                Map.SetOwner(tile, Nobody);
                Map[tile] = TileType.Road;
                Map.SetRoadOwner(tile, acting.Id);
                Map.SetBay(tile, side);
                // The road it opens onto has a new side turning, and is drawn again.
                Map.Redraw(Track.Next(tile, side));
                if (!forTrucks) AddStop(tile);
                else
                {
                    var stop = new TruckStop(Cargo.AddStation(tile, Settings.stopCatchmentTiles)) { Owner = acting.Id };
                    truckStops.Add(stop);
                    JoinCargo(stop.Cargo, stop.Owner, new[] { tile });
                }
                return result;
            }
            return CommandResult.Fail("A bay needs plain level road beside it to open onto.");
        }

        /// <summary>Whether a bay could open this way, found by laying it and looking.</summary>
        private bool BayFits(TileCoord tile, Side side)
        {
            var door = Track.Next(tile, side);
            if (!Map.Contains(door) || Map[door] != TileType.Road || Map.IsBay(door) || Map.SpanAt(door) != null) return false;
            if (Map.OneWayRoads.ContainsKey(door)) return false;
            var type = Map[tile];
            Map[tile] = TileType.Road;
            Map.SetBay(tile, side);
            bool fits = new List<TileCoord>(Map.RoadLinks(tile)).Count == 1 && !StopBends() && !BendsIntoCrossing(tile)
                && RoadFitsSlopes(tile, added: tile);
            Map.SetBay(tile, null);
            Map[tile] = type;
            return fits;
        }

        /// <summary>Takes down a bus stop or truck stop. Vehicles lose it from their orders.</summary>
        public CommandResult RemoveStop(TileCoord tile)
        {
            var bus = StopAt(tile);
            var truck = TruckStopAt(tile);
            if (bus == null && truck == null) return CommandResult.Fail("There is no stop there.");
            var allowed = MayChange(bus != null ? bus.Owner : truck.Owner);
            if (!allowed.Ok) return allowed;
            bool bay = Map.IsBay(tile);
            foreach (var vehicle in RoadVehicles)
            {
                vehicle.GetSegment(out var from, out var to, out _);
                if (!vehicle.Parked && (from.Equals(tile) || to.Equals(tile))) return CommandResult.Fail("A vehicle is at the stop.");
                // A bay takes its road with it, which nothing may be left heading for.
                if (bay && vehicle.Uses(tile)) return CommandResult.Fail("A vehicle still calls there. Change its orders first.");
            }
            var result = Pay(Settings.removeStopCost);
            if (!result.Ok) return result;

            DropOrdersTo(tile, null);
            if (bus != null) stops.Remove(bus);
            else
            {
                truckStops.Remove(truck);
                Cargo.RemoveStation(truck.Cargo);
            }
            if (bay)
            {
                var door = Track.Next(tile, Map.Bays[tile]);
                Map.SetBay(tile, null);
                Map.SetRoadOwner(tile, Nobody);
                Map[tile] = TileType.Grass;
                Map.Redraw(door);
            }
            UpdateHousesInReach();
            return result;
        }

        /// <summary>
        /// Takes one tile out of a train station, with its track. The rest stays one station, and
        /// the last tile to go takes the station with it.
        /// </summary>
        public CommandResult RemoveStationTile(TileCoord tile)
        {
            var station = Map.Contains(tile) ? RailStationAt(tile) : null;
            if (station == null) return CommandResult.Fail("There is no train station there.");
            var allowed = MayChange(station.Owner);
            if (!allowed.Ok) return allowed;
            FreeTrack raised = null;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (station.Holds(free)) raised = free;
            }
            if (raised != null ? trains.Exists(t => t.Path.Exists(leg => leg.Free == raised)) : trains.Exists(t => t.Uses(tile)))
            {
                return CommandResult.Fail("A train uses that track.");
            }
            int cost = Price(Settings.removeStationCost - (raised != null ? 1 : Track.Count(Map.TrackAt(tile))) * Settings.railRefund);
            if (cost > 0 && Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);

            if (raised != null) TakeUp(raised);
            else
            {
                Map.SetTrack(tile, TrackPieces.None);
                Map.SetRailType(tile, RailType.Rail);
                Map.SetOwner(tile, Nobody);
                Map[tile] = Map.HasTram(tile) ? TileType.Tramway : TileType.Grass;
            }
            station.RemoveTile(tile, Map);

            var rest = new List<TileCoord>(station.Tiles);
            rest.Sort(TileOrder.ByRow.Compare);
            if (rest.Count == 0)
            {
                DropOrdersTo(tile, null);
                Cargo.Remove(station.Cargo);
                railStations.Remove(station);
            }
            else
            {
                DropOrdersTo(tile, rest[0]);
                if (station.Tile.Equals(tile)) station.Tile = rest[0];
                station.Cargo.Recover(rest);
            }
            UpdateHousesInReach();
            return CommandResult.Success;
        }

        /// <summary>Sends orders for a tile elsewhere, or takes them out if there is nowhere.</summary>
        /// <summary>Points orders of one kind from a tile to another.</summary>
        private void MoveOrders(OrderKind kind, TileCoord from, TileCoord to)
        {
            var followers = new List<IHasOrders>();
            followers.AddRange(RoadVehicles);
            followers.AddRange(trains);
            foreach (var vehicle in followers)
            {
                foreach (var order in vehicle.Orders.All)
                {
                    if (order.Kind != kind || !order.Tile.Equals(from)) continue;
                    order.Tile = to;
                    Changed(vehicle);
                }
            }
        }

        private void DropOrdersTo(TileCoord tile, TileCoord? instead)
        {
            var followers = new List<IHasOrders>();
            followers.AddRange(RoadVehicles);
            followers.AddRange(trains);
            foreach (var vehicle in followers)
            {
                for (int i = vehicle.Orders.All.Count - 1; i >= 0; i--)
                {
                    if (i >= vehicle.Orders.All.Count) continue;
                    var order = vehicle.Orders.All[i];
                    if (order.Kind != OrderKind.Station || !order.Tile.Equals(tile)) continue;
                    if (instead.HasValue)
                    {
                        order.Tile = instead.Value;
                        Changed(vehicle);
                    }
                    else RemoveOrder(vehicle, i);
                }
            }
        }

        private Station StationOn(TileCoord tile) =>
            (Station)StopAt(tile) ?? (Station)RailStationAt(tile) ?? (Station)DockAt(tile) ?? AirportAt(tile);

        private static CargoStation CargoOf(Station station) =>
            station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo;

        /// <summary>Names the station on a tile. An empty name brings the usual one back.</summary>
        public CommandResult RenameStation(TileCoord tile, string name)
        {
            var station = StationOn(tile);
            var cargo = station != null ? CargoOf(station) : TruckStopAt(tile)?.Cargo;
            if (station == null && cargo == null) return CommandResult.Fail("There is no station there.");
            int owner = station != null ? station.Owner : TruckStopAt(tile).Owner;
            if (owner == Nobody) return CommandResult.Fail("That is nobody's to name.");
            var allowed = MayChange(owner);
            if (!allowed.Ok) return allowed;
            name = Tidy(name);
            if (name.Length > MaxStationNameLength) return CommandResult.Fail("Pick a shorter name.");
            if (name.Length == 0) name = null;

            var parts = new List<Station>();
            var cargos = new List<CargoStation>();
            Gather(station, cargo, parts, cargos);
            if (name != null)
            {
                foreach (var other in Parts())
                {
                    if (!parts.Contains(other) && StationName(other) == name) return CommandResult.Fail("Another station has that name.");
                }
                foreach (var other in truckStops)
                {
                    if (!cargos.Contains(other.Cargo) && TruckStopName(other) == name) return CommandResult.Fail("Another station has that name.");
                }
            }
            foreach (var part in parts) part.CustomName = name;
            foreach (var part in cargos) part.CustomName = name;
            return CommandResult.Success;
        }

        /// <summary>Collects every part of the station that a part belongs to, on both its sides.</summary>
        private void Gather(Station station, CargoStation cargo, List<Station> parts, List<CargoStation> cargos)
        {
            if (station != null && !parts.Contains(station)) parts.Add(station);
            if (cargo != null && !cargos.Contains(cargo)) cargos.Add(cargo);
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var part in Parts())
                {
                    var side = CargoOf(part);
                    if (!parts.Contains(part) && (parts.Exists(part.SameStationAs) || side != null && cargos.Exists(side.SameStationAs)))
                    {
                        parts.Add(part);
                        grew = true;
                    }
                    if (side != null && parts.Contains(part) && !cargos.Contains(side))
                    {
                        cargos.Add(side);
                        grew = true;
                    }
                }
                foreach (var side in Cargo.Stations)
                {
                    if (cargos.Contains(side) || !cargos.Exists(side.SameStationAs)) continue;
                    cargos.Add(side);
                    grew = true;
                }
            }
        }

        /// <summary>
        /// Makes two stations that need not touch into one, sharing who and what waits there.
        /// The second one's name is kept.
        /// </summary>
        public CommandResult JoinStations(TileCoord first, TileCoord second)
        {
            var one = StationOn(first);
            var other = StationOn(second);
            var oneCargo = one != null ? CargoOf(one) : TruckStopAt(first)?.Cargo;
            var otherCargo = other != null ? CargoOf(other) : TruckStopAt(second)?.Cargo;
            if (one == null && oneCargo == null || other == null && otherCargo == null) return CommandResult.Fail("Click a station.");
            int owner = one?.Owner ?? TruckStopAt(first).Owner;
            if (owner == Nobody || owner != (other?.Owner ?? TruckStopAt(second).Owner)) return CommandResult.Fail("Only your own stations can be joined.");
            var allowed = MayChange(owner);
            if (!allowed.Ok) return allowed;

            var parts = new List<Station>();
            var cargos = new List<CargoStation>();
            Gather(one, oneCargo, parts, cargos);
            if (other != null && parts.Contains(other) || otherCargo != null && cargos.Contains(otherCargo)) return CommandResult.Fail("Those are one station already.");
            var theirParts = new List<Station>();
            var theirCargos = new List<CargoStation>();
            Gather(other, otherCargo, theirParts, theirCargos);
            bool people = parts.Count > 0 && theirParts.Count > 0, goods = cargos.Count > 0 && theirCargos.Count > 0;
            if (!people && !goods) return CommandResult.Fail("A bus stop and a truck stop by themselves have nothing to share.");

            int left = int.MaxValue, bottom = int.MaxValue, right = int.MinValue, top = int.MinValue;
            void Include(TileCoord tile)
            {
                left = Math.Min(left, tile.X);
                bottom = Math.Min(bottom, tile.Y);
                right = Math.Max(right, tile.X);
                top = Math.Max(top, tile.Y);
            }
            foreach (var part in parts) foreach (var tile in TilesOf(part)) Include(tile);
            foreach (var part in theirParts) foreach (var tile in TilesOf(part)) Include(tile);
            foreach (var part in cargos) { Include(part.Low); Include(part.High); }
            foreach (var part in theirCargos) { Include(part.Low); Include(part.High); }
            if (right - left >= Settings.stationSpread || top - bottom >= Settings.stationSpread)
            {
                return CommandResult.Fail($"A station can spread over {Settings.stationSpread} tiles at most.");
            }

            var name = (theirParts.Count > 0 ? theirParts[0].CustomName : null) ?? (theirCargos.Count > 0 ? theirCargos[0].CustomName : null)
                ?? (parts.Count > 0 ? parts[0].CustomName : null) ?? (cargos.Count > 0 ? cargos[0].CustomName : null);
            if (people)
            {
                // One queue at a time is handed over, and every part that shared it moves across.
                while (parts.Exists(p => !p.SameStationAs(theirParts[0])))
                {
                    var moving = parts.Find(p => !p.SameStationAs(theirParts[0]));
                    var sharing = parts.FindAll(moving.SameStationAs);
                    moving.HandOver(theirParts[0]);
                    foreach (var part in sharing) part.Join(theirParts[0]);
                }
            }
            if (goods)
            {
                foreach (var part in cargos) part.Join(theirCargos[0]);
            }
            foreach (var part in parts) part.CustomName = name;
            foreach (var part in theirParts) part.CustomName = name;
            foreach (var part in cargos) part.CustomName = name;
            foreach (var part in theirCargos) part.CustomName = name;
            UpdateHousesInReach();
            return CommandResult.Success;
        }

        private static IEnumerable<TileCoord> TilesOf(Station station) =>
            station is RailStation rail ? rail.Tiles : station is HubStation hub ? hub.Tiles : new[] { station.Tile };
    }
}
