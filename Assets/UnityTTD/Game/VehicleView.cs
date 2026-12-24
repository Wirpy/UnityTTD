using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>A second camera that stays on one vehicle, drawn into a picture for its window.</summary>
    internal sealed class VehicleView
    {
        private readonly Camera camera;
        public RenderTexture Picture { get; }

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

        /// <summary>Looks at the place, or stops drawing while there is nothing to see.</summary>
        public void Watch(Vector3? place)
        {
            camera.enabled = place.HasValue;
            if (!place.HasValue) return;
            var rotation = Quaternion.Euler(40f, 30f, 0f);
            camera.transform.SetPositionAndRotation(place.Value - rotation * Vector3.forward * 5f, rotation);
        }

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
