namespace UnityTTD.Core
{
    /// <summary>A note the player has put up on a tile. It gets in nothing's way.</summary>
    public sealed class Sign
    {
        /// <summary>As long as a sign's text can be, as in OpenTTD.</summary>
        public const int MaxLength = 31;

        public int Id { get; }
        /// <summary>The company that put it up, and the only one that may change it.</summary>
        public int Owner { get; internal set; }
        public TileCoord Tile { get; internal set; }
        public string Text { get; internal set; }

        internal Sign(int id, TileCoord tile, string text)
        {
            Id = id;
            Tile = tile;
            Text = text;
        }
    }
}
