using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>A small map of everything, in the corner. Clicking it moves the camera there.</summary>
    public partial class GameRunner
    {
        private const float MapPixels = 220f;
        private bool showMap;
        private Texture2D map;
        private float mapDrawn;

        /// <summary>The most points along a side of the picture; larger maps show every few tiles.</summary>
        private const int MapPoints = 256;
        private const float NarrowestMap = 60f;

        /// <summary>The corner of the screen, in the shape of the map.</summary>
        private Rect MapArea
        {
            get
            {
                var tiles = simulation.Map;
                float longest = Mathf.Max(tiles.Width, tiles.Height);
                float width = Mathf.Max(NarrowestMap, MapPixels * tiles.Width / longest);
                float height = Mathf.Max(NarrowestMap, MapPixels * tiles.Height / longest);
                return new Rect(Screen.width - width - 10f, Screen.height - height - 10f, width, height);
            }
        }

        private int TilesPerPoint => (Mathf.Max(simulation.Map.Width, simulation.Map.Height) + MapPoints - 1) / MapPoints;

        private void DrawMap()
        {
            var tiles = simulation.Map;
            int step = TilesPerPoint, width = (tiles.Width + step - 1) / step, height = (tiles.Height + step - 1) / step;
            if (map == null || map.width != width || map.height != height)
            {
                if (map != null) Destroy(map);
                map = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                mapDrawn = 0f;
            }
            if (Event.current.type == EventType.Repaint && Time.unscaledTime - mapDrawn > 0.5f)
            {
                mapDrawn = Time.unscaledTime;
                PaintMap();
            }
            var area = MapArea;
            GUI.DrawTexture(area, map);

            var e = Event.current;
            if ((e.type != EventType.MouseDown && e.type != EventType.MouseDrag) || e.button != 0 || !area.Contains(e.mousePosition)) return;
            // North is at the top of the picture, so screen height counts downwards.
            var at = e.mousePosition - area.position;
            Look(new TileCoord((int)(at.x / area.width * tiles.Width), (int)((1f - at.y / area.height) * tiles.Height)));
            e.Use();
        }

        private void PaintMap()
        {
            var tiles = simulation.Map;
            int step = TilesPerPoint;
            var colours = new Color32[map.width * map.height];
            for (int y = 0; y < map.height; y++)
            {
                for (int x = 0; x < map.width; x++)
                {
                    var tile = new TileCoord(Mathf.Min(tiles.Width - 1, x * step), Mathf.Min(tiles.Height - 1, y * step));
                    colours[y * map.width + x] = world.MapColour(tile);
                }
            }
            void Dot(TileCoord tile, Color32 colour)
            {
                if (tiles.Contains(tile)) colours[tile.Y / step * map.width + tile.X / step] = colour;
            }
            foreach (var station in simulation.Stations) Dot(station.Tile, new Color32(255, 230, 0, 255));
            foreach (var stop in simulation.TruckStops) Dot(stop.Tile, new Color32(255, 150, 0, 255));
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle is RoadVehicle road)
                {
                    road.GetSegment(out var from, out _, out _);
                    Dot(from, new Color32(255, 40, 40, 255));
                }
                else if (((Train)vehicle).GetCar(0, out var leg, out _)) Dot(leg.Tile, new Color32(255, 40, 40, 255));
            }
            map.SetPixels32(colours);
            map.Apply();
        }
    }
}
