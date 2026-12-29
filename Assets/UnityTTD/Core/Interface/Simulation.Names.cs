using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Moving signs and the names of stations about.</summary>
    public partial class Simulation
    {
        public CommandResult MoveSign(int id, TileCoord tile)
        {
            var sign = signs.Find(s => s.Id == id);
            if (sign == null) return CommandResult.Fail("That sign is gone.");
            var allowed = MayChange(sign.Owner);
            if (!allowed.Ok) return allowed;
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var there = SignAt(tile);
            if (there != null && there != sign) return CommandResult.Fail("There is already a sign there.");
            sign.Tile = tile;
            return CommandResult.Success;
        }

        /// <summary>The rectangle of ground the parts of a station stand on.</summary>
        private (TileCoord Low, TileCoord High) GroundOf(List<Station> parts, List<CargoStation> cargos)
        {
            int left = int.MaxValue, bottom = int.MaxValue, right = int.MinValue, top = int.MinValue;
            void Include(TileCoord tile)
            {
                left = Math.Min(left, tile.X);
                bottom = Math.Min(bottom, tile.Y);
                right = Math.Max(right, tile.X);
                top = Math.Max(top, tile.Y);
            }
            foreach (var part in parts) foreach (var tile in TilesOf(part)) Include(tile);
            foreach (var part in cargos)
            {
                Include(part.Low);
                Include(part.High);
            }
            return (new TileCoord(left, bottom), new TileCoord(right, top));
        }

        private static bool Within(TileCoord tile, (TileCoord Low, TileCoord High) ground) =>
            tile.X >= ground.Low.X && tile.Y >= ground.Low.Y && tile.X <= ground.High.X && tile.Y <= ground.High.Y;

        /// <summary>
        /// Where the name of the station on a tile is written: where the player put it, or else at
        /// the station itself.
        /// </summary>
        public TileCoord NamePlaceOf(TileCoord tile)
        {
            var station = StationOn(tile);
            var cargo = station != null ? CargoOf(station) : TruckStopAt(tile)?.Cargo;
            var moved = station?.NamePlace ?? cargo?.NamePlace;
            if (!moved.HasValue) return tile;
            var parts = new List<Station>();
            var cargos = new List<CargoStation>();
            Gather(station, cargo, parts, cargos);
            // What it stood on may have been taken away since.
            return Within(moved.Value, GroundOf(parts, cargos)) ? moved.Value : tile;
        }

        /// <summary>Writes a station's name over another tile of the ground it covers, as in OpenTTD.</summary>
        public CommandResult MoveStationName(TileCoord station, TileCoord to)
        {
            var part = StationOn(station);
            var cargo = part != null ? CargoOf(part) : TruckStopAt(station)?.Cargo;
            if (part == null && cargo == null) return CommandResult.Fail("There is no station there.");
            int owner = part != null ? part.Owner : TruckStopAt(station).Owner;
            if (owner == Nobody) return CommandResult.Fail("That is nobody's to move.");
            var allowed = MayChange(owner);
            if (!allowed.Ok) return allowed;

            var parts = new List<Station>();
            var cargos = new List<CargoStation>();
            Gather(part, cargo, parts, cargos);
            if (!Within(to, GroundOf(parts, cargos))) return CommandResult.Fail("The name has to stay over the station.");
            foreach (var each in parts) each.NamePlace = to;
            foreach (var each in cargos) each.NamePlace = to;
            return CommandResult.Success;
        }
    }

    public sealed class MoveSignCommand : Command
    {
        public int Id;
        public TileCoord Tile;

        public MoveSignCommand()
        {
        }

        public MoveSignCommand(int id, TileCoord tile)
        {
            Id = id;
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.MoveSign(Id, Tile);
    }

    public sealed class MoveStationNameCommand : Command
    {
        public TileCoord Station;
        public TileCoord To;

        public MoveStationNameCommand()
        {
        }

        public MoveStationNameCommand(TileCoord station, TileCoord to)
        {
            Station = station;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.MoveStationName(Station, To);
    }
}
