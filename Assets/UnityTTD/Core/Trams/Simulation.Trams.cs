using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Tramway, tram depots and trams. Trams call at the same stops as buses.</summary>
    public partial class Simulation
    {
        private readonly List<Tram> trams = new List<Tram>();
        private readonly List<TileCoord> tramDepots = new List<TileCoord>();

        public IReadOnlyList<Tram> Trams => trams;
        public IReadOnlyList<TileCoord> TramDepots => tramDepots;

        public CommandResult BuildTram(TileCoord tile)
        {
            if (Map.Contains(tile) && Map.IsBay(tile)) return CommandResult.Fail("Trams cannot use a bay stop.");
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type == TileType.RoadRamp) return BuildTramOnFreeRoad(tile);
            if (Map.HasTram(tile)) return CommandResult.Fail("There is already tramway there.");
            if (type != TileType.Road && type != TileType.Grass && type != TileType.Trees && type != TileType.Rail && !OpenForCompany(tile))
            {
                return CommandResult.Fail("Tramway goes on roads, open ground, bridges or straight across track.");
            }
            // Another company's road may not be dug up for rails; a town's streets may.
            var allowed = MayChange(Map.RoadOwnerAt(tile));
            if (!allowed.Ok) return allowed;
            var span = Map.SpanAt(tile);
            if (span != null) return BuildTramOnSpan(span);
            if (Map.TrackAt(tile) != TrackPieces.None)
            {
                var owns = MayCross(Map.OwnerAt(tile));
                if (!owns.Ok) return owns;
                if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
                if (GroundStationAt(tile) != null || IsRailWaypoint(tile) || signals.ContainsKey(tile) || OnCurve(tile)
                    || !TramCanCross(tile, Map.TrackAt(tile), added: tile))
                {
                    return CommandResult.Fail("Tramway can only cross straight track at a right angle.");
                }
            }
            if (RunsAlongCrossing(tile)) return CommandResult.Fail("Tramway cannot run along the track at a level crossing.");
            if (!TramFitsSlopes(tile, added: tile)) return CommandResult.Fail(WrongSlope);
            if (stops.Exists(s => Map.HasTram(s.Tile) && !Map.IsStraightTram(s.Tile, added: tile)))
            {
                return CommandResult.Fail("A drive-through stop needs straight tramway.");
            }
            int cost = Settings.tramCost;
            if (type == TileType.Trees) cost += Settings.clearTreesCost;
            else if (type == TileType.Grass) cost += GrassCost(tile);
            var result = Pay(cost);
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            if (type != TileType.Road && type != TileType.Rail) Map[tile] = TileType.Tramway;
            if (type == TileType.OwnedLand) Map.SetOwner(tile, Nobody);
            Map.SetTram(tile, true);
            Map.SetTramOwner(tile, acting.Id);
            return result;
        }

        /// <summary>Lays tramway over a road bridge or through a road tunnel, from end to end.</summary>
        private CommandResult BuildTramOnSpan(Span span)
        {
            if (!span.Road) return CommandResult.Fail("That is a railway bridge or tunnel.");
            var result = Pay(Settings.tramCost * (span.Length + 1));
            if (!result.Ok) return result;
            foreach (var end in new[] { span.A, span.B })
            {
                Map.SetTram(end, true);
                Map.SetTramOwner(end, acting.Id);
            }
            foreach (var tile in span.Between()) Map.Redraw(tile);
            return result;
        }

        private CommandResult RemoveTramFromSpan(Span span)
        {
            var allowed = MayChange(Map.TramOwnerAt(span.A));
            if (!allowed.Ok) return allowed;
            if (trams.Exists(t => t.Uses(span.A) || t.Uses(span.B))) return CommandResult.Fail("A tram uses that tramway.");
            var result = Pay(Settings.removeTramCost * (span.Length + 1));
            if (!result.Ok) return result;
            ClearTramFromSpan(span);
            return result;
        }

        private void ClearTramFromSpan(Span span)
        {
            foreach (var end in new[] { span.A, span.B })
            {
                Map.SetTram(end, false);
                Map.SetTramOwner(end, Nobody);
            }
            foreach (var tile in span.Between()) Map.Redraw(tile);
        }

        /// <summary>Whether tramway with this track could cross it: no rails leading off along the track.</summary>
        private bool TramCanCross(TileCoord tile, TrackPieces piece, TileCoord? added = null)
        {
            if (piece != TrackPieces.WestEast && piece != TrackPieces.SouthNorth) return false;
            foreach (var next in Map.TramLinks(tile, added))
            {
                if (Track.Touches(piece, Track.Toward(tile, next))) return false;
            }
            return true;
        }

        /// <summary>Whether new tramway would lead along the track of a crossing beside it.</summary>
        private bool RunsAlongCrossing(TileCoord tile)
        {
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map.HasTram(next) && Map.TrackAt(next) != TrackPieces.None
                    && Track.Touches(Map.TrackAt(next), Track.Toward(next, tile))) return true;
            }
            return false;
        }

        public CommandResult RemoveTram(TileCoord tile)
        {
            if (Map.Contains(tile) && Map[tile] == TileType.TramDepot) return RemoveTramDepot(tile);
            if (Map.Contains(tile) && Map[tile] == TileType.RoadRamp) return RemoveTramFromFreeRoad(tile);
            if (!Map.HasTram(tile)) return CommandResult.Fail("There is no tramway there.");
            if (Map.SpanAt(tile) != null) return RemoveTramFromSpan(Map.SpanAt(tile));
            var allowed = MayChange(Map.TramOwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trams.Exists(t => t.Uses(tile))) return CommandResult.Fail("A tram uses that tramway.");
            if (Map[tile] == TileType.Tramway && StopAt(tile) != null) return CommandResult.Fail("A stop is in the way.");
            if (stops.Exists(s => Map.HasTram(s.Tile) && !s.Tile.Equals(tile) && !Map.IsStraightTram(s.Tile, removed: tile)))
            {
                return CommandResult.Fail("That would leave a stop on a bend.");
            }
            if (!TramFitsSlopes(tile, removed: tile)) return CommandResult.Fail(WrongSlope);
            var result = Pay(Settings.removeTramCost);
            if (!result.Ok) return result;
            Map.SetTram(tile, false);
            Map.SetTramOwner(tile, Nobody);
            if (Map[tile] == TileType.Tramway) Map[tile] = TileType.Grass;
            return result;
        }

        /// <summary>Whether tramway on slopes, there and beside it, still only climbs straight up or down.</summary>
        private bool TramFitsSlopes(TileCoord changed, TileCoord? added = null, TileCoord? removed = null)
        {
            var near = new List<TileCoord>(Map.Neighbours(changed)) { changed };
            foreach (var tile in near)
            {
                if (tile.Equals(removed) || (!Map.HasTram(tile) && !tile.Equals(added)) || Map.SpanAt(tile) != null) continue;
                if (Map.IsFlat(tile)) continue;
                if (Map.SlopeAt(tile) == Slope.Other) return false;
                foreach (var next in Map.TramLinks(tile, added, removed))
                {
                    if (!SlopeTakes(tile, next.X != tile.X, next.Y != tile.Y)) return false;
                }
            }
            return true;
        }

        public CommandResult BuildTramDepot(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A depot needs open ground.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            if (!TramDepotEntrance(tile, out _)) return CommandResult.Fail("A tram depot has to be next to tramway without a stop.");
            var result = Pay(Settings.tramDepotCost + ClearCost(tile));
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.TramDepot;
            Map.SetOwner(tile, acting.Id);
            tramDepots.Add(tile);
            return result;
        }

        /// <summary>The tramway tile the depot opens onto.</summary>
        public bool TramDepotEntrance(TileCoord depot, out TileCoord rails)
        {
            foreach (var next in Map.Neighbours(depot))
            {
                if (!Map.HasTram(next) || Map.TramOwnerAt(next) != Map.OwnerAt(depot) && Map[depot] == TileType.TramDepot || StopAt(next) != null || TruckStopAt(next) != null) continue;
                // Not onto a level crossing, nor into the side of a bridge or tunnel.
                if (Map.TrackAt(next) != TrackPieces.None) continue;
                var span = Map.SpanAt(next);
                if (span != null && Track.Toward(next, depot) != Track.Opposite(span.Inward(next))) continue;
                rails = next;
                return true;
            }
            rails = default;
            return false;
        }

        private CommandResult RemoveTramDepot(TileCoord tile)
        {
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trams.Exists(t => t.Uses(tile))) return CommandResult.Fail("A tram is using that depot.");
            var result = Pay(Settings.removeTramCost);
            if (result.Ok)
            {
                Map[tile] = TileType.Grass;
                tramDepots.Remove(tile);
                Map.SetOwner(tile, Nobody);
            }
            return result;
        }

        public CommandResult BuyTram(BusStop from, BusStop to)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stops.");
            if (!Map.HasTram(from.Tile) || !Map.HasTram(to.Tile)) return CommandResult.Fail("Trams only call at stops on tramway.");
            var mayUse = MayChange(from.Owner);
            if (mayUse.Ok) mayUse = MayChange(to.Owner);
            if (!mayUse.Ok) return mayUse;
            var route = PathFinder.FindTram(Map, from.Tile, to.Tile);
            if (route == null) return CommandResult.Fail("No tramway connects those stops.");
            var lead = PathFromTramDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No tram depot is connected to the first stop.");
            var room = RoomFor(VehicleKind.Tram);
            if (!room.Ok) return room;
            var result = Pay(Settings.tramVehicleCost, FinanceCategory.Vehicles);
            if (result.Ok)
            {
                var tram = new Tram(lead, StopAt, Price(Settings.tramVehicleCost)) { Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Tram) };
                tram.Orders.Add(new Order(from.Tile));
                tram.Orders.Add(new Order(to.Tile));
                tram.StartFrom(lead);
                Connect(tram);
                trams.Add(tram);
            }
            return result;
        }

        /// <summary>Sends the newest tram to a depot, to be sold for what it is still worth.</summary>
        public CommandResult SellTram() => SendNewestHome(trams, "tram");

        /// <summary>The shortest way by tramway from the nearest tram depot, depot first.</summary>
        /// <summary>The way by tramway from one tile to another, either of which may be a tram depot.</summary>
        private List<TileCoord> TramWay(TileCoord from, TileCoord to)
        {
            var start = from;
            var end = to;
            if (Map[from] == TileType.TramDepot && !TramDepotEntrance(from, out start)) return null;
            if (Map[to] == TileType.TramDepot && !TramDepotEntrance(to, out end)) return null;
            var way = PathFinder.FindTram(Map, start, end);
            if (way == null) return null;
            if (!start.Equals(from)) way.Insert(0, from);
            if (!end.Equals(to)) way.Add(to);
            return way.Count < 2 ? null : way;
        }

        private List<TileCoord> PathFromTramDepot(TileCoord to)
        {
            List<TileCoord> best = null;
            foreach (var depot in tramDepots)
            {
                if (Map.OwnerAt(depot) != acting.Id || !TramDepotEntrance(depot, out var entrance)) continue;
                var path = PathFinder.FindTram(Map, entrance, to);
                if (path == null || (best != null && path.Count + 1 >= best.Count)) continue;
                path.Insert(0, depot);
                best = path;
            }
            return best;
        }

        private void StepTrams()
        {
            for (int i = 0; i < trams.Count; i++)
            {
                var tram = trams[i];
                acting = companies[tram.Owner];
                double yearsPerStep = StepSeconds / (Settings.daySeconds * 365.0);
                double cost = Settings.tramRunningCostPerYear * RunningFactor * yearsPerStep;
                Company.SpendRunning(VehicleKind.Tram, cost);
                Drive(tram, cost);
                if (tram.WantsService(Settings))
                {
                    SendForService(tram);
                    traffic.Place(tram);
                }
                if (!tram.InDepot) continue;
                trams.RemoveAt(i--);
                Company.Earn(tram.Value, FinanceCategory.Vehicles);
            }
        }
    }
}
