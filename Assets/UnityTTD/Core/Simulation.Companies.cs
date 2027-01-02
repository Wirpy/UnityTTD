using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Companies, what each owns, and running player commands. As in OpenTTD, a company may only
    /// change what it owns, trains only run on their company's track, and road vehicles drive on
    /// any road.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>The owner of what belongs to no company, such as town streets.</summary>
        public const int Nobody = -1;
        public const int MaxCompanies = 15;

        private readonly List<Company> companies = new List<Company>();
        /// <summary>The company whose command or vehicle is being worked on.</summary>
        private Company acting;
        private int nextVehicleId = 1;

        public IReadOnlyList<Company> Companies => companies;

        /// <summary>
        /// Inside a command, the company doing it; otherwise the first one. Anything on screen
        /// should use Companies[the player's company] instead.
        /// </summary>
        public Company Company => acting;

        /// <summary>Does what a player asked. All player changes to a game go through here.</summary>
        public CommandResult Execute(Command command)
        {
            if (command == null || command.Company < 0 || command.Company >= companies.Count) return CommandResult.Fail("There is no such company.");
            if (Editing && !command.AllowedInEditor) return CommandResult.Fail("That cannot be done in the scenario editor.");
            if (companies[command.Company].Closed && !command.AllowedWhenClosed) return CommandResult.Fail("That company has closed.");
            var before = acting;
            acting = companies[command.Company];
            try
            {
                // Stops and signals change a tile's look without changing the map.
                TileCoord? place = null;
                foreach (var field in command.GetType().GetFields())
                {
                    var value = field.GetValue(command);
                    if (value is List<TileCoord> along && along.Count > 0) place = along[along.Count - 1];
                    if (!(value is TileCoord tile) || !Map.Contains(tile)) continue;
                    Map.changedTiles.Add(tile);
                    place = tile;
                }
                double had = acting.Money;
                var result = command.Run(this);
                ForgetPlaceNames();
                if (result.Ok && place.HasValue && acting.Money < had) Paid?.Invoke(new Payment(acting.Id, place.Value, acting.Money - had));
                TopUpSandbox();
                return result;
            }
            finally
            {
                acting = before;
            }
        }

        /// <summary>
        /// Which tiles of a refused command stand in its way, tried out on this game, which must be
        /// a copy kept for nothing else.
        /// </summary>
        internal IReadOnlyList<TileCoord> Trouble(Command command)
        {
            if (command.Company < 0 || command.Company >= companies.Count) return null;
            var before = acting;
            acting = companies[command.Company];
            try
            {
                return command.Trouble(this);
            }
            finally
            {
                acting = before;
            }
        }

        /// <summary>Lays what it can of some track, and returns the tiles that would not take theirs.</summary>
        internal List<TileCoord> TroubleAlong(IReadOnlyList<TileCoord> tiles, IReadOnlyList<TrackPieces> pieces, RailType rail)
        {
            var bad = new List<TileCoord>();
            for (int i = 0; i < tiles.Count; i++)
            {
                if (Map.Contains(tiles[i]) && (Map.TrackAt(tiles[i]) & pieces[i]) != 0) continue;
                if ((i == 0 || i == tiles.Count - 1) && tiles.Count > 1 && IsDepot(tiles[i])) continue;
                if (!BuildRail(tiles[i], pieces[i], rail).Ok) bad.Add(tiles[i]);
            }
            return bad;
        }

        /// <summary>Starts another company, with the same money and loan as the first had.</summary>
        internal CommandResult FoundCompany(string name)
        {
            if (companies.Count >= MaxCompanies) return CommandResult.Fail($"There can be {MaxCompanies} companies at most.");
            AddCompany(string.IsNullOrWhiteSpace(name) ? $"Company {companies.Count + 1}" : name.Trim());
            return CommandResult.Success;
        }

        private Company AddCompany(string name)
        {
            var company = new Company(Settings.startMoney, Settings.startLoan, Calendar.EconomyDate.Year) { Id = companies.Count, Name = name, FoundedAs = name, Autorenew = Settings.autorenew,
                RenewMonthsBefore = Settings.autorenewMonthsBefore, RenewMoney = Settings.autorenewMoney };
            // Each new company gets a colour nobody has yet.
            foreach (CompanyColour colour in new[]
            {
                CompanyColour.DarkBlue, CompanyColour.Red, CompanyColour.Green, CompanyColour.Yellow, CompanyColour.Purple,
                CompanyColour.Orange, CompanyColour.LightBlue, CompanyColour.White, CompanyColour.Pink, CompanyColour.DarkGreen,
                CompanyColour.Brown, CompanyColour.Cream, CompanyColour.Mauve, CompanyColour.Grey, CompanyColour.PaleGreen,
            })
            {
                if (companies.Exists(c => c.Colour == colour)) continue;
                company.Colour = colour;
                break;
            }
            companies.Add(company);
            return company;
        }

        internal Train TrainWithId(int id) => trains.Find(t => t.Id == id);
        internal RoadVehicle RoadVehicleWithId(int id) => (RoadVehicle)buses.Find(b => b.Id == id) ?? (RoadVehicle)trucks.Find(t => t.Id == id) ?? trams.Find(t => t.Id == id);

        /// <summary>Fails if the owner is another company. Nobody's things may be changed by all.</summary>
        private CommandResult MayChange(int owner) =>
            owner == Nobody || owner == acting.Id ? CommandResult.Success : NotYours(owner);

        /// <summary>A drive-through stop may go on a competitor's road, unless the game says not.</summary>
        private CommandResult MayStopOn(TileCoord road) =>
            Settings.roadStopOnCompetitorRoad ? CommandResult.Success : MayChange(Map.RoadOwnerAt(road));

        /// <summary>Road and track of different companies may cross, unless the game says not.</summary>
        private CommandResult MayCross(int owner) =>
            Settings.crossingWithCompetitor ? CommandResult.Success : MayChange(owner);

        internal CommandResult NotYours(int owner) => CommandResult.Fail($"That belongs to {companies[owner].Name}.");

        /// <summary>Whether tiles from a command are on the map and no longer than a drag can be.</summary>
        internal bool TilesOk(List<TileCoord> tiles) =>
            tiles != null && tiles.Count > 0 && tiles.Count <= Math.Max(Map.Width, Map.Height) * 4 && tiles.TrueForAll(Map.Contains);
    }
}
