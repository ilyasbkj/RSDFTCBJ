#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.EditorTools
{
    public static class PerretesBuildCli
    {
        private const string OutputDir = @"C:\Users\yuiop\Desktop\PerretesBuild";
        private const string OutputExe = @"C:\Users\yuiop\Desktop\PerretesBuild\Perretes.exe";

        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/MainMenuScene.unity",
            "Assets/Scenes/SampleScene.unity",
            "Assets/Scenes/Arena_ColiseoNocturno.unity"
        };

        [MenuItem("Perretes/Build Windows 64-bit Limpia (Desktop)")]
        public static void BuildWindows64Clean()
        {
            BuildInternal(development: false);
        }

        public static void BuildWindows64CleanBatch()
        {
            int exitCode = BuildInternal(development: false) ? 0 : 1;
            EditorApplication.Exit(exitCode);
        }

        public static void BuildWindows64DevBatch()
        {
            int exitCode = BuildInternal(development: true) ? 0 : 1;
            EditorApplication.Exit(exitCode);
        }

        private static void SanitizeAllBuildScenes()
        {
            Material dustMat = GetOrCreateDustMaterial();
            string initialScenePath = SceneManager.GetActiveScene().path;

            foreach (string scenePath in BuildScenes)
            {
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                bool dirty = false;
                int removedMissing = 0;
                int fixedMats = 0;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        if (missing > 0)
                        {
                            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                            removedMissing += missing;
                            dirty = true;
                        }

                        var psr = t.GetComponent<ParticleSystemRenderer>();
                        if (psr != null && dustMat != null)
                        {
                            Material current = psr.sharedMaterial;
                            if (current == null || (!AssetDatabase.Contains(current) && current.name.Contains("Sprites/Default")))
                            {
                                psr.sharedMaterial = dustMat;
                                fixedMats++;
                                dirty = true;
                            }
                        }
                    }
                }

                if (dirty)
                {
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[PerretesBuildCli] Escena saneada '{scenePath}': missingScripts={removedMissing}, unsavedParticleMats={fixedMats}");
                }
            }

            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(initialScenePath) && File.Exists(initialScenePath))
                EditorSceneManager.OpenScene(initialScenePath, OpenSceneMode.Single);
        }

        private static Material GetOrCreateDustMaterial()
        {
            const string path = "Assets/Materials/Showroom/Mat_ParticleDust.mat";
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Showroom"))
                AssetDatabase.CreateFolder("Assets/Materials", "Showroom");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (s == null) return null;
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool BuildInternal(bool development)
        {
            SanitizeAllBuildScenes();

            try
            {
                if (Directory.Exists(OutputDir))
                {
                    foreach (string file in Directory.GetFiles(OutputDir))
                        File.Delete(file);
                    foreach (string dir in Directory.GetDirectories(OutputDir))
                        Directory.Delete(dir, true);
                }
                else
                {
                    Directory.CreateDirectory(OutputDir);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PerretesBuildCli] No se pudo limpiar {OutputDir}: {ex.Message}");
                return false;
            }

            // Sin CompressWithLz4 (evita corrupcion de data.unity3d) y con CleanBuildCache
            BuildOptions opts = BuildOptions.CleanBuildCache;
            if (development)
                opts |= BuildOptions.Development;

            var buildOptions = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = OutputExe,
                target = BuildTarget.StandaloneWindows64,
                options = opts
            };

            Debug.Log($"[PerretesBuildCli] Iniciando build limpia Windows64 (dev={development}) en {OutputExe}...");
            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[PerretesBuildCli] BUILD OK! Tamaño: {summary.totalSize / (1024f * 1024f):F2} MB, Tiempo: {summary.totalTime.TotalSeconds:F1}s, Warnings: {summary.totalWarnings}");
                return true;
            }

            Debug.LogError($"[PerretesBuildCli] BUILD FALLIDA: {summary.result} (Errores: {summary.totalErrors})");
            return false;
        }
    }
}
#endif
