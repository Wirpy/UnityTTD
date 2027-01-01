using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

/// <summary>Builds the Windows player the self-test runs (tools/selftest.ps1, docs/SELFTEST.md).</summary>
public static class SelfTestBuild
{
    public static void Build()
    {
        var arguments = Environment.GetCommandLineArgs();
        var output = arguments[Array.IndexOf(arguments, "-selftestoutput") + 1];
        // A name of its own gives the test player its own saves, options and scores, apart from the game's.
        var name = PlayerSettings.productName;
        PlayerSettings.productName = name + " SelfTest";
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Main.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
            });
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        finally
        {
            PlayerSettings.productName = name;
        }
    }
}
