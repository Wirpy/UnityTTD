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
        private static readonly int[] TreeKinds = { 1579, 1586, 1593, 1600, 1607, 1614, 1621, 1628, 1635, 1642, 1649, 1656, 1663, 1670, 1677, 1684, 1691, 1698, 1705 };
        /// <summary>Those of them that are not conifers.</summary>
        private static readonly int[] LeafTrees = { 1579, 1586, 1593, 1607, 1614, 1621, 1635, 1649, 1656, 1677, 1684, 1691, 1705 };

        private const int BusModel = 3284;
        // The road truck and rail wagon drawn for each cargo. Other cargo travels as goods.
        private static readonly Dictionary<string, int> Trucks = new Dictionary<string, int>
        {
            { "coal", 3292 }, { "wood", 3348 }, { "mail", 3300 }, { "oil", 3308 }, { "livestock", 3316 },
            { "goods", 3324 }, { "grain", 3340 }, { "iron_ore", 3364 }, { "steel", 3356 }, { "valuables", 3372 },
            { "wheat", 3340 }, { "maize", 3340 }, { "copper", 3364 },
        };
        private static readonly Dictionary<string, int> Wagons = new Dictionary<string, int>
        {
            { "coal", 2737 }, { "wood", 2765 }, { "mail", 2741 }, { "oil", 2745 }, { "livestock", 2749 },
            { "goods", 2753 }, { "grain", 2761 }, { "iron_ore", 2773 }, { "steel", 2769 }, { "valuables", 2777 },
            { "wheat", 2761 }, { "maize", 2761 }, { "copper", 2773 },
        };

        /// <summary>Added to a truck's or wagon's number for the model of what it carries.</summary>
        private const int Load = 200000;
        private const int Carriage = 2733;

        /// <summary>The looks of a building site: footings, then an empty shell.</summary>
        private static readonly int[] Sites = { 1421, 1422 };
        private Models models;

        /// <summary>A number that looks random but is always the same for a tile.</summary>
        private static int Mix(int x, int y, int salt) => Simulation.TileMix(x, y, salt);

        private bool DrawHouseModel(TileCoord tile, Vector3 at)
        {
            if (models == null) return false;
            var building = simulation.Map.BuildingAt(tile);
            if (building != null && !building.IsFinished && DrawSite(tile, at, building, simulation.HouseOn(tile).Model)) return true;
            int number = simulation.HouseOn(tile).Model;
            if (!models.Has(number)) return false;
            // A large building is one model on all of its tiles, and is placed from the first.
            if (building == null || building.Kind == BuildingKind.House || tile.Equals(building.Tile))
            {
                var house = models.Add(number, parent, at);
                if (number == LiftHouse) AddLift(house);
            }
            return true;
        }

        // The pieces each industry is made of, handed out to its tiles in turn.
        private static readonly Dictionary<string, int[]> IndustryPieces = new Dictionary<string, int[]>
        {
            { "coal_mine", new[] { 2013, 2018, 2023, 2021, 2023, 2022 } },
            { "power_station", new[] { 2047, 2050, 2047, 2053 } },
            { "forest", new[] { 2077, 2077, 2077, ForestLogs, 2077 } },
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

        /// <summary>2071 without a floor, as tools/models/industries.py makes it.</summary>
        private const int ForestLogs = 302071;

        /// <summary>
        /// The trees of one tile of a forest: three to five, each a little off its place, of its
        /// own size and turned its own way, so that no rows show.
        /// </summary>
        private void DrawForestTrees(TileCoord cell, Vector3 at)
        {
            int count = 3 + Mix(cell.X, cell.Y, 29) % 3;
            int first = Mix(cell.X, cell.Y, 28) % 4;
            for (int i = 0; i < count; i++)
            {
                int quarter = (first + i) % 4;
                float Nudge(int salt) => Mix(cell.X, cell.Y, salt + i) % 100 / 300f - 0.165f;
                // A fifth tree stands in the middle of the other four.
                var spot = i == 4 ? Vector3.zero : new Vector3(quarter % 2 == 0 ? -0.24f : 0.24f, 0f, quarter < 2 ? -0.24f : 0.24f);
                spot += new Vector3(Nudge(40), 0f, Nudge(50));
                int number = Conifers[Mix(cell.X, cell.Y, 30 + i) % Conifers.Length];
                if (!models.Has(number)) continue;
                var tree = models.Add(number, parent, at + spot);
                tree.gameObject.AddComponent<Standing>();
                tree.localRotation = Quaternion.Euler(0f, Mix(cell.X, cell.Y, 60 + i) % 360, 0f);
                float size = 0.65f + Mix(cell.X, cell.Y, 70 + i) % 100 / 220f;
                tree.localScale = new Vector3(size, size * (0.9f + Mix(cell.X, cell.Y, 80 + i) % 100 / 450f), size);
            }
        }

        /// <summary>Added to a piece's number for the open ironwork on top of it.</summary>
        internal const int Ironwork = 100000;

        private bool DrawIndustryModels(Industry industry)
        {
            if (models == null || !IndustryPieces.TryGetValue(industry.Type.id, out var pieces)) return false;
            foreach (int number in pieces)
            {
                if (!models.Has(number)) return false;
            }

            int next = 0, stage = SiteStage(industry);
            foreach (var cell in industry.Cells)
            {
                var at = OnGround(Centre(cell));
                if (stage < 2 && models.Has(Sites[0]))
                {
                    models.Add(Sites[0], parent, at);
                    if (stage == 1) models.Add(pieces[next % pieces.Length], parent, at).localScale = new Vector3(1f, 0.5f, 1f);
                    next++;
                    continue;
                }
                int number = pieces[next++ % pieces.Length];
                var shape = models.Add(number, parent, at);
                if (models.Has(Ironwork + number)) models.Add(Ironwork + number, parent, at);
                AddIndustryMotion(number, at, shape, industry);
                // The bank's two halves join along the north axis; turn them when it lies east to west.
                if (industry.Type.id == "bank" && industry.Width > industry.Depth) shape.RotateAround(shape.position, Vector3.up, 90f);
                if (number == 2077) DrawForestTrees(cell, at);
            }
            return true;
        }

        /// <summary>
        /// Where the i-th of a tile's trees stands: each in a quarter of its own, a little off its
        /// middle, so that none grows inside another.
        /// </summary>
        private static Vector3 TreeSpot(TileCoord tile, int i)
        {
            int quarter = (Mix(tile.X, tile.Y, 9) + i) % 4;
            float Nudge(int salt) => Mix(tile.X, tile.Y, salt + i) % 100 / 700f - 0.07f;
            return new Vector3((quarter % 2 == 0 ? -0.23f : 0.23f) + Nudge(10), 0f, (quarter < 2 ? -0.23f : 0.23f) + Nudge(20));
        }

        /// <summary>Three to a tile; in a natural landscape from one to four, so that woods look uneven.</summary>
        private int TreesOn(TileCoord tile) => simulation.Settings.NaturalLand ? 1 + Mix(tile.X, tile.Y, 80) % 4 : 3;

        /// <summary>How large the i-th tree is beside the others. Natural woods mix young and tall ones.</summary>
        private float TreeStature(TileCoord tile, int i) => simulation.Settings.NaturalLand ? 0.65f + Mix(tile.X, tile.Y, 90 + i) % 100 / 160f : 1f;

        /// <summary>Which model the i-th of a tile's trees is.</summary>
        private int TreeModelAt(TileCoord tile, int i)
        {
            int chosen = simulation.Map.SpeciesAt(tile);
            int mix = Mix(tile.X, tile.Y, 3 + i), conifers = simulation.ConifersIn100(tile);
            var kinds = conifers < 0 || chosen >= 0 ? TreeKinds : Mix(tile.X, tile.Y, 70 + i) % 100 < conifers ? Conifers : LeafTrees;
            return kinds[(chosen >= 0 ? chosen : mix) % kinds.Length];
        }

        private bool DrawTreeModels(TileCoord tile, Vector3 at)
        {
            if (models == null) return false;
            if (CanPlant(tile) && Plant(tile)) return true;
            for (int i = 0; i < TreesOn(tile); i++)
            {
                int number = TreeModelAt(tile, i);
                if (!models.Has(number)) return false;
                var tree = models.Add(number, parent, at + TreeSpot(tile, i));
                tree.gameObject.AddComponent<Standing>();
                tree.localScale *= 0.85f * TreeStature(tile, i);
                // Young trees are small.
                int young = simulation.Map.TreeMonthsToGrow(tile);
                if (young > 0) tree.localScale *= 1f - 0.2f * Mathf.Min(young, 3);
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
            var body = models.Add(number, holder, Vector3.down * lift);
            AddWheels(number, body);
            return holder;
        }

        /// <summary>Added to a vehicle's number for the spokes of each axle, as tools/models/build.py makes them.</summary>
        private const int Spokes = 1000000;

        /// <summary>
        /// Puts the spokes on a vehicle's wheels, to turn as it goes. They hang from its body, so
        /// that the vehicle still has as many parts of its own as before.
        /// </summary>
        private void AddWheels(int number, Transform body)
        {
            TurningWheels turning = null;
            for (int axle = 1; models.Has(axle * Spokes + number); axle++)
            {
                var hub = new GameObject("Axle").transform;
                hub.SetParent(body, false);
                var spokes = models.Add(axle * Spokes + number, hub, Vector3.zero);
                // The axle goes through the middle of its two wheels' spokes.
                var bounds = spokes.GetComponent<MeshFilter>().sharedMesh.bounds;
                hub.localPosition = bounds.center;
                spokes.localPosition = -bounds.center;
                spokes.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (turning == null) turning = body.gameObject.AddComponent<TurningWheels>();
                turning.Add(hub, bounds.extents.y);
            }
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

        // The numbers the models and the pictures in the windows go by.
        internal static int TruckNumber(string cargo, int shape) =>
            (Trucks.TryGetValue(cargo ?? "", out var found) ? found : Trucks["goods"]) + ShapeStep(shape);

        internal static int BusNumber(int shape) => BusModel + ShapeStep(shape);

        /// <summary>Added to a wagon's or depot's number for monorail and maglev.</summary>
        internal static int RailKind(RailType kind) => kind == RailType.Monorail ? 400000 : kind == RailType.Maglev ? 500000 : 0;

        internal static int WagonNumber(string cargo) => string.IsNullOrEmpty(cargo) ? Carriage
            : Wagons.TryGetValue(cargo, out var found) ? found : Wagons["goods"];

        /// <summary>The model for a truck, named so that a change of cargo or truck can be seen.</summary>
        private Transform TruckModel(Truck truck, float lift)
        {
            return LoadedModel(TruckNumber(truck.CargoId, truck.Type.shape), truck.CargoId + truck.Type.shape, lift);
        }

        private Transform BusModelFor(Bus bus, float lift)
        {
            var holder = VehicleModel(BusNumber(bus.Type.shape), lift);
            if (holder != null) holder.name = "Bus" + bus.Type.shape;
            return holder;
        }

        private Transform WagonModel(string cargo, float lift, RailType rail = RailType.Rail)
        {
            int number = cargo.Length == 0 ? Carriage : WagonNumber(cargo), own = RailKind(rail) + number;
            var holder = VehicleModel(HasModel(own) ? own : number, lift);
            if (holder == null || cargo.Length == 0) return holder;
            holder.name = cargo;
            // Its load, hidden until there is something aboard.
            if (models.Has(Load + number)) models.Add(Load + number, holder, Vector3.down * lift).gameObject.SetActive(false);
            return holder;
        }

        /// <summary>The model of the load of truck or wagon <paramref name="number"/>, so many quarters full.</summary>
        private static int LoadNumber(int number, int step) => Load + (step < CargoPiles.LoadSteps ? 10000 * step : 0) + number;

        /// <summary>Fills an open truck's or wagon's load to match what is aboard.</summary>
        private void ShowLoad(Transform truck, int number, int aboard, int capacity)
        {
            if (truck.childCount != 2) return;
            var load = truck.GetChild(1);
            int step = CargoPiles.LoadStep(aboard, capacity);
            load.gameObject.SetActive(step > 0);
            if (step > 0 && models.Has(LoadNumber(number, step))) models.Change(load, LoadNumber(number, step));
        }

        // Electric, monorail and maglev engines, made by tools/models/engines.py.
        private static readonly (string part, int number)[] NewerEngines =
        {
            ("SH '30'", 2937), ("SH '40'", 2937), ("AsiaStar", 2965), ("T.I.M.", 2973), ("X2001", 2981),
            ("Millennium", 2985), ("Pegasus", 2993), ("Leviathan", 3009), ("Cyclops", 3013),
        };

        internal static int EngineModel(string name)
        {
            foreach (var (part, number) in NewerEngines)
            {
                if (name.Contains(part)) return number;
            }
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
