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

        private void BuildIndustries()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (!ColorUtility.TryParseHtmlString(industry.Type.colour, out var colour)) colour = Color.grey;
                float height = Mathf.Max(0.2f, industry.Type.height);
                var at = Centre(industry.Tile);
                parent = transform;
                Shape(PrimitiveType.Cube, at + Vector3.up * (height / 2f), new Vector3(0.9f, height, 0.9f), colour);
                Shape(PrimitiveType.Cylinder, at + new Vector3(0.25f, height + 0.25f, 0.25f), new Vector3(0.2f, 0.25f, 0.2f), Color.grey);
            }
        }

        private void RefreshCargo()
        {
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
