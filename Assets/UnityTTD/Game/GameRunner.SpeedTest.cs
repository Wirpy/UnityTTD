using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The self-test's timing of many vehicles, run by tools/speedtest.cmd (docs/SELFTEST.md):
    /// how long a step of the game and a drawn frame take with 1,000 to 10,000 vehicles.
    /// </summary>
    public partial class GameRunner
    {
        private readonly StringBuilder testSteps = new StringBuilder(), testDrawing = new StringBuilder();

        private IEnumerator TimeVehicles()
        {
            foreach (int count in SpeedTestFleet.Sizes)
            {
                Beat();
                yield return null;
                var game = SpeedTestFleet.Build(count, out var focus);
                Beat();

                // The steps alone, with nothing drawn. The first ones, while the buses leave their depots, are not counted.
                yield return Steps(game, 200, 30);
                var measured = new FrameTimings();
                game.Timings = measured;
                yield return Steps(game, 400, 60);
                double Average(Timing timing) => measured[timing].Average();
                double whole = Average(Timing.Step), trains = Average(Timing.Trains), road = Average(Timing.RoadVehicles);
                testSteps.AppendLine(Row(count, whole, trains, road, whole - trains - road, measured[Timing.Step].Worst()));

                // The same game on screen, near the buses: first standing still, then running at normal speed.
                Begin(game);
                SetUpTestLook();
                yield return Look(new Vector3(focus.X + 0.5f, 0f, focus.Y + 0.5f), 40f);
                var still = new List<double>();
                yield return Frames(still, 200, 20);
                speed = 1f;
                frozen = false;
                yield return null;
                timings.Clear();
                var running = new List<double>();
                var clock = Stopwatch.StartNew();
                yield return Frames(running, 200, 20);
                double reached = timings[Timing.Step].Total * Simulation.StepSeconds / clock.Elapsed.TotalSeconds;
                double updates = timings[Timing.World].Average();
                SetUpTestLook();
                testDrawing.AppendLine(Row(count, FrameResult.Of(still).Median, FrameResult.Of(running).Median, updates, reached));
            }
        }

        private static string Row(int vehicles, params double[] figures)
        {
            var row = new StringBuilder(string.Format(CultureInfo.InvariantCulture, "  {0,6}", vehicles));
            foreach (var figure in figures) row.AppendFormat(CultureInfo.InvariantCulture, " {0,8:0.00}", figure);
            return row.ToString();
        }

        /// <summary>Steps a game this many times, or for this many seconds if that comes first.</summary>
        private IEnumerator Steps(Simulation game, int most, double seconds)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < most && clock.Elapsed.TotalSeconds < seconds; i++)
            {
                game.Step();
                if (i % 10 != 9) continue;
                Beat();
                yield return null;
            }
        }

        private IEnumerator Frames(List<double> times, int most, double seconds)
        {
            var clock = Stopwatch.StartNew();
            while (times.Count < most && clock.Elapsed.TotalSeconds < seconds)
            {
                Beat();
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000.0);
            }
        }
    }
}
