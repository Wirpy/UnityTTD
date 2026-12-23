using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Chooses which OpenGFX model stands for what. Numbers are OpenTTD sprite numbers.
    /// Everything here returns false or null without the graphics, and the plain shapes are used.
    /// </summary>
    public partial class WorldView
    {
        private static readonly int[] SmallHouses = { 1446, 1488, 1490, 1492, 1494, 1496, 1500, 1506, 1512, 1518, 1567, 1569, 1575 };
        private static readonly int[] MiddleHouses = { 1423, 1425, 1460, 1463, 1466, 1469, 1475, 1478, 1523, 1529, 1537, 1539 };
        private static readonly int[] TallHouses = { 1442, 1535, 1545, 1551 };
        private static readonly int[] TreeKinds = { 1579, 1586, 1593, 1600, 1607, 1614, 1621, 1628, 1635, 1642, 1649, 1656, 1663, 1670, 1677, 1684, 1691, 1698, 1705 };

        private const int BusModel = 3284;
        private const int CoalTruck = 3292, FullCoalTruck = 3380;
        private const int WoodTruck = 3348, FullWoodTruck = 3396;
        private const int GoodsTruck = 3324;
        private const int Carriage = 2733;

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
            int away = int.MaxValue;
            foreach (var town in simulation.Towns)
            {
                away = Mathf.Min(away, Mathf.Max(Mathf.Abs(town.Centre.X - tile.X), Mathf.Abs(town.Centre.Y - tile.Y)));
            }

            int pick = Mix(tile.X, tile.Y, 1);
            int[] kinds = away <= 1
                ? (pick % 4 == 0 ? TallHouses : MiddleHouses)
                : away == 2 && pick % 2 == 0 ? MiddleHouses : SmallHouses;
            int number = kinds[Mix(tile.X, tile.Y, 2) % kinds.Length];
            if (!models.Has(number)) return false;
            models.Add(number, parent, at);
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

        /// <summary>A truck with both its empty and its full model; see <see cref="ShowLoad"/>.</summary>
        private Transform TruckModel(string cargo, float lift)
        {
            int empty = cargo == "coal" ? CoalTruck : cargo == "wood" ? WoodTruck : GoodsTruck;
            int full = cargo == "coal" ? FullCoalTruck : cargo == "wood" ? FullWoodTruck : GoodsTruck;
            var holder = VehicleModel(empty, lift);
            if (holder == null) return null;
            holder.name = cargo;
            if (models.Has(full)) models.Add(full, holder, Vector3.down * lift);
            return holder;
        }

        private static void ShowLoad(Transform truck, bool loaded)
        {
            if (truck.childCount != 2) return;
            truck.GetChild(0).gameObject.SetActive(!loaded);
            truck.GetChild(1).gameObject.SetActive(loaded);
        }

        private static int EngineModel(string name)
        {
            if (name.Contains("Jubilee") || name.Contains("8P")) return 2905;
            if (name.Contains("A4")) return 2913;
            if (name.Contains("Kirby")) return 2921;
            return 2929; // the diesels
        }
    }
}
