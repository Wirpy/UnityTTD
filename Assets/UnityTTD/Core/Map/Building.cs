namespace UnityTTD.Core
{
    public enum BuildingKind { House, Church, Theatre, Hotel, Stadium, Mall }

    /// <summary>
    /// A building there is something to say about: one still going up, one the town has rebuilt,
    /// or one of the large or special kinds. A house tile without one is an ordinary finished house.
    /// </summary>
    public sealed class Building
    {
        /// <summary>How many looks a building goes through before it is finished.</summary>
        public const int Finished = 3;

        /// <summary>The tile with the lowest x and y.</summary>
        public TileCoord Tile { get; }
        public BuildingKind Kind { get; }
        public int Width { get; }
        public int Depth { get; }

        /// <summary>From 0 to <see cref="Finished"/>.</summary>
        public int Stage => Age >= Finished ? Finished : (int)Age;
        public bool IsFinished => Stage == Finished;
        /// <summary>How many times the town has pulled down what stood here to build afresh.</summary>
        public int Rebuilt { get; internal set; }
        /// <summary>Construction stages gone by.</summary>
        internal float Age;

        internal Building(TileCoord tile, BuildingKind kind, int width, int depth, float age = 0f)
        {
            Tile = tile;
            Kind = kind;
            Width = width;
            Depth = depth;
            Age = age;
        }
    }
}
