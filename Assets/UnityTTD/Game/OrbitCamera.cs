using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// Turn, zoom and move around the map. Reads input from IMGUI events, which work
    /// with either of Unity's input settings.
    /// </summary>
    public class OrbitCamera : MonoBehaviour
    {
        private readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        private Vector3 target;
        private float distance = 40f;
        private float yaw = 30f;
        private float pitch = 50f;

        private float farthest = 100f;

        /// <summary>The point being looked at.</summary>
        public Vector3 Target => target;
        public float Distance => distance;

        public void Frame(Vector3 centre, float size, float limit = 0f)
        {
            target = centre;
            distance = size * 0.9f;
            farthest = limit > 0f ? limit : Mathf.Max(100f, size * 1.8f);
            // At once, as this is also called while a menu has the camera switched off.
            Place();
        }

        /// <summary>Moves to look at a point, keeping the angle and distance.</summary>
        public void Focus(Vector3 point) => target = point;

        private void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown) held.Add(e.keyCode);
            else if (e.type == EventType.KeyUp) held.Remove(e.keyCode);
            else if (e.type == EventType.ScrollWheel) distance = Mathf.Clamp(distance * (e.delta.y > 0 ? 1.1f : 0.9f), 5f, farthest);
            else if (e.type == EventType.MouseDrag && e.button == 1)
            {
                yaw += e.delta.x * 0.3f;
                pitch = Mathf.Clamp(pitch + e.delta.y * 0.3f, 15f, 85f);
            }
        }

        // A key let go while a menu is open would otherwise stay held.
        private void OnDisable() => held.Clear();

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) held.Clear();
        }

        private void LateUpdate()
        {
            var move = Vector3.zero;
            if (held.Contains(KeyCode.W)) move.z += 1f;
            if (held.Contains(KeyCode.S)) move.z -= 1f;
            if (held.Contains(KeyCode.D)) move.x += 1f;
            if (held.Contains(KeyCode.A)) move.x -= 1f;
            // Shift goes faster, for crossing a large map.
            float pace = held.Contains(KeyCode.LeftShift) || held.Contains(KeyCode.RightShift) ? 2f : 0.5f;
            target += Quaternion.Euler(0f, yaw, 0f) * move * (distance * pace * Time.unscaledDeltaTime);

            Place();
        }

        private void Place()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
        }
    }
}
