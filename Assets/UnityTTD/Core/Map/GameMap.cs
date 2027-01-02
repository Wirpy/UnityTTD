using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum TileType : byte
    {
        Grass,
        Water,
        Trees,
        House,
        Road,
        Rail,
        RailDepot,
        Industry,
        RoadDepot,
        Statue,
        /// <summary>Tram rails on open ground. Rails on a road leave the tile a road.</summary>
        Tramway,
        TramDepot,
        /// <summary>The quay of a dock, on land beside the water.</summary>
        Dock,
        ShipDepot,
        Lock,
        Airport,
        /// <summary>Open ground the company has bought, which towns cannot build on.</summary>
        OwnedLand,
        Headquarters,
        /// <summary>An end of an aqueduct, on the slope it climbs.</summary>
        Aqueduct,
        /// <summary>Lighthouses and transmitters stand where the map was made with them, for good.</summary>
        Lighthouse,
        Transmitter,
        /// <summary>A ramp, cutting or tunnel mouth of raised or sunken track, which takes the ground.</summary>
        TrackRamp,
        /// <summary>The same for raised or sunken road.</summary>
        RoadRamp,
    }

    /// <summary>Owns what is on every tile.</summary>
    public partial class GameMap
    {
        private readonly TileType[] tiles;
        private readonly TrackPieces[] track;

        private readonly byte[] railTypes;
        // One more than the owning company's id, so that zero means nobody.
        private readonly byte[] owner, roadOwner;

        /// <summary>Tiles changed since the view last asked. It is not part of the game and is not saved.</summary>
        internal readonly HashSet<TileCoord> changedTiles = new HashSet<TileCoord>();
        /// <summary>Tiles where nothing but the trees changed.</summary>
        internal readonly HashSet<TileCoord> changedWoods = new HashSet<TileCoord>();
        /// <summary>Set while only trees on plain grass change, which happens all over a map every day.</summary>
        internal bool onlyWoodsChange;

        /// <summary>The tiles whose house has come, gone or changed, for the game to count again.</summary>
        internal readonly HashSet<int> changedHouses = new HashSet<int>();

        /// <summary>
        /// Road tiles closed for reconstruction, with the days each has left. They are kept in
        /// order, so that a loaded game lists them as the one that was saved does.
        /// </summary>
        internal readonly SortedDictionary<TileCoord, int> roadWorks = new SortedDictionary<TileCoord, int>(TileOrder.ByRow);

        public bool HasRoadWorks(TileCoord c) => roadWorks.ContainsKey(c);

        /// <summary>The longest a side can be, as in OpenTTD.</summary>
        public const int MaxSide = 4096;

        /// <summary>Tiles from west to east.</summary>
        public int Width { get; }
        /// <summary>Tiles from south to north.</summary>
        public int Height { get; }
        public int Area => Width * Height;
        public int ShorterSide => Math.Min(Width, Height);

        // Kept up to date as the map changes, so that nothing has to search a huge map for them.
        // Each is in index order, which runs row by row from south to north.
        private readonly SortedSet<int> houseTiles = new SortedSet<int>();
        private readonly SortedSet<int> trackTiles = new SortedSet<int>();

        private TileCoord CoordOf(int index) => new TileCoord(index % Width, index / Width);

        /// <summary>Every house tile, finished or not, row by row from south to north.</summary>
        public IEnumerable<TileCoord> HouseTiles
        {
            get { foreach (int i in houseTiles) yield return CoordOf(i); }
        }

        /// <summary>Every tile with track on it, row by row from south to north.</summary>
        public IEnumerable<TileCoord> TrackTiles
        {
            get { foreach (int i in trackTiles) yield return CoordOf(i); }
        }

        /// <summary>The company that owns the track or depot on a tile, or Simulation.Nobody.</summary>
        public int OwnerAt(TileCoord c) => owner[c.Y * Width + c.X] - 1;
        /// <summary>The company that built the road on a tile, or Simulation.Nobody.</summary>
        public int RoadOwnerAt(TileCoord c) => roadOwner[c.Y * Width + c.X] - 1;

        /// <summary>
        /// The tiles where a company owns the ground, the road or the tramway, row by row. It reads
        /// only the owners, so going through them costs little however large the map.
        /// </summary>
        internal IEnumerable<TileCoord> TilesOwnedBy(int company)
        {
            byte wanted = (byte)(company + 1);
            for (int i = 0; i < owner.Length; i++)
            {
                if (owner[i] == wanted || roadOwner[i] == wanted || tramOwner[i] == wanted) yield return CoordOf(i);
            }
        }

        internal void SetOwner(TileCoord c, int company) => owner[c.Y * Width + c.X] = (byte)(company + 1);
        internal void SetRoadOwner(TileCoord c, int company) => roadOwner[c.Y * Width + c.X] = (byte)(company + 1);

        public GameMap(int size) : this(size, size)
        {
        }

        public GameMap(int width, int height)
        {
            if (width < 16 || width > MaxSide) throw new ArgumentOutOfRangeException(nameof(width), "A map side must be 16 to 4096 tiles.");
            if (height < 16 || height > MaxSide) throw new ArgumentOutOfRangeException(nameof(height), "A map side must be 16 to 4096 tiles.");
            Width = width;
            Height = height;
            int size = width * height;
            tiles = new TileType[size];
            track = new TrackPieces[size];
            railTypes = new byte[size];
            owner = new byte[size];
            roadOwner = new byte[size];
            heights = new byte[(width + 1) * (height + 1)];
            tram = new bool[size];
            canal = new bool[size];
            buildings = new Building[size];
            tramOwner = new byte[size];
            cover = new byte[size];
        }

        public bool Contains(TileCoord c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height;

        public TileType this[TileCoord c]
        {
            get => tiles[c.Y * Width + c.X];
            set
            {
                int index = c.Y * Width + c.X;
                if (value != TileType.House) houseYears.Remove(index);
                else if (tiles[index] != TileType.House && BuildYear > 0) houseYears[index] = BuildYear;
                if (value == TileType.House || tiles[index] == TileType.House) changedHouses.Add(index);
                // Only ordinary road can be the foot of raised road.
                if (freeRoad.Count > 0 && (value == TileType.Road || tiles[index] == TileType.Road)) roadRoutes.Clear();
                tiles[index] = value;
                if (value == TileType.House) houseTiles.Add(index);
                else houseTiles.Remove(index);
                if (value != TileType.House) PullDown(c);
                if (IsBare(value)) SetFoundation(c, false);
                ForgetGround(c, value);
                (onlyWoodsChange ? changedWoods : changedTiles).Add(c);
            }
        }

        /// <summary>Ground with nothing built on it.</summary>
        public static bool IsBare(TileType type) =>
            type == TileType.Grass || type == TileType.Trees || type == TileType.Water || type == TileType.OwnedLand;

        /// <summary>
        /// Water that ships could sail: flat water, at any height. The sloped tiles of a river are
        /// rapids, which stop them.
        /// </summary>
        public bool IsNavigableWater(TileCoord c) => Contains(c) && this[c] == TileType.Water && IsFlat(c);

        /// <summary>
        /// The tiles that the road on this tile leads to, straight or diagonally. Two road tiles
        /// that touch at a corner join only if neither tile beside that corner is road, so an
        /// ordinary bend stays a bend. The other arguments ask "what if": one more road tile,
        /// or one fewer; or which it would lead to if heights never parted them.
        /// </summary>
        public IEnumerable<TileCoord> RoadLinks(TileCoord c, TileCoord? added = null, TileCoord? removed = null,
            bool anyHeight = false)
        {
            bool IsRoad(TileCoord t) =>
                Contains(t) && !t.Equals(removed) && (this[t] == TileType.Road || t.Equals(added));

            // The end of a bridge or tunnel leads to the other end, and back out the way it faces.
            var span = SpanAt(c);
            if (span != null)
            {
                if (!span.Road) yield break;
                yield return span.Other(c);
                var back = Track.Next(c, Track.Opposite(span.Inward(c)));
                if (IsRoad(back) && LetsIn(back, c) && (anyHeight || Joins(c, back))) yield return back;
                yield break;
            }

            // A bay stop has one way in and out.
            if (bays.TryGetValue(c, out var door))
            {
                var next = Track.Next(c, door);
                if (IsRoad(next) && LetsIn(next, c) && (anyHeight || Joins(c, next))) yield return next;
                yield break;
            }

            // Nothing cuts a corner any differently for a bay standing there.
            bool Through(TileCoord t) => IsRoad(t) && !IsBay(t);

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var next = c.Offset(dx, dy);
                    if (!IsRoad(next) || !LetsIn(next, c) || !(anyHeight || Joins(c, next))) continue;
                    if (dx != 0 && dy != 0 && (Through(c.Offset(dx, 0)) || Through(c.Offset(0, dy)))) continue;
                    yield return next;
                }
            }
        }

        /// <summary>The end of a bridge or tunnel can only be driven into from straight behind.</summary>
        private bool LetsIn(TileCoord tile, TileCoord from)
        {
            if (bays.TryGetValue(tile, out var door)) return Track.Next(tile, door).Equals(from);
            var span = SpanAt(tile);
            if (span == null) return true;
            return from.ManhattanDistance(tile) == 1 && Track.Toward(tile, from) == Track.Opposite(span.Inward(tile));
        }

        /// <summary>No bend or junction here: at most two links, pointing opposite ways.</summary>
        public bool IsStraightRoad(TileCoord c, TileCoord? added = null, TileCoord? removed = null)
        {
            var links = new List<TileCoord>(RoadLinks(c, added, removed));
            if (links.Count < 2) return true;
            return links.Count == 2 && links[0].X + links[1].X == 2 * c.X && links[0].Y + links[1].Y == 2 * c.Y;
        }

        /// <summary>Track on a tile. A road tile with track on it is a level crossing.</summary>
        public TrackPieces TrackAt(TileCoord c) => track[c.Y * Width + c.X];

        internal void SetTrack(TileCoord c, TrackPieces pieces)
        {
            int index = c.Y * Width + c.X;
            track[index] = pieces;
            if (pieces != TrackPieces.None) trackTiles.Add(index);
            else trackTiles.Remove(index);
            changedTiles.Add(c);
        }

        /// <summary>The kind of rail on a tile with track or a depot.</summary>
        public RailType RailTypeAt(TileCoord c) => (RailType)railTypes[c.Y * Width + c.X];

        internal void SetRailType(TileCoord c, RailType type)
        {
            railTypes[c.Y * Width + c.X] = (byte)type;
            changedTiles.Add(c);
        }

        private readonly SortedDictionary<TileCoord, Side> oneWay = new SortedDictionary<TileCoord, Side>(TileOrder.ByRow);

        /// <summary>Road tiles that may only be driven one way, and which way.</summary>
        public IReadOnlyDictionary<TileCoord, Side> OneWayRoads => oneWay;

        internal void SetOneWay(TileCoord c, Side? way)
        {
            if (way.HasValue) oneWay[c] = way.Value;
            else oneWay.Remove(c);
            changedTiles.Add(c);
        }

        /// <summary>Whether a vehicle may drive from one tile of road to the next.</summary>
        public bool MayDrive(TileCoord from, TileCoord to)
        {
            bool With(TileCoord tile)
            {
                if (!oneWay.TryGetValue(tile, out var way)) return true;
                Track.Offset(way, out int x, out int y);
                return (to.X - from.X) * x + (to.Y - from.Y) * y > 0;
            }
            return With(from) && With(to);
        }

        /// <summary>
        /// The tiles beside this one, east, west, north and south. Map making asks millions of
        /// times, so a foreach over them makes no garbage.
        /// </summary>
        public NeighbourTiles Neighbours(TileCoord c) => new NeighbourTiles(this, c);

        public readonly struct NeighbourTiles : IEnumerable<TileCoord>
        {
            private readonly GameMap map;
            private readonly TileCoord centre;

            internal NeighbourTiles(GameMap map, TileCoord centre)
            {
                this.map = map;
                this.centre = centre;
            }

            public Enumerator GetEnumerator() => new Enumerator(map, centre);
            IEnumerator<TileCoord> IEnumerable<TileCoord>.GetEnumerator() => GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator : IEnumerator<TileCoord>
            {
                private readonly GameMap map;
                private readonly TileCoord centre;
                private int step;

                internal Enumerator(GameMap map, TileCoord centre)
                {
                    this.map = map;
                    this.centre = centre;
                    step = 0;
                    Current = default;
                }

                public TileCoord Current { get; private set; }
                object System.Collections.IEnumerator.Current => Current;

                public bool MoveNext()
                {
                    while (step < 4)
                    {
                        var next = step == 0 ? centre.Offset(1, 0) : step == 1 ? centre.Offset(-1, 0)
                            : step == 2 ? centre.Offset(0, 1) : centre.Offset(0, -1);
                        step++;
                        if (!map.Contains(next)) continue;
                        Current = next;
                        return true;
                    }
                    return false;
                }

                public void Reset() => step = 0;
                public void Dispose() { }
            }
        }
    }
}
