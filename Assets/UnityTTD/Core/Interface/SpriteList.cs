using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnityTTD.Core
{
    /// <summary>Where a picture is on its sheet, from the top left, and how OpenGFX places it.</summary>
    public struct SpriteRect
    {
        public int X, Y, Width, Height;
        /// <summary>From the spot it belongs to, to its top left corner, in pixels to the right and down.</summary>
        public int OffsetX, OffsetY;
    }

    /// <summary>The lists that tools/gfx/interface.py writes beside its two sheets of pictures.</summary>
    public static class SpriteList
    {
        public static Dictionary<string, SpriteRect> Parse(string text)
        {
            var found = new Dictionary<string, SpriteRect>();
            foreach (var line in text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(' ');
                if (parts.Length != 7) continue;
                int Number(int i) => int.Parse(parts[i], CultureInfo.InvariantCulture);
                found[parts[0]] = new SpriteRect
                {
                    X = Number(1), Y = Number(2), Width = Number(3), Height = Number(4), OffsetX = Number(5), OffsetY = Number(6),
                };
            }
            return found;
        }

        /// <summary>The name of an effect's frame in the list, such as "steam:0".</summary>
        public static string Frame(EffectKind kind, int frame)
        {
            string name = kind == EffectKind.ExplosionLarge ? "explosion_large" : kind == EffectKind.ExplosionSmall ? "explosion_small"
                : kind == EffectKind.CrashSmoke ? "crash_smoke" : kind.ToString().ToLowerInvariant();
            return name + ":" + frame.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The icon of each tool, in the order the game lists them.</summary>
        public static readonly string[] ToolIcons =
        {
            "look", "road", "remove", "bus_stop", "bus", "rail", "station", "signal", "rail_depot", "train", "truck_stop", "truck",
            "road_depot", "curve", "raise", "lower", "road_bridge", "rail_bridge", "road_tunnel", "rail_tunnel", "waypoint",
            "one_way", "convert", "orders", "tramway", "tram_depot", "tram", "canal", "lock", "dock", "ship_depot", "buoy", "ship",
            "airport", "aircraft", "level", "trees", "buy_land", "sign", "headquarters", "query", "join", "aqueduct", "demolish", "water",
            "house", "industry",
        };

        /// <summary>The icons of the main toolbar and the title screen.</summary>
        public static readonly string[] ToolbarIcons =
        {
            "pause", "fast", "menu", "save", "map", "towns", "subsidies", "stations", "finances", "companies", "graphs",
            "industries", "train", "road_vehicles", "ship", "aircraft", "zoom_in", "zoom_out", "build_rail", "build_road",
            "build_tram", "build_water", "build_air", "landscaping", "music", "news", "query",
        };
    }
}
