using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Raised road and the ramps and tunnel mouths that lead to it.</summary>
    public partial class WorldView
    {
        private static readonly Color RoadSurface = new Color(0.3f, 0.3f, 0.32f);

        /// <summary>Draws what stands above or in the ground. Buried road is out of sight.</summary>
        private void DrawFreeRoad(TileCoord tile)
        {
            var map = simulation.Map;
            foreach (var free in map.FreeRoadAt(tile))
            {
                if (map.IsBuried(free)) continue;
                var leg = new RoadLeg(tile, free.A, free.B, free.HeightA, free.HeightB);
                Vector3 Point(float t)
                {
                    leg.Point(t, out float x, out float y, out float level, out _, out _);
                    return new Vector3(x + 0.5f, level * LevelHeight, y + 0.5f);
                }

                // A piece that dips below the ground is the mouth of a tunnel.
                bool mouth = free.Low < map.TileHeight(tile);
                for (int i = 0; i < FreeTrackSteps; i++)
                {
                    var start = Point(i / (float)FreeTrackSteps);
                    var end = Point((i + 1) / (float)FreeTrackSteps);
                    var along = end - start;
                    var middle = Vector3.Lerp(start, end, 0.5f);
                    if (!mouth) Bar(middle + Vector3.down * 0.05f, along, new Vector3(0.66f, 0.08f, along.magnitude * 1.1f), Stone);
                    Bar(middle, along, new Vector3(0.56f, 0.02f, along.magnitude * 1.1f), RoadSurface);
                    if (free.Tram) TramRails(start, end);
                }
                if (!mouth)
                {
                    // A pillar at one side, so that it does not block what is underneath.
                    var centre = Point(0.5f);
                    var aside = Vector3.Cross(Vector3.up, (Point(0.6f) - Point(0.4f)).normalized) * (map.IsRaised(free) ? 0.34f : 0f);
                    var foot = centre + aside;
                    float ground = GroundHeight(foot), height = centre.y - ground;
                    if (height > 0.05f) Shape(PrimitiveType.Cube, new Vector3(foot.x, ground + height / 2f, foot.z), new Vector3(0.1f, height, 0.1f), Stone);
                    continue;
                }
                // An arch where the road goes under.
                var side = free.HeightA < free.HeightB ? free.A : free.HeightB < free.HeightA ? free.B
                    : map.SurfaceHeight(tile.X + 0.5f + Edge(free.A).x, tile.Y + 0.5f + Edge(free.A).z)
                        > map.SurfaceHeight(tile.X + 0.5f + Edge(free.B).x, tile.Y + 0.5f + Edge(free.B).z) ? free.A : free.B;
                var into = Edge(side);
                var across = new Vector3(into.z, 0f, into.x).normalized * 0.38f;
                var floor = Centre(tile) + into * 0.6f + Vector3.up * (free.Low * LevelHeight);
                Bar(floor + Vector3.up * 0.22f, into, new Vector3(0.64f, 0.42f, 0.04f), Dark);
                Bar(floor + across + Vector3.up * 0.24f, into, new Vector3(0.12f, 0.48f, 0.14f), Stone);
                Bar(floor - across + Vector3.up * 0.24f, into, new Vector3(0.12f, 0.48f, 0.14f), Stone);
                Bar(floor + Vector3.up * 0.52f, into, new Vector3(0.9f, 0.14f, 0.16f), Stone);
            }
        }

        /// <summary>Puts a vehicle that is on its way over or under. False if it is on ordinary road.</summary>
        private bool PlaceOver(Transform shape, RoadVehicle vehicle)
        {
            if (!vehicle.PointOver(out float x, out float y, out float level, out float dx, out float dy, out float climb)) return false;
            shape.position = new Vector3(x + 0.5f, level * LevelHeight + 0.18f, y + 0.5f);
            shape.rotation = Quaternion.LookRotation(new Vector3(dx, 0f, dy).normalized + Vector3.up * (climb * LevelHeight));
            return true;
        }
    }
}
