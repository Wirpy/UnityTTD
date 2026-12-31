using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public abstract partial class RoadVehicle
    {
        /// <summary>The square of the map it was last put down on, and its turn among all road vehicles.</summary>
        private List<RoadVehicle> square;
        private int turn;

        /// <summary>
        /// Road vehicles by the square of the map they are on, so that one only has to look at those
        /// near it. Vehicles in a depot are left out, for no other vehicle heeds them. It is filled
        /// afresh each step and each vehicle is moved in it after it has driven.
        /// </summary>
        internal sealed class Traffic
        {
            private readonly Dictionary<long, List<RoadVehicle>> squares = new Dictionary<long, List<RoadVehicle>>();
            private readonly Dictionary<int, RoadVehicle> numbered = new Dictionary<int, RoadVehicle>();
            private readonly List<RoadVehicle> found = new List<RoadVehicle>();
            private int turns;

            internal void Fill(IEnumerable<RoadVehicle> all)
            {
                squares.Clear();
                numbered.Clear();
                turns = 0;
                foreach (var vehicle in all)
                {
                    vehicle.turn = turns++;
                    vehicle.square = null;
                    numbered[vehicle.Id] = vehicle;
                    Place(vehicle);
                }
            }

            /// <summary>Puts a vehicle where it now is.</summary>
            internal void Place(RoadVehicle vehicle)
            {
                List<RoadVehicle> now = null;
                if (!vehicle.Indoors)
                {
                    vehicle.Locate(out float x, out float y, out _, out _);
                    long key = Key(Square(x), Square(y));
                    if (!squares.TryGetValue(key, out now)) squares.Add(key, now = new List<RoadVehicle>(2));
                }
                if (now == vehicle.square) return;
                vehicle.square?.Remove(vehicle);
                now?.Add(vehicle);
                vehicle.square = now;
            }

            internal RoadVehicle Numbered(int id) => numbered.TryGetValue(id, out var vehicle) ? vehicle : null;

            /// <summary>
            /// Every vehicle on the squares that cover this area, in no particular order. The list is
            /// used again by the next call.
            /// </summary>
            internal List<RoadVehicle> Within(float minX, float maxX, float minY, float maxY)
            {
                found.Clear();
                for (int y = Square(minY); y <= Square(maxY); y++)
                {
                    for (int x = Square(minX); x <= Square(maxX); x++)
                    {
                        if (squares.TryGetValue(Key(x, y), out var here)) found.AddRange(here);
                    }
                }
                return found;
            }

            private static int Square(float coordinate) => (int)Math.Floor(coordinate);
            private static long Key(int x, int y) => (long)y << 32 | (uint)x;
        }

        /// <summary>Every vehicle no further than this from it, and some that are.</summary>
        private List<RoadVehicle> Around(Traffic traffic, float reach)
        {
            Locate(out float x, out float y, out _, out _);
            return traffic.Within(x - reach, x + reach, y - reach, y + reach);
        }
    }
}
