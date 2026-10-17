using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Perception.BuildTools
{
    public static class PlaytestBuild
    {
        private static string _previousJdk;
        private static System.Reflection.PropertyInfo _jdkProperty;
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Windows/piror.exe");
        public static void Android()
        {
            // 仅本机构建缺少内置 JDK 时使用已校验的工具包；云构建沿用容器工具链。
            string jdk = Path.GetFullPath("../Toolchain/jdk");
            if (Directory.Exists(jdk))
            {
                var type = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
                _jdkProperty = type?.GetProperty("jdkRootPath");
                if (_jdkProperty == null) throw new Exception("Android build support missing");
                _previousJdk = (string)_jdkProperty.GetValue(null);
                _jdkProperty.SetValue(null, jdk);
            }
            Build(BuildTarget.Android, "Android/piror.apk");
        }
        public static void IOS() => Build(BuildTarget.iOS, "iOS");
        private static void Build(BuildTarget target, string path)
        {
            try
            {
                string root = Environment.GetEnvironmentVariable("PLAYTEST_OUTPUT");
                var args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "-playtestOutput");
                if (index >= 0 && index + 1 < args.Length) root = Path.GetFullPath(args[index + 1]);
                if (string.IsNullOrEmpty(root)) root = Path.GetFullPath("../Builds");
                Directory.CreateDirectory(root);
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length != 3 || !scenes[0].EndsWith("Start Scene.unity")) throw new Exception("Unexpected build scene list");
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.productName = "piror";
                PlayerSettings.bundleVersion = "0.1.20261017";
                var group = BuildPipeline.GetBuildTargetGroup(target);
                if (target == BuildTarget.Android)
                {
                    PlayerSettings.SetApplicationIdentifier(group, "com.xxl1590.emergence");
                    PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.IL2CPP);
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
                    PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.Android.bundleVersionCode = 20261017;
                    EditorUserBuildSettings.buildAppBundle = false;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                }
                if (target == BuildTarget.iOS)
                {
                    PlayerSettings.SetApplicationIdentifier(group, "com.xxl1590.emergence");
                    PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.IL2CPP);
                    PlayerSettings.iOS.targetOSVersionString = "13.0";
                }
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes, target = target, locationPathName = Path.Combine(root, path),
                    options = BuildOptions.CompressWithLz4HC | BuildOptions.DetailedBuildReport
                });
#if UNITY_IOS
                if (target == BuildTarget.iOS && report.summary.result == BuildResult.Succeeded)
                {
                    string projectPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(Path.Combine(root, path));
                    var project = new UnityEditor.iOS.Xcode.PBXProject();
                    project.ReadFromFile(projectPath);
                    string main = project.GetUnityMainTargetGuid();
                    project.SetBuildProperty(main, "CODE_SIGN_STYLE", "Manual");
                    project.SetBuildProperty(main, "PROVISIONING_PROFILE_SPECIFIER", "$(EMERGENCE_PROFILE)");
                    project.SetBuildProperty(project.GetUnityFrameworkTargetGuid(), "PROVISIONING_PROFILE_SPECIFIER", "");
                    project.WriteToFile(projectPath);
                }
#endif
                string summary = $"{target}: {report.summary.result}\nErrors: {report.summary.totalErrors}\nBytes: {report.summary.totalSize}\n";
                File.WriteAllText(Path.Combine(root, target + ".txt"), summary);
                if (report.summary.result != BuildResult.Succeeded) throw new Exception(summary);
                RestoreTools();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); RestoreTools(); EditorApplication.Exit(1); }
        }
        private static void RestoreTools()
        {
            if (_previousJdk != null) _jdkProperty.SetValue(null, _previousJdk);
        }
    }
}
