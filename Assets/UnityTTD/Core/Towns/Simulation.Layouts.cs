using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>How a town lays out its streets, as OpenTTD lets the player choose.</summary>
    public enum RoadLayout
    {
        /// <summary>Winding streets that may run one tile apart.</summary>
        Original,
        /// <summary>Winding streets that keep two tiles apart, leaving more room for houses.</summary>
        BetterRoads,
        /// <summary>Blocks of two by two houses.</summary>
        Grid2x2,
        /// <summary>Blocks of three by three houses.</summary>
        Grid3x3,
    }

    /// <summary>Cities, street layouts and the bridges towns build.</summary>
    public partial class Simulation
    {
        /// <summary>The value of the layout setting that gives each town one of its own.</summary>
        public const int RandomLayout = 4;
        private const int ShortTownBridge = 5;
        private const int LongestTownBridge = 10;

        private RoadLayout LayoutFor(TileCoord centre) =>
            Settings.townRoadLayout >= RandomLayout ? (RoadLayout)(TileMix(centre.X, centre.Y, Settings.seed) % RandomLayout)
            : (RoadLayout)Math.Max(0, Settings.townRoadLayout);

        /// <summary>Gives the starting towns their layouts, and makes some of them cities.</summary>
        private void LayOutTowns()
        {
            int every = Settings.largerTowns;
            int first = every > 0 ? TileMix(Settings.seed, every, 5) % every : 0;
            for (int i = 0; i < Towns.Count; i++)
            {
                var town = Towns[i];
                town.Layout = LayoutFor(town.Centre);
                town.City = every > 0 && (first + i) % every == 0;
                int houses = town.Houses * (town.City ? Math.Max(1, Settings.initialCitySize) : 1);
                ClearGridStreets(town);
                for (int attempt = 0; attempt < houses * 20 && town.Houses < houses; attempt++) Grow(town, atOnce: true);
            }
        }

        /// <summary>A new town's houses are put up without heed to any grid: those in the way of one go.</summary>
        private void ClearGridStreets(Town town)
        {
            bool cleared = false;
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    var tile = town.Centre.Offset(dx, dy);
                    if (!Map.Contains(tile) || Map[tile] != TileType.House || !OnGridStreet(town, tile)) continue;
                    Map[tile] = TileType.Grass;
                    changedTiles.Add(tile);
                    town.Houses--;
                    cleared = true;
                }
            }
            if (cleared) HousesChanged();
        }

        /// <summary>Tiles from one street to the next in a grid town, or 0 for a town without a grid.</summary>
        private static int GridPeriod(Town town) =>
            town.Layout == RoadLayout.Grid2x2 ? 3 : town.Layout == RoadLayout.Grid3x3 ? 4 : 0;

        private static int StreetGap(RoadLayout layout) =>
            layout == RoadLayout.Original ? 1 : layout == RoadLayout.BetterRoads ? 2 : 0;

        /// <summary>Whether a tile is kept for a street of the town's grid.</summary>
        private static bool OnGridStreet(Town town, TileCoord tile)
        {
            int period = GridPeriod(town);
            return period > 0 && ((tile.X - town.Centre.X) % period == 0 || (tile.Y - town.Centre.Y) % period == 0);
        }

        /// <summary>Whether a street going the given way onto a tile keeps to the town's grid.</summary>
        private static bool FollowsGrid(Town town, TileCoord tile, int dx, int dy)
        {
            int period = GridPeriod(town);
            if (period == 0) return true;
            return dx != 0 ? (tile.Y - town.Centre.Y) % period == 0 : (tile.X - town.Centre.X) % period == 0;
        }

        /// <summary>
        /// Carries a street that runs straight up to a river or railway over it. The bridge starts
        /// on the open tile ahead of the road, or on the last road tile if that is at the bank.
        /// </summary>
        private bool TryTownBridge(Town town, TileCoord at, int dx, int dy)
        {
            var next = at.Offset(dx, dy);
            bool atBank = IsAcross(next);
            var from = atBank ? at : next;
            if (atBank)
            {
                // Only where the street ends heading this way.
                foreach (var link in Map.RoadLinks(at))
                {
                    if (link.X != at.X - dx || link.Y != at.Y - dy) return false;
                }
                if (StopAt(at) != null || TruckStopAt(at) != null || IsRoadWaypoint(at)) return false;
            }
            else if (!IsOpenGround(from) || !IsAcross(from.Offset(dx, dy))) return false;

            int longest = Math.Min(LongestTownBridge, ShortTownBridge + town.Houses / 100);
            var to = from.Offset(dx, dy);
            int between = 0;
            while (IsAcross(to) && between <= longest)
            {
                to = to.Offset(dx, dy);
                between++;
            }
            // Not over big lakes or the sea, and only where the street can go on.
            if (between == 0 || between > longest || !IsOpenGround(to) || !IsOpenGround(to.Offset(dx, dy))) return false;

            var kinds = new List<Span>();
            foreach (var type in BridgeType.All)
            {
                if (CanBuild(type) && CheckBridge(from, to, true, type.Kind, out var span, atBank ? at : (TileCoord?)null).Ok) kinds.Add(span);
            }
            if (kinds.Count == 0) return false;

            var bridge = kinds[growth.Next(kinds.Count)];
            Map.AddSpan(bridge);
            foreach (var end in new[] { from, to })
            {
                if (Map[end] != TileType.Road) AddTownRoad(town, end);
                else townRoads[end] = town;
                changedTiles.Add(end);
            }
            return true;
        }

        /// <summary>Carries a street that runs into a hill through it, where it comes out on open ground.</summary>
        private bool TryTownTunnel(Town town, TileCoord at, int dx, int dy)
        {
            var from = at.Offset(dx, dy);
            if (!IsOpenGround(from) || Map.IsFlat(from)) return false;
            if (!CheckTunnel(from, true, out var tunnel).Ok || tunnel.Length > LongestTownTunnel) return false;
            if (tunnel.B.X - from.X != dx * (tunnel.Length + 1) || tunnel.B.Y - from.Y != dy * (tunnel.Length + 1)) return false;
            if (!IsOpenGround(tunnel.B)) return false;
            Map.AddSpan(tunnel);
            foreach (var end in new[] { tunnel.A, tunnel.B })
            {
                AddTownRoad(town, end);
                changedTiles.Add(end);
            }
            return true;
        }

        private const int LongestTownTunnel = 8;

        private bool IsAcross(TileCoord tile) =>
            Map.Contains(tile) && (Map[tile] == TileType.Water || Map[tile] == TileType.Rail);
    }
}
