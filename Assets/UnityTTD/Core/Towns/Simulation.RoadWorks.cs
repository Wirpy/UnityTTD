namespace UnityTTD.Core
{
    /// <summary>
    /// The road works a company can pay a town for. While they last, streets near the centre are
    /// dug up now and then. Vehicles go round a dug up tile, or wait at it if there is no other way.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Streets closer than this to the town centre are dug up.</summary>
        private const int RoadWorkReach = 8;
        /// <summary>Each day a street tile is dug up with a chance of one in this many.</summary>
        private const int RoadWorkChance = 138;
        private const int RoadWorkDays = 55;

        private void StepRoadWorksDay()
        {
            if (Map.roadWorks.Count > 0)
            {
                foreach (var tile in new System.Collections.Generic.List<TileCoord>(Map.roadWorks.Keys))
                {
                    if (--Map.roadWorks[tile] > 0 && Map[tile] == TileType.Road) continue;
                    Map.roadWorks.Remove(tile);
                    changedTiles.Add(tile);
                }
            }

            foreach (var town in Towns)
            {
                if (town.RoadWorkMonths == 0) continue;
                for (int y = -RoadWorkReach; y <= RoadWorkReach; y++)
                {
                    for (int x = -RoadWorkReach; x <= RoadWorkReach; x++)
                    {
                        var tile = town.Centre.Offset(x, y);
                        if (System.Math.Abs(x) + System.Math.Abs(y) >= RoadWorkReach || !Map.Contains(tile)) continue;
                        if (!CanDigUp(tile, town) || management.Next(RoadWorkChance) != 0) continue;
                        Map.roadWorks[tile] = RoadWorkDays;
                        changedTiles.Add(tile);
                        foreach (var vehicle in RoadVehicles) vehicle.Reroute(tile);
                    }
                }
            }
        }

        /// <summary>A flat stretch or junction of the town's own street with nothing on it.</summary>
        private bool CanDigUp(TileCoord tile, Town town)
        {
            if (Map[tile] != TileType.Road || Map.HasRoadWorks(tile) || !townRoads.TryGetValue(tile, out var owner) || owner != town) return false;
            if (!Map.IsFlat(tile) || Map.SpanAt(tile) != null || Map.TrackAt(tile) != TrackPieces.None || Map.HasTram(tile)) return false;
            if (StopAt(tile) != null || TruckStopAt(tile) != null || IsRoadWaypoint(tile)) return false;
            int links = 0;
            foreach (var _ in Map.RoadLinks(tile)) links++;
            if (links < 2) return false;
            foreach (var vehicle in RoadVehicles)
            {
                vehicle.GetSegment(out var from, out var to, out _);
                if (from.Equals(tile) || to.Equals(tile)) return false;
            }
            return true;
        }
    }
}
