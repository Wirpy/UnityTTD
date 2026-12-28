using System;
using System.Collections.Generic;
using System.IO;

namespace UnityTTD.Core
{
    /// <summary>
    /// Makes a scenario from an OpenTTD savegame or scenario: the land, water, trees, towns with
    /// their houses and streets, industries and the year. Companies, vehicles, track, stations,
    /// bridges and tunnels are not brought over, as ours are kept in quite another way.
    /// </summary>
    public partial class Simulation
    {
        public const int LargestImport = 256;

        /// <summary>OpenTTD's numbers for the temperate industries we have.</summary>
        private static readonly Dictionary<long, string> OpenTtdIndustries = new Dictionary<long, string>
        {
            { 0, "coal_mine" }, { 1, "power_station" }, { 2, "sawmill" }, { 3, "forest" }, { 4, "oil_refinery" }, { 5, "oil_rig" },
            { 6, "factory" }, { 8, "steel_mill" }, { 9, "farm" }, { 11, "oil_wells" }, { 12, "bank" }, { 18, "iron_mine" },
        };

        private static readonly string[] ImportedTownNames =
        {
            "Westby", "Eastholm", "Northwick", "Southam", "Millbrook", "Ashford", "Kingsley", "Lakeside", "Oakham", "Ravenfield",
            "Stonebridge", "Elmstead", "Fernleigh", "Highcliff", "Brackwater", "Coldharbour", "Dunmore", "Farrow", "Greywell", "Hollowtree",
        };

        /// <summary>A scenario made from an OpenTTD file, ready to edit or to start playing.</summary>
        /// <exception cref="SaveException">It cannot be done; the message says why.</exception>
        public static Simulation FromOpenTtd(byte[] data, GameSettings settings, Content content)
        {
            try
            {
                return new Simulation(OpenTtdFile.Read(data), settings, content ?? new Content());
            }
            catch (InvalidDataException error)
            {
                throw new SaveException(error.Message, error);
            }
            catch (Exception error) when (error is KeyNotFoundException || error is InvalidCastException || error is IndexOutOfRangeException
                || error is ArgumentException)
            {
                throw new SaveException("That file lacks something needed to read it.", error);
            }
        }

        private Simulation(OpenTtdFile file, GameSettings settings, Content content)
        {
            var size = First(file, "MAPS");
            long wide = (long)size["dim_x"], deep = (long)size["dim_y"];
            if (wide < 32 || deep < 32 || wide > LargestImport || deep > LargestImport)
            {
                throw new InvalidDataException($"The map is {wide} by {deep}. Maps up to {LargestImport} by {LargestImport} can be brought over.");
            }
            int dimX = (int)wide, dimY = (int)deep;
            var types = file.Raw["MAPT"];
            var heights = file.Raw["MAPH"];
            if (types.Length != dimX * dimY || heights.Length != dimX * dimY) throw new InvalidDataException("The map in that file is damaged.");

            Settings = settings;
            settings.editing = true;
            settings.climate = "temperate";
            settings.mapSize = Math.Max(dimX, dimY);
            settings.mapHeight = settings.mapSize;
            if (file.Tables.ContainsKey("DATE"))
            {
                // Days since the year 0, at 365.2425 to the year.
                long year = (long)First(file, "DATE")["date"] * 400 / 146097;
                settings.startYear = (int)Math.Max(FirstStartYear, Math.Min(LastStartYear, year));
            }
            Map = new GameMap(settings.mapSize);
            Map.BuildYear = settings.startYear;
            Calendar = new Calendar(settings.startYear, settings.daySeconds);
            breakdownRandom = new GameRandom(unchecked(settings.seed * 101 + 11));
            management = ManagementRandom(settings.seed);
            acting = AddCompany("Company 1");

            // OpenTTD's x runs towards the south west of its screen and y towards the south east.
            // Turned so that our x is its y, and our y is its x backwards, nothing is mirrored.
            int Index(int x, int y) => y * dimX + x;
            TileCoord Ours(int x, int y) => new TileCoord(y, dimX - 1 - x);
            ShapeImportedLand(heights, dimX, dimY);

            var houses = new List<TileCoord>();
            var roads = new List<TileCoord>();
            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    int theirX = dimX - 1 - y, theirY = x;
                    var tile = new TileCoord(x, y);
                    // Their edge of nothing, and what is outside a map wider than it is deep, is sea.
                    bool outside = theirX < 0 || theirY >= dimY;
                    int type = outside ? 6 : types[Index(theirX, theirY)] >> 4;
                    if ((type == 6 || type == 7) && Map.IsFlat(tile)) Map[tile] = TileType.Water;
                    else if (type == 4) Map[tile] = TileType.Trees;
                    else if (type == 2) roads.Add(tile);
                    else if (type == 3) houses.Add(tile);
                }
            }
            foreach (var tile in roads) Map[tile] = TileType.Road;
            foreach (var tile in houses) Map[tile] = TileType.House;

            var towns = ImportTowns(file, dimX, Ours);
            Towns = towns;
            Town Nearest(TileCoord tile)
            {
                var best = towns[0];
                foreach (var town in towns)
                {
                    if (town.Centre.ManhattanDistance(tile) < best.Centre.ManhattanDistance(tile)) best = town;
                }
                return best;
            }
            foreach (var tile in houses) Nearest(tile).Houses++;

            Cargo = new CargoNetwork(content, HousesNear, Settings) { RatingBonus = TruckStopBonus };
            ListenForSupplies();
            builder = new GameRandom(unchecked(Settings.seed * 17 + 3));
            ImportIndustries(file, Ours);
            wantedIndustries = Cargo.Industries.Count;

            StartTowns();
            StartLandscape();
            // Only streets near a town belong to it; the roads between towns are nobody's.
            foreach (var tile in roads)
            {
                if (Map[tile] != TileType.Road) continue;
                var town = Nearest(tile);
                if (town.Centre.ManhattanDistance(tile) <= 10) townRoads[tile] = town;
            }
            StartEconomy();
            StartDisasters();
            StartGoals();
            StartRivals();
            routingRandom = new GameRandom(unchecked(settings.seed * 149 + 31));
            StartScripts();
            UpdateHousesInReach();
        }

        private static Dictionary<string, object> First(OpenTtdFile file, string table)
        {
            foreach (var record in file.Tables[table].Values) return record;
            throw new InvalidDataException("That file lacks something needed to read it.");
        }

        /// <summary>Their heights are of each tile's north corner; ours go to the same places once turned.</summary>
        private void ShapeImportedLand(byte[] heights, int dimX, int dimY)
        {
            int corners = Map.Width + 1;
            int highest = 0;
            foreach (var h in heights) highest = Math.Max(highest, h);
            var height = new int[corners, corners];
            for (int y = 0; y < corners; y++)
            {
                for (int x = 0; x < corners; x++)
                {
                    int theirX = dimX - y, theirY = x;
                    if (theirX < 0 || theirX >= dimX || theirY >= dimY) continue;
                    int h = heights[theirY * dimX + theirX];
                    // Ours go less high.
                    height[x, y] = highest > GameMap.MaxHeight ? (h * GameMap.MaxHeight + highest - 1) / highest : h;
                }
            }
            MapGenerator.LowerSteepCorners(height);
            for (int y = 0; y < corners; y++)
            {
                for (int x = 0; x < corners; x++) Map.SetCornerHeight(x, y, height[x, y]);
            }
        }

        private List<Town> ImportTowns(OpenTtdFile file, int dimX, Func<int, int, TileCoord> ours)
        {
            var towns = new List<Town>();
            var names = new HashSet<string>();
            int made = 0;
            foreach (var record in file.Tables["CITY"].Values)
            {
                long xy = (long)record["xy"];
                var centre = ours((int)(xy % dimX), (int)(xy / dimX));
                if (!Map.Contains(centre)) continue;
                // OpenTTD makes most names up from parts, which we do not copy, so those get ours.
                var name = record.TryGetValue("name", out var given) ? (string)given : "";
                while (name.Length == 0 || !names.Add(name))
                {
                    name = ImportedTownNames[made % ImportedTownNames.Length] + (made >= ImportedTownNames.Length ? $" {made / ImportedTownNames.Length + 1}" : "");
                    made++;
                }
                towns.Add(new Town(name.Length > 30 ? name.Substring(0, 30) : name, centre));
            }
            if (towns.Count < 2) throw new InvalidDataException("A map needs at least two towns.");
            return towns;
        }

        private void ImportIndustries(OpenTtdFile file, Func<int, int, TileCoord> ours)
        {
            if (!file.Tables.TryGetValue("INDY", out var records)) return;
            var size = First(file, "MAPS");
            long dimX = (long)size["dim_x"];
            foreach (var record in records.Values)
            {
                if (!OpenTtdIndustries.TryGetValue((long)record["type"], out var id)) continue;
                var type = Array.Find(Cargo.Content.industries, t => t.id == id);
                var shape = type == null ? null : IndustryShape.Parse(type.shapes[0]);
                if (shape == null) continue;

                long at = (long)record["location.tile"];
                int w = (int)(long)record["location.w"], h = (int)(long)record["location.h"];
                // Their ground's corner of lowest x and y is, turned, the corner of highest y.
                var corner = ours((int)(at % dimX) + w - 1, (int)(at / dimX));
                PlaceImported(type, shape, corner, Math.Max(w, h));
            }
        }

        /// <summary>Builds our ground plan on, or as near as can be to, where theirs stood.</summary>
        private void PlaceImported(IndustryType type, List<TileCoord> shape, TileCoord corner, int reach)
        {
            var ground = type.place == "sea" ? TileType.Water : TileType.Grass;
            for (int far = 0; far <= reach + 2; far++)
            {
                for (int y = -far; y <= far; y++)
                {
                    for (int x = -far; x <= far; x++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) != far) continue;
                        var start = corner.Offset(x, y);
                        bool open = shape.TrueForAll(cell =>
                        {
                            var tile = start.Offset(cell.X, cell.Y);
                            return Map.Contains(tile) && Map.IsFlat(tile) && (Map[tile] == ground || ground == TileType.Grass && Map[tile] == TileType.Trees);
                        });
                        if (!open) continue;
                        foreach (var cell in shape) Map[start.Offset(cell.X, cell.Y)] = TileType.Industry;
                        Cargo.Add(type, start, shape);
                        return;
                    }
                }
            }
        }
    }
}
