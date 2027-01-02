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

        private void BuildIndustry(Industry industry)
        {
            if (!ColorUtility.TryParseHtmlString(industry.Type.colour, out var colour)) colour = Color.grey;
            float height = Mathf.Max(0.2f, industry.Type.height);
            var holder = new GameObject(industry.Type.name).transform;
            holder.SetParent(transform, false);
            industryShapes.Add(industry, holder);
            Relist(new Vector2Int(industry.Tile.X / Chunk, industry.Tile.Y / Chunk));
            parent = holder;
            if (DrawIndustryModels(industry))
            {
                Mark(holder, 0, SeeKind.Industries);
                if (Underground) Ghost(holder);
                return;
            }

            foreach (var cell in industry.Cells)
            {
                Shape(PrimitiveType.Cube, OnGround(Centre(cell)) + Vector3.up * (height / 2f), new Vector3(0.92f, height, 0.92f), colour);
            }
            Shape(PrimitiveType.Cylinder, OnGround(Centre(industry.Cells[0])) + Vector3.up * (height + 0.3f), new Vector3(0.3f, 0.3f, 0.3f), Color.grey);
            Mark(holder, 0, SeeKind.Industries);
            if (Underground) Ghost(holder);
        }

        /// <summary>Set when what is drawn of the map has changed.</summary>
        private bool industriesStale = true;
        private int industriesSeen = -1;

        /// <summary>Takes away industries that have closed or are out of sight, and builds the others.</summary>
        private void UpdateIndustries()
        {
            if (!industriesStale && industriesSeen == simulation.Cargo.IndustryChanges) return;
            industriesStale = false;
            industriesSeen = simulation.Cargo.IndustryChanges;

            var open = new HashSet<Industry>(simulation.Cargo.Industries);
            foreach (var industry in new List<Industry>(industryShapes.Keys))
            {
                if (open.Contains(industry) && IsDrawn(industry.Tile)) continue;
                Destroy(industryShapes[industry].gameObject);
                industryShapes.Remove(industry);
                // A closed oil rig leaves open sea behind.
                foreach (var cell in industry.Cells) DrawTile(cell);
            }
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industryShapes.ContainsKey(industry) || !IsDrawn(industry.Tile)) continue;
                // One on a square that is still being drawn comes with the square.
                if (drawing == new Vector2Int(industry.Tile.X / Chunk, industry.Tile.Y / Chunk)) continue;
                foreach (var cell in industry.Cells) DrawTile(cell);
                BuildIndustry(industry);
            }
        }

        private void DrawRoadDepot(TileCoord tile, Vector3 at)
        {
            Shape(PrimitiveType.Cube, at + Vector3.up * 0.25f, new Vector3(0.8f, 0.5f, 0.8f), new Color(0.5f, 0.45f, 0.4f));
            if (!simulation.RoadDepotEntrance(tile, out var road)) return;
            var door = Vector3.Lerp(at, Centre(road), 0.4f);
            Shape(PrimitiveType.Cube, door + Vector3.up * 0.15f, new Vector3(0.3f, 0.3f, 0.3f), new Color(0.15f, 0.15f, 0.15f));
        }

        private void RefreshCargo()
        {
            UpdateIndustries();
            for (; truckStopsDrawn < simulation.TruckStops.Count; truckStopsDrawn++)
            {
                if (models != null && models.Has(TruckStopModel))
                {
                    DrawTile(simulation.TruckStops[truckStopsDrawn].Tile);
                    continue;
                }
                parent = transform;
                var post = OnGround(Centre(simulation.TruckStops[truckStopsDrawn].Tile)) + new Vector3(-0.4f, 0f, -0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.cyan);
            }

            parent = transform;
            while (trucks.Count < simulation.Trucks.Count)
            {
                trucks.Add(TruckModel(simulation.Trucks[trucks.Count], 0.16f)
                    ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.28f, 0.55f), new Color(0.95f, 0.7f, 0.1f)));
            }
            while (trucks.Count > simulation.Trucks.Count)
            {
                Destroy(trucks[trucks.Count - 1].gameObject);
                trucks.RemoveAt(trucks.Count - 1);
            }

            for (int i = 0; i < trucks.Count; i++)
            {
                // Selling one truck moves the others down the list, maybe onto a model for other cargo.
                if (trucks[i].childCount > 0 && trucks[i].name != simulation.Trucks[i].CargoId + simulation.Trucks[i].Type.shape)
                {
                    Destroy(trucks[i].gameObject);
                    trucks[i] = TruckModel(simulation.Trucks[i], 0.16f);
                }
                Place(trucks[i], simulation.Trucks[i]);
                var truck = simulation.Trucks[i];
                ShowLoad(trucks[i], TruckNumber(truck.CargoId, truck.Type.shape), truck.Load, truck.Capacity);
            }
        }
    }
}
