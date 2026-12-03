using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Reflex.EditorTools
{
    /// Command-line and menu builds. The game builds itself at runtime (Boot.cs), so the scene is empty.
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Reflex/Build Windows")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Build/Win/Reflex.exe");

        [MenuItem("Reflex/Build WebGL")]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "Build/WebGL");

        static void Build(BuildTarget target, string output)
        {
            EnsureScene();
            EnsureMaterial();
            EnsureIcon();
            PlayerSettings.productName = "Reflex";
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false; // ignored where the licence requires the splash
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.03f, 0.05f, 0.11f);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[BUILD] {target} {s.result} errors={s.totalErrors} size={s.totalSize / 1024}KB time={s.totalTime.TotalSeconds:F0}s -> {output}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// Primitives use this material so the Standard shader is included in the player build.
        static void EnsureMaterial()
        {
            const string path = "Assets/Resources/ReflexLit.mat";
            if (File.Exists(path)) return;
            Directory.CreateDirectory("Assets/Resources");
            var m = new Material(Shader.Find("Standard")) { enableInstancing = true };
            m.SetFloat("_Glossiness", 0.15f);
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
        }

        /// App icon drawn from code (no image assets): night-blue tile, sky disc, gold ring.
        static void EnsureIcon()
        {
            const string path = "Assets/Editor/Icon.png";
            if (!File.Exists(path))
            {
                const int n = 256;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var bg = new Color(0.05f, 0.09f, 0.17f); var sky = new Color(0.45f, 0.82f, 1f); var gold = new Color(1f, 0.84f, 0.35f);
                float c = n / 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // rounded square, radius 48
                        float qx = Mathf.Max(Mathf.Abs(x + 0.5f - c) - (c - 48), 0), qy = Mathf.Max(Mathf.Abs(y + 0.5f - c) - (c - 48), 0);
                        float tile = Mathf.Clamp01(48 - Mathf.Sqrt(qx * qx + qy * qy));
                        float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                        var col = bg;
                        col = Color.Lerp(col, gold, Mathf.Clamp01(Mathf.Min(d - 78, 100 - d)));  // ring 78..100
                        col = Color.Lerp(col, sky, Mathf.Clamp01(52 - d));                       // disc r52
                        col.a = tile;
                        t.SetPixel(x, y, col);
                    }
                File.WriteAllBytes(path, t.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
