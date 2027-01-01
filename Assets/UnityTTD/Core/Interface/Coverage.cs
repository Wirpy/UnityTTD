using System.Collections.Generic;

namespace UnityTTD.Core
{
    // What a place takes and gives, for the station tool and the town window.
    public partial class Simulation
    {
        /// <summary>What a station reaching from one corner to the other would accept.</summary>
        public StationAcceptance AcceptedBetween(TileCoord low, TileCoord high)
        {
            var tiles = new List<TileCoord>(TilesBetween(low, high));
            return AcceptedAmong(tiles);
        }

        /// <summary>
        /// What such a station would be given to carry: people and mail where there are houses,
        /// and what the industries in reach make.
        /// </summary>
        public StationAcceptance SuppliedBetween(TileCoord low, TileCoord high)
        {
            var found = new StationAcceptance();
            var made = new HashSet<string>();
            foreach (var tile in TilesBetween(low, high))
            {
                if (Map[tile] == TileType.House) found.Passengers = true;
                var industry = Cargo.At(tile);
                if (industry == null) continue;
                foreach (var output in industry.Type.Outputs)
                {
                    if (!string.IsNullOrEmpty(output)) made.Add(output);
                }
            }
            if (found.Passengers) made.Add("mail");
            foreach (var type in Cargo.Content.cargo)
            {
                if (made.Contains(type.id)) found.Cargo.Add(type.id);
            }
            return found;
        }

        /// <summary>
        /// What the houses of a town accept, taken together. A station there accepts what the
        /// houses in its own reach do, which may be less.
        /// </summary>
        public StationAcceptance AcceptedInTown(Town town)
        {
            var houses = new List<TileCoord>();
            int reach = 10 + (int)System.Math.Sqrt(town.Houses) * 2;
            foreach (var tile in TilesBetween(town.Centre.Offset(-reach, -reach), town.Centre.Offset(reach, reach)))
            {
                if (Map[tile] == TileType.House && NearestTown(tile) == town) houses.Add(tile);
            }
            return AcceptedAmong(houses);
        }

        private StationAcceptance AcceptedAmong(List<TileCoord> tiles)
        {
            var found = new StationAcceptance();
            foreach (var tile in tiles)
            {
                if (Map[tile] != TileType.House) continue;
                found.Passengers = true;
                break;
            }
            foreach (var type in Cargo.Content.cargo)
            {
                if (Cargo.AcceptsAmong(tiles, type.id)) found.Cargo.Add(type.id);
            }
            return found;
        }

        private IEnumerable<TileCoord> TilesBetween(TileCoord low, TileCoord high)
        {
            for (int y = low.Y; y <= high.Y; y++)
            {
                for (int x = low.X; x <= high.X; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map.Contains(tile)) yield return tile;
                }
            }
        }
    }
}
