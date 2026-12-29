using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Works out what can be heard by comparing the game with how it was a moment ago, so the
    /// simulation itself knows nothing about sound. One watcher follows one game.
    /// </summary>
    public class SoundWatcher
    {
        private readonly Simulation simulation;
        private readonly Dictionary<RoadVehicle, (bool atStop, bool broken)> road =
            new Dictionary<RoadVehicle, (bool, bool)>();
        private readonly Dictionary<Train, TrainState> trains = new Dictionary<Train, TrainState>();
        private readonly HashSet<TileCoord> closed = new HashSet<TileCoord>();
        private readonly int company;
        private int year;
        private double income;
        private int news;
        private int blasts;
        private DateTime day;
        private readonly Random dice = new Random(3);
        private readonly Dictionary<Train, bool> inTunnel = new Dictionary<Train, bool>();
        private readonly HashSet<Train> wrecked = new HashSet<Train>();
        private readonly Dictionary<Ship, CraftState> ships = new Dictionary<Ship, CraftState>();
        private readonly Dictionary<Aircraft, FlightPhase> planes = new Dictionary<Aircraft, FlightPhase>();

        /// <summary>
        /// Says whether a place is near enough to the view to be heard. Null means everywhere is.
        /// It does not bear on departures from stops, income or news.
        /// </summary>
        public Func<float, float, bool> InView;

        /// <summary>The chance, in one in so many a game day, that an industry in view is heard.</summary>
        internal int IndustryOdds = 40;

        /// <param name="company">Whose money is listened to.</param>
        public SoundWatcher(Simulation simulation, int company = 0)
        {
            this.simulation = simulation;
            this.company = company;
            year = simulation.Companies[company].ThisYear.Year;
            day = simulation.Calendar.EconomyDate;
            blasts = simulation.BlastsMade;
            news = simulation.NewsPosted;
            Look(new List<SoundId>());
        }

        /// <summary>Adds what has happened since the last call, each sound once.</summary>
        public void Listen(ICollection<SoundId> heard)
        {
            var found = new List<SoundId>();
            Look(found);
            foreach (var sound in found)
            {
                if (!heard.Contains(sound)) heard.Add(sound);
            }
        }

        private void Look(List<SoundId> heard)
        {
            foreach (var bus in simulation.Buses) Watch(bus, SoundId.BusDeparture, heard);
            foreach (var truck in simulation.Trucks) Watch(truck, SoundId.TruckDeparture, heard);

            foreach (var train in simulation.Trains)
            {
                if (trains.TryGetValue(train, out var before) && train.State == TrainState.Running &&
                    (before == TrainState.InDepot || before == TrainState.Loading))
                {
                    heard.Add(Departure(train.Engine));
                }
                trains[train] = train.State;
                WatchTunnelAndCrash(train, heard);
            }

            WatchCrossings(heard);
            WatchMoney(heard);
            WatchShips(heard);
            WatchAircraft(heard);
            WatchBlasts(heard);
            WatchIndustries(heard);
            WatchNews(heard);
        }

        private static SoundId Departure(EngineType engine) =>
            engine.railType == RailType.Maglev ? SoundId.MaglevDeparture
            : engine.railType == RailType.Monorail ? SoundId.MonorailDeparture
            : engine.railType == RailType.Electric ? SoundId.ElectricDeparture
            : engine.name.Contains("Steam") ? SoundId.SteamDeparture
            : SoundId.DieselDeparture;

        private bool Near(float x, float y) => InView == null || InView(x, y);

        /// <summary>As in OpenTTD, only steam engines whistle going into a tunnel.</summary>
        private void WatchTunnelAndCrash(Train train, List<SoundId> heard)
        {
            bool seen = train.GetCar(0, out var leg, out _);
            bool inside = seen && leg.Span != null && leg.Span.Tunnel;
            if (inside && inTunnel.TryGetValue(train, out bool was) && !was && Departure(train.Engine) == SoundId.SteamDeparture
                && Near(leg.Tile.X + 0.5f, leg.Tile.Y + 0.5f))
            {
                heard.Add(SoundId.Tunnel);
            }
            inTunnel[train] = inside;

            if (train.State != TrainState.Crashed) return;
            if (wrecked.Add(train) && seen && Near(leg.Tile.X + 0.5f, leg.Tile.Y + 0.5f)) heard.Add(SoundId.TrainCrash);
        }

        private void WatchShips(List<SoundId> heard)
        {
            foreach (var ship in simulation.Ships)
            {
                if (ships.TryGetValue(ship, out var before) && before == CraftState.AtStation && ship.State == CraftState.Moving
                    && Near(ship.Tile.X + 0.5f, ship.Tile.Y + 0.5f))
                {
                    heard.Add(ship.CargoId == null ? SoundId.FerryHorn : SoundId.CargoShipHorn);
                }
                ships[ship] = ship.State;
            }
        }

        private void WatchAircraft(List<SoundId> heard)
        {
            foreach (var plane in simulation.Aircraft)
            {
                var now = plane.Phase;
                if (planes.TryGetValue(plane, out var before) && before != now && Near(plane.X, plane.Y))
                {
                    if (now == FlightPhase.TakingOff)
                    {
                        heard.Add(plane.Type.helicopter ? SoundId.HelicopterTakeoff
                            : plane.Type.jet ? SoundId.JetTakeoff : SoundId.PropellerTakeoff);
                    }
                    else if (now == FlightPhase.Crashed) heard.Add(SoundId.Explosion);
                    else if (before == FlightPhase.Landing && now == FlightPhase.Rolling) heard.Add(SoundId.Touchdown);
                }
                planes[plane] = now;
            }
        }

        private void WatchBlasts(List<SoundId> heard)
        {
            if (simulation.BlastsMade == blasts) return;
            blasts = simulation.BlastsMade;
            // A train crash has a sound of its own.
            if (!heard.Contains(SoundId.TrainCrash) && Near(simulation.LastBlast.X, simulation.LastBlast.Y)) heard.Add(SoundId.Explosion);
        }

        /// <summary>Now and then an industry in view is heard at work, or a farm's animals.</summary>
        private void WatchIndustries(List<SoundId> heard)
        {
            if (simulation.Calendar.EconomyDate == day) return;
            day = simulation.Calendar.EconomyDate;
            foreach (var industry in simulation.Cargo.Industries)
            {
                SoundId sound;
                switch (industry.Type.id)
                {
                    case "factory": sound = SoundId.FactoryWhistle; break;
                    case "coal_mine":
                    case "iron_mine": sound = SoundId.MineHeadgear; break;
                    case "power_station": sound = SoundId.PowerSpark; break;
                    case "sawmill": sound = SoundId.Sawmill; break;
                    case "farm": sound = SoundId.Sheep; break;
                    default: continue;
                }
                if (industry.Wrecked || !Near(industry.Tile.X + industry.Width / 2f, industry.Tile.Y + industry.Depth / 2f)) continue;
                if (dice.Next(IndustryOdds) != 0) continue;
                if (sound == SoundId.Sheep) sound = new[] { SoundId.Sheep, SoundId.Cow, SoundId.Horse }[dice.Next(3)];
                heard.Add(sound);
                // One at a time is plenty.
                return;
            }
        }

        /// <summary>Applause for a station's first arrival, and a chime for other news of this company.</summary>
        private void WatchNews(List<SoundId> heard)
        {
            var items = simulation.News;
            for (int i = Math.Max(0, items.Count - (simulation.NewsPosted - news)); i < items.Count; i++)
            {
                if (items[i].Company != Simulation.Nobody && items[i].Company != company) continue;
                var sound = items[i].Kind == NewsKind.Station ? SoundId.Applause : SoundId.News;
                if (!heard.Contains(sound)) heard.Add(sound);
            }
            news = simulation.NewsPosted;
        }

        private void Watch(RoadVehicle vehicle, SoundId departure, List<SoundId> heard)
        {
            bool atStop = vehicle.AtStop && !vehicle.BrokenDown;

            if (road.TryGetValue(vehicle, out var before))
            {
                if (before.atStop && !vehicle.Stopped) heard.Add(departure);
                // It has left the stop once it moves, a step after it stops being busy there.
                else if (before.atStop) atStop = true;
                if (!before.broken && vehicle.BrokenDown) heard.Add(SoundId.Breakdown);
            }
            road[vehicle] = (atStop, vehicle.BrokenDown);
        }

        private void WatchCrossings(List<SoundId> heard)
        {
            if (simulation.Trains.Count == 0 && closed.Count == 0) return;
            var map = simulation.Map;
            foreach (var tile in map.TrackTiles)
            {
                if (!map.IsCrossing(tile)) continue;
                if (!simulation.CrossingClosed(tile)) closed.Remove(tile);
                else if (closed.Add(tile)) heard.Add(SoundId.Crossing);
            }
        }

        private void WatchMoney(List<SoundId> heard)
        {
            var books = simulation.Companies[company].Years;
            var current = simulation.Companies[company].ThisYear;
            if (current.Year != year)
            {
                // Judge the year just ended against the one before it, or against breaking even.
                if (books.Count > 1)
                {
                    double last = books[books.Count - 2].Total;
                    double earlier = books.Count > 2 ? books[books.Count - 3].Total : 0;
                    heard.Add(last > earlier ? SoundId.GoodYear : SoundId.BadYear);
                }
                year = current.Year;
                income = 0;
            }

            double now = current[FinanceCategory.TransportIncome];
            if (now > income) heard.Add(SoundId.Cash);
            income = now;
        }
    }
}
