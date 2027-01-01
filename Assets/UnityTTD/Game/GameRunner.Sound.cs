using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What the player hears.</summary>
    public partial class GameRunner
    {
        private SoundPlayer sounds;
        private SoundWatcher watcher;
        private MusicPlayer music;
        private readonly List<SoundId> heard = new List<SoundId>();

        private Simulation financesFor;
        private int financesYear;

        /// <summary>As in OpenTTD, the finances window opens when a year ends.</summary>
        private void ShowYearEndFinances()
        {
            int year = simulation.Calendar.Date.Year;
            bool ended = financesFor == simulation && year > financesYear;
            financesFor = simulation;
            financesYear = year;
            // Someone only watching has no books to look at.
            if (ended && inGame && !simulation.Editing && playerOptions.yearEndFinances && !Watching)
                Open(Window.Finances, id: localCompany);
        }

        /// <summary>Plays what has happened in the game. The demo behind the title screen is silent.</summary>
        private void PlayGameSounds()
        {
            heard.Clear();
            watcher.Listen(heard);
            if (!inGame) return;
            foreach (var sound in heard) sounds.Play(sound);
        }

        /// <summary>Whether a place on the map is on the screen, or close to it.</summary>
        private static bool InEarshot(float x, float y)
        {
            var camera = Camera.main;
            if (camera == null) return true;
            var at = camera.WorldToViewportPoint(new Vector3(x, 0f, y));
            return at.z > 0f && at.x > -0.25f && at.x < 1.25f && at.y > -0.25f && at.y < 1.25f;
        }

        /// <summary>The sound of building something, or of being told no.</summary>
        private void PlayResult(CommandResult result, SoundId done)
        {
            sounds.Play(result.Ok ? done : SoundId.Error);
        }

        private SoundId BuildSound()
        {
            if (tool == Tool.Remove || tool == Tool.Demolish) return SoundId.Demolish;
            if (tool == Tool.Rail || tool == Tool.Curve || tool == Tool.Station || tool == Tool.Signal || tool == Tool.Depot || tool == Tool.RailBridge || tool == Tool.Convert) return SoundId.BuildRail;
            return SoundId.Build;
        }
    }
}
