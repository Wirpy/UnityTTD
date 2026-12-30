using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>What is timed. The first ones are the parts of one step of the game, the rest of one drawn frame.</summary>
    public enum Timing { Step, Daily, Rivals, Passengers, RoadVehicles, Trains, Ships, Aircraft, Cargo, Towns, Frame, World, Interface }

    /// <summary>The last measurements of one thing, in milliseconds.</summary>
    public sealed class TimingSeries
    {
        public const int Capacity = 512;

        private readonly float[] values = new float[Capacity];
        private int next;

        /// <summary>How many are kept, at most <see cref="Capacity"/>.</summary>
        public int Count { get; private set; }
        /// <summary>How many there have ever been.</summary>
        public long Total { get; private set; }

        public void Add(double milliseconds)
        {
            values[next] = (float)milliseconds;
            next = (next + 1) % Capacity;
            if (Count < Capacity) Count++;
            Total++;
        }

        /// <summary>One of the last measurements: 0 is the newest.</summary>
        public float Ago(int back) => values[(next - 1 - back + 2 * Capacity) % Capacity];

        public double Average(int last = Capacity)
        {
            int count = Math.Min(last, Count);
            double sum = 0;
            for (int i = 0; i < count; i++) sum += Ago(i);
            return count == 0 ? 0 : sum / count;
        }

        public double Worst(int last = Capacity)
        {
            int count = Math.Min(last, Count);
            float worst = 0f;
            for (int i = 0; i < count; i++) worst = Math.Max(worst, Ago(i));
            return worst;
        }

        /// <summary>The time that all but this share of the measurements stayed within: 0.01 for the slowest hundredth.</summary>
        public double Slowest(double share)
        {
            if (Count == 0) return 0;
            var sorted = Enumerable.Range(0, Count).Select(Ago).OrderByDescending(v => v).ToArray();
            return sorted[Math.Min(Count - 1, (int)(Count * share))];
        }

        public void Clear()
        {
            next = Count = 0;
            Total = 0;
        }
    }

    /// <summary>
    /// How long the game takes, for finding what makes it slow. It only measures: nothing in the
    /// game reads it, so it changes nothing about how a game goes.
    /// </summary>
    public sealed class FrameTimings
    {
        public static readonly string[] Names =
        {
            "Game step", "Daily and monthly work", "Computer companies", "Passengers and stations", "Road vehicles",
            "Trains", "Ships", "Aircraft", "Cargo", "Towns", "Whole frame", "World drawing updates", "Interface",
        };

        private readonly TimingSeries[] series = Enumerable.Range(0, Names.Length).Select(_ => new TimingSeries()).ToArray();
        private readonly double[] gathered = new double[Names.Length];
        private readonly Queue<(double seconds, int steps)> frames = new Queue<(double, int)>();
        private double windowSeconds;
        private int windowSteps;
        private long stepsSeen;

        public TimingSeries this[Timing timing] => series[(int)timing];

        public static long Now => Stopwatch.GetTimestamp();
        public static double Since(long mark) => (Stopwatch.GetTimestamp() - mark) * 1000.0 / Stopwatch.Frequency;

        /// <summary>Records the time since a mark, and moves the mark to now.</summary>
        public void Lap(Timing timing, ref long mark)
        {
            long now = Stopwatch.GetTimestamp();
            this[timing].Add((now - mark) * 1000.0 / Stopwatch.Frequency);
            mark = now;
        }

        /// <summary>Adds to a time that comes in pieces, until the frame ends.</summary>
        public void Gather(Timing timing, double milliseconds) => gathered[(int)timing] += milliseconds;

        /// <summary>Call once each drawn frame, with how long it was since the last one.</summary>
        public void EndFrame(double seconds)
        {
            this[Timing.Frame].Add(seconds * 1000);
            for (var timing = Timing.World; timing <= Timing.Interface; timing++)
            {
                this[timing].Add(gathered[(int)timing]);
                gathered[(int)timing] = 0;
            }

            int steps = (int)(this[Timing.Step].Total - stepsSeen);
            stepsSeen += steps;
            frames.Enqueue((seconds, steps));
            windowSeconds += seconds;
            windowSteps += steps;
            // Rates are of the last second.
            while (frames.Count > 1 && windowSeconds - frames.Peek().seconds >= 1)
            {
                var old = frames.Dequeue();
                windowSeconds -= old.seconds;
                windowSteps -= old.steps;
            }
        }

        public double FramesPerSecond => windowSeconds <= 0 ? 0 : frames.Count / windowSeconds;
        public double StepsPerSecond => windowSeconds <= 0 ? 0 : windowSteps / windowSeconds;
        /// <summary>How fast the game is going, where 1 is its normal speed.</summary>
        public double SpeedFactor => StepsPerSecond * Simulation.StepSeconds;
        /// <summary>The frame rate of the slowest hundredth of the frames kept: what stutter feels like.</summary>
        public double LowFramesPerSecond
        {
            get
            {
                double slow = this[Timing.Frame].Slowest(0.01);
                return slow <= 0 ? 0 : 1000 / slow;
            }
        }

        public void Clear()
        {
            foreach (var one in series) one.Clear();
            Array.Clear(gathered, 0, gathered.Length);
            frames.Clear();
            windowSeconds = 0;
            windowSteps = 0;
            stepsSeen = 0;
        }

        /// <summary>Everything measured, as text to send to someone.</summary>
        public string Report()
        {
            var culture = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine(string.Format(culture, "Frames a second: {0:0.0} (slowest 1%: {1:0.0})", FramesPerSecond, LowFramesPerSecond));
            text.AppendLine(string.Format(culture, "Game steps a second: {0:0.0} (speed {1:0.00}x)", StepsPerSecond, SpeedFactor));
            text.AppendLine("Milliseconds: now / average / worst / measurements");
            for (int i = 0; i < Names.Length; i++)
            {
                var one = series[i];
                text.AppendLine(string.Format(culture, "  {0}: {1:0.00} / {2:0.00} / {3:0.00} / {4}", Names[i], one.Average(32), one.Average(), one.Worst(), one.Count));
            }
            return text.ToString();
        }
    }
}
