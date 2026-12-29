using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// The looks of whoever runs a company, as one number, so that it can be noted down and typed
    /// in again. Each part has a few choices; the game draws them.
    /// </summary>
    public static class ManagerFace
    {
        public static readonly string[] Parts = { "Skin", "Hair", "Hair colour", "Eyes", "Nose", "Mouth", "Glasses", "Beard", "Clothes" };
        public static readonly int[] Choices = { 5, 8, 6, 4, 4, 5, 3, 5, 6 };

        /// <summary>How many different faces there are.</summary>
        public static int Count
        {
            get
            {
                int count = 1;
                foreach (int choices in Choices) count *= choices;
                return count;
            }
        }

        private static int Wrap(int face) => ((face % Count) + Count) % Count;

        public static int Get(int face, int part)
        {
            face = Wrap(face);
            for (int i = 0; i < part; i++) face /= Choices[i];
            return face % Choices[part];
        }

        public static int With(int face, int part, int choice)
        {
            int step = 1;
            for (int i = 0; i < part; i++) step *= Choices[i];
            int wanted = ((choice % Choices[part]) + Choices[part]) % Choices[part];
            return Wrap(face) + (wanted - Get(face, part)) * step;
        }

        /// <summary>The face a company has until it picks one, different for each.</summary>
        public static int Usual(int company) => (int)((2654435761L * (company + 1) + 12345) % Count);
    }

    public partial class Company
    {
        /// <summary>The face the player picked, or -1 for the usual one.</summary>
        internal int face = -1;
        public int Face => face >= 0 ? face : ManagerFace.Usual(Id);
    }

    public partial class Simulation
    {
        public CommandResult SetManagerFace(int face)
        {
            if (face < 0 || face >= ManagerFace.Count) return CommandResult.Fail("There is no such face.");
            Company.face = face;
            return CommandResult.Success;
        }
    }

    public sealed class SetManagerFaceCommand : Command
    {
        public int Face;

        public SetManagerFaceCommand()
        {
        }

        public SetManagerFaceCommand(int face) => Face = face;

        protected internal override CommandResult Run(Simulation game) => game.SetManagerFace(Face);
    }
}
