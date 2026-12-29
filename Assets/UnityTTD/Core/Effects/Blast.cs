using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Something that blew up in a step, for the view to show. It changes nothing in the game: it
    /// is not saved, and nothing in the simulation reads it.
    /// </summary>
    public struct Blast
    {
        public float X;
        public float Y;
        public bool Large;

        public Blast(float x, float y, bool large)
        {
            X = x;
            Y = y;
            Large = large;
        }
    }

    public partial class Simulation
    {
        /// <summary>Blasts that nobody has taken are forgotten past this many.</summary>
        private const int MostBlasts = 64;

        private readonly List<Blast> blasts = new List<Blast>();

        /// <summary>How many things have blown up, and where the last one was, for whoever listens.</summary>
        internal int BlastsMade { get; private set; }
        internal Blast LastBlast { get; private set; }

        /// <summary>X and Y are in tiles, where 0.5, 0.5 is the middle of the first.</summary>
        private void Explode(float x, float y, bool large = true)
        {
            if (blasts.Count >= MostBlasts) blasts.RemoveAt(0);
            LastBlast = new Blast(x, y, large);
            blasts.Add(LastBlast);
            BlastsMade++;
        }

        private void Explode(TileCoord tile, bool large = true) => Explode(tile.X + 0.5f, tile.Y + 0.5f, large);

        private void Explode(RoadVehicle vehicle)
        {
            vehicle.GetSegment(out var from, out var to, out var fraction);
            Explode(from.X + 0.5f + (to.X - from.X) * fraction, from.Y + 0.5f + (to.Y - from.Y) * fraction);
        }

        /// <summary>Hands over what has blown up since the last call.</summary>
        public void TakeBlasts(List<Blast> into)
        {
            into.AddRange(blasts);
            blasts.Clear();
        }
    }
}
