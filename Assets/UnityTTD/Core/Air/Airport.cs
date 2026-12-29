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
        public int Noise => Id == "city" ? 5 : Id == "metropolitan" ? 8 : Id == "commuter" ? 4 : Id == "international" ? 17
            : Id == "intercontinental" ? 25 : Id == "heliport" ? 1 : Id == "helidepot" ? 2 : 3;
        /// <summary>Only helicopters can use it.</summary>
        public bool HelicoptersOnly => Id == "heliport" || Id == "helidepot" || Id == "helistation";
        /// <summary>Somewhere to buy, mend and keep aircraft.</summary>
        public bool HasHangar => Id != "heliport";
        /// <summary>How many runways it has. Helicopters need none.</summary>
        public int Runways => HelicoptersOnly ? 0 : Id == "intercontinental" ? 4 : Id == "metropolitan" || Id == "international" ? 2 : 1;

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
            new AirportType("helidepot", "Helidepot", 2, 2, 1976, int.MaxValue, 4, 1),
            new AirportType("helistation", "Helistation", 4, 2, 1980, int.MaxValue, 4, 3),
            new AirportType("intercontinental", "Intercontinental airport", 9, 11, 2002, int.MaxValue, 10, 10),
        };

        public static AirportType Get(string id) => Array.Find(All, t => t.Id == id);
    }

    /// <summary>
    /// An airport on level ground. A runway lies along the side with the lowest y, the gates
    /// beside it, and the hangar in the far corner. Larger airports have more runways, some only
    /// to land on and the others to take off from.
    /// </summary>
    public class Airport : HubStation
    {
        public AirportType Type { get; }

        /// <summary>Set by its owner to stop aircraft landing. Those on the ground can still leave.</summary>
        public bool Closed { get; internal set; }

        /// <summary>Days a wreck still blocks the runways. No aeroplane lands or takes off meanwhile.</summary>
        public int ClosedDays { get; internal set; }

        internal Airport(Town town, CargoStation cargo, AirportType type, TileCoord corner)
            : base(town, cargo, corner, type.Width, type.Depth, type.Catchment)
        {
            Type = type;
        }

        /// <summary>The rows of the airport, counted from its corner, that aircraft land along.</summary>
        public int[] LandingRows => Type.Runways == 4 ? new[] { 0, Depth - 2 } : new[] { 0 };

        /// <summary>The rows they take off along.</summary>
        public int[] TakeoffRows => Type.Runways == 4 ? new[] { 1, Depth - 1 } : Type.Runways == 2 ? new[] { Depth - 1 } : new[] { 0 };

        public bool IsRunway(int row) => Type.Runways > 0 && (System.Array.IndexOf(LandingRows, row) >= 0 || System.Array.IndexOf(TakeoffRows, row) >= 0);

        /// <summary>Points in the world's ground plan, where tile (x, y) has its middle at (x + 0.5, y + 0.5).</summary>
        public void RunwayStart(out float x, out float y, int row = 0)
        {
            x = Corner.X + 0.5f;
            y = Corner.Y + row + 0.5f;
        }

        public void RunwayEnd(out float x, out float y, int row = 0)
        {
            x = Corner.X + Width - 0.5f;
            y = Corner.Y + row + 0.5f;
        }

        public void Gate(int gate, out float x, out float y)
        {
            // Helicopters stand on pads, placed as they are drawn.
            if (Type.HelicoptersOnly)
            {
                var pad = Pads[System.Math.Max(0, gate) % Pads.Length];
                x = Corner.X + pad.X + 0.5f;
                y = Corner.Y + pad.Y + 0.5f;
                return;
            }
            if (Type.Runways == 4)
            {
                int across = Type.Gates / 2;
                x = Corner.X + 0.5f + (gate % across + 0.5f) * (Width - 1f) / across;
                y = Corner.Y + (gate < across ? 3.5f : 6.5f);
                return;
            }
            x = Corner.X + 0.5f + (gate + 0.5f) * (Width - 1f) / Type.Gates;
            y = Corner.Y + 1.5f;
        }

        /// <summary>The landing pads of an airport for helicopters, counted from its corner.</summary>
        public TileCoord[] Pads => Type.Id == "helidepot" ? new[] { new TileCoord(0, 1) }
            : Type.Id == "helistation" ? new[] { new TileCoord(2, 0), new TileCoord(3, 0), new TileCoord(3, 1) }
            : new[] { new TileCoord(0, 0) };

        /// <summary>The hangar's tile, counted from the corner.</summary>
        public TileCoord HangarCell => Type.Id == "helidepot" ? new TileCoord(1, 0)
            : Type.Id == "helistation" || Type.Id == "heliport" ? new TileCoord(0, 0)
            // Clear of the runway along the far side, where there is one.
            : new TileCoord(0, Type.Runways == 4 ? Depth - 3 : Type.Runways == 2 ? Depth - 2 : Depth - 1);

        public void Hangar(out float x, out float y)
        {
            x = Corner.X + HangarCell.X + 0.5f;
            y = Corner.Y + HangarCell.Y + 0.5f;
        }
    }
}
