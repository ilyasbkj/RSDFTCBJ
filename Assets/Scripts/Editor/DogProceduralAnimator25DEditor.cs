#if UNITY_EDITOR
using System;
using Perretes.AnimationSystem;
using Perretes.Combat;
using Perretes.Networking;
using UnityEditor;
using UnityEngine;

namespace Perretes.EditorTools
{
    public static class DogAnimPrefabSaver
    {
        public static bool SaveAnimatorToSourcePrefab(DogProceduralAnimator25D sourceAnim, out string savedPrefabName, out string errorMsg)
        {
            savedPrefabName = string.Empty;
            errorMsg = string.Empty;

            if (sourceAnim == null)
            {
                errorMsg = "No hay ningún DogProceduralAnimator25D seleccionado.";
                return false;
            }

            string prefabPath = ResolveSourcePrefabPath(sourceAnim.gameObject);
            if (string.IsNullOrEmpty(prefabPath))
            {
                errorMsg = $"No se encontró el archivo .prefab para '{sourceAnim.gameObject.name}'.";
                return false;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null)
            {
                errorMsg = $"No se pudo abrir el prefab en {prefabPath}.";
                return false;
            }

            try
            {
                var targetAnim = prefabRoot.GetComponent<DogProceduralAnimator25D>();
                if (targetAnim == null)
                {
                    targetAnim = prefabRoot.AddComponent<DogProceduralAnimator25D>();
                }

                // Copiar todos los parametros ajustables de animacion preservando las referencias internas del prefab
                targetAnim.LocomotionWeight = sourceAnim.LocomotionWeight;
                targetAnim.CartoonExaggeration = sourceAnim.CartoonExaggeration;
                targetAnim.MaxSquashStretch = sourceAnim.MaxSquashStretch;
                targetAnim.LegSpeedMultiplier = sourceAnim.LegSpeedMultiplier;
                targetAnim.WalkCyclesPerSecond = sourceAnim.WalkCyclesPerSecond;
                targetAnim.DashCyclesPerSecond = sourceAnim.DashCyclesPerSecond;
                targetAnim.WalkStepReach = sourceAnim.WalkStepReach;
                targetAnim.DashStepReach = sourceAnim.DashStepReach;
                targetAnim.StepClearanceHeight = sourceAnim.StepClearanceHeight;
                targetAnim.DashStepClearanceHeight = sourceAnim.DashStepClearanceHeight;
                targetAnim.FrontPawFoldAngle = sourceAnim.FrontPawFoldAngle;
                targetAnim.BackPawFoldAngle = sourceAnim.BackPawFoldAngle;
                targetAnim.PawPushOffAngle = sourceAnim.PawPushOffAngle;

                EditorUtility.SetDirty(targetAnim);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                AssetDatabase.SaveAssets();

                savedPrefabName = System.IO.Path.GetFileName(prefabPath);
                Debug.Log($"[Perretes] Configuración de animación guardada en prefab: {prefabPath}");
                return true;
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        public static string ResolveSourcePrefabPath(GameObject runtimeGo)
        {
            if (runtimeGo == null) return null;

            // 1. Si es instancia directa de un prefab en escena o asset
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(runtimeGo);
            if (src != null)
            {
                string p = AssetDatabase.GetAssetPath(src);
                if (!string.IsNullOrEmpty(p) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    return p;
            }

            // 2. Buscar en el catalogo de PerretesMatchManager comparando el Profile (DogFighterProfileSO)
            var combat = runtimeGo.GetComponent<DogCombatController>();
            var health = runtimeGo.GetComponent<DogHealthAndStatus>();
            DogFighterProfileSO profile = combat != null ? combat.Profile : (health != null ? health.Profile : null);

            var mm = PerretesMatchManager.Instance;
            if (mm != null && mm.Characters != null)
            {
                for (int i = 0; i < mm.Characters.Length; i++)
                {
                    var pf = mm.Characters[i].FighterPrefab;
                    if (pf == null) continue;
                    var pfCombat = pf.GetComponent<DogCombatController>();
                    if (profile != null && pfCombat != null && pfCombat.Profile == profile)
                    {
                        string p = AssetDatabase.GetAssetPath(pf);
                        if (!string.IsNullOrEmpty(p)) return p;
                    }
                }
            }

            // 3. Buscar en Assets/Prefabs/Network y Assets/Prefabs por Profile o nombre limpio
            string cleanName = runtimeGo.name
                .Replace("(Clone)", "")
                .Replace("Local_P1_", "")
                .Replace("Local_P2_", "")
                .Replace("Online_P1_", "")
                .Replace("Online_P2_", "")
                .Replace("Online_P3_", "")
                .Replace("Online_P4_", "")
                .Replace("Training_P1_", "")
                .Replace("Training_Dummy_", "")
                .Trim();

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Network", "Assets/Prefabs" });
            string fallbackByName = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (pf == null) continue;

                if (profile != null)
                {
                    var pfCombat = pf.GetComponent<DogCombatController>();
                    if (pfCombat != null && pfCombat.Profile == profile)
                    {
                        return path;
                    }
                }

                string fileNoExt = System.IO.Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileNoExt, cleanName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fileNoExt, cleanName + "_NetFighter", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackByName = path;
                }
            }

            return fallbackByName;
        }
    }

    [CustomEditor(typeof(DogProceduralAnimator25D))]
    public class DogProceduralAnimator25DEditor : Editor
    {
        private string lastFeedback;
        private bool lastWasError;

        public override void OnInspectorGUI()
        {
            var anim = (DogProceduralAnimator25D)target;

            // Barra superior destacada para guardar al prefab incluso durante Play Mode
            EditorGUILayout.BeginVertical("box");
            GUI.backgroundColor = new Color(0.22f, 0.85f, 0.45f, 1f);
            string btnLabel = Application.isPlaying
                ? "💾 Guardar Animación al Prefab (Play Mode)"
                : "💾 Guardar Animación en el Prefab";
            if (GUILayout.Button(btnLabel, GUILayout.Height(30)))
            {
                if (DogAnimPrefabSaver.SaveAnimatorToSourcePrefab(anim, out string prefabName, out string err))
                {
                    lastFeedback = $"¡Guardado correctamente en {prefabName}!";
                    lastWasError = false;
                }
                else
                {
                    lastFeedback = err;
                    lastWasError = true;
                }
            }
            GUI.backgroundColor = Color.white;

            if (!string.IsNullOrEmpty(lastFeedback))
            {
                EditorGUILayout.HelpBox(lastFeedback, lastWasError ? MessageType.Error : MessageType.Info);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);
            DrawDefaultInspector();
        }
    }
}
#endif
