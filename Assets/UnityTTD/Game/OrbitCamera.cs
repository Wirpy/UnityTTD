using System;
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
        private Camera view;
        /// <summary>True while a button that moves or turns the view is held, having gone down on the map.</summary>
        private bool dragging;

        /// <summary>How near the camera comes to what it looks at, in tiles.</summary>
        public const float Nearest = 2f;

        private float farthest = 100f;
        /// <summary>Where the thing being followed is now, or null while it cannot be seen.</summary>
        private Func<Vector3?> following;

        /// <summary>True while the player is typing, so that letters do not move the view.</summary>
        public bool Typing { get; set; }

        /// <summary>How fast the keys move the view, where 1 is the usual.</summary>
        public float Speed = 1f;
        public bool InvertZoom;
        /// <summary>True while W, A, S and D move the view too, and not only the arrows.</summary>
        public bool Letters;
        /// <summary>True for a point on the screen where the wheel belongs to the controls, not the map.</summary>
        public Func<Vector2, bool> OverInterface;

        /// <summary>Moves nearer for a factor below one, and away above it.</summary>
        public void Zoom(float factor)
        {
            distance = Mathf.Clamp(distance * factor, Nearest, farthest);
            Place();
        }

        /// <summary>The point being looked at.</summary>
        public Vector3 Target => target;
        public float Distance => distance;
        public Quaternion Angle => Quaternion.Euler(pitch, yaw, 0f);

        /// <summary>Looks at a point from a given distance, keeping the angle.</summary>
        public void LookAt(Vector3 point, float from)
        {
            following = null;
            target = point;
            distance = Mathf.Clamp(from, Nearest, farthest);
            Place();
        }

        public void Frame(Vector3 centre, float size, float limit = 0f)
        {
            following = null;
            target = centre;
            distance = size * 0.9f;
            farthest = limit > 0f ? limit : Mathf.Max(100f, size * 1.8f);
            // At once, as this is also called while a menu has the camera switched off.
            Place();
        }

        /// <summary>Moves to look at a point, keeping the angle and distance.</summary>
        public void Focus(Vector3 point)
        {
            following = null;
            target = point;
        }

        /// <summary>Stays on something that moves, until the player moves the view.</summary>
        public void Follow(Func<Vector3?> where) => following = where;

        public bool IsFollowing => following != null;

        private void OnGUI()
        {
            var e = Event.current;
            // Letters typed into a box, and keys held with Ctrl, are not for moving.
            if (e.type == EventType.KeyDown)
            {
                if (!GameRunner.Typing && !e.control && !e.command) held.Add(e.keyCode);
            }
            else if (e.type == EventType.KeyUp) held.Remove(e.keyCode);
            else if (e.type == EventType.ScrollWheel && OverInterface?.Invoke(e.mousePosition) != true) ZoomAt(e.mousePosition, (e.delta.y > 0) != InvertZoom ? 1.1f : 0.9f);
            // As in OpenTTD, the right button drags the map. With Ctrl, or the middle button, it turns the view.
            else if (e.type == EventType.MouseDown && e.button != 0) dragging = OverInterface?.Invoke(e.mousePosition) != true;
            else if (e.rawType == EventType.MouseUp && e.button != 0) dragging = false;
            else if (e.type == EventType.MouseDrag && dragging && (e.button == 2 || (e.button == 1 && (e.control || e.command))))
            {
                yaw += e.delta.x * 0.3f;
                pitch = Mathf.Clamp(pitch + e.delta.y * 0.3f, 15f, 85f);
            }
            else if (e.type == EventType.MouseDrag && dragging && e.button == 1)
            {
                // The ground stays under the pointer.
                if (!GroundAt(e.mousePosition - e.delta, out var before) || !GroundAt(e.mousePosition, out var now)) return;
                following = null;
                target += before - now;
                Place();
            }
        }

        /// <summary>The point under the pointer, on flat ground at the height being looked at.</summary>
        private bool GroundAt(Vector2 point, out Vector3 ground)
        {
            ground = target;
            if (view == null) view = GetComponent<Camera>();
            if (view == null) return false;
            var ray = view.ScreenPointToRay(new Vector3(point.x, Screen.height - point.y, 0f));
            if (!new Plane(Vector3.up, target).Raycast(ray, out float along)) return false;
            ground = ray.GetPoint(along);
            return true;
        }

        /// <summary>Zooms while what the pointer is on stays put. A followed vehicle stays in the middle.</summary>
        private void ZoomAt(Vector2 point, float factor)
        {
            bool found = GroundAt(point, out var fixedPoint);
            float before = distance;
            distance = Mathf.Clamp(distance * factor, Nearest, farthest);
            if (found && following == null) target = fixedPoint + (target - fixedPoint) * (distance / before);
            Place();
        }

        // A key let go while a menu is open would otherwise stay held.
        private void OnDisable()
        {
            held.Clear();
            dragging = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) held.Clear();
        }

        private void LateUpdate()
        {
            var move = Vector3.zero;
            if (Typing) held.Clear();
            if (held.Contains(KeyCode.UpArrow) || (Letters && held.Contains(KeyCode.W))) move.z += 1f;
            if (held.Contains(KeyCode.DownArrow) || (Letters && held.Contains(KeyCode.S))) move.z -= 1f;
            if (held.Contains(KeyCode.RightArrow) || (Letters && held.Contains(KeyCode.D))) move.x += 1f;
            if (held.Contains(KeyCode.LeftArrow) || (Letters && held.Contains(KeyCode.A))) move.x -= 1f;
            if (move != Vector3.zero) following = null;
            var place = following?.Invoke();
            if (place.HasValue) target = place.Value;
            // Shift goes faster, for crossing a large map.
            float pace = held.Contains(KeyCode.LeftShift) || held.Contains(KeyCode.RightShift) ? 2f : 0.5f;
            target += Quaternion.Euler(0f, yaw, 0f) * move * (distance * pace * Speed * Time.unscaledDeltaTime);

            Place();
        }

        private void Place()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
            // From high up, nothing is near, and depth is then told apart far better.
            if (view == null) view = GetComponent<Camera>();
            if (view != null) view.nearClipPlane = Mathf.Clamp(distance * 0.02f, 0.3f, 10f);
        }
    }
}
