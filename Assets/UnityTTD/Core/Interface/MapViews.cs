using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What the small map shows.</summary>
    public enum MapView { Terrain, Vehicles, Industries, Routes, Owners, Vegetation, CargoFlow }

    public readonly struct MapColour
    {
        public readonly byte R, G, B;

        public MapColour(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        /// <summary>A colour written as 0xRRGGBB.</summary>
        public static MapColour Of(int rgb) => new MapColour((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    /// <summary>Two stations that vehicles run between, and how much those vehicles can carry.</summary>
    public sealed class FlowLink
    {
        public TileCoord From;
        public TileCoord To;
        public int Capacity;
        public int Vehicles;
        /// <summary>Units carried along it of late, and the room the vehicles offered while doing so.</summary>
        public int Carried;
        public int Room;
    }

    public partial class Simulation
    {
        private static readonly MapColour SeaColour = MapColour.Of(0x3273BE), Land = MapColour.Of(0x5A7A4A),
            PaleLand = MapColour.Of(0x6B7C62);

        /// <summary>
        /// The colour of every <paramref name="step"/>th tile, row by row, for one view of the small
        /// map. Large maps need a step above 1 to fit on screen.
        /// </summary>
        public MapColour[] MapPicture(MapView view, int step = 1)
        {
            int width = (Map.Width + step - 1) / step, height = (Map.Height + step - 1) / step;
            var picture = new MapColour[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++) picture[y * width + x] = MapColourAt(view, new TileCoord(x * step, y * step));
            }

            void Dot(TileCoord tile, MapColour colour)
            {
                if (Map.Contains(tile)) picture[tile.Y / step * width + tile.X / step] = colour;
            }
            if (view == MapView.Terrain || view == MapView.Vehicles || view == MapView.Routes)
            {
                bool contours = view == MapView.Terrain;
                foreach (var station in Stations) Dot(station.Tile, MapColour.Of(contours ? 0x80C8FF : 0xFFE600));
                foreach (var stop in TruckStops) Dot(stop.Tile, MapColour.Of(contours ? 0x80C8FF : 0xFF9600));
            }
            if (view == MapView.Terrain || view == MapView.Vehicles)
            {
                foreach (var vehicle in Vehicles)
                {
                    if (TryLocate(vehicle, out var x, out var y)) Dot(new TileCoord((int)x, (int)y), view == MapView.Terrain ? MapColour.Of(0xFFFFFF) : ColourOf(vehicle.Kind));
                }
            }
            if (view == MapView.Industries)
            {
                foreach (var industry in Cargo.Industries)
                {
                    var colour = IndustryColour(industry.Type);
                    foreach (var cell in industry.Cells) Dot(cell, colour);
                }
            }
            return picture;
        }

        /// <summary>Where a vehicle is on the map, in tiles. False while it is out of sight in a depot.</summary>
        public bool TryLocate(IVehicle vehicle, out float x, out float y)
        {
            x = y = 0f;
            if (vehicle is RoadVehicle road)
            {
                if (road.IsInDepot) return false;
                road.GetSegment(out var from, out var to, out var fraction);
                x = from.X + (to.X - from.X) * fraction + 0.5f;
                y = from.Y + (to.Y - from.Y) * fraction + 0.5f;
                return true;
            }
            if (vehicle is Craft craft)
            {
                if (craft.State == CraftState.InDepot) return false;
                if (craft is Ship ship)
                {
                    x = ship.Tile.X + 0.5f;
                    y = ship.Tile.Y + 0.5f;
                }
                else
                {
                    var plane = (Aircraft)craft;
                    x = plane.X;
                    y = plane.Y;
                }
                return true;
            }
            if (!((Train)vehicle).GetCar(0, out var leg, out _)) return false;
            x = leg.Tile.X + 0.5f;
            y = leg.Tile.Y + 0.5f;
            return true;
        }

        public static MapColour ColourOf(VehicleKind kind)
        {
            switch (kind)
            {
                case VehicleKind.Bus: return MapColour.Of(0xFF4040);
                case VehicleKind.Truck: return MapColour.Of(0xFFA030);
                case VehicleKind.Train: return MapColour.Of(0xFFFFFF);
                case VehicleKind.Tram: return MapColour.Of(0xFF60D0);
                case VehicleKind.Ship: return MapColour.Of(0x60F0FF);
                default: return MapColour.Of(0xFFFF50);
            }
        }

        public static MapColour IndustryColour(IndustryType type)
        {
            var text = type.colour ?? "";
            return text.Length == 7 && text[0] == '#'
                && int.TryParse(text.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var rgb)
                ? MapColour.Of(rgb) : MapColour.Of(0x888888);
        }

        public static MapColour ColourOfCompany(CompanyColour colour)
        {
            int[] shades =
            {
                0x1F3FA0, 0x2F8F6F, 0xC02020, 0xE0C020, 0x60A0E0, 0x30A030, 0x206020, 0xE070A0,
                0xE07820, 0x8040A0, 0x805030, 0xB0A070, 0x906080, 0x808080, 0xE0E0E0,
            };
            int at = Array.IndexOf(Enum.GetValues(typeof(CompanyColour)), colour);
            return MapColour.Of(shades[Math.Max(0, at) % shades.Length]);
        }

        private MapColour MapColourAt(MapView view, TileCoord tile)
        {
            var type = Map[tile];
            bool water = type == TileType.Water || type == TileType.Aqueduct || type == TileType.ShipDepot || type == TileType.Lock;
            int height = Map.TileHeight(tile);
            switch (view)
            {
                case MapView.Terrain:
                    // As OpenTTD's contour map: the land shaded by height, with what is built on it.
                    if (water) return MapColour.Of(0x1C448C);
                    if (Map.TrackAt(tile) != TrackPieces.None) return MapColour.Of(0xA8A8A8);
                    switch (type)
                    {
                        case TileType.House: return MapColour.Of(0x8C0000);
                        case TileType.Road:
                        case TileType.RoadDepot: return MapColour.Of(0x181818);
                        case TileType.Rail:
                        case TileType.RailDepot: return MapColour.Of(0xA8A8A8);
                        case TileType.Dock:
                        case TileType.Airport: return MapColour.Of(0x80C8FF);
                        case TileType.Industry: return MapColour.Of(0xB42C18);
                        case TileType.Lighthouse:
                        case TileType.Transmitter:
                        case TileType.Statue: return MapColour.Of(0xFFFFFF);
                        default: return Contour(height);
                    }
                case MapView.Vehicles:
                case MapView.Industries:
                    return water ? SeaColour : PaleLand;
                case MapView.Routes:
                case MapView.CargoFlow:
                    if (Map.TrackAt(tile) != TrackPieces.None) return MapColour.Of(0xD0D0D0);
                    if (type == TileType.Road || type == TileType.RoadDepot) return MapColour.Of(0x3A3A3A);
                    if (Map.HasTram(tile)) return MapColour.Of(0xA070B0);
                    if (type == TileType.Dock || type == TileType.Airport) return MapColour.Of(0xFFE600);
                    if (type == TileType.House) return MapColour.Of(0x8A5A4E);
                    return water ? SeaColour : Land;
                case MapView.Owners:
                    var station = StationAt(tile);
                    int owner = station?.Owner ?? (type == TileType.Road ? Map.RoadOwnerAt(tile) : Map.OwnerAt(tile));
                    if (owner >= 0 && owner < companies.Count) return ColourOfCompany(companies[owner].Colour);
                    if (type == TileType.House) return MapColour.Of(0xB0786A);
                    return water ? SeaColour : Land;
                default:
                    if (water) return SeaColour;
                    if (type == TileType.Trees) return MapColour.Of(0x1F5A25);
                    if (type == TileType.Grass || type == TileType.OwnedLand) return Height(height);
                    return MapColour.Of(0x707070);
            }
        }

        private static readonly int[] Contours =
            { 0x24401E, 0x2E4C24, 0x3A5A2C, 0x486A34, 0x587A3E, 0x6A8A48, 0x7E9A56, 0x94AA66, 0xAABA78, 0xC0C88C, 0xD6D6A2 };

        /// <summary>The colour of land at a height on the contour map, dark low down and pale high up.</summary>
        public static MapColour Contour(int height) => MapColour.Of(Contours[Math.Max(0, Math.Min(Contours.Length - 1, height))]);

        private static MapColour Height(int height) =>
            new MapColour((byte)Math.Min(255, 90 + height * 10), (byte)Math.Min(255, 150 + height * 8), (byte)Math.Min(255, 65 + height * 8));

        /// <summary>
        /// The legs that vehicles' orders run, between stations and stops. A leg served both ways
        /// is one link.
        /// </summary>
        public List<FlowLink> Flows(int company)
        {
            var links = new Dictionary<(TileCoord, TileCoord), FlowLink>();
            var order = new List<FlowLink>();
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Owner != company) continue;
                var calls = new List<TileCoord>();
                foreach (var stop in ((IHasOrders)vehicle).Orders.All)
                {
                    if (stop.Kind == OrderKind.Station) calls.Add(stop.Tile);
                }
                if (calls.Count < 2) continue;
                int capacity = CapacityOf(vehicle);
                var counted = new HashSet<(TileCoord, TileCoord)>();
                for (int i = 0; i < calls.Count; i++)
                {
                    TileCoord a = calls[i], b = calls[(i + 1) % calls.Count];
                    if (a.Equals(b)) continue;
                    var key = LinkKey(a, b);
                    if (!counted.Add(key)) continue;
                    if (!links.TryGetValue(key, out var link))
                    {
                        link = new FlowLink { From = key.Item1, To = key.Item2 };
                        links.Add(key, link);
                        order.Add(link);
                    }
                    link.Capacity += capacity;
                    link.Vehicles++;
                }
            }
            AddCarried(company, links, order);
            return order;
        }

        /// <summary>How many passengers or units of cargo a vehicle holds in all.</summary>
        public int CapacityOf(IVehicle vehicle)
        {
            if (vehicle is Craft craft) return craft.Capacity;
            if (vehicle is Train train)
            {
                int room = Seats(train) + train.EngineMailRoom;
                foreach (var wagon in train.Wagons)
                {
                    if (!wagon.IsCarriage) room += WagonCapacity(wagon, train.RailType);
                }
                return room;
            }
            return vehicle is Truck truck ? truck.Capacity : ((Bus)vehicle).Capacity(Settings);
        }
    }
}
