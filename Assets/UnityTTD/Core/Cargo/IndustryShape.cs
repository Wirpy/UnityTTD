using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A ground plan written as rows separated by "/", where X is building and . is open ground,
    /// for example "XXX/XX.".
    /// </summary>
    public static class IndustryShape
    {
        public const int Largest = 6;

        /// <summary>The tiles that are built on, from the corner. Null if the text is not a valid shape.</summary>
        public static List<TileCoord> Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            var cells = new List<TileCoord>();
            var rows = text.Split('/');
            if (rows.Length > Largest) return null;
            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length > Largest) return null;
                for (int x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] == 'X') cells.Add(new TileCoord(x, y));
                    else if (rows[y][x] != '.') return null;
                }
            }
            return cells.Count > 0 ? cells : null;
        }
    }
}
