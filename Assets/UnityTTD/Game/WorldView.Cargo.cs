using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Draws industries, truck stops and trucks.</summary>
    public partial class WorldView
    {
        private readonly List<Transform> trucks = new List<Transform>();
        private int truckStopsDrawn;

        private readonly Dictionary<Industry, Transform> industryShapes = new Dictionary<Industry, Transform>();

        private void BuildIndustries()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (!ColorUtility.TryParseHtmlString(industry.Type.colour, out var colour)) colour = Color.grey;
                float height = Mathf.Max(0.2f, industry.Type.height);
                var holder = new GameObject(industry.Type.name).transform;
                holder.SetParent(transform, false);
                industryShapes.Add(industry, holder);
                parent = holder;

                var middle = Centre(industry.Tile) + new Vector3((industry.Width - 1) / 2f, 0f, (industry.Depth - 1) / 2f);
                Shape(PrimitiveType.Cube, middle + Vector3.up * (height / 2f), new Vector3(industry.Width - 0.2f, height, industry.Depth - 0.2f), colour);
                Shape(PrimitiveType.Cylinder, Centre(industry.Tile) + Vector3.up * (height + 0.3f), new Vector3(0.3f, 0.3f, 0.3f), Color.grey);
            }
        }

        private void RemoveClosedIndustries()
        {
            if (industryShapes.Count == simulation.Cargo.Industries.Count) return;

            var open = new HashSet<Industry>(simulation.Cargo.Industries);
            foreach (var industry in new List<Industry>(industryShapes.Keys))
            {
                if (open.Contains(industry)) continue;
                Destroy(industryShapes[industry].gameObject);
                industryShapes.Remove(industry);
            }
        }

        private void DrawDepot(TileCoord tile, Vector3 at)
        {
            Shape(PrimitiveType.Cube, at + Vector3.up * 0.25f, new Vector3(0.8f, 0.5f, 0.8f), new Color(0.5f, 0.45f, 0.4f));
            if (!simulation.Entrance(tile, out var road)) return;
            var door = Vector3.Lerp(at, Centre(road), 0.4f);
            Shape(PrimitiveType.Cube, door + Vector3.up * 0.15f, new Vector3(0.3f, 0.3f, 0.3f), new Color(0.15f, 0.15f, 0.15f));
        }

        private void RefreshCargo()
        {
            RemoveClosedIndustries();
            parent = transform;
            for (; truckStopsDrawn < simulation.TruckStops.Count; truckStopsDrawn++)
            {
                var post = Centre(simulation.TruckStops[truckStopsDrawn].Tile) + new Vector3(-0.4f, 0f, -0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.cyan);
            }

            while (trucks.Count < simulation.Trucks.Count)
            {
                trucks.Add(Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.28f, 0.55f), new Color(0.95f, 0.7f, 0.1f)));
            }
            while (trucks.Count > simulation.Trucks.Count)
            {
                Destroy(trucks[trucks.Count - 1].gameObject);
                trucks.RemoveAt(trucks.Count - 1);
            }

            for (int i = 0; i < trucks.Count; i++) Place(trucks[i], simulation.Trucks[i]);
        }
    }
}
