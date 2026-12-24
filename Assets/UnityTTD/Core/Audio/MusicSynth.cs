using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A tune written for this game. Chords take one bar each. The melody has a word for each half
    /// beat: a note such as "F4" or "Bb4", "-" to hold the one before, or "." for a rest; bars are
    /// divided by "|".
    /// </summary>
    public class Tune
    {
        public string Name { get; }
        public int BeatsPerMinute { get; }
        public int BeatsPerBar { get; }
        /// <summary>How late the off-beats come: 0.5 is straight, 0.66 swings.</summary>
        public float Swing { get; }
        public IReadOnlyList<string> Chords { get; }
        public IReadOnlyList<string[]> Melody { get; }

        internal Tune(string name, int beatsPerMinute, int beatsPerBar, float swing, string chords, string melody)
        {
            Name = name;
            BeatsPerMinute = beatsPerMinute;
            BeatsPerBar = beatsPerBar;
            Swing = swing;
            Chords = chords.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var bars = new List<string[]>();
            foreach (var bar in melody.Split('|')) bars.Add(bar.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            Melody = bars;
        }

        public float Seconds => Chords.Count * BeatsPerBar * 60f / BeatsPerMinute;
    }

    /// <summary>
    /// Plays the game's own tunes with a few made instruments, so there are no music files and
    /// nothing under another licence.
    /// </summary>
    public static class MusicSynth
    {
        public const int SampleRate = SoundSynth.SampleRate;

        public static readonly IReadOnlyList<Tune> Tunes = new[]
        {
            new Tune("Morning Freight", 112, 4, 0.64f,
                "F F Bb F C7 Bb F C7 F F Bb F C7 Bb F F",
                "C5 . A4 C5 D5 - C5 . | A4 - F4 . G4 A4 - . | Bb4 . D5 . F5 - D5 . | C5 - - - A4 - . . |" +
                "G4 . Bb4 . C5 - E5 . | D5 - Bb4 . G4 - . . | A4 C5 F5 - D5 C5 A4 . | G4 - E4 . G4 - . . |" +
                "C5 . A4 C5 D5 - F5 . | C5 - A4 . F4 A4 - . | Bb4 D5 F5 - G5 F5 D5 . | C5 - - . A4 C5 - . |" +
                "Bb4 - G4 . E4 G4 Bb4 . | D5 - C5 . Bb4 - G4 . | A4 - C5 . A4 - F4 . | F4 - - - . . . ."),
            new Tune("Branch Line", 132, 3, 0.5f,
                "C G7 G7 C C F G7 C Am Em F C Dm G7 C C",
                "E4 - G4 - C5 - | B4 - - - G4 - | A4 - B4 - D5 - | C5 - - - . . |" +
                "G4 - C5 - E5 - | F5 - E5 - D5 - | B4 - C5 - D5 - | E5 - - - . . |" +
                "A4 - C5 - E5 - | G5 - E5 - B4 - | A4 - C5 - F5 - | E5 - - - C5 - |" +
                "D5 - F5 - A4 - | G4 - B4 - D5 - | C5 - - - - - | - - . . . ."),
            new Tune("Harbour Lights", 96, 4, 0.5f,
                "Dm7 G7 Cmaj7 Am7 Dm7 G7 Cmaj7 Cmaj7 Fmaj7 Fm7 Cmaj7 A7 Dm7 G7 Cmaj7 G7",
                "A4 - - C5 - D5 - . | B4 - - G4 - - . . | E5 - - D5 - B4 - . | C5 - - - . . . . |" +
                "F4 - A4 - C5 - E5 - | D5 - - B4 - - . . | E5 - - - G4 - - - | - - . . . . . . |" +
                "A4 - C5 - E5 - - . | Ab4 - C5 - Eb5 - - . | G4 - B4 - E5 - D5 . | Db5 - - - A4 - . . |" +
                "D5 - C5 - A4 - F4 - | G4 - - B4 - D5 - . | C5 - - - - - - . | . . . . B4 - . ."),
            new Tune("Full Steam", 140, 4, 0.5f,
                "G G D7 G Em C D7 D7 G G C Am G D7 G G",
                "D4 . G4 . B4 . G4 . | D5 - B4 - G4 - . . | C5 . A4 . F#4 . A4 . | B4 - - - G4 - . . |" +
                "E4 G4 B4 - E5 - B4 . | C5 - E5 - G5 - E5 . | F#5 - D5 - A4 - C5 - | D5 - - - . . . . |" +
                "D5 . D5 . B4 . D5 . | G5 - D5 - B4 - . . | E5 . C5 . G4 . C5 . | E5 - - - C5 - . . |" +
                "B4 . D5 . G5 . D5 . | C5 - A4 - F#4 - A4 - | G4 - B4 - D5 - B4 - | G4 - - - . . . ."),
        };

        /// <summary>Mono samples between -1 and 1. The end leads back to the beginning.</summary>
        public static float[] Make(Tune tune)
        {
            double beat = 60.0 / tune.BeatsPerMinute;
            var samples = new float[(int)(tune.Seconds * SampleRate)];
            var random = new Random(77);

            // When a half beat starts, counting from the start of the tune.
            double At(int half) => (half / 2 + (half % 2 == 0 ? 0 : tune.Swing)) * beat;

            void Add(double start, double seconds, double pitch, float loudness, Func<double, double, double> voice)
            {
                int first = (int)(start * SampleRate), count = (int)(seconds * SampleRate);
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)SampleRate;
                    // A soft start and end, so that nothing clicks.
                    double edge = Math.Min(1, Math.Min(t / 0.008, (seconds - t) / 0.03));
                    // What rings past the end carries on at the start, so the tune loops.
                    samples[(first + i) % samples.Length] += (float)(voice(t, pitch) * Math.Max(0, edge)) * loudness;
                }
            }

            int halves = tune.BeatsPerBar * 2;
            for (int bar = 0; bar < tune.Chords.Count; bar++)
            {
                var chord = ChordNotes(tune.Chords[bar]);
                for (int n = 0; n < tune.BeatsPerBar; n++)
                {
                    double start = At(bar * halves + n * 2);
                    bool waltz = tune.BeatsPerBar == 3;
                    // Bass on the strong beats, chords and a brush on the others.
                    if (waltz ? n == 0 : n % 2 == 0)
                    {
                        int note = chord[0] - 24 + (!waltz && n == 2 ? chord[2] - chord[0] : 0);
                        Add(start, beat * 0.9, Pitch(note), 0.26f, Bass);
                        Add(start, 0.12, 0, 0.30f, (t, _) => Math.Sin(2 * Math.PI * (55 * t - 90 * t * t)) * Math.Exp(-t / 0.05));
                    }
                    else
                    {
                        foreach (var note in chord) Add(start, beat * 0.7, Pitch(note), 0.055f, Keys);
                    }
                    Add(At(bar * halves + n * 2 + 1), 0.05, 0, 0.05f, (t, _) => (random.NextDouble() * 2 - 1) * Math.Exp(-t / 0.012));
                }
            }

            for (int bar = 0; bar < tune.Melody.Count; bar++)
            {
                var words = tune.Melody[bar];
                for (int i = 0; i < words.Length; i++)
                {
                    if (words[i] == "." || words[i] == "-") continue;
                    int first = bar * halves + i, end = first + 1;
                    for (int j = i + 1; j < words.Length && words[j] == "-"; j++) end++;
                    Add(At(first), At(end) - At(first), Pitch(Note(words[i])), 0.17f, Lead);
                }
            }

            for (int i = 0; i < samples.Length; i++) samples[i] = Math.Max(-1f, Math.Min(1f, samples[i]));
            return samples;
        }

        private static double Sine(double pitch, double t) => Math.Sin(2 * Math.PI * pitch * t);

        private static double Bass(double t, double pitch) => (Sine(pitch, t) + Sine(pitch * 2, t) * 0.3) * Math.Exp(-t / 0.5);

        private static double Keys(double t, double pitch) => (Sine(pitch, t) + Sine(pitch * 2, t) * 0.4) * Math.Exp(-t / 0.25);

        /// <summary>A mellow reed, with a little waver on long notes.</summary>
        private static double Lead(double t, double pitch)
        {
            double phase = 2 * Math.PI * pitch * t + Math.Min(1, t * 2) * 0.3 * Math.Sin(2 * Math.PI * 5 * t);
            return (Math.Sin(phase) + Math.Sin(phase * 2) * 0.25 + Math.Sin(phase * 3) * 0.18) * (0.6 + 0.4 * Math.Exp(-t / 0.3));
        }

        private static double Pitch(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);

        /// <summary>A note name such as "C5", "F#4" or "Bb4" as a MIDI number. 60 is C4.</summary>
        internal static int Note(string name)
        {
            int note = Letter(name[0]), at = 1;
            if (name[at] == '#') { note++; at++; }
            else if (name[at] == 'b') { note--; at++; }
            return note + 12 * (int.Parse(name.Substring(at), System.Globalization.CultureInfo.InvariantCulture) + 1);
        }

        private static int Letter(char letter)
        {
            int index = "CDEFGAB".IndexOf(letter);
            if (index < 0) throw new FormatException($"{letter} is not a note.");
            return new[] { 0, 2, 4, 5, 7, 9, 11 }[index];
        }

        /// <summary>The notes of a chord such as "F", "Am", "C7", "Dm7" or "Cmaj7", from the octave below middle C.</summary>
        internal static int[] ChordNotes(string name)
        {
            int root = Letter(name[0]) + 48, at = 1;
            if (at < name.Length && name[at] == '#') { root++; at++; }
            else if (at < name.Length && name[at] == 'b') { root--; at++; }
            var kind = name.Substring(at);
            switch (kind)
            {
                case "": return new[] { root, root + 4, root + 7 };
                case "m": return new[] { root, root + 3, root + 7 };
                case "7": return new[] { root, root + 4, root + 7, root + 10 };
                case "m7": return new[] { root, root + 3, root + 7, root + 10 };
                case "maj7": return new[] { root, root + 4, root + 7, root + 11 };
                default: throw new FormatException($"{name} is not a chord.");
            }
        }
    }
}
