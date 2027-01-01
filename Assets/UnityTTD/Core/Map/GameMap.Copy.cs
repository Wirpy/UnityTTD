using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public partial class GameMap
    {
        /// <summary>Forgets all that is not in the arrays, which are about to be written over.</summary>
        private void Empty()
        {
            foreach (int corner in buildingCorners)
            {
                var building = buildings[corner];
                if (building == null) continue;
                for (int dy = 0; dy < building.Depth; dy++)
                {
                    for (int dx = 0; dx < building.Width; dx++) buildings[corner + dy * Width + dx] = null;
                }
            }
            buildingCorners.Clear();
            changedTiles.Clear();
            changedHouses.Clear();
            roadRoutes.Clear();
            StopPenalty = null;
            houseTiles.Clear();
            trackTiles.Clear();
            houseYears.Clear();
            roadWorks.Clear();
            saplings.Clear();
            species.Clear();
            bays.Clear();
            oneWay.Clear();
            foundations.Clear();
            ramps.Clear();
            spans.Clear();
            ends.Clear();
            layers.Clear();
            freeTrack.Clear();
            freeRoad.Clear();
        }

        /// <summary>
        /// The same map again, sharing nothing that can change. It is copied field by field, since
        /// writing a large map out and reading it back takes a second or more. A test fails when a
        /// field is added here and not copied. What is only remembered, or only for the view, is
        /// left empty.
        /// </summary>
        /// <param name="spare">An old copy that nothing uses any more, to save making new arrays.</param>
        internal GameMap Copy(GameMap spare = null)
        {
            var copy = spare != null && spare.Width == Width && spare.Height == Height ? spare : new GameMap(Width, Height);
            if (copy == spare) copy.Empty();
            copy.BuildYear = BuildYear;
            Array.Copy(tiles, copy.tiles, tiles.Length);
            Array.Copy(track, copy.track, track.Length);
            Array.Copy(railTypes, copy.railTypes, railTypes.Length);
            Array.Copy(owner, copy.owner, owner.Length);
            Array.Copy(roadOwner, copy.roadOwner, roadOwner.Length);
            Array.Copy(heights, copy.heights, heights.Length);
            Array.Copy(tram, copy.tram, tram.Length);
            Array.Copy(canal, copy.canal, canal.Length);
            Array.Copy(tramOwner, copy.tramOwner, tramOwner.Length);
            Array.Copy(cover, copy.cover, cover.Length);

            // A building goes on getting older, and every tile of it must lead to the same one.
            foreach (int corner in buildingCorners)
            {
                var old = buildings[corner];
                var building = new Building(old.Tile, old.Kind, old.Width, old.Depth, old.Age) { Rebuilt = old.Rebuilt };
                copy.buildingCorners.Add(corner);
                for (int dy = 0; dy < old.Depth; dy++)
                {
                    for (int dx = 0; dx < old.Width; dx++) copy.buildings[corner + dy * Width + dx] = building;
                }
            }

            copy.houseTiles.UnionWith(houseTiles);
            copy.trackTiles.UnionWith(trackTiles);
            foreach (var pair in houseYears) copy.houseYears.Add(pair.Key, pair.Value);
            foreach (var pair in roadWorks) copy.roadWorks.Add(pair.Key, pair.Value);
            foreach (var pair in saplings) copy.saplings.Add(pair.Key, pair.Value);
            foreach (var pair in species) copy.species.Add(pair.Key, pair.Value);
            foreach (var pair in bays) copy.bays.Add(pair.Key, pair.Value);
            foreach (var pair in oneWay) copy.oneWay.Add(pair.Key, pair.Value);
            copy.foundations.UnionWith(foundations);
            foreach (var pair in ramps) copy.ramps.Add(pair.Key, pair.Value);

            // A bridge can be rebuilt as another kind, and both its ends must lead to the same one.
            foreach (var old in spans)
            {
                var span = new Span(old.A, old.B, old.Tunnel, old.Road, old.Level, old.Bridge, old.Water);
                copy.spans.Add(span);
                copy.ends.Add(span.A, span);
                copy.ends.Add(span.B, span);
            }
            foreach (var pair in layers) copy.layers.Add(pair.Key, new List<TileLayer>(pair.Value));

            foreach (var pair in freeTrack)
            {
                copy.freeTrack.Add(pair.Key, pair.Value.ConvertAll(free =>
                    new FreeTrack(free.Tile, free.Piece, free.HeightA, free.HeightB, free.RailType, free.Owner) { Signal = free.Signal }));
            }
            foreach (var pair in freeRoad)
            {
                copy.freeRoad.Add(pair.Key, pair.Value.ConvertAll(free =>
                    new FreeRoad(free.Tile, free.Piece, free.HeightA, free.HeightB, free.Owner) { Tram = free.Tram, TramOwner = free.TramOwner }));
            }
            return copy;
        }
    }
}
