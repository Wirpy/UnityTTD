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

        private Rect MapArea => new Rect(Screen.width - MapPixels - 10f, Screen.height - MapPixels - 10f, MapPixels, MapPixels);

        private void DrawMap()
        {
            var tiles = simulation.Map;
            if (map == null || map.width != tiles.Size)
            {
                if (map != null) Destroy(map);
                map = new Texture2D(tiles.Size, tiles.Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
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
            Look(new TileCoord((int)(at.x / area.width * tiles.Size), (int)((1f - at.y / area.height) * tiles.Size)));
            e.Use();
        }

        private void PaintMap()
        {
            var tiles = simulation.Map;
            var colours = new Color32[tiles.Size * tiles.Size];
            for (int y = 0; y < tiles.Size; y++)
            {
                for (int x = 0; x < tiles.Size; x++) colours[y * tiles.Size + x] = Colour(new TileCoord(x, y));
            }
            void Dot(TileCoord tile, Color32 colour)
            {
                if (tiles.Contains(tile)) colours[tile.Y * tiles.Size + tile.X] = colour;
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

        private Color32 Colour(TileCoord tile)
        {
            switch (simulation.Map[tile])
            {
                case TileType.Water: return new Color32(50, 115, 190, 255);
                case TileType.Trees: return new Color32(40, 100, 45, 255);
                case TileType.House: return new Color32(190, 90, 70, 255);
                case TileType.Road: return new Color32(90, 90, 90, 255);
                case TileType.Rail: return new Color32(60, 50, 45, 255);
                case TileType.RailDepot:
                case TileType.RoadDepot: return new Color32(235, 235, 235, 255);
                case TileType.Industry: return new Color32(160, 80, 170, 255);
                case TileType.Lighthouse:
                case TileType.Transmitter: return new Color32(230, 230, 230, 255);
                case TileType.Statue: return new Color32(255, 255, 255, 255);
                default:
                    var height = simulation.Map.TileHeight(tile);
                    return new Color32((byte)(90 + height * 10), (byte)(150 + height * 8), (byte)(65 + height * 8), 255);
            }
        }
    }
}
