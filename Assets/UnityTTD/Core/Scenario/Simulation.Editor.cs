using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The scenario editor. While editing, time stands still, building is free and no council
    /// objects. A scenario is a game saved in that state; StartPlaying turns it into a game.
    /// </summary>
    public partial class Simulation
    {
        public const int FirstStartYear = 1920;
        public const int LastStartYear = 2050;
        private const int MaxGoals = 8;

        public bool Editing => Settings.editing;

        private CommandResult NotEditing => CommandResult.Fail("That is only done in the scenario editor.");

        /// <summary>Begins a game on the edited map, with a new company and nothing yet earned.</summary>
        public void StartPlaying()
        {
            Settings.editing = false;
            companies.Clear();
            signs.Clear();
            acting = AddCompany("Company 1");
            foreach (var town in Towns) town.ResetRatings();
            // Streets of towns founded in the editor stay theirs.
            foreach (var tile in new List<TileCoord>(townRoads.Keys))
            {
                if (Map[tile] != TileType.Road) townRoads.Remove(tile);
            }
            StartTowns();
            StartLandscape();
            StartEconomy();
            StartDisasters();
            StartGoals();
            StartRivals();
            wantedIndustries = Cargo.Industries.Count;
            UpdateHousesInReach();
            StartScripts();
        }

        /// <summary>Puts water on open, level ground, or takes it away.</summary>
        internal CommandResult EditWater(TileCoord tile, bool water)
        {
            if (!Editing) return NotEditing;
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (water)
            {
                if (type != TileType.Grass && type != TileType.Trees || Map.LayersAt(tile).Count > 0) return CommandResult.Fail("Water needs open ground.");
                if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            }
            else if (type != TileType.Water || Map.LayersAt(tile).Count > 0) return CommandResult.Fail("There is no open water there.");
            Map[tile] = water ? TileType.Water : TileType.Grass;
            changedTiles.Add(tile);
            return CommandResult.Success;
        }

        /// <summary>Puts a house on open, level ground, for the nearest town.</summary>
        internal CommandResult EditHouse(TileCoord tile)
        {
            if (!Editing) return NotEditing;
            if (!Map.Contains(tile) || Map[tile] != TileType.Grass && Map[tile] != TileType.Trees || Map.LayersAt(tile).Count > 0)
            {
                return CommandResult.Fail("A house needs open ground.");
            }
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            Map[tile] = TileType.House;
            NearestTown(tile).Houses++;
            changedTiles.Add(tile);
            UpdateHousesInReach();
            return CommandResult.Success;
        }

        /// <summary>Builds an industry with its corner on this tile, in the first of its shapes that fits.</summary>
        internal CommandResult EditIndustry(string id, TileCoord tile)
        {
            if (!Editing) return NotEditing;
            var type = Array.Find(Cargo.Content.industries, t => t.id == id);
            if (type == null) return CommandResult.Fail("There is no such industry.");
            foreach (var text in type.shapes)
            {
                var shape = IndustryShape.Parse(text);
                if (shape == null || !shape.TrueForAll(cell => FitsIndustry(tile.Offset(cell.X, cell.Y)))) continue;
                foreach (var cell in shape)
                {
                    Map[tile.Offset(cell.X, cell.Y)] = TileType.Industry;
                    changedTiles.Add(tile.Offset(cell.X, cell.Y));
                }
                Cargo.Add(type, tile, shape);
                return CommandResult.Success;
            }
            return CommandResult.Fail($"There is not room for a {type.name.ToLowerInvariant()} there.");
        }

        private bool FitsIndustry(TileCoord tile) =>
            Map.Contains(tile) && (Map[tile] == TileType.Grass || Map[tile] == TileType.Trees) && Map.IsFlat(tile) && Map.LayersAt(tile).Count == 0;

        internal CommandResult EditRemoveIndustry(TileCoord tile)
        {
            if (!Editing) return NotEditing;
            return RemoveIndustry(tile);
        }

        /// <summary>Takes down an industry, leaving grass, or open water where it stood at sea.</summary>
        private CommandResult RemoveIndustry(TileCoord tile)
        {
            var industry = Map.Contains(tile) ? Cargo.At(tile) : null;
            if (industry == null || Map[tile] != TileType.Industry) return CommandResult.Fail("There is no industry there.");
            // An oil rig takes its dock with it.
            if (industry.Type.id == OilRig && !RemoveRigDock(industry)) return CommandResult.Fail("Something is using the oil rig's dock.");
            foreach (var cell in industry.Cells)
            {
                Map[cell] = industry.Type.place == "sea" ? TileType.Water : TileType.Grass;
                changedTiles.Add(cell);
            }
            Cargo.Remove(industry);
            return CommandResult.Success;
        }

        internal CommandResult EditStartYear(int year)
        {
            if (!Editing) return NotEditing;
            if (year < FirstStartYear || year > LastStartYear) return CommandResult.Fail($"A game can start from {FirstStartYear} to {LastStartYear}.");
            Settings.startYear = year;
            Calendar = new Calendar(year, Settings.daySeconds);
            Map.BuildYear = year;
            return CommandResult.Success;
        }

        internal CommandResult EditAddGoal(string kind, int target, int beforeYear)
        {
            if (!Editing) return NotEditing;
            if (Array.IndexOf(Goal.Kinds, kind) < 0 || target <= 0) return CommandResult.Fail("A goal needs a kind and a number above 0.");
            if (beforeYear != 0 && beforeYear <= Settings.startYear) return CommandResult.Fail("The year must be after the game starts.");
            if (Settings.goals.Length >= MaxGoals) return CommandResult.Fail($"A scenario can have {MaxGoals} goals.");
            var goals = new List<Goal>(Settings.goals) { new Goal { kind = kind, target = target, beforeYear = beforeYear } };
            Settings.goals = goals.ToArray();
            StartGoals();
            return CommandResult.Success;
        }

        internal CommandResult EditClearGoals()
        {
            if (!Editing) return NotEditing;
            Settings.goals = new Goal[0];
            StartGoals();
            return CommandResult.Success;
        }
    }
}
