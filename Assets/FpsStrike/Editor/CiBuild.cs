using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FpsStrike.EditorTools
{
    /// <summary>
    /// 배치 모드 빌드용: Unity -batchmode -quit -projectPath . -executeMethod FpsStrike.EditorTools.CiBuild.Mac
    /// </summary>
    public static class CiBuild
    {
        public static void Mac() => Build(BuildTarget.StandaloneOSX, "Builds/Mac/FpsStrike.app");
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/FpsStrike.exe");
        public static void WebGL() => Build(BuildTarget.WebGL, "Builds/WebGL");

        static void Build(BuildTarget target, string path)
        {
            typeof(FpsStrikeSetup).GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { false });
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/FpsStrike/Scenes/FpsStrike.unity" },
                locationPathName = path, target = target, options = BuildOptions.None
            });
            Debug.Log("[CiBuild] result=" + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
