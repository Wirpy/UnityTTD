using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The cargo flow drawn over the main view, from station to station.</summary>
    public partial class GameRunner
    {
        private static readonly Color32 EmptyFlow = new Color32(64, 224, 64, 255);
        private static readonly Color32 FullFlow = new Color32(240, 64, 48, 255);
        private static readonly Color32 UnusedFlow = new Color32(170, 170, 170, 255);
        /// <summary>The most squares one line is drawn with, however long it is on screen.</summary>
        private const int MostDots = 400;

        private bool flowsOnMainMap;
        private List<FlowLink> mainFlows = new List<FlowLink>();
        private float mainFlowsRead;

        /// <summary>Green with room to spare, through to red when what runs there is full; grey before anything has run.</summary>
        private static Color FlowColour(FlowLink link) =>
            link.Room == 0 ? (Color)UnusedFlow : Color.Lerp(EmptyFlow, FullFlow, link.Carried / (float)link.Room);

        /// <summary>Thicker the more is carried.</summary>
        private static float FlowWidth(FlowLink link, int most) => 2f + 4f * link.Carried / most;

        private static int MostCarried(List<FlowLink> links)
        {
            int most = 1;
            foreach (var link in links) most = Mathf.Max(most, link.Carried);
            return most;
        }

        private void DrawMainFlows()
        {
            if (!flowsOnMainMap || Event.current.type != EventType.Repaint) return;
            if (Time.unscaledTime - mainFlowsRead > 1f)
            {
                mainFlowsRead = Time.unscaledTime;
                mainFlows = simulation.Flows(localCompany);
            }

            int most = MostCarried(mainFlows);
            var was = GUI.color;
            var screen = new Rect(0f, 0f, ScreenW, ScreenH);
            foreach (var link in mainFlows)
            {
                if (!OnScreen(link.From, out var from) | !OnScreen(link.To, out var to)) continue;
                if (Mathf.Max(from.x, to.x) < screen.xMin || Mathf.Min(from.x, to.x) > screen.xMax
                    || Mathf.Max(from.y, to.y) < screen.yMin || Mathf.Min(from.y, to.y) > screen.yMax) continue;
                float width = FlowWidth(link, most);
                var colour = FlowColour(link);
                // Let the land show through.
                colour.a = 0.8f;
                GUI.color = colour;
                int dots = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / (width / 2f)), 1, MostDots);
                for (int d = 0; d <= dots; d++)
                {
                    var at = Vector2.Lerp(from, to, d / (float)dots);
                    if (screen.Contains(at) && !OverBars(new Rect(at.x, at.y, 1f, 1f))) Dot(at, width);
                }
            }
            GUI.color = was;
        }

        /// <summary>Where the middle of a tile is in the interface; false when it is behind the camera.</summary>
        private bool OnScreen(TileCoord tile, out Vector2 point)
        {
            var place = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
            var seen = Camera.main.WorldToScreenPoint(place + Vector3.up * (world.GroundHeight(place) + 0.3f));
            point = new Vector2(seen.x / uiScale, (Screen.height - seen.y) / uiScale);
            return seen.z > 0f;
        }
    }
}
