using System;
using System.IO;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The pictures, models and sounds a mod puts in place of the game's own. A later mod wins.
    /// They only change what this computer shows and plays.
    /// </summary>
    internal static class ModAssets
    {
        /// <summary>The newest mod's copy of a file, or null if no mod has one.</summary>
        private static byte[] Find(string folder, string file)
        {
            var mods = GameRunner.ModFolders();
            for (int i = mods.Count - 1; i >= 0; i--)
            {
                var path = Path.Combine(mods[i], folder, file);
                try
                {
                    if (File.Exists(path)) return File.ReadAllBytes(path);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning(e.Message);
                }
            }
            return null;
        }

        /// <summary>
        /// A texture from "graphics/name.png", or else the game's own. A mod's has to be laid out
        /// as the game's is, though it may be finer.
        /// </summary>
        public static Texture2D Texture(string resource)
        {
            var bytes = Find("graphics", Path.GetFileName(resource) + ".png");
            if (bytes != null)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (texture.LoadImage(bytes))
                {
                    var usual = Resources.Load<Texture2D>(resource);
                    if (usual != null)
                    {
                        texture.filterMode = usual.filterMode;
                        texture.wrapMode = usual.wrapMode;
                    }
                    return texture;
                }
                Debug.LogWarning($"A mod's {Path.GetFileName(resource)}.png is not a picture.");
            }
            return Resources.Load<Texture2D>(resource);
        }

        public static AudioClip Sound(SoundId sound) => Clip(Find("sounds", sound + ".wav"), sound.ToString());

        /// <summary>The music of every mod, in order.</summary>
        public static AudioClip[] Music()
        {
            var clips = new System.Collections.Generic.List<AudioClip>();
            foreach (var mod in GameRunner.ModFolders())
            {
                try
                {
                    var folder = Path.Combine(mod, "music");
                    if (!Directory.Exists(folder)) continue;
                    var files = Directory.GetFiles(folder, "*.wav");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (var file in files)
                    {
                        var clip = Clip(File.ReadAllBytes(file), Path.GetFileNameWithoutExtension(file));
                        if (clip != null) clips.Add(clip);
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning(e.Message);
                }
            }
            return clips.ToArray();
        }

        private static AudioClip Clip(byte[] bytes, string name)
        {
            if (bytes == null) return null;
            if (!WavFile.TryRead(bytes, out var samples, out var channels, out var rate))
            {
                Debug.LogWarning($"A mod's sound {name} is not a WAV file the game can read.");
                return null;
            }
            var clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
