using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// One record in a saved game: named values, like a JSON object. Everything is looked up by
    /// name, so a save made before something existed simply lacks its name and the reader gets
    /// the fallback instead. Names that nothing asks for are ignored.
    /// </summary>
    internal sealed class SaveNode
    {
        internal readonly Dictionary<string, object> Values;

        public SaveNode() : this(new Dictionary<string, object>())
        {
        }

        internal SaveNode(Dictionary<string, object> values) => Values = values;

        public bool Has(string name) => Values.TryGetValue(name, out var value) && value != null;

        public void Set(string name, long value) => Values[name] = value;
        public void Set(string name, double value) => Values[name] = value;
        public void Set(string name, bool value) => Values[name] = value;
        public void Set(string name, string value) => Values[name] = value;
        public void Set(string name, byte[] value) => Values[name] = Convert.ToBase64String(value);
        public void Set(string name, SaveNode value) => Values[name] = value?.Values;
        public void Set(string name, TileCoord tile) => Values[name] = new List<object> { (long)tile.X, (long)tile.Y };

        public long GetLong(string name, long fallback = 0) => Has(name) ? Convert.ToInt64(Values[name]) : fallback;
        public int GetInt(string name, int fallback = 0) => (int)GetLong(name, fallback);
        public double GetDouble(string name, double fallback = 0) => Has(name) ? Convert.ToDouble(Values[name]) : fallback;
        public float GetFloat(string name, float fallback = 0f) => (float)GetDouble(name, fallback);
        public bool GetBool(string name, bool fallback = false) => Has(name) ? (bool)Values[name] : fallback;
        public string GetString(string name, string fallback = null) => Has(name) ? (string)Values[name] : fallback;
        public byte[] GetBytes(string name) => Has(name) ? Convert.FromBase64String((string)Values[name]) : null;

        public TileCoord GetTile(string name, TileCoord fallback = default) => Has(name) ? Tile(Values[name]) : fallback;

        public SaveNode GetNode(string name) => Has(name) ? new SaveNode((Dictionary<string, object>)Values[name]) : null;

        /// <summary>An enum by name, so that adding to it in the middle does not change old saves.</summary>
        public T GetEnum<T>(string name, T fallback = default) where T : struct =>
            Has(name) && Enum.TryParse((string)Values[name], out T value) ? value : fallback;

        public void SetList<T>(string name, IEnumerable<T> items, Func<T, object> write)
        {
            var list = new List<object>();
            foreach (var item in items)
            {
                var written = write(item);
                list.Add(written is SaveNode node ? node.Values : written);
            }
            Values[name] = list;
        }

        public void SetNodes<T>(string name, IEnumerable<T> items, Func<T, SaveNode> write) => SetList(name, items, write);

        public void SetTiles(string name, IEnumerable<TileCoord> tiles) =>
            SetList(name, tiles, t => new List<object> { (long)t.X, (long)t.Y });

        /// <summary>The raw items of a list; empty if there is none.</summary>
        public IList<object> GetList(string name) => Has(name) ? (List<object>)Values[name] : (IList<object>)new List<object>();

        public IEnumerable<SaveNode> GetNodes(string name)
        {
            foreach (var item in GetList(name)) yield return new SaveNode((Dictionary<string, object>)item);
        }

        public List<TileCoord> GetTiles(string name)
        {
            var tiles = new List<TileCoord>();
            foreach (var item in GetList(name)) tiles.Add(Tile(item));
            return tiles;
        }

        private static TileCoord Tile(object value)
        {
            var pair = (IList)value;
            return new TileCoord(Convert.ToInt32(pair[0]), Convert.ToInt32(pair[1]));
        }
    }
}
