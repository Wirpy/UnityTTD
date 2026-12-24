using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>A small map of everything, in the corner, in several views. Clicking it moves the camera there.</summary>
    public partial class GameRunner
    {
        private const float MapPixels = 260f;
        private const float MapHead = 92f;
        private static readonly string[] ViewNames = { "Terrain", "Vehicles", "Industries", "Routes", "Owners", "Vegetation", "Cargo flow" };

        private bool showMap;
        private MapView mapView;
        private Texture2D map;
        private float mapDrawn;
        private List<FlowLink> flows = new List<FlowLink>();

        /// <summary>The most points along a side of the picture; larger maps show every few tiles.</summary>
        private const int MapPoints = 256;
        private const float NarrowestMap = 60f;

        private int TilesPerPoint => (Mathf.Max(simulation.Map.Width, simulation.Map.Height) + MapPoints - 1) / MapPoints;

        /// <summary>The size of the picture on screen, in the shape of the map.</summary>
        private Vector2 PictureSize
        {
            get
            {
                var tiles = simulation.Map;
                float longest = Mathf.Max(tiles.Width, tiles.Height);
                return new Vector2(Mathf.Max(NarrowestMap, MapPixels * tiles.Width / longest), Mathf.Max(NarrowestMap, MapPixels * tiles.Height / longest));
            }
        }

        /// <summary>The whole map window: the views, the picture and its legend.</summary>
        private Rect MapArea => new Rect(Screen.width - MapPixels - 20f, Screen.height - PictureSize.y - MapHead - LegendHeight - 16f,
            MapPixels + 10f, PictureSize.y + MapHead + LegendHeight + 6f);

        private float LegendHeight => Mathf.Ceil(Legend().Count / 2f) * 18f;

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

            var legend = Legend();
            var whole = MapArea;
            GUI.Box(whole, "");
            var picked = (MapView)GUI.SelectionGrid(new Rect(whole.x + 5f, whole.y + 4f, MapPixels, MapHead - 8f), (int)mapView, Translated(ViewNames), 2);
            if (picked != mapView)
            {
                mapView = picked;
                mapDrawn = 0f;
            }

            var size = PictureSize;
            var area = new Rect(whole.x + 5f + (MapPixels - size.x) / 2f, whole.y + MapHead, size.x, size.y);
            GUI.DrawTexture(area, map);
            if (mapView == MapView.CargoFlow && Event.current.type == EventType.Repaint) DrawFlows(area);

            var was = GUI.color;
            for (int i = 0; i < legend.Count; i++)
            {
                float x = whole.x + 5f + (i % 2) * MapPixels / 2f, y = area.yMax + 2f + (i / 2) * 18f;
                GUI.color = Shade(legend[i].colour);
                GUI.DrawTexture(new Rect(x, y + 5f, 9f, 9f), Texture2D.whiteTexture);
                GUI.color = was;
                GUI.Label(new Rect(x + 13f, y, MapPixels / 2f - 13f, 20f), legend[i].name);
            }

            var e = Event.current;
            if ((e.type != EventType.MouseDown && e.type != EventType.MouseDrag) || e.button != 0 || !area.Contains(e.mousePosition)) return;
            // North is at the top of the picture, so screen height counts downwards.
            var at = e.mousePosition - area.position;
            Look(new TileCoord((int)(at.x / area.width * tiles.Width), (int)((1f - at.y / area.height) * tiles.Height)));
            e.Use();
        }

        private static Color Shade(MapColour colour) => new Color32(colour.R, colour.G, colour.B, 255);

        private List<(MapColour colour, string name)> Legend()
        {
            var legend = new List<(MapColour, string)>();
            void Entry(int rgb, string name) => legend.Add((MapColour.Of(rgb), T(name)));
            switch (mapView)
            {
                case MapView.Terrain:
                    Entry(0x3273BE, "Water");
                    Entry(0x28642D, "Trees");
                    Entry(0xBE5A46, "Houses");
                    Entry(0xA050AA, "Industries");
                    Entry(0xFFE600, "Stations");
                    Entry(0xFF2828, "Vehicles");
                    break;
                case MapView.Vehicles:
                    foreach (VehicleKind kind in System.Enum.GetValues(typeof(VehicleKind))) legend.Add((Simulation.ColourOf(kind), T(kind.ToString())));
                    break;
                case MapView.Industries:
                    foreach (var industry in simulation.Cargo.Content.industries) legend.Add((Simulation.IndustryColour(industry), T(industry.name)));
                    break;
                case MapView.Routes:
                case MapView.CargoFlow:
                    Entry(0x3A3A3A, "Road");
                    Entry(0xD0D0D0, "Railway track");
                    Entry(0xA070B0, "Tramway");
                    Entry(0xFFE600, "Stations");
                    if (mapView == MapView.CargoFlow)
                    {
                        Entry(0x40E040, "Small capacity");
                        Entry(0xF04030, "Large capacity");
                    }
                    break;
                case MapView.Owners:
                    foreach (var company in simulation.Companies)
                    {
                        if (!company.Closed) legend.Add((Simulation.ColourOfCompany(company.Colour), company.Name));
                    }
                    break;
                default:
                    Entry(0x1F5A25, "Trees");
                    Entry(0x5A964B, "Grass");
                    Entry(0x707070, "Built on");
                    break;
            }
            return legend;
        }

        private void PaintMap()
        {
            var picture = simulation.MapPicture(mapView, TilesPerPoint);
            var colours = new Color32[picture.Length];
            for (int i = 0; i < picture.Length; i++) colours[i] = new Color32(picture[i].R, picture[i].G, picture[i].B, 255);
            map.SetPixels32(colours);
            map.Apply();
            if (mapView == MapView.CargoFlow) flows = simulation.Flows(localCompany);
        }

        /// <summary>A line for each leg vehicles run, thicker and redder the more they carry.</summary>
        private void DrawFlows(Rect area)
        {
            int most = 1;
            foreach (var link in flows) most = Mathf.Max(most, link.Capacity);
            float scale = area.width / simulation.Map.Width;
            Vector2 Point(TileCoord tile) => new Vector2(area.x + (tile.X + 0.5f) * scale, area.yMax - (tile.Y + 0.5f) * scale);

            var was = GUI.color;
            var matrix = GUI.matrix;
            foreach (var link in flows)
            {
                float share = (float)link.Capacity / most;
                Vector2 from = Point(link.From), along = Point(link.To) - from;
                float width = 2f + share * 4f;
                GUI.color = Color.Lerp(new Color32(64, 224, 64, 255), new Color32(240, 64, 48, 255), share);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, from);
                GUI.DrawTexture(new Rect(from.x, from.y - width / 2f, along.magnitude, width), Texture2D.whiteTexture);
                GUI.matrix = matrix;
            }
            GUI.color = was;
        }
    }
}
