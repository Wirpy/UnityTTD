using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The countryside: rough and rocky ground, farm fields, trees that grow and spread,
    /// lighthouses and transmitters, as OpenTTD has them.
    /// </summary>
    public partial class Simulation
    {
        private const int MonthsToGrow = 3;
        /// <summary>Trees stop spreading once they cover one tile in this many.</summary>
        private const int TreeRoom = 6;
        /// <summary>A farm plants a new field about one month in this many.</summary>
        private const int FieldMonths = 8;
        private const int FieldsAtStart = 12;
        private const int FieldReach = 8;
        private const int LighthousesApart = 16;
        private const int TransmittersApart = 9;

        private GameRandom landscape;

        private static GameRandom LandscapeRandom(int seed) => new GameRandom(unchecked(seed * 163 + 41));

        /// <summary>Dresses a new map.</summary>
        private void StartLandscape()
        {
            landscape = LandscapeRandom(Settings.seed);
            if (Settings.roughAndRocks) ScatterRocks();
            if (Settings.landmarks)
            {
                BuildLighthouses();
                BuildTransmitters();
            }
            if (!Settings.farmFields) return;
            foreach (var farm in Farms())
            {
                for (int i = 0; i < FieldsAtStart; i++) PlantField(farm);
            }
        }

        private void StepLandscapeMonth()
        {
            if (Settings.farmFields)
            {
                foreach (var farm in Farms())
                {
                    if (landscape.Next(FieldMonths) == 0) PlantField(farm);
                }
            }
            if (Settings.treeGrowth) GrowTrees();
        }

        private TileCoord RandomTile() => new TileCoord(landscape.Next(Map.Size), landscape.Next(Map.Size));

        private bool IsGrassland(TileCoord tile) => Map.Contains(tile) && Map[tile] == TileType.Grass && !Map.UnderBridge(tile);

        /// <summary>Patches of rough ground, and fewer but larger ones of rock.</summary>
        private void ScatterRocks()
        {
            int area = Map.Size * Map.Size;
            for (int i = area / 96; i > 0; i--) Patch(GroundCover.Rough, 1 + landscape.Next(8));
            for (int i = area / 384; i > 0; i--) Patch(GroundCover.Rocks, 3 + landscape.Next(10));
        }

        private void Patch(GroundCover cover, int count)
        {
            var tile = RandomTile();
            for (int tries = 0; count > 0 && tries < 40; tries++)
            {
                if (IsGrassland(tile))
                {
                    Map.SetCover(tile, cover);
                    count--;
                }
                var (dx, dy) = Directions[landscape.Next(4)];
                if (Map.Contains(tile.Offset(dx, dy))) tile = tile.Offset(dx, dy);
            }
        }

        private List<Industry> Farms()
        {
            var farms = new List<Industry>();
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Type.id == "farm") farms.Add(industry);
            }
            return farms;
        }

        /// <summary>Ploughs a rectangle somewhere near a farm, if at least half of it is open.</summary>
        private void PlantField(Industry farm)
        {
            int width = 3 + landscape.Next(3), depth = 3 + landscape.Next(3);
            var corner = farm.Tile.Offset(landscape.Next(-FieldReach, FieldReach + 1) - width / 2,
                landscape.Next(-FieldReach, FieldReach + 1) - depth / 2);
            var kind = (GroundCover)((int)GroundCover.Field + landscape.Next(4));

            var open = new List<TileCoord>();
            foreach (var tile in Area(corner, corner.Offset(width - 1, depth - 1)))
            {
                if (IsGrassland(tile) && Map.CoverAt(tile) != GroundCover.Rocks && !Map.IsField(tile)) open.Add(tile);
            }
            if (open.Count * 2 < width * depth) return;
            foreach (var tile in open) Map.SetCover(tile, kind);
        }

        /// <summary>A month in the woods: young trees grow, some spread and some die.</summary>
        private void GrowTrees()
        {
            foreach (var tile in Map.Saplings) Map.SetSapling(tile, Map.TreeMonthsToGrow(tile) - 1);

            var woods = new List<TileCoord>();
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map[tile] == TileType.Trees) woods.Add(tile);
                }
            }

            int trees = woods.Count;
            foreach (var tile in woods)
            {
                if (Map.TreeMonthsToGrow(tile) > 0) continue;
                int fate = landscape.Next(192);
                if (fate < 4)
                {
                    var next = tile.Offset(landscape.Next(-1, 2), landscape.Next(-1, 2));
                    if (trees >= Map.Size * Map.Size / TreeRoom || !IsGrassland(next)) continue;
                    var cover = Map.CoverAt(next);
                    if (cover != GroundCover.None && cover != GroundCover.Rough) continue;
                    PutTrees(next);
                    trees++;
                }
                else if (fate < 7)
                {
                    Map[tile] = TileType.Grass;
                    trees--;
                }
            }
        }

        /// <summary>New trees, young if trees grow in this game.</summary>
        private void PutTrees(TileCoord tile)
        {
            Map[tile] = TileType.Trees;
            if (Settings.treeGrowth && !Editing) Map.SetSapling(tile, MonthsToGrow);
        }

        /// <summary>What clearing grass costs, which is more where it is rough or rocky.</summary>
        private int GrassCost(TileCoord tile)
        {
            switch (Map.CoverAt(tile))
            {
                case GroundCover.Rough: return Settings.clearRoughCost;
                case GroundCover.Rocks: return Settings.clearRocksCost;
                default: return Settings.clearGrassCost;
            }
        }

        /// <summary>On flat ground by the sea, well apart from one another.</summary>
        private void BuildLighthouses()
        {
            if (Settings.seaCoasts <= 0) return;
            var built = new List<TileCoord>();
            int wanted = 1 + Map.Size / 64;
            for (int tries = Map.Size * Map.Size; tries > 0 && built.Count < wanted; tries--)
            {
                var tile = RandomTile();
                if (!IsGrassland(tile) || !Map.IsFlat(tile) || Map.TileHeight(tile) != 0 || !ByTheSea(tile)) continue;
                if (built.Exists(other => other.ManhattanDistance(tile) < LighthousesApart)) continue;
                Map[tile] = TileType.Lighthouse;
                built.Add(tile);
            }
        }

        /// <summary>Beside water that is not far from the edge of the map.</summary>
        private bool ByTheSea(TileCoord tile)
        {
            int reach = Map.Size / 4;
            if (tile.X >= reach && tile.Y >= reach && tile.X < Map.Size - reach && tile.Y < Map.Size - reach) return false;
            int water = 0;
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.Water && Map.IsFlat(next) && Map.TileHeight(next) == 0) water++;
            }
            return water > 0;
        }

        /// <summary>On flat ground high up, as OpenTTD puts them.</summary>
        private void BuildTransmitters()
        {
            int high = Math.Max(2, Map.HighestPoint * 2 / 3);
            var built = new List<TileCoord>();
            int wanted = 1 + Map.Size * Map.Size / 4096;
            for (int tries = Map.Size * Map.Size; tries > 0 && built.Count < wanted; tries--)
            {
                var tile = RandomTile();
                if (!IsGrassland(tile) || !Map.IsFlat(tile) || Map.TileHeight(tile) < high) continue;
                if (built.Exists(other => other.ManhattanDistance(tile) < TransmittersApart)) continue;
                Map[tile] = TileType.Transmitter;
                built.Add(tile);
            }
        }
    }
}
