using System;

namespace UnityTTD.Core
{
    /// <summary>What the climate makes of a tile.</summary>
    public enum Zone
    {
        Normal,
        Snow,
        Desert,
    }

    /// <summary>
    /// The climates: snow on high arctic ground and deserts in the tropics, as OpenTTD has them.
    /// Which tiles are which follows from the land and the map number, so nothing is saved.
    /// </summary>
    public partial class Simulation
    {
        private const int MonthsSuppliesLast = 2;
        private const int DesertSpacing = 12;
        /// <summary>Land this close to water stays green.</summary>
        private const int DesertFromWater = 4;

        private int MonthNumber => Calendar.EconomyDate.Year * 12 + Calendar.EconomyDate.Month;

        /// <summary>The snow comes no higher up than on alpine land, so that a custom height still has some.</summary>
        private const int TallestPreset = 24;

        public int SnowLine => Settings.snowLine > 0 ? Settings.snowLine
            // Above the hills between the ranges, or nearly all the land would be white.
            : Settings.mountainRanges > 0 ? Math.Max(3, MapGenerator.PeakHeight(Map.ShorterSide, Settings.hillHeight) / 4)
            : Math.Max(1, (Math.Min(Settings.hillHeight, TallestPreset) + 1) / 2);

        /// <summary>No forest is planted from this height up.</summary>
        private int TreeLine => Settings.mountainRanges > 0
            ? Math.Max(3, MapGenerator.PeakHeight(Map.ShorterSide, Settings.hillHeight) * 7 / 10) : GameMap.MaxHeight + 1;

        /// <summary>
        /// How many in a hundred of the trees on a tile are conifers, more of them higher up, or
        /// -1 on a map without forests, where all kinds are mixed.
        /// </summary>
        public int ConifersIn100(TileCoord tile)
        {
            if (Settings.forests <= 0) return -1;
            int line = Settings.mountainRanges > 0 ? TreeLine : Math.Max(4, Settings.hillHeight);
            return Math.Min(95, 15 + 110 * Map.TileHeight(tile) / line);
        }

        public Zone ZoneAt(TileCoord tile)
        {
            if (Settings.climate == "arctic") return Map.TileHeight(tile) >= SnowLine ? Zone.Snow : Zone.Normal;
            if (Settings.climate != "tropic" || DesertNoise(tile) < 0.55) return Zone.Normal;
            for (int dy = -DesertFromWater; dy <= DesertFromWater; dy++)
            {
                for (int dx = -DesertFromWater; dx <= DesertFromWater; dx++)
                {
                    var near = tile.Offset(dx, dy);
                    if (Map.Contains(near) && Map[near] == TileType.Water) return Zone.Normal;
                }
            }
            return Zone.Desert;
        }

        /// <summary>Smooth noise from 0 to 1: a number at each point of a coarse grid, blended between.</summary>
        private double DesertNoise(TileCoord tile)
        {
            double Point(int x, int y)
            {
                unchecked
                {
                    uint mix = (uint)(x * 374761393 + y * 668265263 + Settings.seed * 1442695041);
                    mix = (mix ^ (mix >> 13)) * 1274126177;
                    return (mix ^ (mix >> 16)) / (double)uint.MaxValue;
                }
            }
            int gx = tile.X / DesertSpacing, gy = tile.Y / DesertSpacing;
            double fx = tile.X % DesertSpacing / (double)DesertSpacing, fy = tile.Y % DesertSpacing / (double)DesertSpacing;
            double south = Point(gx, gy) * (1 - fx) + Point(gx + 1, gy) * fx;
            double north = Point(gx, gy + 1) * (1 - fx) + Point(gx + 1, gy + 1) * fx;
            return south * (1 - fy) + north * fy;
        }

        private bool SuitsZone(IndustryType type, TileCoord tile)
        {
            var zone = ZoneAt(tile);
            switch (type.zone)
            {
                case "snow": return zone == Zone.Snow;
                case "belowSnow": return zone != Zone.Snow;
                case "desert": return zone == Zone.Desert;
                case "notDesert": return zone != Zone.Desert;
                default: return true;
            }
        }

        private void ListenForSupplies()
        {
            Cargo.TownSupplied = (tile, cargo) => NearestTown(tile).Supplied[cargo] = MonthNumber;
            Cargo.MayReceive = station => NearestTown(station.Tile).MaySendTo(OwnerOf(station));
            Cargo.MovedIn = Map.IsFinishedHouse;
            Cargo.HouseAccepts = HouseAccepts;
            Cargo.HouseSends = tile => HouseOn(tile).Mail;
            Cargo.HousesSent = CountMailMade;
            Cargo.HouseCarried = CountMailCarried;
        }

        private int OwnerOf(CargoStation station) =>
            truckStops.Find(s => s.Cargo == station)?.Owner ?? railStations.Find(s => s.Cargo == station)?.Owner
            ?? docks.Find(s => s.Cargo == station)?.Owner ?? airports.Find(s => s.Cargo == station)?.Owner ?? Nobody;
    }
}
