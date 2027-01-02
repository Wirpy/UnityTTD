using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>A map of everything, as large as its window, in several views. Clicking it moves the camera there.</summary>
    public partial class GameRunner
    {
        /// <summary>The column of buttons at the right, and the width of one entry of the legend.</summary>
        private const float MapButtons = 100f, MapKey = 130f, MapRow = 22f;
        private static readonly string[] ViewNames = { "Terrain", "Vehicles", "Industries", "Routes", "Owners", "Vegetation", "Cargo flow" };

        private MapView mapView;
        private Texture2D map;
        private float mapDrawn;
        private List<FlowLink> flows = new List<FlowLink>();

        /// <summary>The most points along a side of the picture; larger maps show every few tiles.</summary>
        private const int MapPoints = 256;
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
            // A kind of industry the pointer rests on blinks, so the picture is redrawn as it turns.
            bool lit = highlighted != null && (int)(Time.unscaledTime / BlinkSeconds) % 2 == 0;
            if (Event.current.type == EventType.Repaint && (Time.unscaledTime - mapDrawn > 0.5f || lit != paintedLit))
            {
                mapDrawn = Time.unscaledTime;
                paintedLit = lit;
                PaintMap();
            }

            // The picture takes what the buttons at the right and the legend below leave.
            var room = new Rect(4f, CaptionHeight + 4f, current.Area.width - 8f, current.Area.height - CaptionHeight - 8f);
            var legend = Legend();
            float across = room.width - GripSize;
            int columns = Mathf.Max(1, (int)(across / MapKey));
            int rows = Mathf.Min((legend.Count + columns - 1) / columns, Mathf.Max(1, (int)(room.height / 3f / 18f)));
            var area = new Rect(room.x, room.y, room.width - MapButtons - 4f, room.height - rows * 18f - 4f);

            var button = new Rect(area.xMax + 4f, room.y, MapButtons, MapRow);
            var names = Translated(ViewNames);
            for (int i = 0; i < names.Length; i++, button.y += MapRow)
            {
                if (GUI.Toggle(button, (int)mapView == i, names[i], GUI.skin.button) && (int)mapView != i)
                {
                    mapView = (MapView)i;
                    mapDrawn = 0f;
                }
            }
            button.y += 4f;
            mapTowns = GUI.Toggle(button, mapTowns, T("Town names"));
            button.y += MapRow;
            GUI.Label(button, $"{T("Zoom")}: {mapZoom}x");
            button.y += MapRow;
            if (GUI.Button(new Rect(button.x, button.y, MapButtons / 2f, MapRow), "-")) mapZoom = Mathf.Max(1, mapZoom / 2);
            if (GUI.Button(new Rect(button.x + MapButtons / 2f, button.y, MapButtons / 2f, MapRow), "+")) mapZoom = Mathf.Min(16, mapZoom * 2);
            button.y += MapRow + 4f;
            if (mapView == MapView.CargoFlow) flowsOnMainMap = GUI.Toggle(button, flowsOnMainMap, T("Show on the main map"));
            if (mapView == MapView.Industries) DrawChainSwitch(button);

            // Points on screen for one tile: at 1x the whole map just fits.
            float scale = Mathf.Min(area.width / tiles.Width, area.height / tiles.Height) * mapZoom;
            var full = new Vector2(tiles.Width * scale, tiles.Height * scale);
            // Zoomed in, the part around where the main view looks. From the picture's top left corner.
            var orbit = Orbit();
            float Along(float size, float length, float centre) =>
                length <= size ? (size - length) / 2f : Mathf.Clamp(size / 2f - centre, size - length, 0f);
            var offset = new Vector2(Along(area.width, full.x, orbit == null ? full.x / 2f : orbit.Target.x * scale),
                Along(area.height, full.y, orbit == null ? full.y / 2f : (tiles.Height - orbit.Target.z) * scale));
            // While the picture is dragged it stays put, or it would run away under the mouse.
            if (mapHeld.HasValue) offset = mapHeld.Value;

            var was = GUI.color;
            GUI.color = new Color32(16, 24, 40, 255);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = was;
            GUI.BeginGroup(area);
            {
                var whole = new Rect(offset.x, offset.y, full.x, full.y);
                var seen = new Rect(0f, 0f, area.width, area.height);
                // The last points of the picture may stand for more tiles than the map has.
                float over = (height * step - tiles.Height) * scale;
                GUI.DrawTexture(new Rect(whole.x, whole.y - over, width * step * scale, height * step * scale), map);
                Vector2 OnPicture(float x, float z) => new Vector2(whole.x + x * scale, whole.yMax - z * scale);
                if (Event.current.type == EventType.Repaint)
                {
                    if (mapView == MapView.CargoFlow) DrawFlows(whole);
                    if (mapTowns) DrawMapNames(seen, OnPicture);
                    DrawViewOutline(seen, OnPicture);
                }
            }
            GUI.EndGroup();

            string under = null;
            var picked = mapView == MapView.Industries ? ShownIndustries() : null;
            for (int i = 0; i < legend.Count && i < rows * columns; i++)
            {
                float x = room.x + (i % columns) * across / columns, y = area.yMax + 2f + (i / columns) * 18f;
                // A click in the legend leaves that colour out of the picture, or puts it back.
                var key = new Rect(x, y, across / columns, 18f);
                if (mapView == MapView.Industries && key.Contains(Event.current.mousePosition)) under = simulation.Cargo.Content.industries[i].name;
                bool off = leftOut.Contains(legend[i].name)
                    || mapView == MapView.Industries && mapIndustry != null && !picked.Contains(simulation.Cargo.Content.industries[i]);
                if (GUI.Button(key, "", GUIStyle.none)) PressLegend(i, legend[i].name);
                GUI.color = off ? Shade(legend[i].colour) * 0.35f : Shade(legend[i].colour);
                GUI.DrawTexture(new Rect(x, y + 5f, 9f, 9f), Texture2D.whiteTexture);
                GUI.color = was;
                GUI.Label(new Rect(x + 13f, y, key.width - 13f, 20f), (off ? "- " : "") + legend[i].name);
            }

            var e = Event.current;
            if (e.type == EventType.Repaint) highlighted = under;
            if (e.rawType == EventType.MouseUp) mapHeld = null;
            if (!area.Contains(e.mousePosition)) return;
            if (e.type == EventType.ScrollWheel)
            {
                mapZoom = e.delta.y > 0 != playerOptions.invertZoom ? Mathf.Max(1, mapZoom / 2) : Mathf.Min(16, mapZoom * 2);
                e.Use();
                return;
            }
            if ((e.type != EventType.MouseDown && e.type != EventType.MouseDrag) || e.button != 0) return;
            if (e.type == EventType.MouseDown) mapHeld = offset;
            // North is at the top of the picture, so screen height counts downwards.
            var at = e.mousePosition - area.position - offset;
            if (at.x >= 0f && at.y >= 0f && at.x < full.x && at.y < full.y)
                Look(new TileCoord((int)(at.x / scale), Mathf.Min(tiles.Height - 1, (int)(tiles.Height - at.y / scale))));
            e.Use();
        }

        /// <summary>The name over each town, leaving out those that would lie over another.</summary>
        private void DrawMapNames(Rect seen, System.Func<float, float, Vector2> onPicture)
        {
            mapNamed.Clear();
            foreach (var town in simulation.Towns)
            {
                var on = onPicture(town.Centre.X, town.Centre.Y);
                if (!seen.Contains(on)) continue;
                var size = mapText.CalcSize(new GUIContent(town.Name));
                var label = new Rect(on.x - size.x / 2f, on.y - size.y / 2f, size.x, size.y);
                if (mapNamed.Exists(other => other.Overlaps(label))) continue;
                mapNamed.Add(label);
                GUI.Label(label, town.Name, mapText);
            }
        }

        private readonly List<Rect> mapNamed = new List<Rect>();
        private int mapZoom = 1;
        private bool mapTowns = true;
        /// <summary>Where the picture lay when a drag on it began.</summary>
        private Vector2? mapHeld;
        private readonly HashSet<string> leftOut = new HashSet<string>();
        /// <summary>The kind of industry the pointer rests on in the legend, as in OpenTTD.</summary>
        private string highlighted;
        private bool paintedLit;
        private const float BlinkSeconds = 0.45f;

        /// <summary>The ground the main view shows, drawn as an outline.</summary>
        private void DrawViewOutline(Rect area, System.Func<float, float, Vector2> onPicture)
        {
            var view = Camera.main;
            var orbit = Orbit();
            if (view == null || orbit == null) return;
            var ground = new Plane(Vector3.up, orbit.Target);
            var corners = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                var ray = view.ViewportPointToRay(new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f, 0f));
                // A corner looking over the horizon is taken a long way off.
                var point = ray.GetPoint(ground.Raycast(ray, out float along) ? along : orbit.Distance * 4f);
                corners[i] = onPicture(point.x, point.z);
            }
            var was = GUI.color;
            GUI.color = Color.white;
            for (int i = 0; i < 4; i++)
            {
                Vector2 from = corners[i], to = corners[(i + 1) % 4];
                int dots = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / 2f), 1, 400);
                for (int d = 0; d <= dots; d++)
                {
                    var on = Vector2.Lerp(from, to, d / (float)dots);
                    if (area.Contains(on)) GUI.DrawTexture(new Rect(on.x - 1f, on.y - 1f, 2f, 2f), Texture2D.whiteTexture);
                }
            }
            GUI.color = was;
        }

        private static Color Shade(MapColour colour) => new Color32(colour.R, colour.G, colour.B, 255);

        private List<(MapColour colour, string name)> Legend()
        {
            var legend = new List<(MapColour, string)>();
            void Entry(int rgb, string name) => legend.Add((MapColour.Of(rgb), T(name)));
            switch (mapView)
            {
                case MapView.Terrain:
                    Entry(0x1C448C, "Water");
                    Entry(0x181818, "Road");
                    Entry(0xA8A8A8, "Railway track");
                    Entry(0x80C8FF, "Stations");
                    Entry(0x8C0000, "Houses");
                    Entry(0xB42C18, "Industries");
                    Entry(0xFFFFFF, "Vehicles");
                    // The shades of the land, low to high.
                    for (int level = 0; level <= 10; level += 2) legend.Add((Simulation.Contour(level), $"{T("Height")} {level}"));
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
                        Entry(0x40E040, "Room to spare");
                        Entry(0xF04030, "Full");
                        Entry(0xAAAAAA, "Not run yet");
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
            var hidden = Legend().FindAll(entry => leftOut.Contains(entry.name));
            var plain = MapColour.Of(0x5A964B);
            for (int i = 0; i < picture.Length; i++)
            {
                var shade = picture[i];
                if (hidden.Exists(entry => entry.colour.R == shade.R && entry.colour.G == shade.G && entry.colour.B == shade.B)) shade = plain;
                colours[i] = new Color32(shade.R, shade.G, shade.B, 255);
            }
            if (mapView == MapView.Industries && mapIndustry != null) PaintChosen(colours, map.width, TilesPerPoint);
            if (paintedLit) PaintHighlighted(colours, map.width, TilesPerPoint);
            map.SetPixels32(colours);
            map.Apply();
            if (mapView == MapView.CargoFlow) flows = simulation.Flows(localCompany);
        }

        /// <summary>The id of the industry type the industry map is narrowed to, or null for all.</summary>
        private string mapIndustry;
        /// <summary>Whether it then shows that industry's whole chain.</summary>
        private bool mapWholeChain;

        /// <summary>The industries picked out: one, its chain, or all.</summary>
        private List<IndustryType> ShownIndustries()
        {
            var all = new List<IndustryType>(simulation.Cargo.Content.industries);
            if (mapIndustry == null) return all;
            var wanted = mapWholeChain ? IndustryChain.Of(simulation.Cargo.Content).Around(mapIndustry) : new HashSet<string> { mapIndustry };
            return all.FindAll(industry => wanted.Contains(industry.id));
        }

        /// <summary>Opens the map, or brings it forward, showing one industry or its chain.</summary>
        private void ShowIndustriesOnMap(string id, bool wholeChain)
        {
            mapView = MapView.Industries;
            mapIndustry = id;
            mapWholeChain = wholeChain;
            leftOut.Clear();
            mapDrawn = 0f;
            Open(Window.Map);
        }

        /// <summary>
        /// The button with the links of a chain, under the views: with it on, the industry picked
        /// out in the legend is shown with all that supply it and take from it.
        /// </summary>
        private void DrawChainSwitch(Rect button)
        {
            var area = new Rect(button.x, button.y, MapButtons, MapRow + 4f);
            var words = new GUIContent("", T("Industry chains: Ctrl+click an industry below to see only it, with this on its whole chain"));
            bool on = GUI.Toggle(area, mapWholeChain, words, GUI.skin.button);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(area.center.x - 10f, area.center.y - 5f, 20f, 10f), ChainLinks);
            if (on == mapWholeChain) return;
            mapWholeChain = on;
            mapDrawn = 0f;
        }

        private Texture2D chainLinks;

        /// <summary>Two links of a chain, one through the other.</summary>
        private Texture2D ChainLinks => chainLinks != null ? chainLinks : chainLinks = Picture(20, 10, (x, y) =>
        {
            bool Link(int left) => x >= left && x < left + 12 && y >= 1 && y < 9
                && (x < left + 2 || x >= left + 10 || y < 3 || y >= 7)
                // The corners are rounded off.
                && !((x == left || x == left + 11) && (y == 1 || y == 8));
            return Link(0) || Link(8) ? Ink : new Color32(0, 0, 0, 0);
        });

        private void PressLegend(int entry, string name)
        {
            mapDrawn = 0f;
            bool industries = mapView == MapView.Industries;
            // Ctrl+click leaves only that industry, and again brings back the rest.
            if (industries && (Event.current.control || Event.current.command))
            {
                var id = simulation.Cargo.Content.industries[entry].id;
                mapIndustry = mapIndustry == id ? null : id;
                leftOut.Clear();
            }
            // A plain click ends that, and otherwise takes a colour out or puts it back.
            else if (industries && mapIndustry != null) mapIndustry = null;
            else if (!leftOut.Remove(name)) leftOut.Add(name);
        }

        /// <summary>Paints over the industries not asked for, and marks those asked for a little larger.</summary>
        private void PaintChosen(Color32[] colours, int width, int step)
        {
            var shown = ShownIndustries();
            var plain = MapColour.Of(0x5A964B);
            int height = colours.Length / width;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var industry in simulation.Cargo.Industries)
                {
                    bool wanted = shown.Contains(industry.Type);
                    if (wanted != (pass == 1)) continue;
                    var colour = wanted ? Simulation.IndustryColour(industry.Type) : plain;
                    if (wanted && leftOut.Contains(T(industry.Type.name))) colour = plain;
                    int around = wanted ? 1 : 0;
                    foreach (var cell in industry.Cells)
                    {
                        for (int dy = -around; dy <= around; dy++)
                        {
                            for (int dx = -around; dx <= around; dx++)
                            {
                                int x = cell.X / step + dx, y = cell.Y / step + dy;
                                if (x >= 0 && y >= 0 && x < width && y < height) colours[y * width + x] = new Color32(colour.R, colour.G, colour.B, 255);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>Every industry of one kind in white, a little larger than it is so that it is found.</summary>
        private void PaintHighlighted(Color32[] colours, int width, int step)
        {
            int height = colours.Length / width;
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Type.name != highlighted) continue;
                foreach (var cell in industry.Cells)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x = cell.X / step + dx, y = cell.Y / step + dy;
                            if (x >= 0 && y >= 0 && x < width && y < height) colours[y * width + x] = new Color32(255, 255, 255, 255);
                        }
                    }
                }
            }
        }

        /// <summary>A line for each leg vehicles run, thicker the more they carry and redder the fuller they are.</summary>
        private void DrawFlows(Rect area)
        {
            int most = MostCarried(flows);
            float scale = area.width / simulation.Map.Width;
            Vector2 Point(TileCoord tile) => new Vector2(area.x + (tile.X + 0.5f) * scale, area.yMax - (tile.Y + 0.5f) * scale);

            var was = GUI.color;
            foreach (var link in flows)
            {
                Vector2 from = Point(link.From), along = Point(link.To) - from;
                float width = FlowWidth(link, most);
                GUI.color = FlowColour(link);
                // A row of small squares stays inside the scrolled window, where a turned picture would not.
                int dots = Mathf.CeilToInt(along.magnitude / (width / 2f));
                for (int d = 0; d <= dots; d++) Dot(from + along * (d / (float)Mathf.Max(1, dots)), width);
            }
            GUI.color = was;
        }
    }
}
