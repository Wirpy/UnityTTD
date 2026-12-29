using System.Collections.Generic;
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

        /// <summary>Plays what has happened in the game. The demo behind the title screen is silent.</summary>
        private void PlayGameSounds()
        {
            heard.Clear();
            watcher.Listen(heard);
            if (!inGame) return;
            foreach (var sound in heard) sounds.Play(sound);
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
