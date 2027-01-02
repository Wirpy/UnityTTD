using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Which vehicle is under the mouse.</summary>
    public partial class WorldView
    {
        /// <summary>A vehicle seen from far off is still this many pixels across to click.</summary>
        private const float SmallestTarget = 18f;

        /// <summary>
        /// The vehicle drawn under a point of the screen (origin bottom left), or null. Where several
        /// overlap, the one whose middle is nearest the point, as in OpenTTD.
        /// </summary>
        public IVehicle VehicleAt(Camera camera, Vector2 point)
        {
            IVehicle found = null;
            float nearest = float.MaxValue;
            foreach (var (vehicle, shape) in DrawnVehicles())
            {
                if (shape == null || !shape.gameObject.activeInHierarchy) continue;
                if (!OnScreen(camera, shape, out var area) || !area.Contains(point)) continue;
                float away = (area.center - point).sqrMagnitude;
                if (away >= nearest) continue;
                nearest = away;
                found = vehicle;
            }
            return found;
        }

        /// <summary>Where each vehicle in sight stands, and whose it is. A train gives one place for each car.</summary>
        public IEnumerable<(Vector3 At, int Owner)> VehiclePlaces()
        {
            foreach (var (vehicle, shape) in DrawnVehicles())
            {
                if (shape != null && shape.gameObject.activeInHierarchy) yield return (shape.position, vehicle.Owner);
            }
        }

        private IEnumerable<(IVehicle, Transform)> DrawnVehicles()
        {
            // Road vehicles in a depot are inside it, so a click there is for the depot.
            for (int i = 0; i < buses.Count && i < simulation.Buses.Count; i++)
            {
                if (!simulation.Buses[i].IsInDepot) yield return (simulation.Buses[i], buses[i]);
            }
            for (int i = 0; i < trucks.Count && i < simulation.Trucks.Count; i++)
            {
                if (!simulation.Trucks[i].IsInDepot) yield return (simulation.Trucks[i], trucks[i]);
            }
            foreach (var pair in trams)
            {
                if (!pair.Key.IsInDepot) yield return (pair.Key, pair.Value);
            }
            foreach (var pair in trains)
            {
                foreach (var car in pair.Value) yield return (pair.Key, car);
            }
            foreach (var pair in ships) yield return (pair.Key, pair.Value);
            foreach (var pair in planes) yield return (pair.Key, pair.Value);
        }

        /// <summary>The rectangle of the screen that a shape covers.</summary>
        private static bool OnScreen(Camera camera, Transform shape, out Rect area)
        {
            area = default;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            foreach (var renderer in shape.GetComponentsInChildren<Renderer>())
            {
                var bounds = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    var point = camera.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, side));
                    if (point.z <= 0f) return false;
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            if (min.x > max.x) return false;
            var middle = (min + max) / 2f;
            var size = Vector2.Max(max - min, new Vector2(SmallestTarget, SmallestTarget));
            area = new Rect(middle - size / 2f, size);
            return true;
        }
    }
}
