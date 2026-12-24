using System;

namespace UnityTTD.Core
{
    /// <summary>The player's sound settings. They belong to the player, not to one game.</summary>
    [Serializable]
    public class SoundOptions
    {
        /// <summary>0 is silent, 1 is full.</summary>
        public float volume = 0.7f;
        public bool buttonsAndBuilding = true;
        public bool vehicles = true;
        public bool levelCrossings = true;
        public bool news = true;
        public bool music = true;
        public float musicVolume = 0.4f;

        public static SoundGroup GroupOf(SoundId sound)
        {
            switch (sound)
            {
                case SoundId.Click:
                case SoundId.Build:
                case SoundId.BuildRail:
                case SoundId.Demolish:
                case SoundId.Error:
                    return SoundGroup.ButtonsAndBuilding;
                case SoundId.Crossing:
                    return SoundGroup.LevelCrossings;
                case SoundId.News:
                case SoundId.GoodYear:
                case SoundId.BadYear:
                    return SoundGroup.News;
                default:
                    return SoundGroup.Vehicles;
            }
        }

        public bool Allows(SoundId sound)
        {
            if (volume <= 0f) return false;
            switch (GroupOf(sound))
            {
                case SoundGroup.ButtonsAndBuilding: return buttonsAndBuilding;
                case SoundGroup.Vehicles: return vehicles;
                case SoundGroup.LevelCrossings: return levelCrossings;
                default: return news;
            }
        }
    }
}
