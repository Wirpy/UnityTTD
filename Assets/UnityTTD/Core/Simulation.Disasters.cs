using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A submarine cruising the sea. It does no harm.</summary>
    public class Submarine
    {
        public TileCoord From;
        public TileCoord To;
        /// <summary>How far it is from From to To, 0 to 1.</summary>
        public float Progress;
        public int HeadingX;
        public int HeadingY;
        public float DaysLeft;
        public bool Big;
    }

    /// <summary>
    /// The disasters of OpenTTD, in the same years. Most happen at once, with a news message;
    /// a crashed zeppelin lies on its airport for a while, and submarines cruise about harmlessly.
    /// Off unless switched on.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>How long a wrecked industry takes to get going again.</summary>
        private const int RebuildingMonths = 6;
        private const int SubsidenceTiles = 30;
        /// <summary>How long a crashed zeppelin lies on the runway.</summary>
        private const int ZeppelinDays = 180;
        /// <summary>Vehicles this close to the big UFO break down.</summary>
        private const int BigUfoReach = 12;
        private const int BigUfoBreakdownTicks = 480;
        private const int SubmarineDays = 120;
        /// <summary>Game days a submarine takes to cross a tile.</summary>
        private const float SubmarineDaysPerTile = 0.43f;

        private readonly List<Submarine> submarines = new List<Submarine>();
        public IReadOnlyList<Submarine> Submarines => submarines;

        private GameRandom disasterRandom;
        private int daysToDisaster;

        private void StartDisasters()
        {
            disasterRandom = new GameRandom(unchecked(Settings.seed * 131 + 9));
            daysToDisaster = NextDisasterDelay();
            submarines.Clear();
        }

        private int NextDisasterDelay() => 730 + disasterRandom.Next(512);

        private void StepDisasterDay()
        {
            ClearWreckage();
            if (--daysToDisaster > 0) return;
            daysToDisaster = NextDisasterDelay();
            if (!Settings.disasters) return;

            int year = Calendar.Date.Year;
            var possible = new List<Action>();
            if (year >= 1930 && year < 1955) possible.Add(ZeppelinCrash);
            if (year >= 1940 && year < 1970) possible.Add(UfoWrecksARoadVehicle);
            if (year >= 1960 && year < 1990) possible.Add(() => AirRaid("airplane", "A fighter jet has bombed the {0}."));
            if (year >= 1970 && year < 2000) possible.Add(() => AirRaid("helicopter", "A helicopter gunship has attacked the {0}."));
            if (year >= 2000 && year < 2100) possible.Add(BigUfoLands);
            if (year >= 1940 && year < 1965) possible.Add(() => SubmarineSurfaces(false));
            if (year >= 1975 && year < 2010) possible.Add(() => SubmarineSurfaces(true));
            if (year >= 1950 && year < 1985) possible.Add(MineSubsidence);
            if (possible.Count > 0) possible[disasterRandom.Next(possible.Count)]();
        }

        private void UfoWrecksARoadVehicle()
        {
            int count = buses.Count + trucks.Count;
            if (count == 0) return;
            int pick = disasterRandom.Next(count);
            bool bus = pick < buses.Count;
            var wrecked = bus ? (RoadVehicle)buses[pick] : trucks[pick - buses.Count];
            wrecked.GetSegment(out var at, out _, out _);
            Saw(SightKind.SmallUfo, at);
            Explode(wrecked);
            if (bus) buses.RemoveAt(pick);
            else trucks.RemoveAt(pick - buses.Count);
            Cargo.Announce($"A small UFO has destroyed a {(bus ? "bus" : "truck")}.", NewsKind.Accident, at);
        }

        private Industry PickIndustry(string disaster)
        {
            var found = new List<Industry>();
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Type.disaster == disaster) found.Add(industry);
            }
            return found.Count == 0 ? null : found[disasterRandom.Next(found.Count)];
        }

        private void AirRaid(string kind, string news)
        {
            var target = PickIndustry(kind);
            if (target == null) return;
            target.Wreck(RebuildingMonths);
            Saw(kind == "airplane" ? SightKind.Jet : SightKind.Gunship, target.Tile);
            int cell = 0;
            foreach (var tile in target.Cells)
            {
                // Not so many that they hide one another.
                if (cell++ % 3 == 0) Explode(tile);
            }
            Cargo.Announce(string.Format(news, target.Type.name.ToLowerInvariant()), NewsKind.Accident, target.Tile);
        }

        /// <summary>The ground gives way in a line from a mine, taking track and houses with it.</summary>
        private void MineSubsidence()
        {
            var mine = PickIndustry("subsidence");
            if (mine == null) return;
            var direction = Track.Sides[disasterRandom.Next(Track.Sides.Length)];
            var tile = mine.Tile;
            bool houses = false;
            for (int i = 0; i < SubsidenceTiles && Map.Contains(tile); i++, tile = Track.Next(tile, direction))
            {
                if (Map[tile] == TileType.House)
                {
                    PullDownHouse(tile);
                    houses = true;
                }
                else if (CanCollapse(tile)) CollapseTrack(tile);
                else continue;
                changedTiles.Add(tile);
            }
            if (houses) UpdateHousesInReach();
            Cargo.Announce($"The ground has subsided at the {mine.Type.name.ToLowerInvariant()}.", NewsKind.Accident, mine.Tile);
        }

        private void PullDownHouse(TileCoord tile)
        {
            NearestTown(tile).Houses--;
            Map[tile] = TileType.Grass;
        }

        private void CollapseTrack(TileCoord tile)
        {
            Map.SetTrack(tile, TrackPieces.None);
            Map.SetOwner(tile, Nobody);
            signals.Remove(tile);
            secondSignals.Remove(tile);
            if (Map[tile] == TileType.Rail) Map[tile] = TileType.Grass;
        }

        /// <summary>Plain track with no train on it. Stations, curves and bridges hold.</summary>
        private bool CanCollapse(TileCoord tile) =>
            Map.TrackAt(tile) != TrackPieces.None && Map.SpanAt(tile) == null && GroundStationAt(tile) == null
            && !Map.HasTram(tile) && !IsDepot(tile) && !OnCurve(tile) && !trains.Exists(t => t.Uses(tile));

        /// <summary>Crashes on an airfield or city airport, closing its runway. With neither, it just flies past.</summary>
        internal void ZeppelinCrash()
        {
            var airport = airports.Find(x => x.Type.Id == "small" || x.Type.Id == "city");
            if (airport == null)
            {
                Saw(SightKind.Zeppelin, Map.Width / 2f, Map.Height / 2f);
                return;
            }
            Saw(SightKind.Zeppelin, airport.Corner.X + 1.5f, airport.Corner.Y + 0.5f);
            airport.ClosedDays = ZeppelinDays;
            Explode(airport.Corner.X + 1.2f, airport.Corner.Y + 0.5f);
            Explode(airport.Corner.X + 2.1f, airport.Corner.Y + 0.6f, large: false);
            changedTiles.Add(airport.Tile);
            Post(NewsKind.Accident, $"A zeppelin has crashed at {airport.Town.Name} airport and blocks the runway.", airport.Tile);
        }

        private void ClearWreckage()
        {
            foreach (var airport in airports)
            {
                if (airport.ClosedDays > 0 && --airport.ClosedDays == 0) changedTiles.Add(airport.Tile);
            }
        }

        /// <summary>
        /// Lands by a train of a player's. Vehicles around it break down, and the air force blows
        /// it up, taking the houses, trees and empty track close by.
        /// </summary>
        internal void BigUfoLands()
        {
            var targets = new List<TileCoord>();
            foreach (var train in trains)
            {
                if (companies[train.Owner].Computer || train.State == TrainState.InDepot || train.Path.Count == 0) continue;
                var leg = train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))];
                if (leg.OnGround && Map[leg.Tile] == TileType.Rail && !IsDepot(leg.Tile)) targets.Add(leg.Tile);
            }
            if (targets.Count == 0) return;
            var landing = targets[disasterRandom.Next(targets.Count)];

            float seconds = BigUfoBreakdownTicks * CargoNetwork.TickSeconds;
            foreach (var vehicle in RoadVehicles)
            {
                vehicle.GetSegment(out var from, out _, out _);
                if (from.ManhattanDistance(landing) <= BigUfoReach) vehicle.Break(seconds);
            }
            foreach (var train in trains)
            {
                if (train.State == TrainState.InDepot || train.Path.Count == 0) continue;
                var leg = train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))];
                if (leg.Tile.ManhattanDistance(landing) <= BigUfoReach) train.Upkeep.Break(seconds);
            }

            Saw(SightKind.LargeUfo, landing);
            Explode(landing);
            Explode(landing.X - 1.5f, landing.Y - 1.5f, large: false);
            Explode(landing.X + 2.5f, landing.Y + 1.5f, large: false);
            bool houses = false;
            for (int y = -3; y < 3; y++)
            {
                for (int x = -3; x < 3; x++)
                {
                    var tile = landing.Offset(x, y);
                    if (!Map.Contains(tile)) continue;
                    if (Map[tile] == TileType.House)
                    {
                        PullDownHouse(tile);
                        houses = true;
                    }
                    else if (Map[tile] == TileType.Trees) Map[tile] = TileType.Grass;
                    else if (Map[tile] == TileType.Rail && CanCollapse(tile) && !companies[Math.Max(0, Map.OwnerAt(tile))].Computer) CollapseTrack(tile);
                    else continue;
                    changedTiles.Add(tile);
                }
            }
            if (houses) UpdateHousesInReach();
            Post(NewsKind.Accident, $"A large UFO has landed near {NearestTown(landing).Name} and been destroyed by the air force.", landing);
        }

        /// <summary>Comes in from the top or bottom edge of the map, if there is sea where it tries.</summary>
        internal void SubmarineSurfaces(bool big)
        {
            int x = disasterRandom.Next(Map.Width);
            bool far = disasterRandom.Next(2) == 0;
            var tile = new TileCoord(x, far ? Map.Height - 1 : 0);
            if (Map[tile] != TileType.Water) return;
            submarines.Add(new Submarine { From = tile, To = tile, HeadingY = far ? -1 : 1, DaysLeft = SubmarineDays, Big = big });
        }

        private void StepSubmarines()
        {
            for (int i = submarines.Count - 1; i >= 0; i--)
            {
                var boat = submarines[i];
                float days = StepSeconds / Settings.daySeconds;
                boat.DaysLeft -= days;
                if (boat.DaysLeft <= 0f)
                {
                    submarines.RemoveAt(i);
                    continue;
                }
                boat.Progress += days / SubmarineDaysPerTile;
                if (boat.Progress < 1f) continue;
                boat.Progress -= 1f;
                boat.From = boat.To;
                var ahead = boat.From.Offset(boat.HeadingX, boat.HeadingY);
                if (Map.Contains(ahead) && Map[ahead] == TileType.Water && disasterRandom.Next(90) != 0) boat.To = ahead;
                else
                {
                    // Turn a quarter, one way or the other, and try again.
                    int turn = disasterRandom.Next(2) == 0 ? 1 : -1;
                    (boat.HeadingX, boat.HeadingY) = (-turn * boat.HeadingY, turn * boat.HeadingX);
                }
            }
        }
    }
}
