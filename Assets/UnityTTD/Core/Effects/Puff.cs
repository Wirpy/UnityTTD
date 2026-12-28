namespace UnityTTD.Core
{
    public enum EffectKind { Chimney, Steam, Diesel, Spark, ExplosionLarge, ExplosionSmall, Breakdown, CrashSmoke }

    /// <summary>
    /// One smoke cloud, spark or explosion. It is timed in ticks of 27 milliseconds of game time,
    /// with OpenTTD's frame counts and speeds, and drawn with OpenGFX's sprite for the frame.
    /// </summary>
    public class Puff
    {
        public const float TickSeconds = CargoNetwork.TickSeconds;

        public EffectKind Kind;
        /// <summary>In tiles, where 0.5, 0.5 is the middle of the first.</summary>
        public float X;
        public float Y;
        /// <summary>Sprite pixels above what it stands on, before it has risen.</summary>
        public float Lift;
        /// <summary>The height it stands on, in levels of land; not a number if that is the ground.</summary>
        public float Level = float.NaN;
        /// <summary>Game seconds since it appeared.</summary>
        public float Age;
        /// <summary>Stays, going round its frames, until it is taken away.</summary>
        public bool Lasting;

        public int Ticks => (int)(Age / TickSeconds);

        public static int Frames(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.Chimney: return 8;
                case EffectKind.Steam: return 5;
                case EffectKind.Diesel: return 6;
                case EffectKind.Spark: return 6;
                case EffectKind.ExplosionLarge: return 16;
                case EffectKind.ExplosionSmall: return 12;
                case EffectKind.Breakdown: return 4;
                default: return 5;
            }
        }

        /// <summary>Which frame to show, or -1 once it is over.</summary>
        public int Frame
        {
            get
            {
                int t = Ticks;
                if (Lasting) return t / 8 % Frames(Kind);
                int frame;
                switch (Kind)
                {
                    case EffectKind.Steam:
                    case EffectKind.CrashSmoke: frame = (t + 8) / 16; break;
                    case EffectKind.Diesel: frame = (t + 7) / 8; break;
                    case EffectKind.Spark: frame = t / 3; break;
                    case EffectKind.ExplosionLarge:
                    case EffectKind.ExplosionSmall: frame = t / 4; break;
                    default: frame = t / 8; break;
                }
                return frame < Frames(Kind) ? frame : -1;
            }
        }

        /// <summary>Sprite pixels it has gone up since it appeared.</summary>
        public float Rise =>
            Kind == EffectKind.Steam ? Ticks / 8 : Kind == EffectKind.Diesel || Kind == EffectKind.CrashSmoke ? Ticks / 4 : 0;
    }
}
