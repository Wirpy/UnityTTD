namespace UnityTTD.Core
{
    public enum BridgeKind
    {
        Wooden,
        Concrete,
        Girder,
        ConcreteSuspension,
        SteelSuspension,
        FastSuspension,
        Cantilever,
        StrongCantilever,
        FastCantilever,
        HeavyGirder,
        Tubular,
        FastTubular,
        Silicon,
    }

    /// <summary>
    /// What one kind of bridge offers. Years, lengths, price factors and speeds follow OpenTTD.
    /// </summary>
    public sealed class BridgeType
    {
        public readonly BridgeKind Kind;
        public readonly string Name;
        public readonly int Year;
        /// <summary>The fewest and most tiles it can cross, not counting its two ends.</summary>
        public readonly int Shortest;
        public readonly int Longest;
        /// <summary>The price of a stretch, in 256ths of the basic bridge price.</summary>
        public readonly int PriceFactor;
        /// <summary>OpenTTD's speed number: 56 is one tile a second.</summary>
        public readonly int Speed;

        private BridgeType(BridgeKind kind, string name, int year, int shortest, int longest, int priceFactor, int speed)
        {
            Kind = kind;
            Name = name;
            Year = year;
            Shortest = shortest;
            Longest = longest;
            PriceFactor = priceFactor;
            Speed = speed;
        }

        public float TilesPerSecond => Speed / 56f;

        private const int Any = int.MaxValue;

        /// <summary>In the order of <see cref="BridgeKind"/>.</summary>
        public static readonly BridgeType[] All =
        {
            new BridgeType(BridgeKind.Wooden, "Wooden", 0, 0, Any, 80, 32),
            new BridgeType(BridgeKind.Concrete, "Concrete", 0, 0, 2, 112, 48),
            new BridgeType(BridgeKind.Girder, "Steel girder", 1930, 0, 5, 144, 64),
            new BridgeType(BridgeKind.ConcreteSuspension, "Concrete suspension", 0, 2, 10, 168, 80),
            new BridgeType(BridgeKind.SteelSuspension, "Steel suspension", 1930, 3, Any, 185, 96),
            new BridgeType(BridgeKind.FastSuspension, "Fast suspension", 1930, 3, Any, 192, 112),
            new BridgeType(BridgeKind.Cantilever, "Cantilever", 1930, 3, 7, 224, 160),
            new BridgeType(BridgeKind.StrongCantilever, "Strong cantilever", 1930, 3, 8, 232, 208),
            new BridgeType(BridgeKind.FastCantilever, "Fast cantilever", 1930, 3, 9, 248, 240),
            new BridgeType(BridgeKind.HeavyGirder, "Heavy girder", 1930, 0, 2, 240, 256),
            new BridgeType(BridgeKind.Tubular, "Tubular steel", 1995, 2, Any, 255, 320),
            new BridgeType(BridgeKind.FastTubular, "Fast tubular", 2005, 2, Any, 380, 512),
            new BridgeType(BridgeKind.Silicon, "Silicon tubular", 2010, 2, Any, 510, 608),
        };

        public static BridgeType Of(BridgeKind kind) => All[(int)kind];
    }
}
