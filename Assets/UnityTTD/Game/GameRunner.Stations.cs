using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Joining and naming stations.</summary>
    public partial class GameRunner
    {
        private TileCoord? joinFrom;

        /// <summary>Picks up joining with a station just built, as Ctrl+build does in OpenTTD.</summary>
        private void JoinDistant(TileCoord built)
        {
            PickTool(Tool.JoinStations);
            joinFrom = built;
            message = T("Now click the station it is to be part of.");
        }
        private TileCoord? renamingStation;
        private string stationName = "";

        /// <summary>The side of a tile nearest to where it was clicked, which a bay opens onto if it can.</summary>
        private Side SideClicked(TileCoord tile)
        {
            float x = lastHit.x - tile.X - 0.5f, y = lastHit.z - tile.Y - 0.5f;
            if (Mathf.Abs(x) > Mathf.Abs(y)) return x > 0f ? Side.East : Side.West;
            return y > 0f ? Side.North : Side.South;
        }

        private void PickStationToJoin(TileCoord tile)
        {
            if (simulation.StopAt(tile) == null && simulation.TruckStopAt(tile) == null && simulation.RailStationAt(tile) == null
                && simulation.DockAt(tile) == null && simulation.AirportAt(tile) == null)
            {
                message = "Click a station.";
            }
            else if (!joinFrom.HasValue)
            {
                joinFrom = tile;
                message = "Now click the station it is to be part of.";
            }
            else
            {
                Do(new JoinStationsCommand(joinFrom.Value, tile), joined =>
                {
                    PlayResult(joined, SoundId.Click);
                    message = joined.Error ?? "The two are now one station.";
                });
                joinFrom = null;
            }
        }

        private void DrawRenameButton(TileCoord tile, string name)
        {
            if (Small("Move name")) MoveStationName(tile);
            if (!Small("Rename")) return;
            renamingStation = tile;
            stationName = name;
        }

        /// <summary>The field under a station's line, while it is being renamed.</summary>
        private void DrawRenameField(TileCoord tile)
        {
            if (!renamingStation.HasValue || !renamingStation.Value.Equals(tile)) return;
            GUILayout.BeginHorizontal();
            bool enter = EnterIn("station name");
            stationName = TextBox("station name", stationName, Simulation.MaxStationNameLength);
            if (Small("Save name") | enter)
            {
                Do(new RenameStationCommand(tile, stationName), r => Report(r, "Renamed."));
                renamingStation = null;
            }
            if (Small("Cancel")) renamingStation = null;
            GUILayout.EndHorizontal();
        }
    }
}
