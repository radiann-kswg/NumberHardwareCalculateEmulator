using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NumberHardware
{
    public static class WebBuild
    {
        /// <summary>Build/NumberHardwareCalculateEmulator/ に Web ビルドを作る。Pages と同じく、リポジトリ名の下の階層で開けるようにする。</summary>
        [MenuItem("Tools/Web ビルド")]
        public static void Run()
        {
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "Build/NumberHardwareCalculateEmulator", BuildTarget.WebGL, BuildOptions.None);
            Debug.Log($"Build result: {report.summary.result}, errors {report.summary.totalErrors}, {report.summary.totalSize} bytes");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
