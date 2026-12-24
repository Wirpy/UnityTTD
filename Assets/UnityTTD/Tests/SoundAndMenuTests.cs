using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SoundAndMenuTests
    {
        [Test]
        public void EverySoundCanBeMadeAndStartsAndEndsQuietly()
        {
            foreach (SoundId sound in Enum.GetValues(typeof(SoundId)))
            {
                var samples = SoundSynth.Make(sound);
                float peak = 0f;
                foreach (var sample in samples)
                {
                    Assert.That(sample, Is.InRange(-1f, 1f), sound.ToString());
                    peak = Math.Max(peak, Math.Abs(sample));
                }
                Assert.That(peak, Is.GreaterThan(0.05f), sound.ToString());
                Assert.That(samples[0], Is.EqualTo(0f), sound.ToString());
                Assert.That(samples[samples.Length - 1], Is.EqualTo(0f), sound.ToString());
                Assert.That(samples.Length, Is.LessThan(SoundSynth.SampleRate * 2), sound.ToString());
            }
        }

        [Test]
        public void SwitchingAGroupOffSilencesOnlyThatGroup()
        {
            var options = new SoundOptions { vehicles = false };
            Assert.False(options.Allows(SoundId.Cash));
            Assert.True(options.Allows(SoundId.Click));
            options.volume = 0f;
            Assert.False(options.Allows(SoundId.Click));
        }

        [Test]
        public void TheStartingBusIsHeardLeavingAndEarning()
        {
            var simulation = new Simulation(new GameSettings { vehicleBreakdowns = 0 });
            var watcher = new SoundWatcher(simulation);
            var departures = new List<float>();
            int payments = 0;
            for (int i = 0; i < (int)(180f / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                var heard = new List<SoundId>();
                watcher.Listen(heard);
                if (heard.Contains(SoundId.BusDeparture)) departures.Add(i * Simulation.StepSeconds);
                if (heard.Contains(SoundId.Cash)) payments++;
            }

            Assert.That(departures.Count, Is.GreaterThan(1));
            Assert.That(payments, Is.GreaterThan(0));
            // Once per visit to a stop, not over and over while it stands or queues there.
            for (int i = 1; i < departures.Count; i++) Assert.That(departures[i] - departures[i - 1], Is.GreaterThan(10f));
        }

        [Test]
        public void EveryMapSizeAndTerrainMakesAPlayableGame()
        {
            // Larger ones are slow to make; MapSizeTests covers them.
            for (int size = 0; size < 2; size++)
            {
                for (int terrain = 0; terrain < NewGameChoices.HillHeights.Length; terrain++)
                {
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var settings = new GameSettings();
                        var choices = new NewGameChoices { MapSize = size, MapHeight = size, Terrain = terrain, StartYear = 1, Seed = seed, Industries = 3 };
                        var content = new Content();
                        choices.Apply(settings, content);
                        var simulation = new Simulation(settings, content);
                        Assert.AreEqual(NewGameChoices.MapSizes[size], simulation.Map.Width);
                        Assert.AreEqual(1, simulation.Buses.Count);
                    }
                }
            }
        }

        [Test]
        public void ChoicesStartFromTheSettingsFile()
        {
            var choices = NewGameChoices.From(new GameSettings { mapSize = 128, hillHeight = 4, startYear = 1950, seed = 7 });
            Assert.AreEqual(128, NewGameChoices.MapSizes[choices.MapSize]);
            Assert.AreEqual(128, NewGameChoices.MapSizes[choices.MapHeight]);
            Assert.AreEqual(4, NewGameChoices.HillHeights[choices.Terrain]);
            Assert.AreEqual(1950, NewGameChoices.StartYears[choices.StartYear]);
            Assert.AreEqual(7, choices.Seed);
        }
    }
}
