using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Opening things by clicking them on the map, as in OpenTTD: vehicles, the names of towns,
    /// stations and signs, and stations, depots, industries and headquarters themselves. Only the
    /// Look tool opens things; with any other, a click does what the tool does.
    /// </summary>
    public partial class GameRunner
    {
        private enum Subject { Vehicle, Town, Station, TruckStop, Depot, Industry, Headquarters, Tile, Place }

        // What the information window being drawn is about.
        private Subject subject => current.Subject;
        private TileCoord subjectTile => current.Tile;
        private int subjectId => current.Id;

        private bool LooksAtThings => tool == Tool.Look && placing == null && !simulation.Editing;

        /// <summary>A name written on the map, and what clicking it does.</summary>
        private struct MapSign
        {
            public Rect Area;
            public string Text;
            public Action Open;
            /// <summary>The owner's colour for the board of a station.</summary>
            public Color? Board;
            /// <summary>For words written straight on the map, over a shadow, with no board.</summary>
            public GUIStyle Plain, Shadow;
        }

        private static GUIStyle SignStyle() => nameStyle;

        /// <summary>The most town names looked at for one frame.</summary>
        private const int MostTownNames = 120;

        /// <summary>
        /// The towns named in the last frame. They need less room to be named again than the
        /// others, so that a name just touching another does not blink as the camera moves.
        /// </summary>
        private HashSet<int> townsNamed = new HashSet<int>(), townsNamedNow = new HashSet<int>();
        /// <summary>The room a name needs about it to be written where it was not before.</summary>
        private const float NewNameClearance = 8f;

        private readonly List<MapSign> signsNow = new List<MapSign>();
        private int signsFrame = -1;
        private Simulation signsOf;
        /// <summary>How big each name is in each style, as measuring words is slow.</summary>
        private readonly Dictionary<(string, GUIStyle), Vector2> signSizes = new Dictionary<(string, GUIStyle), Vector2>();

        /// <summary>
        /// The names in view, worked out once a frame: the interface is gone through several times
        /// in each, and there can be well over a thousand towns to look at.
        /// </summary>
        private List<MapSign> SignsNow()
        {
            if (signsFrame == Time.frameCount && signsOf == simulation) return signsNow;
            signsFrame = Time.frameCount;
            signsOf = simulation;
            signsNow.Clear();
            signsNow.AddRange(MapSigns());
            return signsNow;
        }

        private Vector2 SignSize(string text, GUIStyle style)
        {
            if (!signSizes.TryGetValue((text, style), out var size))
            {
                // Populations change, so old words pile up.
                if (signSizes.Count > 4000) signSizes.Clear();
                signSizes.Add((text, style), size = style.CalcSize(new GUIContent(text)));
            }
            return size;
        }

        /// <summary>Whether a point of the screen is in view, or near enough for a name there to reach into it.</summary>
        private bool NearScreen(Vector3 point)
        {
            float margin = 300f * uiScale;
            return point.z > 0f && point.x > -margin && point.x < Screen.width + margin
                && point.y > -margin && point.y < Screen.height + margin;
        }

        /// <summary>
        /// Every name in view, those that win a click last: player signs, then towns, then stations,
        /// which is the order OpenTTD picks them in.
        /// </summary>
        private IEnumerable<MapSign> MapSigns()
        {
            var style = SignStyle();
            if (see[SeeKind.Signs] == SeeMode.Hidden) yield break;

            var camera = Camera.main;
            // Built at the point on screen over or under a place on the map.
            Vector3 Seen(TileCoord tile, float above)
            {
                var place = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
                return camera.WorldToScreenPoint(place + Vector3.up * (world.GroundHeight(place) + above));
            }

            MapSign? At(TileCoord tile, float above, bool below, string text, Action open, GUIStyle written = null)
            {
                var point = Seen(tile, above);
                if (!NearScreen(point)) return null;
                var size = SignSize(text, written ?? style);
                float y = (Screen.height - point.y) / uiScale + (below ? 6f : -size.y);
                var area = new Rect(point.x / uiScale - size.x / 2f, y, size.x, size.y);
                if (OverBars(area)) return null;
                return new MapSign { Area = area, Text = text, Open = open };
            }

            bool Wanted(int owner) => playerOptions.rivalSigns || owner == localCompany || owner < 0;

            foreach (var sign in simulation.Signs)
            {
                if (!Wanted(sign.Owner)) continue;
                var tile = sign.Tile;
                var shown = At(tile, 0.3f, false, sign.Text, () => ClickWithSignTool(tile));
                if (shown.HasValue) yield return Owned(shown.Value, sign.Owner);
            }
            if (playerOptions.townNames)
            {
                foreach (var name in TownSigns()) yield return name;
            }

            // Far names are smaller. Unless all are asked for, the farthest are left out, and
            // where two would lie on top of each other only the larger town's is written.
            List<MapSign> TownSigns()
            {
                var orbit = Orbit();
                float looking = Mathf.Max(40f, orbit != null ? orbit.Distance : 0f);
                float small = looking * 1.6f, gone = Mathf.Max(120f, looking * 2.5f);
                bool all = playerOptions.allTownNames;
                var inView = new List<(float Depth, int Index)>();
                for (int i = 0; i < simulation.Towns.Count; i++)
                {
                    var point = Seen(simulation.Towns[i].Centre, 1.6f);
                    // One already named is let a little farther off before it is left out.
                    float farthest = all ? float.MaxValue : townsNamed.Contains(i) ? gone * 1.1f : gone;
                    if (NearScreen(point) && point.z < farthest) inView.Add((point.z, i));
                }
                // From high up a large map has over a thousand towns in view, far more than can be
                // read: the largest are the ones named.
                inView.Sort((a, b) =>
                {
                    int larger = simulation.Towns[b.Index].Population.CompareTo(simulation.Towns[a.Index].Population);
                    return larger != 0 ? larger : a.Index.CompareTo(b.Index);
                });
                if (!all && inView.Count > MostTownNames) inView.RemoveRange(MostTownNames, inView.Count - MostTownNames);
                townsNamedNow.Clear();
                var kept = new List<(float Depth, MapSign Sign)>();
                foreach (var (depth, index) in inView)
                {
                    var town = simulation.Towns[index];
                    bool named = townsNamed.Contains(index);
                    // The smaller writing likewise comes a little later to one written large.
                    var written = depth > (named ? small * 1.05f : small) ? townFar : townNear;
                    var text = $"{town.Name} ({town.Population.ToString("N0", CultureInfo.InvariantCulture)})";
                    var shown = At(town.Centre, 1.6f, false, text, () => OpenInfo(Subject.Town, default, index), written);
                    if (!shown.HasValue) continue;
                    var sign = shown.Value;
                    var room = sign.Area;
                    if (!named)
                    {
                        room.min -= Vector2.one * NewNameClearance;
                        room.max += Vector2.one * NewNameClearance;
                    }
                    if (!all && kept.Exists(k => k.Sign.Area.Overlaps(room))) continue;
                    sign.Plain = written;
                    sign.Shadow = written == townFar ? townFarShadow : townNearShadow;
                    kept.Add((depth, sign));
                    townsNamedNow.Add(index);
                }
                (townsNamed, townsNamedNow) = (townsNamedNow, townsNamed);
                // The nearest last, so that it wins a click.
                kept.Sort((a, b) => b.Depth.CompareTo(a.Depth));
                return kept.ConvertAll(k => k.Sign);
            }

            foreach (var tile in WaypointsAndBuoys())
            {
                if (!playerOptions.waypointNames) break;
                if (!Wanted(simulation.Map.OwnerAt(tile))) continue;
                var at = tile;
                var shown = At(tile, 0f, true, simulation.PlaceNameAt(tile), () => OpenInfo(Subject.Place, at));
                if (shown.HasValue) yield return Boarded(shown.Value, tile);
            }
            if (!playerOptions.stationNames) yield break;
            var names = simulation.NameStations();
            var stations = new List<Station>(simulation.Stations);
            foreach (var station in stations)
            {
                if (!Wanted(station.Owner)) continue;
                var tile = station.Tile;
                // Putting a name together is wasted on one that is out of view.
                if (!NearScreen(Seen(simulation.NamePlaceOf(tile), 0f))) continue;
                var icons = station is RailStation ? TrainIcon : station is Dock ? ShipIcon : station is Airport ? PlaneIcon : BusIcon;
                var shown = At(simulation.NamePlaceOf(tile), 0f, true, Iconed(icons, names.Of(station)), () => OpenInfo(Subject.Station, tile));
                if (shown.HasValue) yield return Owned(shown.Value, station.Owner);
            }
            var withCargo = new HashSet<object>();
            foreach (var station in stations)
            {
                if (station is RailStation rail) withCargo.Add(rail.Cargo.Whole);
                else if (station is HubStation hub) withCargo.Add(hub.Cargo.Whole);
            }
            foreach (var stop in simulation.TruckStops)
            {
                if (!Wanted(stop.Owner)) continue;
                // One built beside a train station, dock or airport goes by that station's name.
                if (withCargo.Contains(stop.Cargo.Whole)) continue;
                var tile = stop.Tile;
                if (!NearScreen(Seen(simulation.NamePlaceOf(tile), 0f))) continue;
                var shown = At(simulation.NamePlaceOf(tile), 0f, true, Iconed(LorryIcon, names.Of(stop)), () => OpenInfo(Subject.TruckStop, tile));
                if (shown.HasValue) yield return Owned(shown.Value, stop.Owner);
            }
        }

        // OpenTTD's little pictures, where its font has them.
        private const string TrainIcon = "\uE2B4", LorryIcon = "\uE2B5", BusIcon = "\uE2B6", PlaneIcon = "\uE2B7", ShipIcon = "\uE2B8";

        private string Iconed(string icon, string name) => playerOptions.pixelFont ? $"{name} {icon}" : name;

        private MapSign Boarded(MapSign sign, TileCoord tile) => Owned(sign, simulation.Map.OwnerAt(tile));

        private MapSign Owned(MapSign sign, int owner)
        {
            if (owner >= 0 && owner < simulation.Companies.Count)
                sign.Board = WorldView.CompanyColours[(int)simulation.Companies[owner].Colour];
            return sign;
        }

        /// <summary>Farther from the camera than this, a vehicle is too small to make out.</summary>
        private const float VehicleDotsBeyond = 450f;

        /// <summary>Each vehicle far off is marked with a dot in its owner's colour, as it would not be seen.</summary>
        private void DrawFarVehicles()
        {
            var camera = Camera.main;
            if (!world.Streamed || camera == null) return;
            var eye = camera.transform.position;
            float size = 3f, edge = 1f;
            var was = GUI.color;
            foreach (var (at, owner) in world.VehiclePlaces())
            {
                if ((at - eye).sqrMagnitude < VehicleDotsBeyond * VehicleDotsBeyond) continue;
                var point = camera.WorldToScreenPoint(at);
                if (!NearScreen(point)) continue;
                var dot = new Rect(point.x / uiScale - size / 2f, (Screen.height - point.y) / uiScale - size / 2f, size, size);
                if (OverBars(dot)) continue;
                // A dark rim, so that a green or brown one is not lost in the land.
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(dot.x - edge, dot.y - edge, size + 2f * edge, size + 2f * edge), Texture2D.whiteTexture);
                GUI.color = owner >= 0 && owner < simulation.Companies.Count
                    ? WorldView.CompanyColours[(int)simulation.Companies[owner].Colour] : Color.white;
                GUI.DrawTexture(dot, Texture2D.whiteTexture);
            }
            GUI.color = was;
        }

        private void DrawMapSigns()
        {
            // Nothing here is a control, so there is only something to do when drawing.
            if (Event.current.type != EventType.Repaint) return;
            DrawFarVehicles();
            // Names take no clicks, so that building tools work through them.
            foreach (var sign in SignsNow())
            {
                if (sign.Plain != null)
                {
                    var under = sign.Area;
                    under.position += Vector2.one;
                    GUI.Label(under, sign.Text, sign.Shadow);
                    GUI.Label(sign.Area, sign.Text, sign.Plain);
                }
                else DrawBoard(sign.Area, sign.Text, sign.Board);
            }
        }

        /// <summary>Opens whatever was clicked: a name first, then a vehicle, then what is on the tile.</summary>
        private void OpenAt(Vector2 point)
        {
            CloseSign();
            Action open = null;
            foreach (var sign in SignsNow())
            {
                if (sign.Area.Contains(point)) open = sign.Open;
            }
            if (open != null)
            {
                open();
                sounds.Play(SoundId.Click);
                return;
            }

            var vehicle = world.VehicleAt(Camera.main, new Vector2(point.x * uiScale, Screen.height - point.y * uiScale));
            if (vehicle != null) ClickVehicle(vehicle);
            else
            {
                if (!TileUnder(point, out var tile)) return;
                if (IsWaypointOrBuoy(tile))
                {
                    OpenInfo(Subject.Place, tile);
                    sounds.Play(SoundId.Click);
                    return;
                }
                switch (simulation.ClickKindAt(tile))
                {
                    case ClickKind.Station: OpenInfo(Subject.Station, tile); break;
                    case ClickKind.TruckStop: OpenInfo(Subject.TruckStop, tile); break;
                    case ClickKind.Depot: OpenInfo(Subject.Depot, tile); break;
                    case ClickKind.Industry: OpenInfo(Subject.Industry, simulation.Cargo.At(tile).Tile); break;
                    case ClickKind.Headquarters: OpenInfo(Subject.Headquarters, tile, simulation.Map.OwnerAt(tile)); break;
                    default: return;
                }
            }
            sounds.Play(SoundId.Click);
        }

        private void OpenInfo(Subject what, TileCoord tile, int id = 0)
        {
            Open(what == Subject.Vehicle ? Window.Vehicle : what == Subject.Depot ? Window.Depot : Window.Info, what, tile, id);
        }

        private IVehicle SubjectVehicle() => VehicleOf(subjectId);

        private Industry SubjectIndustry()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Tile.Equals(subjectTile)) return industry;
            }
            return null;
        }

        private string InfoTitle()
        {
            switch (subject)
            {
                case Subject.Vehicle:
                    var vehicle = SubjectVehicle();
                    return vehicle == null ? "Vehicle" : $"{vehicle.Kind} {vehicle.Number}";
                case Subject.Town: return simulation.Towns[subjectId].Name;
                case Subject.Station:
                    var station = simulation.StationAt(subjectTile);
                    return station == null ? "Station" : simulation.StationName(station);
                case Subject.TruckStop:
                    var stop = simulation.TruckStopAt(subjectTile);
                    return stop == null ? "Truck stop" : simulation.TruckStopName(stop);
                case Subject.Depot:
                    var kind = simulation.DepotKindAt(subjectTile);
                    return !kind.HasValue ? "Depot" : kind == DepotKind.Hangar ? "Hangar" : simulation.PlaceNameAt(subjectTile);
                case Subject.Industry:
                    var named = SubjectIndustry();
                    return named == null ? "Industry" : IndustryName(named);
                case Subject.Tile: return "Land information";
                case Subject.Place:
                    var place = simulation.PlaceKindAt(subjectTile);
                    return place == NamedPlace.Buoy ? "Buoy" : "Waypoint";
                default: return "Headquarters";
            }
        }

        private void DrawInfo()
        {
            if (PlacePictured(current) != null) DrawPlacePicture();
            switch (subject)
            {
                case Subject.Town: DrawTown(subjectId); break;
                case Subject.Station:
                    var station = simulation.StationAt(subjectTile);
                    if (station == null) GUILayout.Label("That station is gone.");
                    else
                    {
                        DrawOwner(station.Owner);
                        DrawStation(station);
                        DrawReachButton(subjectTile);
                        DrawAirportClosure(station);
                        DrawCallerButtons(subjectTile, station.Owner);
                    }
                    break;
                case Subject.TruckStop:
                    var stop = simulation.TruckStopAt(subjectTile);
                    if (stop == null) GUILayout.Label("That truck stop is gone.");
                    else
                    {
                        DrawOwner(stop.Owner);
                        DrawTruckStop(stop);
                        DrawReachButton(subjectTile);
                        DrawCallerButtons(subjectTile, stop.Owner);
                    }
                    break;
                case Subject.Industry: DrawIndustryInfo(); break;
                case Subject.Headquarters: DrawHeadquartersInfo(); break;
                case Subject.Tile: DrawTileInfo(); break;
                case Subject.Place: DrawPlaceInfo(); break;
            }
        }

        private void DrawOwner(int company)
        {
            if (company != localCompany && company >= 0 && company < simulation.Companies.Count)
            {
                GUILayout.Label($"Belongs to {simulation.Companies[company].Name}.");
            }
        }

        /// <summary>As in OpenTTD, an industry goes by the nearest town and what it is.</summary>
        private string IndustryName(Industry industry)
        {
            var type = T(industry.Type.name);
            // English names are written as a title; a translation is left as it is.
            if (type == industry.Type.name) type = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(type);
            return simulation.Towns.Count == 0 ? type : $"{TownNear(industry.Tile)} {type}";
        }

        private void DrawIndustryInfo()
        {
            var industry = SubjectIndustry();
            if (industry == null)
            {
                GUILayout.Label("That industry has closed.");
                return;
            }
            if (industry.Closing) Shadowed(GUILayoutUtility.GetRect(100f, 18f, GUILayout.ExpandWidth(true)),
                T("The industry has announced imminent closure!"), new Color(1f, 0.85f, 0.2f), oneLine, false);
            // A line for each cargo, with its picture, as in OpenTTD.
            var accepts = industry.Type.accepts ?? new string[0];
            if (accepts.Length > 0) GUILayout.Label(T("Requires:"));
            foreach (var id in accepts) CargoLine(id, T(simulation.Cargo.Content.Cargo(id).name));

            var figures = industry.Figures;
            if (!string.IsNullOrEmpty(string.Join("", industry.Type.Outputs)))
            {
                GUILayout.Label(T("Production last month:"));
                if (figures.Months == 0) GUILayout.Label("Figures come at the end of the month.");
                else
                {
                    int column = Industry.Made;
                    foreach (var id in industry.Type.Outputs)
                    {
                        int made = figures.Last(column), carried = figures.Last(column + 1);
                        CargoLine(id, $"{made:N0} {CargoWord(id)} ({Mathf.Min(100, made == 0 ? 0 : carried * 100 / made)}% {T("transported")})");
                        column = Industry.MadeAlso;
                    }
                }
                if (simulation.Settings.setProduction && industry.Extracts)
                {
                    GUILayout.Label($"{industry.Rate} in each batch");
                    int rate = industry.Rate;
                    GUILayout.BeginHorizontal();
                    if (Small("Half")) rate = Math.Max(1, industry.Rate / 2);
                    if (Small("Less")) rate = Math.Max(1, industry.Rate - 1);
                    if (Small("More")) rate = Math.Min(255, industry.Rate + 1);
                    if (Small("Double")) rate = Math.Min(255, industry.Rate * 2);
                    GUILayout.EndHorizontal();
                    if (rate != industry.Rate) DoAsHost(new SandboxSetProductionCommand(industry.Tile, rate));
                }
            }
            if (accepts.Length > 0 && figures.Months > 0) GUILayout.Label($"Delivered here last month: {figures.Last(Industry.Delivered):N0}");
            if (industry.Wrecked) GUILayout.Label("Wrecked: it produces nothing for now.");

            // Across the bottom, as in OpenTTD.
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("Industry chain"), GUILayout.Height(24f), GUILayout.ExpandWidth(true)))
            {
                chainPick = industry.Type.id;
                Open(Window.Chain);
            }
            if (GUILayout.Button(T("Cargo graph"), GUILayout.Height(24f), GUILayout.ExpandWidth(true)))
                Open(Window.CargoHistory, Subject.Industry, industry.Tile);
            GUILayout.EndHorizontal();
        }

        private void DrawHeadquartersInfo()
        {
            if (simulation.Map[subjectTile] != TileType.Headquarters) GUILayout.Label("The headquarters has moved.");
            else if (subjectId == localCompany) DrawCompany();
            else
            {
                DrawOwner(subjectId);
                GUILayout.Label($"Company value: {Money(simulation.CompanyValue(simulation.Companies[subjectId]))}");
            }
        }
    }
}
