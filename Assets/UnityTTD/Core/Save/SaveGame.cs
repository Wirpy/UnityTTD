using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>A saved game that cannot be written or read. The message is fit to show the player.</summary>
    public class SaveException : Exception
    {
        public SaveException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// A game as bytes: gzipped JSON. This is our own format, not OpenTTD's.
    ///
    /// Adding something to the game: write it in the matching method in SaveState.cs under a new
    /// name, and read it back with a fallback that suits saves made without it. No version change
    /// is needed for that. Raise Version only if an existing name changes meaning, and then make
    /// the reader handle the older numbers too.
    /// </summary>
    public static class SaveGame
    {
        public const int Version = 1;
        private const string Format = "UnityTTD save";

        public static byte[] Write(Simulation simulation)
        {
            var file = new SaveNode();
            file.Set("format", Format);
            file.Set("version", Version);
            file.Set("game", simulation.ToSave());
            var text = Encoding.UTF8.GetBytes(SaveText.Write(file));

            using (var packed = new MemoryStream())
            {
                using (var zip = new GZipStream(packed, CompressionMode.Compress, true)) zip.Write(text, 0, text.Length);
                return packed.ToArray();
            }
        }

        /// <summary>The game as it was saved, ready to carry on.</summary>
        public static Simulation Read(byte[] data)
        {
            SaveNode file;
            try
            {
                using (var zip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress))
                using (var reader = new StreamReader(zip, Encoding.UTF8))
                {
                    file = SaveText.Read(reader.ReadToEnd());
                }
                if (file.GetString("format") != Format) throw new SaveException("That is not a saved game.");
            }
            catch (Exception error) when (!(error is SaveException))
            {
                throw new SaveException("That file is damaged or is not a saved game.", error);
            }

            if (file.GetInt("version") > Version)
            {
                throw new SaveException("That game was saved by a newer version of UnityTTD.");
            }

            try
            {
                return Simulation.FromSave(file.GetNode("game"));
            }
            catch (Exception error)
            {
                throw new SaveException("The saved game is damaged and cannot be loaded.", error);
            }
        }
    }
}
