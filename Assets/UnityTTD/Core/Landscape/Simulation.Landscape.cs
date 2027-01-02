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
        /// <summary>A farm's fields move on to their next look about one month in this many.</summary>
        private const int FieldChangeMonths = 3;
        /// <summary>Further than this from every farm, a field belongs to nobody.</summary>
        private const int FieldKept = FieldReach + 5;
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
                    if (landscape.Next(FieldChangeMonths) == 0) ChangeFields(farm);
                }
                ClearAbandonedFields();
            }
            if (Settings.treeGrowth && !GrowsByTheDay) GrowTrees(0, 1);
        }

        /// <summary>
        /// Looking through every tile of a large map at once stalls the game, so there the woods
        /// are done a few rows a day. Each row still has its turn once a month.
        /// </summary>
        private bool GrowsByTheDay => Map.Area > 256 * 256;

        private const int ShortestMonth = 28;

        private void StepLandscapeDay()
        {
            int turn = Calendar.EconomyDate.Day - 1;
            if (Settings.treeGrowth && GrowsByTheDay && turn < ShortestMonth) GrowTrees(turn, ShortestMonth);
        }

        private TileCoord RandomTile() => new TileCoord(landscape.Next(Map.Width), landscape.Next(Map.Height));

        private bool IsGrassland(TileCoord tile) => Map.Contains(tile) && Map[tile] == TileType.Grass && !Map.UnderBridge(tile);

        /// <summary>Patches of rough ground, and fewer but larger ones of rock.</summary>
        private void ScatterRocks()
        {
            int area = Map.Area;
            if (Settings.NaturalLand)
            {
                // Here and there some bare rock. The rest of the wild ground has its own places.
                for (int i = area / 768; i > 0; i--) Patch(GroundCover.Crag, 2 + landscape.Next(8));
                return;
            }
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
                if (IsGrassland(tile) && Map.CoverAt(tile) != GroundCover.Rocks && Map.CoverAt(tile) != GroundCover.Crag
                    && Map.CoverAt(tile) != GroundCover.Bog && !Map.IsField(tile)) open.Add(tile);
            }
            if (open.Count * 2 < width * depth) return;
            foreach (var tile in open) Map.SetCover(tile, kind);
        }

        /// <summary>Ploughed, sown, growing and ripe in turn.</summary>
        private void ChangeFields(Industry farm)
        {
            var reach = new TileCoord(FieldReach, FieldReach);
            foreach (var tile in Area(farm.Tile.Offset(-reach.X, -reach.Y), farm.Tile.Offset(reach.X, reach.Y)))
            {
                if (!Map.Contains(tile) || !Map.IsField(tile)) continue;
                var cover = Map.CoverAt(tile);
                Map.SetCover(tile, cover == GroundCover.FieldFour ? GroundCover.Field : cover + 1);
            }
        }

        /// <summary>Fields whose farm has closed or been cleared go back to grass.</summary>
        private void ClearAbandonedFields()
        {
            var farms = Farms();
            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map[tile] != TileType.Grass || !Map.IsField(tile)) continue;
                    if (!farms.Exists(f => Math.Abs(f.Tile.X - x) <= FieldKept && Math.Abs(f.Tile.Y - y) <= FieldKept))
                        Map.SetCover(tile, GroundCover.None);
                }
            }
        }

        /// <summary>
        /// A month in the woods, on every <paramref name="every"/>th row from <paramref name="first"/>:
        /// young trees grow, some spread and some die.
        /// </summary>
        private void GrowTrees(int first, int every)
        {
            Map.onlyWoodsChange = true;
            foreach (var tile in Map.Saplings)
            {
                if (tile.Y % every == first) Map.SetSapling(tile, Map.TreeMonthsToGrow(tile) - 1);
            }

            var woods = new List<TileCoord>();
            for (int y = first; y < Map.Height; y += every)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map[tile] == TileType.Trees) woods.Add(tile);
                }
            }

            // How full the whole map is, judged by these rows.
            int trees = woods.Count * every;
            foreach (var tile in woods)
            {
                if (Map.TreeMonthsToGrow(tile) > 0) continue;
                int fate = landscape.Next(192);
                if (fate < 4)
                {
                    var next = tile.Offset(landscape.Next(-1, 2), landscape.Next(-1, 2));
                    if (trees >= Map.Area / TreeRoom || !IsGrassland(next)) continue;
                    var cover = Map.CoverAt(next);
                    if (cover != GroundCover.None && cover != GroundCover.Rough) continue;
                    // Rough ground looks different once there are trees on it.
                    Map.onlyWoodsChange = cover == GroundCover.None;
                    PutTrees(next);
                    Map.onlyWoodsChange = true;
                    trees++;
                }
                else if (fate < 7)
                {
                    Map[tile] = TileType.Grass;
                    Saw(SightKind.Withered, tile);
                    trees--;
                }
            }
            Map.onlyWoodsChange = false;
        }

        /// <summary>New trees, young if trees grow in this game.</summary>
        private void PutTrees(TileCoord tile, int species = -1)
        {
            Map[tile] = TileType.Trees;
            Map.SetSpecies(tile, species);
            if (Settings.treeGrowth && !Editing) Map.SetSapling(tile, MonthsToGrow);
        }

        /// <summary>What clearing grass costs, which is more where it is rough or rocky.</summary>
        private int GrassCost(TileCoord tile)
        {
            switch (Map.CoverAt(tile))
            {
                case GroundCover.Rough:
                case GroundCover.Bog:
                case GroundCover.Heath: return Settings.clearRoughCost;
                case GroundCover.Rocks:
                case GroundCover.Crag: return Settings.clearRocksCost;
                default: return Settings.clearGrassCost;
            }
        }

        /// <summary>On flat ground by the sea, well apart from one another.</summary>
        private void BuildLighthouses()
        {
            if (Settings.seaCoasts <= 0) return;
            var built = new List<TileCoord>();
            int wanted = 1 + Math.Max(Map.Width, Map.Height) / 64;
            for (int tries = Map.Area; tries > 0 && built.Count < wanted; tries--)
            {
                var tile = RandomTile();
                if (Map[tile] != TileType.Grass || !ByTheSea(tile) || Map.TileHeight(tile) != 0 || !Map.IsFlat(tile) || Map.UnderBridge(tile)) continue;
                if (built.Exists(other => other.ManhattanDistance(tile) < LighthousesApart)) continue;
                Map[tile] = TileType.Lighthouse;
                built.Add(tile);
            }
        }

        /// <summary>Beside water that is not far from the edge of the map.</summary>
        private bool ByTheSea(TileCoord tile)
        {
            int across = Map.Width / 4, up = Map.Height / 4;
            if (tile.X >= across && tile.Y >= up && tile.X < Map.Width - across && tile.Y < Map.Height - up) return false;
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
            // Mountain ranges have little flat ground near the top, so there the foothills count too.
            int high = Math.Max(2, Map.HighestPoint > 24 ? Map.HighestPoint / 4 : Map.HighestPoint * 2 / 3);
            var built = new List<TileCoord>();
            // A natural landscape has few of them, far apart: its high flat ground lies in a few places.
            int wanted = 1 + Map.Area / (Settings.NaturalLand ? 16384 : 4096);
            int apart = Settings.NaturalLand ? 48 : TransmittersApart;
            for (int tries = Map.Area; tries > 0 && built.Count < wanted; tries--)
            {
                var tile = RandomTile();
                if (Map[tile] != TileType.Grass || Map.TileHeight(tile) < high || !Map.IsFlat(tile) || Map.UnderBridge(tile)) continue;
                if (built.Exists(other => other.ManhattanDistance(tile) < apart)) continue;
                Map[tile] = TileType.Transmitter;
                built.Add(tile);
            }
        }
    }
}
