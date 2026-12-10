#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Tulou.EditorTools
{
    /// <summary>
    /// Windows x64 打包脚本。
    /// 菜单：Tulou ▸ 构建 ▸ Windows x64
    /// 命令行：-executeMethod Tulou.EditorTools.TulouBuild.BuildWindows
    /// </summary>
    public static class TulouBuild
    {
        private const string ProductName = "土楼最终定稿";
        private const string ExeName = "TulouFinal";
        private const string ScenePath = "Assets/Scenes/Tulou_PCVR.unity";
        private const string OutputDir = "Builds/土楼最终定稿";

        [MenuItem("Tulou/构建/Windows x64")]
        public static void BuildWindows()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = "1.0";

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            Directory.CreateDirectory(OutputDir);
            string exePath = Path.Combine(OutputDir, ExeName + ".exe");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(string.Format("[TulouBuild] result={0} size={1} bytes time={2} output={3}",
                summary.result, summary.totalSize, summary.totalTime, exePath));

            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage message in step.messages)
                {
                    if (message.type == LogType.Error || message.type == LogType.Exception)
                    {
                        Debug.LogError("[TulouBuild] " + message.content);
                    }
                }
            }

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[TulouBuild] 打包失败: " + summary.result);
                EditorApplication.Exit(1);
            }

            Debug.Log("[TulouBuild] 打包完成: " + Path.GetFullPath(exePath));
        }
    }
}
#endif
