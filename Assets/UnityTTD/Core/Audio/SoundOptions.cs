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
        public bool disasters = true;
        public bool ambient = true;
        public bool music = true;
        /// <summary>Which tunes play: 0 all of them, 1 and 2 the player's own lists.</summary>
        public int playlist;
        public bool shuffle;
        /// <summary>The names of the tunes in the player's own lists, in order.</summary>
        public string[] custom1 = new string[0];
        public string[] custom2 = new string[0];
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
                case SoundId.Applause:
                    return SoundGroup.News;
                case SoundId.Explosion:
                case SoundId.TrainCrash:
                    return SoundGroup.Disasters;
                case SoundId.FactoryWhistle:
                case SoundId.MineHeadgear:
                case SoundId.PowerSpark:
                case SoundId.Sheep:
                case SoundId.Cow:
                case SoundId.Horse:
                case SoundId.Sawmill:
                    return SoundGroup.Ambient;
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
                case SoundGroup.Disasters: return disasters;
                case SoundGroup.Ambient: return ambient;
                default: return news;
            }
        }
    }
}
