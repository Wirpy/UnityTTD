using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Closing airports, and helicopters on oil rigs. As in OpenTTD, a rig takes helicopters of
    /// any company as well as ships, and both serve the one station, which is the rig's dock.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>How high a rig's landing deck stands above the sea, in levels.</summary>
        private const float RigDeckHeight = 1f;

        /// <summary>Closes an airport to incoming aircraft, or opens it again.</summary>
        public CommandResult SetAirportClosed(TileCoord tile, bool closed)
        {
            var airport = AirportAt(tile);
            if (airport == null) return CommandResult.Fail("There is no airport there.");
            if (airport.Owner != acting.Id) return NotYours(airport.Owner);
            airport.Closed = closed;
            return CommandResult.Success;
        }

        /// <summary>The oil rig's station, given a tile of the rig or its berth; otherwise null.</summary>
        public Dock RigAt(TileCoord tile)
        {
            var dock = DockAt(tile);
            if (dock != null) return dock.Tile.Equals(dock.Berth) && RigCell(dock).HasValue ? dock : null;
            var industry = Map.Contains(tile) ? Cargo.At(tile) : null;
            if (industry == null || industry.Type.id != OilRig) return null;
            foreach (var other in docks)
            {
                if (other.Tile.Equals(other.Berth) && industry.Within(other.Tile, 1)) return other;
            }
            return null;
        }

        /// <summary>Where an aircraft sent to this tile lands: an airport or an oil rig, or null.</summary>
        public HubStation LandingPlaceAt(TileCoord tile) => (HubStation)AirportAt(tile) ?? RigAt(tile);

        /// <summary>The rig tile beside a rig's berth, which helicopters stand on; null once the rig is gone.</summary>
        private TileCoord? RigCell(Dock dock)
        {
            foreach (var next in Map.Neighbours(dock.Tile))
            {
                if (Cargo.At(next)?.Type.id == OilRig) return next;
            }
            return null;
        }

        private CommandResult AddRigOrder(Aircraft plane, TileCoord tile)
        {
            var rig = RigAt(tile);
            if (rig == null) return CommandResult.Fail("Click an airport.");
            if (!plane.Type.helicopter) return CommandResult.Fail("Only helicopters can land on an oil rig.");
            plane.Orders.Add(new Order(rig.Tile, OrderKind.Station));
            return CommandResult.Success;
        }

        /// <summary>A helicopter on its way to an oil rig, on it, or leaving.</summary>
        private void FlyAtRig(Aircraft plane, HubStation target, float speed)
        {
            var rig = RigAt(plane.At);
            var cell = rig == null ? null : RigCell(rig);
            if (cell == null)
            {
                // The rig has gone from under it: away to wherever it is wanted next.
                if (target == null) return;
                plane.At = target.Tile;
                plane.Gate = -1;
                plane.State = CraftState.Moving;
                plane.Phase = FlightPhase.TakingOff;
                return;
            }

            float x = cell.Value.X + 0.5f, y = cell.Value.Y + 0.5f;
            float deck = Map.TileHeight(cell.Value) + RigDeckHeight;
            switch (plane.Phase)
            {
                case FlightPhase.TakingOff:
                    if (Move(plane, plane.X, plane.Y, HelicopterAltitude, speed)) plane.Phase = FlightPhase.Flying;
                    return;

                case FlightPhase.Flying:
                case FlightPhase.Holding:
                    // Orders can change in the air.
                    if (target != null && target != rig)
                    {
                        plane.At = target.Tile;
                        plane.Phase = FlightPhase.Flying;
                        return;
                    }
                    if (plane.Phase == FlightPhase.Flying)
                    {
                        if (!Move(plane, x, y, HelicopterAltitude, speed)) return;
                        plane.Phase = FlightPhase.Holding;
                        plane.Circle = 0f;
                    }
                    // One helicopter on the deck at a time.
                    if (!aircraft.Exists(a => a != plane && a.Gate == 0 && a.At.Equals(rig.Tile)))
                    {
                        plane.Gate = 0;
                        plane.Phase = FlightPhase.Landing;
                        return;
                    }
                    plane.Circle += speed * 0.5f * StepSeconds / HoldingRadius;
                    Move(plane, x + HoldingRadius * (float)DeterministicMath.Sin(plane.Circle),
                        y + HoldingRadius * (1f - (float)DeterministicMath.Cos(plane.Circle)), HelicopterAltitude, speed);
                    return;

                case FlightPhase.Landing:
                    if (!Move(plane, x, y, deck, speed)) return;
                    plane.Phase = FlightPhase.AtGate;
                    plane.State = CraftState.AtStation;
                    plane.Arrived();
                    if (target == rig) plane.Orders.Arrived(Settings.daySeconds);
                    return;

                case FlightPhase.AtGate:
                    if (!plane.Started || target == null) return;
                    if (target == rig)
                    {
                        double earned = 0;
                        RefitCraft(plane, plane.Orders.Current, rig.Cargo);
                        var plan = plane.CargoId == null ? PassengerCall(plane, plane.Orders, rig) : CargoCall(plane, plane.Orders, rig.Cargo, plane.CargoId);
                        var mail = plane.MailCapacity > 0 ? CargoCall(plane, plane.Orders, rig.Cargo, "mail") : null;
                        bool done = plane.Serve(StepSeconds, rig, Cargo, Settings, plan, ref earned, mail);
                        CraftEarns(plane, earned);
                        if (done && !plane.HeadingToDepot.HasValue && plane.Orders.MayLeave(Settings.daySeconds))
                        {
                            plane.Orders.Leaving(Settings.daySeconds);
                            plane.Orders.Advance();
                        }
                        return;
                    }
                    plane.Gate = -1;
                    plane.At = target.Tile;
                    plane.State = CraftState.Moving;
                    plane.Phase = FlightPhase.TakingOff;
                    return;
            }
        }
    }
}
