using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What the query tool tells about a tile.</summary>
    public sealed class TileReport
    {
        public TileCoord Tile;
        /// <summary>What stands there, such as "Road" or "Coal mine".</summary>
        public string What;
        /// <summary>Who owns it: a company's name, a town's, or "Nobody".</summary>
        public string Owner;
        /// <summary>The nearest town, whose council has a say there.</summary>
        public string Authority;
        public string CouncilRating;
        public int Height;
        public bool Flat;
        /// <summary>Names of the cargo a station here would be paid for, and that it would be given.</summary>
        public List<string> Accepts = new List<string>();
        public List<string> Supplies = new List<string>();
    }

    /// <summary>The square a station reaches, and what it would find there.</summary>
    public sealed class StationReach
    {
        public TileCoord Low;
        public TileCoord High;
        public int Houses;
        public List<string> Accepts = new List<string>();
        public List<string> Supplies = new List<string>();
    }

    public partial class Simulation
    {
        public const string PassengerName = "Passengers";

        /// <summary>What a station covering a rectangle of tiles would reach.</summary>
        public StationReach ReachOf(TileCoord from, TileCoord to, int reach)
        {
            var found = new StationReach
            {
                Low = new TileCoord(System.Math.Min(from.X, to.X) - reach, System.Math.Min(from.Y, to.Y) - reach),
                High = new TileCoord(System.Math.Max(from.X, to.X) + reach, System.Math.Max(from.Y, to.Y) + reach),
            };
            var industries = new List<Industry>();
            for (int y = found.Low.Y; y <= found.High.Y; y++)
            {
                for (int x = found.Low.X; x <= found.High.X; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (!Map.Contains(tile)) continue;
                    if (Map[tile] == TileType.House) found.Houses++;
                    var industry = Map[tile] == TileType.Industry ? Cargo.At(tile) : null;
                    if (industry != null && !industries.Contains(industry)) industries.Add(industry);
                }
            }

            if (found.Houses > 0)
            {
                found.Accepts.Add(PassengerName);
                found.Supplies.Add(PassengerName);
            }
            foreach (var cargo in Cargo.Content.cargo)
            {
                bool taken = cargo.townHousesNeeded > 0 && found.Houses >= cargo.townHousesNeeded
                    || industries.Exists(i => i.Accepts(cargo.id));
                if (taken) found.Accepts.Add(cargo.name);
                bool given = cargo.perHouse > 0 && found.Houses > 0 || industries.Exists(i => i.Produces(cargo.id));
                if (given) found.Supplies.Add(cargo.name);
            }
            return found;
        }

        public TileReport ReportOn(TileCoord tile)
        {
            if (!Map.Contains(tile)) return null;
            var town = NearestTown(tile);
            var here = ReachOf(tile, tile, 0);
            var report = new TileReport
            {
                Tile = tile,
                What = NameOf(tile),
                Height = Map.TileHeight(tile),
                Flat = Map.IsFlat(tile),
                Authority = town.Name,
                CouncilRating = Town.NameOfRating(town.RatingOf(Company.Id)),
                Accepts = here.Accepts,
                Supplies = here.Supplies,
            };

            int owner = Map[tile] == TileType.Road ? Map.RoadOwnerAt(tile) : Map.OwnerAt(tile);
            var station = StationAt(tile);
            if (station != null) owner = station.Owner;
            var stop = TruckStopAt(tile);
            if (stop != null) owner = stop.Owner;
            report.Owner = owner >= 0 && owner < companies.Count ? companies[owner].Name
                : Map[tile] == TileType.House || townRoads.ContainsKey(tile) ? town.Name : "Nobody";
            return report;
        }

        private string NameOf(TileCoord tile)
        {
            if (RailStationAt(tile) != null) return "Railway station";
            if (DockAt(tile) != null) return "Dock";
            var airport = AirportAt(tile);
            if (airport != null) return airport.Type.Name;
            if (StopAt(tile) != null) return "Bus stop";
            if (TruckStopAt(tile) != null) return "Truck stop";
            foreach (var buoy in Buoys)
            {
                if (buoy.Equals(tile)) return "Buoy";
            }
            if (IsDepot(tile)) return "Rail depot";
            switch (Map[tile])
            {
                case TileType.Grass: return Map.HasTram(tile) ? "Tramway" : "Grass";
                case TileType.Water: return "Water";
                case TileType.Trees: return "Trees";
                case TileType.House: return "House";
                case TileType.Road: return Map.TrackAt(tile) != TrackPieces.None ? "Level crossing" : "Road";
                case TileType.Rail: return "Railway track";
                case TileType.Industry: return Cargo.At(tile)?.Type.name ?? "Industry";
                case TileType.RoadDepot: return "Road depot";
                case TileType.Statue: return "Statue";
                case TileType.Tramway: return "Tramway";
                case TileType.TramDepot: return "Tram depot";
                case TileType.ShipDepot: return "Ship depot";
                case TileType.Lock: return "Lock";
                case TileType.OwnedLand: return "Company land";
                case TileType.RoadRamp: return "Road ramp or tunnel mouth";
                case TileType.TrackRamp: return "Railway ramp or tunnel mouth";
                case TileType.Headquarters: return "Headquarters";
                default: return Map[tile].ToString();
            }
        }
    }
}
