using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The window of the query tool: what a tile is and who owns it.</summary>
    public partial class GameRunner
    {
        private void DrawTileInfo()
        {
            var report = simulation.ReportOn(current.Tile);
            if (report == null) return;
            GUILayout.Label($"{T("Tile")} {report.Tile.X}, {report.Tile.Y}: {T(report.What)}");
            Figure("Owner", T(report.Owner));
            Figure("Local authority", report.Authority);
            Figure("Council", T(report.CouncilRating));
            Figure("Height", report.Flat ? report.Height.ToString() : $"{report.Height} ({T("slope")})");
            var industry = simulation.Cargo.At(current.Tile);
            if (industry != null)
            {
                if (Small("Open industry")) OpenInfo(Subject.Industry, industry.Tile);
            }
            if (report.Accepts.Count > 0) GUILayout.Label($"{T("Accepts")}: {Names(report.Accepts)}");
            if (report.Supplies.Count > 0) GUILayout.Label($"{T("Supplies")}: {Names(report.Supplies)}");
        }

        private static string Names(IEnumerable<string> english)
        {
            var names = new List<string>();
            foreach (var name in english) names.Add(T(name).ToLowerInvariant());
            return string.Join(", ", names);
        }
    }
}
