using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>One-command Windows player build for the finished Wyrdlands scene.</summary>
public static class WyrdBuild
{
    public static void BuildWindows()
    {
        var sw = Stopwatch.StartNew();
        string root = Directory.GetParent(Application.dataPath).FullName;
        string dir = Path.Combine(root, "Build", "Wyrdlands");
        Directory.CreateDirectory(dir);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(WyrdRuntimeSetup.ScenePath, true) };
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { WyrdRuntimeSetup.ScenePath },
            locationPathName = Path.Combine(dir, "Wyrdlands.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        long bytes = 0;
        if (Directory.Exists(dir))
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) bytes += new FileInfo(f).Length;
        UnityEngine.Debug.Log("WYRD_BUILDPLAYER " + report.summary.result + " errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings + " bytes=" + bytes + " seconds=" + Math.Round(sw.Elapsed.TotalSeconds, 1) + " out=" + dir);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(2);
    }
}
