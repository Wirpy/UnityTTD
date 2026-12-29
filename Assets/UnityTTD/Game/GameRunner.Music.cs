using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The music window: the playlist, the tracks and the buttons to move between them.</summary>
    public partial class GameRunner
    {
        private static readonly string[] PlaylistNames = { "All", "Custom 1", "Custom 2" };

        private void DrawMusic()
        {
            var options = sounds.Options;
            var list = music.List;
            bool changed = false;

            GUILayout.Label($"{T("Now playing")}: {music.Name}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("Previous"))) music.Previous();
            if (GUILayout.Button(T(options.music ? "Stop" : "Play")))
            {
                options.music = !options.music;
                changed = true;
            }
            if (GUILayout.Button(T("Next"))) music.Next();
            GUILayout.EndHorizontal();

            GUILayout.Label(T("Music volume"));
            float volume = GUILayout.HorizontalSlider(options.musicVolume, 0f, 1f);
            changed |= volume != options.musicVolume;
            options.musicVolume = volume;

            GUILayout.Space(8f);
            GUILayout.Label(T("Playlist"));
            int picked = GUILayout.SelectionGrid(options.playlist, Translated(PlaylistNames), PlaylistNames.Length);
            bool shuffle = GUILayout.Toggle(options.shuffle, T("Shuffle"));
            changed |= picked != options.playlist || shuffle != options.shuffle;
            options.shuffle = shuffle;
            if (picked != options.playlist)
            {
                options.playlist = picked;
                // A tune that is not on the new list gives way to the first that is.
                var chosen = list.Chosen();
                if (!chosen.Contains(list.Current)) music.Play(chosen[0]);
            }

            GUILayout.Space(8f);
            GUILayout.Label(T("Tracks. Tick 1 or 2 to put one on your own list."));
            for (int i = 0; i < list.Tunes.Count; i++)
            {
                GUILayout.BeginHorizontal();
                string mark = i == list.Current ? "▶ " : "";
                if (GUILayout.Button($"{mark}{list.Tunes[i]}"))
                {
                    music.Play(i);
                    options.music = true;
                    changed = true;
                }
                for (int own = Playlist.Custom1; own <= Playlist.Custom2; own++)
                {
                    bool on = list.InList(own, i);
                    if (GUILayout.Toggle(on, own.ToString(), GUILayout.ExpandWidth(false)) == on) continue;
                    list.Toggle(own, i);
                    changed = true;
                }
                GUILayout.EndHorizontal();
            }

            if (changed) sounds.SaveOptions();
        }
    }
}
