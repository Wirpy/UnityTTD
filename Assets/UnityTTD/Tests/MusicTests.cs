using System;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class MusicTests
    {
        [Test]
        public void EveryTuneHasAFullBarForEachChord()
        {
            foreach (var tune in MusicSynth.Tunes)
            {
                Assert.AreEqual(tune.Chords.Count, tune.Melody.Count, tune.Name);
                for (int bar = 0; bar < tune.Melody.Count; bar++)
                {
                    Assert.AreEqual(tune.BeatsPerBar * 2, tune.Melody[bar].Length, $"{tune.Name}, bar {bar + 1}");
                }
            }
        }

        [Test]
        public void EveryTuneCanBePlayedWithoutDistorting()
        {
            foreach (var tune in MusicSynth.Tunes)
            {
                var samples = MusicSynth.Make(tune);
                Assert.AreEqual((int)(tune.Seconds * MusicSynth.SampleRate), samples.Length, tune.Name);
                Assert.That(samples.Max(s => Math.Abs(s)), Is.InRange(0.3f, 0.98f), tune.Name);
            }
        }
    }
}
