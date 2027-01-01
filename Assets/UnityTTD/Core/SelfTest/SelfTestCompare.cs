using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>The frame times of one view, in milliseconds.</summary>
    public readonly struct FrameResult
    {
        public readonly double Median, Slowest;

        public FrameResult(double median, double slowest)
        {
            Median = median;
            Slowest = slowest;
        }

        /// <summary>The middle frame, and the one that all but a hundredth stayed within.</summary>
        public static FrameResult Of(IEnumerable<double> milliseconds)
        {
            var sorted = milliseconds.OrderBy(m => m).ToArray();
            if (sorted.Length == 0) return default;
            return new FrameResult(sorted[sorted.Length / 2], sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(sorted.Length * 0.99) - 1)]);
        }

        /// <summary>
        /// Slower by more than one run differs from the next: a tenth and half a millisecond for
        /// the middle frame, or a third and two milliseconds for the slowest.
        /// </summary>
        public bool SlowerThan(FrameResult before) =>
            Median > before.Median * 1.1 && Median > before.Median + 0.5 ||
            Slowest > before.Slowest * 1.33 && Slowest > before.Slowest + 2;

        public string Write(string name) => string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00} {2:0.00}", name, Median, Slowest);

        /// <summary>Reads lines made by Write. Lines that are not such are passed over.</summary>
        public static Dictionary<string, FrameResult> Read(IEnumerable<string> lines)
        {
            var read = new Dictionary<string, FrameResult>();
            foreach (var line in lines)
            {
                var part = line.Trim().Split(' ');
                if (part.Length == 3 && double.TryParse(part[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var median)
                    && double.TryParse(part[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var slowest))
                {
                    read[part[0]] = new FrameResult(median, slowest);
                }
            }
            return read;
        }
    }

    /// <summary>Comparing two pictures of the same view.</summary>
    public static class PictureCompare
    {
        /// <summary>How far one of red, green or blue must move for a point to count as changed.</summary>
        public const int Tolerance = 24;
        /// <summary>A picture has changed if more than this share of its points have.</summary>
        public const double Allowed = 0.002;

        /// <summary>
        /// The share of points that differ between two pictures of one size, four bytes a point.
        /// If <paramref name="marked"/> is given, it gets the new picture, greyed, with the
        /// changed points red.
        /// </summary>
        public static double Changed(byte[] before, byte[] after, byte[] marked = null)
        {
            if (before == null || after == null || before.Length != after.Length || after.Length == 0) return 1;
            int changed = 0;
            for (int i = 0; i + 3 < after.Length; i += 4)
            {
                bool differs = Math.Abs(before[i] - after[i]) > Tolerance || Math.Abs(before[i + 1] - after[i + 1]) > Tolerance
                    || Math.Abs(before[i + 2] - after[i + 2]) > Tolerance;
                if (differs) changed++;
                if (marked == null) continue;
                byte grey = (byte)((after[i] + after[i + 1] + after[i + 2]) / 6 + 60);
                marked[i] = differs ? (byte)255 : grey;
                marked[i + 1] = differs ? (byte)0 : grey;
                marked[i + 2] = differs ? (byte)0 : grey;
                marked[i + 3] = 255;
            }
            return changed / (after.Length / 4.0);
        }
    }
}
