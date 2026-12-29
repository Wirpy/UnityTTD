using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Makes every sound in the game from sine waves and noise, so there are no sound files and
    /// nothing under another licence. The same sound comes out the same every time.
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 22050;

        private const float Tau = (float)(Math.PI * 2.0);
        private const float FadeSeconds = 0.004f;

        /// <summary>Mono samples between -1 and 1.</summary>
        public static float[] Make(SoundId sound)
        {
            var random = new Random(1000 + (int)sound);
            switch (sound)
            {
                case SoundId.Click:
                    return Clip(0.04f, t => Sine(1500f, t) * Decay(t, 0.008f) * 0.5f);
                case SoundId.Build:
                {
                    var noise = Noise(random, 900f);
                    return Clip(0.22f, t => (noise() * Decay(t, 0.03f) * 1.6f + Sine(110f, t) * Decay(t, 0.07f) * 0.6f) * 0.8f);
                }
                case SoundId.BuildRail:
                    // Two ringing hammer blows on a rail.
                    return Clip(0.4f, t => (Ring(t) + Ring(t - 0.16f) * 0.8f) * 0.35f);
                case SoundId.Demolish:
                {
                    var noise = Noise(random, 500f);
                    return Clip(0.45f, t => noise() * Decay(t, 0.12f) * 2f);
                }
                case SoundId.Error:
                    return Clip(0.22f, t => Math.Sign(Sine(150f, t)) * 0.25f * (t < 0.09f || t > 0.12f ? 1f : 0f));
                case SoundId.Cash:
                    // A till bell: a short tick, then two high bells.
                    return Clip(0.55f, t => (Bell(t - 0.02f, 1568f, 0.09f) + Bell(t - 0.11f, 2093f, 0.16f)) * 0.35f
                        + Sine(600f, t) * Decay(t, 0.008f) * 0.3f);
                case SoundId.SteamDeparture:
                {
                    var hiss = Noise(random, 2500f);
                    // A whistle, then chuffs that come faster as the train gets going.
                    return Clip(1.6f, t =>
                    {
                        float whistle = t < 0.55f ? (Sine(587f, t) + Sine(739f, t) + Sine(880f, t)) * 0.14f * Swell(t, 0.55f) : 0f;
                        float since = t - 0.6f;
                        float chuff = since > 0f ? hiss() * Decay((since * (3.5f + since * 2.5f)) % 1f, 0.18f) * 0.7f : 0f;
                        return whistle + chuff;
                    });
                }
                case SoundId.DieselDeparture:
                {
                    var rumble = Noise(random, 300f);
                    return Clip(1.3f, t =>
                    {
                        float horn = t < 0.5f ? (Saw(277f, t) + Saw(349f, t)) * 0.18f * Swell(t, 0.5f) : 0f;
                        float engine = t > 0.45f ? (Saw(55f + t * 14f, t) * 0.25f + rumble()) * Swell(t - 0.45f, 0.85f) : 0f;
                        return horn + engine;
                    });
                }
                case SoundId.BusDeparture:
                    // Two toots of a small horn.
                    return Clip(0.45f, t =>
                    {
                        float on = t < 0.14f ? Swell(t, 0.14f) : t > 0.2f ? Swell(t - 0.2f, 0.25f) : 0f;
                        return (Saw(392f, t) + Saw(494f, t)) * 0.14f * on;
                    });
                case SoundId.TruckDeparture:
                {
                    var rumble = Noise(random, 250f);
                    return Clip(0.8f, t => (Saw(48f + t * 40f, t) * 0.3f + rumble() * 1.5f) * Swell(t, 0.8f));
                }
                case SoundId.Crossing:
                    return Clip(1.2f, t => Bell(t % 0.3f, 880f, 0.1f) * 0.3f * (1f - t / 1.3f));
                case SoundId.Breakdown:
                {
                    var noise = Noise(random, 1200f);
                    // Three coughs of the engine, each weaker.
                    return Clip(0.9f, t => (noise() * 1.2f + Saw(70f - t * 30f, t) * 0.3f) * Decay(t % 0.25f, 0.05f) * (1f - t));
                }
                case SoundId.News:
                    return Clip(0.3f, t => (Bell(t, 1047f, 0.05f) + Bell(t - 0.1f, 1319f, 0.07f)) * 0.3f);
                case SoundId.GoodYear:
                    return Notes(0.16f, 523f, 659f, 784f, 1047f);
                case SoundId.BadYear:
                    return Notes(0.28f, 392f, 370f, 311f);
                case SoundId.Applause:
                {
                    var claps = Noise(random, 3500f);
                    var dice = new Random(5);
                    // Many hands: short bursts at odd moments, swelling and dying away.
                    var starts = new float[140];
                    for (int i = 0; i < starts.Length; i++) starts[i] = (float)dice.NextDouble() * 1.7f;
                    return Clip(1.9f, t =>
                    {
                        float loud = 0f;
                        foreach (var start in starts) loud += Decay(t - start, 0.008f);
                        return claps() * Math.Min(3f, loud) * 0.7f * Swell(t, 1.9f);
                    });
                }
                case SoundId.Explosion:
                {
                    var roar = Noise(random, 350f);
                    var crack = Noise(random, 3000f);
                    return Clip(1.4f, t => roar() * Decay(t, 0.35f) * 3f + crack() * Decay(t, 0.05f)
                        + Sine(55f - t * 20f, t) * Decay(t, 0.3f) * 0.4f);
                }
                case SoundId.TrainCrash:
                {
                    var grind = Noise(random, 2000f);
                    var boom = Noise(random, 300f);
                    // Metal tearing, then the thud and clatter of what falls.
                    return Clip(1.8f, t => grind() * Decay(t, 0.25f) * (0.6f + 0.4f * Sine(37f, t))
                        + boom() * Decay(t - 0.25f, 0.4f) * 2.5f
                        + (Ring(t) + Ring(t - 0.45f) + Ring(t - 0.8f) * 0.6f) * 0.3f);
                }
                case SoundId.ElectricDeparture:
                    // The motors' whine rising.
                    return Clip(1.4f, t => (Sine(180f + t * 160f, t) * 0.2f + Saw(360f + t * 320f, t) * 0.06f) * Swell(t, 1.4f));
                case SoundId.MonorailDeparture:
                {
                    var air = Noise(random, 1500f);
                    return Clip(1.3f, t => (Sine(260f + t * 300f, t) * 0.16f + air() * 0.5f) * Swell(t, 1.3f));
                }
                case SoundId.MaglevDeparture:
                    return Clip(1.5f, t => (Sine(300f + t * t * 500f, t) + Sine(303f + t * t * 505f, t)) * 0.12f * Swell(t, 1.5f));
                case SoundId.Tunnel:
                    // A whistle and its echo.
                    return Clip(1.2f, t => Whistle(t) * Swell(t, 0.5f) + Whistle(t) * Swell(t - 0.55f, 0.5f) * 0.4f);
                case SoundId.PropellerTakeoff:
                {
                    var wash = Noise(random, 700f);
                    return Clip(1.9f, t => (Saw(70f + t * 25f, t) * 0.25f + wash()) * (0.7f + 0.3f * Sine(22f, t)) * Swell(t, 1.9f));
                }
                case SoundId.JetTakeoff:
                {
                    var thrust = Noise(random, 1800f);
                    return Clip(1.9f, t => (thrust() * 1.4f + Sine(900f + t * 600f, t) * 0.07f) * Math.Min(1f, t / 1f) * Swell(t, 1.9f));
                }
                case SoundId.HelicopterTakeoff:
                {
                    var chop = Noise(random, 600f);
                    return Clip(1.9f, t => (chop() * 2.5f + Sine(60f, t) * 0.25f) * Decay(t % 0.11f, 0.03f) * Swell(t, 1.9f));
                }
                case SoundId.Touchdown:
                {
                    var skid = Noise(random, 2600f);
                    return Clip(0.6f, t => (Sine(1300f - t * 500f, t) * 0.18f + skid() * 0.8f) * Decay(t, 0.15f));
                }
                case SoundId.CargoShipHorn:
                    return Clip(1.5f, t => (Saw(98f, t) + Saw(123f, t)) * 0.2f * Swell(t, 1.5f));
                case SoundId.FerryHorn:
                    return Clip(1.2f, t => (Saw(196f, t) + Saw(247f, t)) * 0.16f * (Swell(t, 0.4f) + Swell(t - 0.55f, 0.6f)));
                case SoundId.FactoryWhistle:
                {
                    var steam = Noise(random, 3000f);
                    return Clip(1.1f, t => (Sine(660f, t) * 0.18f + Sine(831f, t) * 0.14f + steam() * 0.4f) * Swell(t, 1.1f));
                }
                case SoundId.MineHeadgear:
                {
                    var creak = Noise(random, 800f);
                    return Clip(1.2f, t => (Ring(t % 0.4f) * 0.15f + creak() * 0.7f) * Swell(t, 1.2f));
                }
                case SoundId.PowerSpark:
                {
                    var spit = Noise(random, 6000f);
                    return Clip(0.5f, t => (spit() * 0.8f + Math.Sign(Sine(100f, t)) * 0.08f) * Decay(t % 0.09f, 0.025f) * (1f - t * 2f));
                }
                case SoundId.Sheep:
                    return Clip(0.8f, t => Saw(330f, t) * 0.18f * (0.6f + 0.4f * Sine(9f, t)) * Swell(t, 0.8f));
                case SoundId.Cow:
                    return Clip(1.3f, t => (Saw(130f - t * 20f, t) * 0.16f + Sine(260f - t * 40f, t) * 0.14f) * Swell(t, 1.3f));
                case SoundId.Horse:
                    return Clip(1f, t => Saw(620f - t * 320f, t) * 0.14f * (0.5f + 0.5f * Math.Abs(Sine(7f, t))) * Swell(t, 1f));
                case SoundId.Sawmill:
                {
                    var dust = Noise(random, 4000f);
                    return Clip(1.3f, t => (Saw(420f - Swell(t - 0.3f, 0.8f) * 120f, t) * 0.14f + dust() * 0.6f) * Swell(t, 1.3f));
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(sound));
            }
        }

        private static float[] Notes(float each, params float[] pitches)
        {
            return Clip(each * pitches.Length + 0.3f, t =>
            {
                float sum = 0f;
                for (int i = 0; i < pitches.Length; i++) sum += Bell(t - i * each, pitches[i], 0.18f);
                return sum * 0.25f;
            });
        }

        private static float[] Clip(float seconds, Func<float, float> wave)
        {
            var samples = new float[(int)(seconds * SampleRate)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                // Fade both ends, so that nothing clicks.
                float edge = Math.Min(1f, Math.Min(i, samples.Length - 1 - i) / (FadeSeconds * SampleRate));
                samples[i] = Math.Max(-1f, Math.Min(1f, wave(t))) * edge;
            }
            return samples;
        }

        private static float Sine(float pitch, float t) => (float)Math.Sin(Tau * pitch * t);

        private static float Saw(float pitch, float t) => 2f * (pitch * t % 1f) - 1f;

        private static float Decay(float t, float time) => t < 0f ? 0f : (float)Math.Exp(-t / time);

        /// <summary>Rises and falls softly over a note this long.</summary>
        private static float Swell(float t, float length) =>
            t < 0f || t > length ? 0f : Math.Min(1f, Math.Min(t / 0.03f, (length - t) / 0.1f));

        private static float Bell(float t, float pitch, float time) =>
            t < 0f ? 0f : (Sine(pitch, t) + Sine(pitch * 2.76f, t) * 0.35f) * Decay(t, time) * Math.Min(1f, t / 0.002f);

        private static float Whistle(float t) => (Sine(587f, t) + Sine(739f, t)) * 0.18f;

        private static float Ring(float t) => Bell(t, 1180f, 0.05f) + Bell(t, 1730f, 0.03f);

        /// <summary>White noise with the high pitches taken off above about <paramref name="cutoff"/>.</summary>
        private static Func<float> Noise(Random random, float cutoff)
        {
            float keep = (float)Math.Exp(-Tau * cutoff / SampleRate);
            float last = 0f;
            return () => last = last * keep + ((float)random.NextDouble() * 2f - 1f) * (1f - keep);
        }
    }
}
