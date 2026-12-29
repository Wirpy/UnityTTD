using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Raised track and the ramps and tunnel mouths that lead to it.</summary>
    public partial class WorldView
    {
        private const int FreeTrackSteps = 4;

        /// <summary>Draws what stands above or in the ground. Buried track is out of sight.</summary>
        private void DrawFreeTrack(TileCoord tile)
        {
            var map = simulation.Map;
            foreach (var free in map.FreeTrackAt(tile))
            {
                if (map.IsBuried(free)) continue;
                var leg = new RailLeg(tile, free.A, free.B, free);
                Vector3 Point(float t)
                {
                    simulation.TrackPoint(leg, t, out float x, out float y, out _, out _);
                    return new Vector3(x + 0.5f, simulation.LegHeight(leg, t) * LevelHeight, y + 0.5f);
                }

                // A piece that dips below the ground is the mouth of a tunnel.
                bool mouth = free.Low < map.TileHeight(tile);
                if (!mouth)
                {
                    for (int i = 0; i < FreeTrackSteps; i++)
                    {
                        var start = Point(i / (float)FreeTrackSteps);
                        var end = Point((i + 1) / (float)FreeTrackSteps);
                        var along = end - start;
                        Bar(Vector3.Lerp(start, end, 0.5f) + Vector3.down * 0.05f, along, new Vector3(0.45f, 0.08f, along.magnitude * 1.1f), Stone);
                    }
                    // A pillar at one side, so that it does not block what is underneath.
                    var middle = Point(0.5f);
                    var aside = Vector3.Cross(Vector3.up, (Point(0.6f) - Point(0.4f)).normalized) * (map.IsRaised(free) ? 0.3f : 0f);
                    var foot = middle + aside;
                    float ground = GroundHeight(foot), height = middle.y - ground;
                    if (height > 0.05f) Shape(PrimitiveType.Cube, new Vector3(foot.x, ground + height / 2f, foot.z), new Vector3(0.1f, height, 0.1f), Stone);
                }
                DrawRun(free.RailType, Point, FreeTrackSteps);
                if (!mouth) continue;
                // An arch where the track goes under.
                var side = free.HeightA < free.HeightB ? free.A : free.HeightB < free.HeightA ? free.B
                    : map.SurfaceHeight(tile.X + 0.5f + Edge(free.A).x, tile.Y + 0.5f + Edge(free.A).z)
                        > map.SurfaceHeight(tile.X + 0.5f + Edge(free.B).x, tile.Y + 0.5f + Edge(free.B).z) ? free.A : free.B;
                var into = Edge(side);
                var across = new Vector3(into.z, 0f, into.x).normalized * 0.32f;
                var floor = Centre(tile) + into * 0.6f + Vector3.up * (free.Low * LevelHeight);
                Bar(floor + Vector3.up * 0.22f, into, new Vector3(0.5f, 0.42f, 0.04f), Dark);
                Bar(floor + across + Vector3.up * 0.24f, into, new Vector3(0.12f, 0.48f, 0.14f), Stone);
                Bar(floor - across + Vector3.up * 0.24f, into, new Vector3(0.12f, 0.48f, 0.14f), Stone);
                Bar(floor + Vector3.up * 0.52f, into, new Vector3(0.76f, 0.14f, 0.16f), Stone);
            }
        }

        /// <summary>Where the middle of a car on raised or sunken track is, and which way it points.</summary>
        private void PlaceOnFreeTrack(Transform car, RailLeg leg, float fraction)
        {
            simulation.TrackPoint(leg, fraction, out float x, out float y, out float dx, out float dy);
            float rise = (simulation.LegHeight(leg, 1f) - simulation.LegHeight(leg, 0f)) * LevelHeight;
            car.position = new Vector3(x + 0.5f, simulation.LegHeight(leg, fraction) * LevelHeight + 0.22f, y + 0.5f);
            car.rotation = Quaternion.LookRotation(new Vector3(dx, 0f, dy).normalized + Vector3.up * rise);
        }
    }
}
