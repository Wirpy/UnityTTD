using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Plays the game's sounds and keeps the player's sound settings. A file at
    /// Assets/Resources/Sounds/&lt;name of the sound&gt; is played instead of the made one.
    /// </summary>
    internal class SoundPlayer
    {
        private const string PrefsKey = "UnityTTD.sound";

        private readonly AudioSource source;
        private readonly Dictionary<SoundId, AudioClip> clips = new Dictionary<SoundId, AudioClip>();
        private readonly Dictionary<SoundId, float> lastPlayed = new Dictionary<SoundId, float>();

        public SoundOptions Options { get; } = new SoundOptions();

        public SoundPlayer(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var saved = PlayerPrefs.GetString(PrefsKey, "");
            if (saved != "") JsonUtility.FromJsonOverwrite(saved, Options);
        }

        public void SaveOptions()
        {
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Options));
            PlayerPrefs.Save();
        }

        public void Play(SoundId sound)
        {
            if (!Options.Allows(sound)) return;
            // Many vehicles, or a long drag, should not pile the same sound on itself.
            float gap = sound == SoundId.Cash ? 0.6f : 0.12f;
            if (lastPlayed.TryGetValue(sound, out var at) && Time.unscaledTime - at < gap) return;
            lastPlayed[sound] = Time.unscaledTime;
            source.PlayOneShot(Clip(sound), Options.volume);
        }

        private AudioClip Clip(SoundId sound)
        {
            if (clips.TryGetValue(sound, out var clip)) return clip;
            clip = ModAssets.Sound(sound);
            if (clip == null) clip = Resources.Load<AudioClip>("Sounds/" + sound);
            if (clip == null)
            {
                var samples = SoundSynth.Make(sound);
                clip = AudioClip.Create(sound.ToString(), samples.Length, 1, SoundSynth.SampleRate, false);
                clip.SetData(samples, 0);
            }
            clips[sound] = clip;
            return clip;
        }
    }
}
