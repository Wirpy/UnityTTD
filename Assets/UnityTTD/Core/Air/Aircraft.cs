namespace UnityTTD.Core
{
    /// <summary>What a moving aircraft is doing.</summary>
    public enum FlightPhase
    {
        Hangar,
        ToGate,
        AtGate,
        ToRunway,
        TakingOff,
        Flying,
        /// <summary>Circling until there is room to land.</summary>
        Holding,
        Landing,
        Rolling,
        ToHangar,
        /// <summary>Wrecked on the runway, which it blocks until it has been cleared away.</summary>
        Crashed,
    }

    public class Aircraft : Craft
    {
        public override VehicleKind Kind => VehicleKind.Aircraft;
        public bool Crashed => Phase == FlightPhase.Crashed;
        /// <summary>How much longer a wreck stays.</summary>
        internal float Wreck;

        public FlightPhase Phase { get; internal set; } = FlightPhase.Hangar;
        /// <summary>Where it is over the ground plan, and how high in levels above sea level.</summary>
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float Altitude { get; internal set; }
        /// <summary>Which way it points.</summary>
        public float HeadingX { get; internal set; } = 1f;
        public float HeadingY { get; internal set; }

        /// <summary>The airport it is at, or flying to.</summary>
        internal TileCoord At;
        /// <summary>The gate it has taken there, or -1.</summary>
        internal int Gate = -1;
        /// <summary>Whether it has the runway there to itself.</summary>
        internal bool OnRunway;
        /// <summary>The row of the runway it has, or had last.</summary>
        internal int Runway;
        /// <summary>Where it is round its holding circle, in radians.</summary>
        internal float Circle;

        internal Aircraft(CraftType type, string cargoId, TileCoord hangar, int price) : base(type, cargoId, hangar, price)
        {
            At = hangar;
        }

        public bool InAir => Phase == FlightPhase.TakingOff || Phase == FlightPhase.Flying ||
                             Phase == FlightPhase.Holding || Phase == FlightPhase.Landing;
    }
}
