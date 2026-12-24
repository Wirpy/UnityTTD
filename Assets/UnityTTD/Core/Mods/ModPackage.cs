using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace UnityTTD.Core
{
    /// <summary>A mod that could not be installed. The message is fit to show the player.</summary>
    public class ModException : Exception
    {
        public ModException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// A mod as one zip file, to pass around. It is unpacked into the mods folder. Only kinds of
    /// file the game reads are taken out, none of them programs, and nothing can be written
    /// outside the mod's own folder.
    /// </summary>
    public static class ModPackage
    {
        public const long LargestPackage = 100 * 1024 * 1024;
        private const long LargestUnpacked = 300 * 1024 * 1024;
        private const int MostFiles = 2000;

        private static readonly HashSet<string> Kinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".json", ".script", ".png", ".jpg", ".wav", ".bytes", ".txt", ".md",
        };

        /// <summary>The files and folders that make a zip a mod, at its top or in one folder.</summary>
        private static readonly string[] Parts = { "content.json", "settings.json", "game.script", "ai.script", "heightmaps/", "graphics/", "sounds/", "music/" };

        /// <summary>A folder name made from a file name or web address.</summary>
        public static string NameFrom(string source)
        {
            var text = (source ?? "").Split('?', '#')[0].TrimEnd('/', '\\');
            text = text.Substring(text.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            if (text.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) text = text.Substring(0, text.Length - 4);
            var name = new System.Text.StringBuilder();
            foreach (var c in text)
            {
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '.') name.Append(c);
                else if (c == '_') name.Append(' ');
                if (name.Length == 60) break;
            }
            var result = name.ToString().Trim(' ', '.');
            return result.Length == 0 ? "mod" : result;
        }

        /// <summary>Unpacks the zip as a mod, replacing one of the same name. Returns its name.</summary>
        public static string Install(Stream zip, string modsFolder, string source)
        {
            var name = NameFrom(source);
            // Left out of the game until it is all there.
            var fresh = Path.Combine(modsFolder, "_installing");
            try
            {
                using (var archive = new ZipArchive(zip, ZipArchiveMode.Read, true))
                {
                    if (archive.Entries.Count > MostFiles) throw new ModException("That mod has too many files.");
                    var top = TopFolder(archive);
                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                    Directory.CreateDirectory(fresh);
                    long total = 0;
                    var buffer = new byte[81920];
                    foreach (var entry in archive.Entries)
                    {
                        var path = entry.FullName.Replace('\\', '/');
                        if (!path.StartsWith(top, StringComparison.Ordinal) || path.EndsWith("/", StringComparison.Ordinal)) continue;
                        path = path.Substring(top.Length);
                        if (!Safe(path) || !Kinds.Contains(Path.GetExtension(path))) continue;

                        var target = Path.Combine(fresh, path);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        // Counted as it is read, since what a zip says about sizes can be false.
                        using (var from = entry.Open())
                        using (var to = File.Create(target))
                        {
                            int read;
                            while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                total += read;
                                if (total > LargestUnpacked) throw new ModException("That mod is too large.");
                                to.Write(buffer, 0, read);
                            }
                        }
                    }
                }
                var installed = Path.Combine(modsFolder, name);
                if (Directory.Exists(installed)) Directory.Delete(installed, true);
                Directory.Move(fresh, installed);
                return name;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException
                || error is NotSupportedException || error is ArgumentException)
            {
                throw new ModException($"The mod could not be installed: {error.Message}", error);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    // It stays left out of the game, and is cleared next time.
                }
            }
        }

        /// <summary>"" if the mod's parts are at the top of the zip, or the folder they are in.</summary>
        private static string TopFolder(ZipArchive archive)
        {
            string found = null;
            foreach (var entry in archive.Entries)
            {
                var path = entry.FullName.Replace('\\', '/');
                if (IsPart(path)) return "";
                int slash = path.IndexOf('/');
                if (found == null && slash > 0 && IsPart(path.Substring(slash + 1))) found = path.Substring(0, slash + 1);
            }
            return found ?? throw new ModException("That zip has nothing in it that the game reads.");
        }

        private static bool IsPart(string path) => Array.Exists(Parts, part =>
            part.EndsWith("/", StringComparison.Ordinal) ? path.StartsWith(part, StringComparison.OrdinalIgnoreCase) && path.Length > part.Length
                : string.Equals(path, part, StringComparison.OrdinalIgnoreCase));

        private static bool Safe(string path)
        {
            if (path.Length == 0 || path.Length > 200 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.IndexOf(':') >= 0) return false;
            foreach (var part in path.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)) return false;
            }
            return true;
        }
    }
}
