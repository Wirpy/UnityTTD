using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class DeterminismTests
    {
        [Test]
        public void OurSinesAndPowersAreRight()
        {
            for (int i = -5000; i <= 5000; i++)
            {
                double angle = i * 0.0137;
                Assert.AreEqual(Math.Sin(angle), DeterministicMath.Sin(angle), 1e-12, $"sin {angle}");
                Assert.AreEqual(Math.Cos(angle), DeterministicMath.Cos(angle), 1e-12, $"cos {angle}");
            }
            Assert.AreEqual(1.0, DeterministicMath.Pow(0.85, 0));
            Assert.AreEqual(Math.Pow(0.85, 12), DeterministicMath.Pow(0.85, 12), 1e-12);
        }

        /// <summary>
        /// These run different code on different processors, which puts network games out of step.
        /// Use DeterministicMath. Audio is made on each computer for itself, so it may differ.
        /// </summary>
        [Test]
        public void GameLogicUsesNoMathThatDiffersBetweenComputers()
        {
            var banned = new Regex(@"\bMathf?\.(Sin|Cos|Tan|Sinh|Cosh|Tanh|Asin|Acos|Atan|Atan2|Pow|Exp|Log|Log10|Cbrt)\b|\bSystem\.Numerics\b");
            var core = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ThisFile())), "Core");
            var found = "";
            foreach (var file in Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains(Path.DirectorySeparatorChar + "Audio" + Path.DirectorySeparatorChar)) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var code = lines[i].TrimStart();
                    if (!code.StartsWith("//") && banned.IsMatch(code)) found += $"\n{Path.GetFileName(file)}:{i + 1}: {code}";
                }
            }
            Assert.IsEmpty(found, found);
        }

        private static string ThisFile([CallerFilePath] string path = "") => path;
    }
}
