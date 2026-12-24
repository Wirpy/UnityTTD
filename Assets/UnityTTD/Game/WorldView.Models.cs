using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Chooses which model stands for what. Numbers are OpenTTD sprite numbers.
    /// Everything here returns false or null without the graphics, and the plain shapes are used.
    /// </summary>
    public partial class WorldView
    {
        private static readonly int[] SmallHouses = { 1446, 1488, 1490, 1492, 1494, 1496, 1500, 1506, 1512, 1518, 1567, 1569, 1575 };
        private static readonly int[] MiddleHouses = { 1423, 1425, 1460, 1463, 1466, 1469, 1475, 1478, 1523, 1529, 1537, 1539 };
        private static readonly int[] TallHouses = { 1442, 1535, 1545, 1551 };
        private static readonly int[] TreeKinds = { 1579, 1586, 1593, 1600, 1607, 1614, 1621, 1628, 1635, 1642, 1649, 1656, 1663, 1670, 1677, 1684, 1691, 1698, 1705 };

        private const int BusModel = 3284;
        // The road truck and rail wagon drawn for each cargo. Other cargo travels as goods.
        private static readonly Dictionary<string, int> Trucks = new Dictionary<string, int>
        {
            { "coal", 3292 }, { "wood", 3348 }, { "mail", 3300 }, { "oil", 3308 }, { "livestock", 3316 },
            { "goods", 3324 }, { "grain", 3340 }, { "iron_ore", 3364 }, { "steel", 3356 }, { "valuables", 3372 },
        };
        private static readonly Dictionary<string, int> Wagons = new Dictionary<string, int>
        {
            { "coal", 2737 }, { "wood", 2765 }, { "mail", 2741 }, { "oil", 2745 }, { "livestock", 2749 },
            { "goods", 2753 }, { "grain", 2761 }, { "iron_ore", 2773 }, { "steel", 2769 }, { "valuables", 2777 },
        };

        /// <summary>Added to a truck's or wagon's number for the model of what it carries.</summary>
        private const int Load = 200000;
        private const int Carriage = 2733;

        /// <summary>The first two looks of a building site; after them the building itself stands.</summary>
        private static readonly int[] Sites = { 1421, 1422 };
        private static readonly Dictionary<BuildingKind, int> SpecialBuildings = new Dictionary<BuildingKind, int>
        {
            { BuildingKind.Church, 1436 }, { BuildingKind.Theatre, 1553 }, { BuildingKind.Hotel, 1450 },
            { BuildingKind.Stadium, 1483 }, { BuildingKind.Mall, 4406 },
        };

        private Models models;

        /// <summary>A number that looks random but is always the same for a tile.</summary>
        private static int Mix(int x, int y, int salt)
        {
            unchecked
            {
                uint n = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
                n ^= n >> 13;
                n *= 1274126177;
                return (int)((n ^ (n >> 16)) & 0x7fffffff);
            }
        }

        /// <summary>Taller buildings stand near the middle of a town, cottages further out.</summary>
        private bool DrawHouseModel(TileCoord tile, Vector3 at)
        {
            if (models == null) return false;
            var building = simulation.Map.BuildingAt(tile);
            if (building != null && building.Stage < Sites.Length)
            {
                if (!models.Has(Sites[building.Stage])) return false;
                models.Add(Sites[building.Stage], parent, at);
                return true;
            }
            if (building != null && SpecialBuildings.TryGetValue(building.Kind, out var special))
            {
                if (!models.Has(special)) return false;
                // One model stands on all of its tiles, and is placed from the first.
                if (tile.Equals(building.Tile)) models.Add(special, parent, at);
                return true;
            }

            int rebuilt = building?.Rebuilt ?? 0;
            int away = int.MaxValue;
            foreach (var town in simulation.Towns)
            {
                away = Mathf.Min(away, Mathf.Max(Mathf.Abs(town.Centre.X - tile.X), Mathf.Abs(town.Centre.Y - tile.Y)));
            }

            // What replaces an old house is built like those nearer the middle.
            if (rebuilt > 0) away = Mathf.Max(0, away - 1);
            int pick = Mix(tile.X, tile.Y, 1 + rebuilt * 10);
            int[] kinds = away <= 1
                ? (pick % 4 == 0 ? TallHouses : MiddleHouses)
                : away == 2 && pick % 2 == 0 ? MiddleHouses : SmallHouses;
            int number = kinds[Mix(tile.X, tile.Y, 2 + rebuilt * 10) % kinds.Length];
            if (!models.Has(number)) return false;
            models.Add(number, parent, at);
            return true;
        }

        // The pieces each industry is made of, handed out to its tiles in turn.
        private static readonly Dictionary<string, int[]> IndustryPieces = new Dictionary<string, int[]>
        {
            { "coal_mine", new[] { 2013, 2018, 2023, 2021, 2023, 2022 } },
            { "power_station", new[] { 2047, 2050, 2047, 2053 } },
            { "forest", new[] { 2077, 2077, 2077, 2071, 2077 } },
            { "sawmill", new[] { 2066, 2070, 2063, 2071, 2069 } },
            { "oil_wells", new[] { 2174 } },
            { "oil_refinery", new[] { 2086, 2083, 2089, 2080, 2092, 2095, 2080, 2083 } },
            { "oil_rig", new[] { 2098 } },
            { "farm", new[] { 2108, 2113, 2115, 2109, 2117, 2111 } },
            { "factory", new[] { 2150, 2151, 2152, 2149, 2152, 2150 } },
            { "iron_mine", new[] { 2325, 2339, 2327, 2331, 2327, 2325 } },
            { "steel_mill", new[] { 2119, 2126, 2121, 2123, 2124, 2128 } },
            { "bank", new[] { 2180, 2181 } },
        };

        private static readonly int[] Conifers = { 1600, 1642, 1663, 1670 };

        /// <summary>Added to a piece's number for the open ironwork on top of it.</summary>
        internal const int Ironwork = 100000;

        private bool DrawIndustryModels(Industry industry)
        {
            if (models == null || !IndustryPieces.TryGetValue(industry.Type.id, out var pieces)) return false;
            foreach (int number in pieces)
            {
                if (!models.Has(number)) return false;
            }

            int next = 0;
            foreach (var cell in industry.Cells)
            {
                var at = OnGround(Centre(cell));
                int number = pieces[next++ % pieces.Length];
                var shape = models.Add(number, parent, at);
                if (models.Has(Ironwork + number)) models.Add(Ironwork + number, parent, at);
                // The bank's two halves join along the north axis; turn them when it lies east to west.
                if (industry.Type.id == "bank" && industry.Width > industry.Depth) shape.RotateAround(shape.position, Vector3.up, 90f);
                if (number != 2077) continue;
                for (int i = 0; i < 4; i++)
                {
                    var spot = new Vector3((i % 2) * 0.44f - 0.22f, 0f, (i / 2) * 0.44f - 0.22f);
                    int tree = Conifers[Mix(cell.X, cell.Y, 30 + i) % Conifers.Length];
                    if (models.Has(tree)) models.Add(tree, parent, at + spot);
                }
            }
            return true;
        }

        private bool DrawTreeModels(TileCoord tile, Vector3 at)
        {
            if (models == null) return false;
            for (int i = 0; i < 3; i++)
            {
                int number = TreeKinds[Mix(tile.X, tile.Y, 3 + i) % TreeKinds.Length];
                if (!models.Has(number)) return false;
                var spot = new Vector3(Mix(tile.X, tile.Y, 10 + i) % 100 / 160f - 0.31f, 0f, Mix(tile.X, tile.Y, 20 + i) % 100 / 160f - 0.31f);
                models.Add(number, parent, at + spot);
            }
            return true;
        }

        /// <summary>
        /// A vehicle to be moved about like the plain shapes: <paramref name="lift"/> is how far
        /// above the ground those are placed, which the model is lowered by.
        /// </summary>
        private Transform VehicleModel(int number, float lift)
        {
            if (models == null || !models.Has(number)) return null;
            var holder = new GameObject("Vehicle").transform;
            holder.SetParent(parent, false);
            models.Add(number, holder, Vector3.down * lift);
            return holder;
        }

        /// <summary>
        /// An empty truck or wagon. An open one has its load as a separate model on top, hidden
        /// until <see cref="ShowLoad"/> says there is something aboard.
        /// </summary>
        private Transform LoadedModel(int number, string name, float lift)
        {
            var holder = VehicleModel(number, lift);
            if (holder == null) return null;
            holder.name = name;
            if (models.Has(Load + number)) models.Add(Load + number, holder, Vector3.down * lift).gameObject.SetActive(false);
            return holder;
        }

        /// <summary>
        /// How far the sprite of a newer shape of bus or truck is from the first one's, as OpenGFX
        /// numbers them.
        /// </summary>
        private static int ShapeStep(int shape) => shape == 2 ? -192 : shape == 3 ? 192 : 0;

        /// <summary>The model for a truck, named so that a change of cargo or truck can be seen.</summary>
        private Transform TruckModel(Truck truck, float lift)
        {
            int number = Trucks.TryGetValue(truck.CargoId, out var found) ? found : Trucks["goods"];
            return LoadedModel(number + ShapeStep(truck.Type.shape), truck.CargoId + truck.Type.shape, lift);
        }

        private Transform BusModelFor(Bus bus, float lift)
        {
            var holder = VehicleModel(BusModel + ShapeStep(bus.Type.shape), lift);
            if (holder != null) holder.name = "Bus" + bus.Type.shape;
            return holder;
        }

        private Transform WagonModel(string cargo, float lift) =>
            cargo.Length == 0 ? VehicleModel(Carriage, lift)
                : LoadedModel(Wagons.TryGetValue(cargo, out var found) ? found : Wagons["goods"], cargo, lift);

        private static void ShowLoad(Transform truck, bool loaded)
        {
            if (truck.childCount == 2) truck.GetChild(1).gameObject.SetActive(loaded);
        }

        private static int EngineModel(string name)
        {
            if (name.Contains("Manley")) return 2949;
            if (name.Contains("Dash")) return 2957;
            if (name.Contains("125")) return 2941;
            if (name.Contains("Chimaera")) return 3001;
            if (name.Contains("Jubilee") || name.Contains("8P")) return 2905;
            if (name.Contains("A4")) return 2913;
            if (name.Contains("Kirby")) return 2921;
            if (name.Contains("37")) return 2933;
            return 2929; // the other diesels
        }
    }
}
