using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Plays one tune after another. Audio files in Assets/Resources/Music are played instead of
    /// the game's own tunes, if there are any.
    /// </summary>
    internal class MusicPlayer
    {
        private readonly AudioSource source;
        private readonly AudioClip[] files;
        private readonly Dictionary<int, AudioClip> made = new Dictionary<int, AudioClip>();
        private Task<float[]> making;
        private int current;
        private int makingTune;
        private bool started;

        public MusicPlayer(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            files = ModAssets.Music();
            if (files.Length == 0) files = Resources.LoadAll<AudioClip>("Music");
        }

        private int Count => files.Length > 0 ? files.Length : MusicSynth.Tunes.Count;

        public string Name => files.Length > 0 ? files[current].name : MusicSynth.Tunes[current].Name;

        public void Next()
        {
            current = (current + 1) % Count;
            source.Stop();
            source.clip = null;
            started = false;
        }

        /// <summary>Call every frame.</summary>
        public void Update(bool wanted, float volume)
        {
            source.volume = volume;
            if (!wanted || volume <= 0f)
            {
                if (source.isPlaying) source.Pause();
                return;
            }
            // Unity also reports a source as not playing while the window is in the background.
            if (!Application.isFocused) return;
            if (source.isPlaying) return;
            if (started && source.time > 0f)
            {
                source.UnPause();
                return;
            }
            if (started) Next();

            var clip = Clip();
            if (clip == null) return;
            source.clip = clip;
            source.Play();
            started = true;
        }

        /// <summary>The current tune, or null while it is still being made.</summary>
        private AudioClip Clip()
        {
            if (files.Length > 0) return files[current];
            if (made.TryGetValue(current, out var clip)) return clip;
            // Making a tune takes a moment, so it is done off the main thread.
            if (making == null)
            {
                var tune = MusicSynth.Tunes[current];
                makingTune = current;
                making = Task.Run(() => MusicSynth.Make(tune));
                return null;
            }
            if (!making.IsCompleted) return null;

            var samples = making.Result;
            making = null;
            // If another tune was picked meanwhile, this one is thrown away.
            if (makingTune != current) return null;
            clip = AudioClip.Create(MusicSynth.Tunes[current].Name, samples.Length, 1, MusicSynth.SampleRate, false);
            clip.SetData(samples, 0);
            made[current] = clip;
            return clip;
        }
    }
}
