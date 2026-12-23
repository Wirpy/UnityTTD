using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// All industries, and how cargo moves in and out of them. Anything that can stop near an
    /// industry (truck stop, rail station, dock) uses this: give it your tile and reach.
    /// </summary>
    public class CargoNetwork
    {
        private readonly List<Industry> industries = new List<Industry>();

        public Content Content { get; }
        public IReadOnlyList<Industry> Industries => industries;

        public CargoNetwork(Content content) => Content = content;

        internal void Add(IndustryType type, TileCoord tile) => industries.Add(new Industry(type, tile));

        public Industry At(TileCoord tile) => industries.Find(i => i.Tile.Equals(tile));

        /// <summary>The industries within this many tiles, counting diagonals.</summary>
        public IEnumerable<Industry> Near(TileCoord tile, int reach)
        {
            foreach (var industry in industries)
            {
                if (Math.Abs(industry.Tile.X - tile.X) <= reach && Math.Abs(industry.Tile.Y - tile.Y) <= reach) yield return industry;
            }
        }

        public int Available(TileCoord tile, int reach, string cargoId)
        {
            int total = 0;
            foreach (var industry in Near(tile, reach))
            {
                if (industry.Produces(cargoId)) total += industry.Stock;
            }
            return total;
        }

        /// <summary>Collects up to this many units and returns how many were collected.</summary>
        public int Take(TileCoord tile, int reach, string cargoId, int most)
        {
            int taken = 0;
            foreach (var industry in Near(tile, reach))
            {
                if (industry.Produces(cargoId)) taken += industry.Take(most - taken);
            }
            return taken;
        }

        public bool Accepts(TileCoord tile, int reach, string cargoId)
        {
            foreach (var industry in Near(tile, reach))
            {
                if (industry.Accepts(cargoId)) return true;
            }
            return false;
        }

        /// <summary>Hands cargo to an industry in reach. Returns how many units it took.</summary>
        public int Deliver(TileCoord tile, int reach, string cargoId, int amount)
        {
            foreach (var industry in Near(tile, reach))
            {
                if (!industry.Accepts(cargoId)) continue;
                industry.Receive(amount);
                return amount;
            }
            return 0;
        }

        /// <summary>What the company is paid for carrying cargo this far.</summary>
        public float Payment(string cargoId, int amount, int distance) =>
            amount * distance * (Content.Cargo(cargoId)?.pricePerUnitPerTile ?? 0f);

        internal void Step(float seconds)
        {
            foreach (var industry in industries) industry.Step(seconds);
        }
    }
}
