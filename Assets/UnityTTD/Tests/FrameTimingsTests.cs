using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class FrameTimingsTests
    {
        [Test]
        public void SeriesKeepsTheLastMeasurements()
        {
            var series = new TimingSeries();
            for (int i = 1; i <= TimingSeries.Capacity + 10; i++) series.Add(i);
            Assert.AreEqual(TimingSeries.Capacity, series.Count);
            Assert.AreEqual(TimingSeries.Capacity + 10, series.Total);
            Assert.AreEqual(TimingSeries.Capacity + 10, series.Ago(0));
            Assert.AreEqual(11, series.Ago(TimingSeries.Capacity - 1));
            Assert.AreEqual(TimingSeries.Capacity + 9.5, series.Average(2));
            Assert.AreEqual(TimingSeries.Capacity + 10, series.Worst());
        }

        [Test]
        public void RatesAreOfTheLastSecond()
        {
            var timings = new FrameTimings();
            // Two seconds at 50 frames a second with no steps, then one at 100 with a step every fifth frame.
            for (int i = 0; i < 100; i++) timings.EndFrame(0.02);
            for (int i = 0; i < 100; i++)
            {
                if (i % 5 == 0) timings[Timing.Step].Add(1);
                timings.EndFrame(0.01);
            }
            Assert.AreEqual(100, timings.FramesPerSecond, 2);
            Assert.AreEqual(20, timings.StepsPerSecond, 1);
            Assert.AreEqual(1, timings.SpeedFactor, 0.05);
            Assert.AreEqual(50, timings.LowFramesPerSecond, 0.1);
            StringAssert.Contains("Game step:", timings.Report());
        }

        [Test]
        public void TimingAGameDoesNotChangeIt()
        {
            var plain = new Simulation(new GameSettings());
            var timed = new Simulation(new GameSettings()) { Timings = new FrameTimings() };
            for (int i = 0; i < 2000; i++)
            {
                plain.Step();
                timed.Step();
            }
            Assert.AreEqual(2000, timed.Timings[Timing.Step].Total);
            Assert.AreEqual(2000, timed.Timings[Timing.Trains].Total);
            Assert.AreEqual(plain.Calendar.Date, timed.Calendar.Date);
            CollectionAssert.AreEqual(plain.Towns.Select(t => t.Population), timed.Towns.Select(t => t.Population));
        }
    }
}
