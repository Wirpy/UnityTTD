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

        /// <param name="company">Whose money is listened to.</param>
        public SoundWatcher(Simulation simulation, int company = 0)
        {
            this.simulation = simulation;
            this.company = company;
            year = simulation.Companies[company].ThisYear.Year;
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
            foreach (var bus in simulation.Buses) Watch(bus, bus.From.Tile, bus.To.Tile, SoundId.BusDeparture, heard);
            foreach (var truck in simulation.Trucks) Watch(truck, truck.From.Tile, truck.To.Tile, SoundId.TruckDeparture, heard);

            foreach (var train in simulation.Trains)
            {
                if (trains.TryGetValue(train, out var before) && train.State == TrainState.Running &&
                    (before == TrainState.InDepot || before == TrainState.Loading))
                {
                    heard.Add(train.Engine.name.Contains("Steam") ? SoundId.SteamDeparture : SoundId.DieselDeparture);
                }
                trains[train] = train.State;
            }

            WatchCrossings(heard);
            WatchMoney(heard);

            var items = simulation.Cargo.News;
            if (items.Count > news) heard.Add(SoundId.News);
            news = items.Count;
        }

        private void Watch(RoadVehicle vehicle, TileCoord from, TileCoord to, SoundId departure, List<SoundId> heard)
        {
            vehicle.GetSegment(out var here, out var next, out var fraction);
            bool atEnd = (fraction < 0.01f && (here.Equals(from) || here.Equals(to))) ||
                         (fraction > 0.99f && (next.Equals(from) || next.Equals(to)));
            bool atStop = vehicle.Stopped && !vehicle.BrokenDown && atEnd;

            if (road.TryGetValue(vehicle, out var before))
            {
                if (before.atStop && !vehicle.Stopped) heard.Add(departure);
                if (!before.broken && vehicle.BrokenDown) heard.Add(SoundId.Breakdown);
            }
            road[vehicle] = (atStop, vehicle.BrokenDown);
        }

        private void WatchCrossings(List<SoundId> heard)
        {
            if (simulation.Trains.Count == 0 && closed.Count == 0) return;
            var map = simulation.Map;
            for (int y = 0; y < map.Size; y++)
            {
                for (int x = 0; x < map.Size; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (map.TrackAt(tile) == TrackPieces.None || map[tile] != TileType.Road) continue;
                    if (!simulation.CrossingClosed(tile)) closed.Remove(tile);
                    else if (closed.Add(tile)) heard.Add(SoundId.Crossing);
                }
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
