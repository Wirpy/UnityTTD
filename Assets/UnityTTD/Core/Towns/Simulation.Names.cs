using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>The kinds of places, besides stations and towns, that have names.</summary>
    public enum NamedPlace { RailDepot, RoadDepot, TramDepot, ShipDepot, RailWaypoint, RoadWaypoint, Buoy }

    /// <summary>Renaming towns, depots, waypoints and buoys.</summary>
    public partial class Simulation
    {
        public const int MaxPlaceNameLength = 30;

        /// <summary>What the player has named, by tile.</summary>
        private readonly SortedDictionary<TileCoord, string> placeNames = new SortedDictionary<TileCoord, string>(TileOrder.ByRow);

        public CommandResult RenameTown(int town, string name)
        {
            if (town < 0 || town >= Towns.Count) return CommandResult.Fail("There is no such town.");
            if (acting.Id != 0) return CommandResult.Fail($"Only {companies[0].Name} can rename towns.");
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > MaxPlaceNameLength) return CommandResult.Fail($"A name has from 1 to {MaxPlaceNameLength} letters.");
            for (int i = 0; i < Towns.Count; i++)
            {
                if (i != town && Towns[i].Name == name) return CommandResult.Fail("Another town is called that.");
            }
            Towns[town].Name = name;
            return CommandResult.Success;
        }

        /// <summary>What kind of nameable place is on a tile, or null.</summary>
        public NamedPlace? PlaceKindAt(TileCoord tile)
        {
            if (!Map.Contains(tile)) return null;
            if (IsDepot(tile)) return NamedPlace.RailDepot;
            if (Map[tile] == TileType.RoadDepot) return NamedPlace.RoadDepot;
            if (Map[tile] == TileType.TramDepot) return NamedPlace.TramDepot;
            if (Map[tile] == TileType.ShipDepot) return NamedPlace.ShipDepot;
            if (IsRailWaypoint(tile)) return NamedPlace.RailWaypoint;
            if (IsRoadWaypoint(tile)) return NamedPlace.RoadWaypoint;
            foreach (var buoy in Buoys)
            {
                if (buoy.Equals(tile)) return NamedPlace.Buoy;
            }
            return null;
        }

        private int PlaceOwner(TileCoord tile, NamedPlace kind)
        {
            switch (kind)
            {
                case NamedPlace.Buoy: return Nobody;
                case NamedPlace.RailDepot:
                case NamedPlace.RoadDepot:
                case NamedPlace.TramDepot:
                case NamedPlace.ShipDepot: return DepotOwner(tile);
                case NamedPlace.RoadWaypoint: return Map.RoadOwnerAt(tile);
                default: return Map.OwnerAt(tile);
            }
        }

        public CommandResult RenamePlace(TileCoord tile, string name)
        {
            var kind = PlaceKindAt(tile);
            if (!kind.HasValue) return CommandResult.Fail("There is nothing to name there.");
            var allowed = MayChange(PlaceOwner(tile, kind.Value));
            if (!allowed.Ok) return allowed;
            name = (name ?? "").Trim();
            if (name.Length > MaxPlaceNameLength) return CommandResult.Fail($"A name has from 1 to {MaxPlaceNameLength} letters.");
            // A rail waypoint over several tracks has one name, kept on each of them so that it
            // stays with whatever is left when some are taken away.
            var tiles = kind == NamedPlace.RailWaypoint ? RailWaypointTiles(tile) : new List<TileCoord> { tile };
            foreach (var each in tiles)
            {
                if (name.Length == 0) placeNames.Remove(each);
                else placeNames[each] = name;
            }
            return CommandResult.Success;
        }

        /// <summary>Before a waypoint is split, puts its name on every track of it, so both parts keep it.</summary>
        private void SpreadWaypointName(List<TileCoord> tiles)
        {
            if (tiles.Count == 0 || !placeNames.TryGetValue(NamedTile(tiles), out var given)) return;
            foreach (var each in tiles) placeNames[each] = given;
        }

        /// <summary>The first of these tiles that has a name, or the first of them all.</summary>
        private TileCoord NamedTile(List<TileCoord> tiles)
        {
            var sorted = new List<TileCoord>(tiles);
            sorted.Sort(TileOrder.ByRow);
            foreach (var each in sorted)
            {
                if (placeNames.ContainsKey(each)) return each;
            }
            return sorted[0];
        }

        /// <summary>What a depot, waypoint or buoy is called: the player's name, or its town and kind.</summary>
        public string PlaceNameAt(TileCoord tile)
        {
            var kind = PlaceKindAt(tile);
            if (!kind.HasValue) return null;
            if (placeNames.TryGetValue(tile, out var given)) return given;
            if (kind == NamedPlace.RailWaypoint)
            {
                // A track added to a named waypoint goes by its name, and all go by one town.
                tile = NamedTile(RailWaypointTiles(tile));
                if (placeNames.TryGetValue(tile, out given)) return given;
            }
            string what = kind == NamedPlace.Buoy ? "buoy"
                : kind == NamedPlace.RailWaypoint || kind == NamedPlace.RoadWaypoint ? "waypoint"
                : kind == NamedPlace.RailDepot ? "rail depot" : kind == NamedPlace.RoadDepot ? "road depot"
                : kind == NamedPlace.TramDepot ? "tram depot" : "ship depot";
            return $"{NearestTown(tile).Name} {what}";
        }

        /// <summary>Names go with what they named, so that whatever is built there later starts without one.</summary>
        private void ForgetPlaceNames()
        {
            if (placeNames.Count == 0) return;
            List<TileCoord> gone = null;
            foreach (var tile in placeNames.Keys)
            {
                if (PlaceKindAt(tile) == null) (gone ?? (gone = new List<TileCoord>())).Add(tile);
            }
            if (gone == null) return;
            foreach (var tile in gone) placeNames.Remove(tile);
        }
    }
}
