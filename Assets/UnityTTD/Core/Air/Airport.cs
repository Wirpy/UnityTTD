using System;

namespace UnityTTD.Core
{
    /// <summary>A kind of airport: its size, its years and its parking.</summary>
    public class AirportType
    {
        public readonly string Id;
        public readonly string Name;
        public readonly int Width;
        public readonly int Depth;
        public readonly int FromYear;
        public readonly int ToYear;
        public readonly int Catchment;
        /// <summary>How many aircraft can be at it at once.</summary>
        public readonly int Gates;
        /// <summary>Too short a runway for jets, which are likely to crash landing on it.</summary>
        public bool ShortRunway => Id == "small" || Id == "commuter";
        /// <summary>How loud it is at a town's centre, on OpenTTD's scale.</summary>
        public int Noise => Id == "city" ? 5 : Id == "metropolitan" ? 8 : Id == "commuter" ? 4 : Id == "international" ? 17 : Id == "heliport" ? 1 : 3;
        /// <summary>Only helicopters can use it.</summary>
        public bool HelicoptersOnly => Width == 1;

        private AirportType(string id, string name, int width, int depth, int fromYear, int toYear, int catchment, int gates)
        {
            Id = id;
            Name = name;
            Width = width;
            Depth = depth;
            FromYear = fromYear;
            ToYear = toYear;
            Catchment = catchment;
            Gates = gates;
        }

        /// <summary>Sizes, years and catchments as in OpenTTD.</summary>
        public static readonly AirportType[] All =
        {
            new AirportType("small", "Small airfield", 4, 3, 0, 1959, 4, 2),
            new AirportType("city", "City airport", 6, 6, 1955, int.MaxValue, 5, 3),
            new AirportType("heliport", "Heliport", 1, 1, 1963, int.MaxValue, 4, 1),
            new AirportType("metropolitan", "Metropolitan airport", 6, 6, 1980, int.MaxValue, 6, 4),
            new AirportType("commuter", "Commuter airport", 5, 4, 1983, int.MaxValue, 4, 3),
            new AirportType("international", "International airport", 7, 7, 1990, int.MaxValue, 8, 5),
        };

        public static AirportType Get(string id) => Array.Find(All, t => t.Id == id);
    }

    /// <summary>
    /// An airport on level ground. The runway lies along the side with the lowest y, the gates
    /// beside it, and the hangar in the far corner.
    /// </summary>
    public class Airport : HubStation
    {
        public AirportType Type { get; }

        /// <summary>Days a wreck still blocks the runway. No aeroplane lands or takes off meanwhile.</summary>
        public int ClosedDays { get; internal set; }

        internal Airport(Town town, CargoStation cargo, AirportType type, TileCoord corner)
            : base(town, cargo, corner, type.Width, type.Depth, type.Catchment)
        {
            Type = type;
        }

        /// <summary>Points in the world's ground plan, where tile (x, y) has its middle at (x + 0.5, y + 0.5).</summary>
        public void RunwayStart(out float x, out float y)
        {
            x = Corner.X + 0.5f;
            y = Corner.Y + 0.5f;
        }

        public void RunwayEnd(out float x, out float y)
        {
            x = Corner.X + Width - 0.5f;
            y = Corner.Y + 0.5f;
        }

        public void Gate(int gate, out float x, out float y)
        {
            if (Type.HelicoptersOnly)
            {
                x = Corner.X + 0.5f;
                y = Corner.Y + 0.5f;
                return;
            }
            x = Corner.X + 0.5f + (gate + 0.5f) * (Width - 1f) / Type.Gates;
            y = Corner.Y + 1.5f;
        }

        public void Hangar(out float x, out float y)
        {
            x = Corner.X + 0.5f;
            y = Corner.Y + Depth - 0.5f;
        }
    }
}
