using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Works out what smokes, sparks and blows up by looking at the game, as OpenTTD does it:
    /// steam and diesel smoke and electric sparks from engines, smoke from broken down vehicles
    /// and power station chimneys, and explosions where something crashes or is destroyed. It
    /// only looks, with dice of its own, so it cannot change how a game goes.
    /// </summary>
    public class EffectWatcher
    {
        /// <summary>More than this many clouds at once add nothing to look at.</summary>
        public const int MostPuffs = 600;
        /// <summary>How long, in ticks, a wreck goes on blowing up.</summary>
        private const int BurningTicks = 200;
        /// <summary>A pace below this is too slow to show smoke.</summary>
        private const float Crawl = 0.03f;

        private readonly Simulation simulation;
        private readonly Random dice = new Random(1);
        private readonly List<Puff> puffs = new List<Puff>();
        /// <summary>The smoke that stays as long as its cause does, by what causes it.</summary>
        private readonly Dictionary<object, Puff> lasting = new Dictionary<object, Puff>();
        private readonly HashSet<object> seen = new HashSet<object>();
        /// <summary>Ticks since each wreck happened.</summary>
        private Dictionary<object, int> wrecks = new Dictionary<object, int>();
        private Dictionary<object, int> burning = new Dictionary<object, int>();
        private readonly List<Blast> blasts = new List<Blast>();
        private float due;
        private int tick;
        private double time;

        public IReadOnlyList<Puff> Puffs => puffs;

        /// <summary>Says whether a place is near enough to the view to matter. Null means everywhere is.</summary>
        public Func<float, float, bool> InView;

        public EffectWatcher(Simulation simulation)
        {
            this.simulation = simulation;
            time = GameSeconds();
            // Whatever is already wrecked in a loaded game has finished blowing up.
            foreach (var train in simulation.Trains)
                if (train.State == TrainState.Crashed) wrecks[train] = BurningTicks;
            foreach (var plane in simulation.Aircraft)
                if (plane.Crashed) wrecks[plane] = BurningTicks;
            simulation.TakeBlasts(blasts);
            blasts.Clear();
        }

        private double GameSeconds()
        {
            var calendar = simulation.Calendar;
            double day = Math.Max(1, (int)Math.Round(simulation.Settings.daySeconds / Simulation.StepSeconds));
            return ((calendar.Date - DateTime.MinValue).TotalDays * day + calendar.StepsToday) * Simulation.StepSeconds;
        }

        /// <summary>Moves on by as much game time as has passed since the last call; none while paused.</summary>
        public void Update()
        {
            double now = GameSeconds();
            // A changed day length or date is not time to catch up on.
            float passed = (float)Math.Max(0, Math.Min(0.5, now - time));
            time = now;
            Advance(passed);
        }

        internal void Advance(float seconds)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                puffs[i].Age += seconds;
                if (puffs[i].Frame < 0) puffs.RemoveAt(i);
            }

            blasts.Clear();
            simulation.TakeBlasts(blasts);
            foreach (var blast in blasts) Add(blast.Large ? EffectKind.ExplosionLarge : EffectKind.ExplosionSmall, blast.X, blast.Y, 8);

            due += seconds;
            while (due >= Puff.TickSeconds)
            {
                due -= Puff.TickSeconds;
                tick++;
                Tick();
            }
        }

        /// <summary>Adds a cloud or explosion, unless it is out of view or there are too many.</summary>
        public Puff Add(EffectKind kind, float x, float y, float lift, float level = float.NaN)
        {
            if (puffs.Count >= MostPuffs || (InView != null && !InView(x, y))) return null;
            var puff = new Puff { Kind = kind, X = x, Y = y, Lift = lift, Level = level };
            puffs.Add(puff);
            return puff;
        }

        private void Tick()
        {
            seen.Clear();
            burning.Clear();
            foreach (var train in simulation.Trains) Watch(train);
            foreach (var bus in simulation.Buses) Watch(bus);
            foreach (var truck in simulation.Trucks) Watch(truck);
            foreach (var tram in simulation.Trams) Watch(tram);
            foreach (var plane in simulation.Aircraft) Watch(plane);
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Wrecked) continue;
                int number = 0;
                foreach (var cell in industry.Cells)
                {
                    if (Chimney(industry.Type.id, number++, out float east, out float north, out float lift))
                        Keep(cell, EffectKind.Chimney, cell.X + 0.5f + east, cell.Y + 0.5f + north, lift, float.NaN);
                }
            }

            // Take away the smoke whose cause is gone.
            if (lasting.Count > seen.Count)
            {
                var gone = new List<object>();
                foreach (var cause in lasting.Keys)
                    if (!seen.Contains(cause)) gone.Add(cause);
                foreach (var cause in gone)
                {
                    puffs.Remove(lasting[cause]);
                    lasting.Remove(cause);
                }
            }
            (wrecks, burning) = (burning, wrecks);
        }

        /// <summary>
        /// Whether the given piece of an industry, counting its tiles in order, has a chimney that
        /// smokes, and where its top is from the middle of the tile. As in OpenTTD's temperate
        /// climate, only the power station has one.
        /// </summary>
        public static bool Chimney(string industry, int piece, out float east, out float north, out float lift)
        {
            // The turbine hall, every fourth tile from the second (tools/models/industries.py, 2050).
            east = 0.17f;
            north = -0.37f;
            lift = 54;
            return industry == "power_station" && piece % 4 == 1;
        }

        private void Keep(object cause, EffectKind kind, float x, float y, float lift, float level)
        {
            if (!lasting.TryGetValue(cause, out var puff))
            {
                puff = Add(kind, x, y, lift, level);
                if (puff == null) return;
                puff.Lasting = true;
                // Chimneys do not puff in step.
                puff.Age = dice.Next(64) * Puff.TickSeconds;
                lasting.Add(cause, puff);
            }
            puff.X = x;
            puff.Y = y;
            puff.Level = level;
            seen.Add(cause);
        }

        /// <summary>Ticks since a wreck was first seen.</summary>
        private int Burn(object wreck)
        {
            int since = wrecks.TryGetValue(wreck, out var before) ? before + 1 : 0;
            burning[wreck] = since;
            return since;
        }

        private float Somewhere(float reach) => ((float)dice.NextDouble() * 2f - 1f) * reach;

        private void Watch(RoadVehicle vehicle)
        {
            if (!vehicle.BrokenDown) return;
            vehicle.GetSegment(out var from, out var to, out var fraction);
            var span = simulation.Map.SpanAt(from);
            bool across = span != null && span.Other(from).Equals(to);
            if (across && span.Tunnel) return;
            Keep(vehicle, EffectKind.Breakdown, from.X + 0.5f + (to.X - from.X) * fraction,
                from.Y + 0.5f + (to.Y - from.Y) * fraction, 5, across ? span.Level : float.NaN);
        }

        private void Watch(Train train)
        {
            if (train.State == TrainState.InDepot || train.Path.Count == 0) return;
            if (train.State == TrainState.Crashed)
            {
                int since = Burn(train);
                if (since == 4 && simulation.CarPosition(train, 0, out float x, out float y, out _, out _))
                    Add(EffectKind.ExplosionLarge, x + 0.5f, y + 0.5f, 8);
                if (since <= BurningTicks && dice.Next(7) == 0 &&
                    simulation.CarPosition(train, dice.Next(train.Units), out x, out y, out _, out _))
                    Add(EffectKind.ExplosionSmall, x + 0.5f + Somewhere(0.25f), y + 0.5f + Somewhere(0.25f), 5 + dice.Next(8));
                return;
            }

            if (train.BrokenDown)
            {
                if (simulation.CarPosition(train, 0, out float x, out float y, out _, out _))
                    Keep(train, EffectKind.Breakdown, x + 0.5f, y + 0.5f, 5, LevelUnder(train, 0));
                return;
            }
            if (train.State != TrainState.Running || train.Pace < Crawl) return;

            int engines = train.Cars;
            var rears = new List<EngineType>(train.RearHeads);
            for (int car = 0; car < train.Units; car++)
            {
                var engine = car >= engines ? rears[car - engines] : car == 0 ? train.Engine : train.Wagons[car - 1].Engine;
                // Monorail and maglev engines show nothing, as in OpenTTD.
                if (engine != null && engine.railType != RailType.Monorail && engine.railType != RailType.Maglev)
                    Emit(train, car, engine);
            }
        }

        private void Emit(Train train, int car, EngineType engine)
        {
            float part = Math.Min(1f, train.Pace / Math.Max(0.1f, train.TopSpeed));
            EffectKind kind;
            float ahead;
            if (engine.railType == RailType.Electric)
            {
                if (tick % 4 != 0 || dice.Next(90) >= 6 - (int)(part * 4)) return;
                kind = EffectKind.Spark;
                ahead = 0f;
            }
            else if (engine.name.Contains("Steam"))
            {
                // Puffs come thickest as it gets going.
                if ((tick & ((1 << (1 + (int)(part * 3))) - 1)) != 0) return;
                kind = EffectKind.Steam;
                ahead = 0.12f;
            }
            else
            {
                // A weak or heavy train smokes more.
                int strain = (32 >> Math.Min(31, train.PowerOn(engine.railType) >> 10)) - (32 >> Math.Min(31, (int)Simulation.Weight(train) >> 9));
                if (part >= 1f || dice.Next(128) >= 64 - (int)(part * 32) + strain) return;
                kind = EffectKind.Diesel;
                ahead = 0.05f;
            }

            if (!simulation.CarPosition(train, car, out float x, out float y, out float dx, out float dy)) return;
            train.GetCar(car, out var leg, out _);
            if (leg.Span == null && simulation.IsDepot(leg.Tile)) return;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length > 0f)
            {
                // The far end of a two-headed engine faces backwards.
                float forward = (car >= train.Cars ? -ahead : ahead) / length;
                x += dx * forward;
                y += dy * forward;
            }
            Add(kind, x + 0.5f, y + 0.5f, 10, LevelUnder(train, car));
        }

        private static float LevelUnder(Train train, int car)
        {
            train.GetCar(car, out var leg, out _);
            return leg.Span != null ? leg.Span.Level : float.NaN;
        }

        private void Watch(Aircraft plane)
        {
            if (plane.State == CraftState.InDepot) return;
            if (plane.Crashed)
            {
                int since = Burn(plane);
                if (since == 0) Add(EffectKind.ExplosionLarge, plane.X, plane.Y, 8, plane.Altitude);
                else if (since <= BurningTicks * 3 && dice.Next(32) == 0)
                    Add(EffectKind.ExplosionSmall, plane.X + Somewhere(0.3f), plane.Y + Somewhere(0.3f), dice.Next(16), plane.Altitude);
            }
            // A plane with a fault trails smoke until it is in its hangar.
            else if (plane.BrokenDown && tick % 16 == 0) Add(EffectKind.CrashSmoke, plane.X, plane.Y, 2, plane.Altitude);
        }
    }
}
