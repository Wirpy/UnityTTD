using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ScriptDocsTests
    {
        [Test]
        public void TheExamplesInTheScriptGuideRead()
        {
            var guide = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "SCRIPTS.md"));
            var examples = Regex.Matches(guide, "```\n(.*?)```", RegexOptions.Singleline).Select(m => m.Groups[1].Value).ToList();
            Assert.AreEqual(3, examples.Count);
            foreach (var example in examples) Assert.IsNull(Script.Problem(example), example);
        }
    }
}
