using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The window that shows who makes what and who takes it.</summary>
    public partial class GameRunner
    {
        private const float ChainBoxWidth = 120f, ChainBoxHeight = 36f, ChainGapX = 90f, ChainGapY = 14f;
        /// <summary>The id of the industry type whose links are picked out, or null.</summary>
        private string chainPick;

        private void DrawChain()
        {
            var chain = IndustryChain.Of(simulation.Cargo.Content);
            if (chain.Nodes.Count == 0)
            {
                GUILayout.Label(T("No industries."));
                return;
            }
            GUILayout.Label(T("Click a box to see what goes in and out of it."));

            // Always there, so that picking a box does not move the boxes.
            bool enabled = GUI.enabled;
            GUILayout.BeginHorizontal();
            GUI.enabled = enabled && chainPick != null && chainPick != IndustryChain.TownId;
            if (GUILayout.Button(T("Show this industry on the map"), GUILayout.ExpandWidth(false))) ShowIndustriesOnMap(chainPick, false);
            GUI.enabled = enabled && chainPick != null;
            if (GUILayout.Button(T("Show its whole chain on the map"), GUILayout.ExpandWidth(false))) ShowIndustriesOnMap(chainPick, true);
            GUILayout.EndHorizontal();
            GUI.enabled = enabled;

            var space = GUILayoutUtility.GetRect(chain.Columns * (ChainBoxWidth + ChainGapX), chain.Rows * (ChainBoxHeight + ChainGapY),
                GUILayout.ExpandWidth(false));
            Rect Box(IndustryChain.Node node) => new Rect(space.x + node.Column * (ChainBoxWidth + ChainGapX),
                space.y + node.Row * (ChainBoxHeight + ChainGapY), ChainBoxWidth, ChainBoxHeight);

            // The picked links are drawn last, on top of the others.
            var was = GUI.color;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var link in chain.Links)
                {
                    bool picked = link.From.Id == chainPick || link.To.Id == chainPick;
                    if (picked != (pass == 1)) continue;
                    GUI.color = picked ? Color.yellow : new Color(1f, 1f, 1f, chainPick == null ? 0.35f : 0.12f);
                    var from = Box(link.From);
                    var to = Box(link.To);
                    float start = from.xMax, end = to.x, turn = end - ChainGapX / 2f;
                    Line(new Vector2(start, from.center.y), new Vector2(turn, from.center.y));
                    Line(new Vector2(turn, from.center.y), new Vector2(turn, to.center.y));
                    Line(new Vector2(turn, to.center.y), new Vector2(end, to.center.y));
                }
            }
            GUI.color = was;

            foreach (var node in chain.Nodes)
            {
                string mark = node.Id == chainPick ? "> " : "";
                if (GUI.Button(Box(node), mark + T(node.Name))) chainPick = chainPick == node.Id ? null : node.Id;
            }

            if (chainPick == null) return;
            var lines = new List<string>();
            foreach (var link in chain.Links)
            {
                if (link.From.Id != chainPick && link.To.Id != chainPick) continue;
                lines.Add($"{T(link.From.Name)} → {T(simulation.Cargo.Content.Cargo(link.Cargo).name)} → {T(link.To.Name)}");
            }
            foreach (var line in lines) GUILayout.Label(line);
        }

        /// <summary>A level or upright line.</summary>
        private static void Line(Vector2 a, Vector2 b) => GUI.DrawTexture(
            new Rect(Mathf.Min(a.x, b.x) - 1f, Mathf.Min(a.y, b.y) - 1f, Mathf.Abs(a.x - b.x) + 2f, Mathf.Abs(a.y - b.y) + 2f), Texture2D.whiteTexture);
    }
}
