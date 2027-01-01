using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>Turns a vehicle's wheels by as far as it has rolled since the last frame.</summary>
    internal sealed class TurningWheels : MonoBehaviour
    {
        /// <summary>
        /// The most the spokes turn in one frame, in degrees. They look the same every quarter turn,
        /// so much more than this would seem to stand still or run backwards.
        /// </summary>
        private const float MostATurn = 30f;

        private readonly List<(Transform axle, float radius)> axles = new List<(Transform, float)>();
        private Vector3 last;
        private bool moved;

        public void Add(Transform axle, float radius) => axles.Add((axle, radius));

        private void LateUpdate()
        {
            var here = transform.position;
            float rolled = moved ? Vector3.Dot(here - last, transform.forward) : 0f;
            last = here;
            moved = true;
            // A vehicle that has jumped, out of a depot say, has not rolled there.
            if (rolled == 0f || Mathf.Abs(rolled) > 1f) return;
            foreach (var (axle, radius) in axles)
            {
                if (radius <= 0f) continue;
                axle.Rotate(Mathf.Clamp(rolled / radius * Mathf.Rad2Deg, -MostATurn, MostATurn), 0f, 0f, Space.Self);
            }
        }
    }
}
