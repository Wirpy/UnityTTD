using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>A second camera that stays on one vehicle, drawn into a picture for its window.</summary>
    internal sealed class VehicleView
    {
        private readonly Camera camera;
        public RenderTexture Picture { get; private set; }

        public VehicleView(Transform parent)
        {
            Picture = new RenderTexture(384, 216, 16);
            camera = new GameObject("Vehicle view").AddComponent<Camera>();
            camera.transform.SetParent(parent, false);
            camera.targetTexture = Picture;
            camera.fieldOfView = 40f;
            camera.enabled = false;
            var main = Camera.main;
            if (main == null) return;
            camera.clearFlags = main.clearFlags;
            camera.backgroundColor = main.backgroundColor;
        }

        /// <summary>Makes the picture as large as the room for it.</summary>
        public void Fit(int width, int height)
        {
            width = Mathf.Clamp(width, 16, 2048);
            height = Mathf.Clamp(height, 16, 2048);
            if (Picture.width == width && Picture.height == height) return;
            camera.targetTexture = null;
            Picture.Release();
            Object.Destroy(Picture);
            Picture = new RenderTexture(width, height, 16);
            camera.targetTexture = Picture;
        }

        /// <summary>Looks at the place, or stops drawing while there is nothing to see.</summary>
        public void Watch(Vector3? place, float from = 5f)
        {
            camera.enabled = place.HasValue;
            if (!place.HasValue) return;
            var rotation = Quaternion.Euler(40f, 30f, 0f);
            camera.transform.SetPositionAndRotation(place.Value - rotation * Vector3.forward * from, rotation);
        }

        /// <summary>Looks at a fixed place from an angle, as an extra view of the map does.</summary>
        public void Watch(Vector3 target, Quaternion angle, float distance, float field)
        {
            camera.enabled = true;
            camera.fieldOfView = field;
            camera.farClipPlane = 2000f;
            camera.transform.SetPositionAndRotation(target - angle * Vector3.forward * distance, angle);
        }

        public void Hide() => camera.enabled = false;

        public void Dispose()
        {
            if (camera != null) Object.Destroy(camera.gameObject);
            if (Picture != null)
            {
                Picture.Release();
                Object.Destroy(Picture);
            }
        }
    }
}
