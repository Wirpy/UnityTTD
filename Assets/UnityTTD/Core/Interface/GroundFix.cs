using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The levelling that would let a refused line of track be built, found by trying it on copies
    /// of the game.
    /// </summary>
    public sealed class GroundFix
    {
        /// <summary>Tiles to level and the height for each, in order.</summary>
        public readonly List<(TileCoord tile, int height)> Levels = new List<(TileCoord, int)>();
        /// <summary>What the levelling and the track cost together.</summary>
        public double Cost { get; private set; }
        /// <summary>Why no levelling helps, or null.</summary>
        public string Error { get; private set; }
        public bool Ok => Error == null && Levels.Count > 0;

        private const int MostTiles = 12;

        /// <summary>Looks for a way round a refusal. The game given is only read.</summary>
        public static GroundFix Find(Simulation game, Command build, int company)
        {
            var fix = new GroundFix();
            var (result, cost, trial) = Try(game, fix.Levels, build, company);
            while (!result.Ok)
            {
                fix.Error = result.Error;
                if (!(result.At is TileCoord at) || !Simulation.GroundRefuses(result.Error) || fix.Levels.Count >= MostTiles) return fix;

                bool further = false;
                foreach (int height in Heights(trial, at))
                {
                    fix.Levels.Add((at, height));
                    var next = Try(game, fix.Levels, build, company);
                    // Good if it goes through, or gets as far as another tile.
                    if (next.result.Ok || next.result.At is TileCoord other && !other.Equals(at) && !fix.Levels.Exists(l => l.tile.Equals(other)))
                    {
                        (result, cost, trial) = next;
                        further = true;
                        break;
                    }
                    fix.Levels.RemoveAt(fix.Levels.Count - 1);
                }
                if (!further) return fix;
            }
            fix.Error = null;
            fix.Cost = cost;
            return fix;
        }

        /// <summary>The heights worth levelling a tile to: those of the track beside it first.</summary>
        private static List<int> Heights(Simulation game, TileCoord at)
        {
            var map = game.Map;
            var heights = new List<int>();
            void Offer(int height)
            {
                if (height >= 0 && height <= GameMap.MaxHeight && !heights.Contains(height)) heights.Add(height);
            }
            foreach (var next in map.Neighbours(at))
            {
                if (map.TrackAt(next) != TrackPieces.None || map[next] == TileType.Road) Offer(map.TileHeight(next));
            }
            int low = map.TileHeight(at);
            Offer(low);
            Offer(low + 1);
            Offer(low - 1);
            return heights;
        }

        private static (CommandResult result, double cost, Simulation trial) Try(Simulation game, List<(TileCoord tile, int height)> levels, Command build, int company)
        {
            var trial = game.Copy();
            var payer = trial.Companies[company];
            payer.Earn(1e12, FinanceCategory.Other);
            double before = payer.Money;
            foreach (var (tile, height) in levels)
            {
                // What will not level shows in the build that follows.
                trial.Execute(new LevelLandCommand(tile, tile, height) { Company = company });
            }
            build.Company = company;
            var result = trial.Execute(build);
            // A line of road counts as built if any of it is, but here all of it is wanted.
            if (result.Ok && build is BuildRoadLineCommand road && !road.Left.Ok) result = road.Left;
            return (result, before - payer.Money, trial);
        }
    }
}
