using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>Plain shapes for what a disaster leaves to be seen.</summary>
    public partial class WorldView
    {
        private readonly List<Transform> submarines = new List<Transform>();

        /// <summary>The sagging hull lies along the runway from this tile.</summary>
        private void DrawZeppelinWreck(Vector3 at)
        {
            var hull = new Color(0.62f, 0.62f, 0.6f);
            var burnt = new Color(0.2f, 0.18f, 0.17f);
            Shape(PrimitiveType.Sphere, at + new Vector3(0.7f, 0.22f, 0f), new Vector3(1.6f, 0.45f, 0.6f), hull);
            Shape(PrimitiveType.Sphere, at + new Vector3(1.6f, 0.14f, 0.05f), new Vector3(0.8f, 0.28f, 0.45f), burnt);
            Shape(PrimitiveType.Cube, at + new Vector3(0f, 0.35f, 0f), new Vector3(0.3f, 0.45f, 0.05f), burnt);
        }

        private void RefreshSubmarines()
        {
            var boats = simulation.Submarines;
            while (submarines.Count < boats.Count)
            {
                var boat = new GameObject("Submarine").transform;
                boat.SetParent(transform, false);
                parent = boat;
                var steel = new Color(0.25f, 0.28f, 0.3f);
                Shape(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.28f, 0.18f, 0.85f), steel);
                Shape(PrimitiveType.Cube, new Vector3(0f, 0.13f, 0.05f), new Vector3(0.1f, 0.14f, 0.2f), steel);
                submarines.Add(boat);
            }
            while (submarines.Count > boats.Count)
            {
                Destroy(submarines[submarines.Count - 1].gameObject);
                submarines.RemoveAt(submarines.Count - 1);
            }

            for (int i = 0; i < boats.Count; i++)
            {
                var boat = boats[i];
                submarines[i].position = Vector3.Lerp(Centre(boat.From), Centre(boat.To), boat.Progress) + Vector3.up * 0.05f;
                submarines[i].localScale = Vector3.one * (boat.Big ? 1.3f : 0.9f);
                submarines[i].rotation = Quaternion.LookRotation(new Vector3(boat.HeadingX, 0f, boat.HeadingY));
            }
        }
    }
}
