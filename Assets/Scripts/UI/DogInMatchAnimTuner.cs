#if UNITY_EDITOR
using System;
using Perretes.AnimationSystem;
using Perretes.Combat;
using Perretes.Networking;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.UI
{
    /// <summary>
    /// Panel flotante en partida (solo en Unity Editor) para ajustar en vivo la animación procedural
    /// de cualquier perro de la arena y guardar los cambios directamente en su archivo .prefab
    /// con un solo clic sin perderlos al salir de Play Mode.
    /// </summary>
    public class DogInMatchAnimTuner : MonoBehaviour
    {
        private static DogInMatchAnimTuner instance;

        private bool panelOpen;
        private int selectedIndex;
        private string statusMessage;
        private bool statusIsError;
        private float statusTimer;
        private Vector2 scrollPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureCreated()
        {
            if (instance != null) return;
            var go = new GameObject("DogInMatchAnimTuner_EditorOnly");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DogInMatchAnimTuner>();
        }

        private void Update()
        {
            if (statusTimer > 0f)
            {
                statusTimer -= Time.unscaledDeltaTime;
                if (statusTimer <= 0f) statusMessage = null;
            }
        }

        private void OnGUI()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0) return;

            var anims = FindObjectsByType<DogProceduralAnimator25D>(FindObjectsSortMode.None);
            if (anims == null || anims.Length == 0) return;

            // Orden determinista por PlayerSlotIndex (P1 primero) para que nunca salte de perro entre frames
            Array.Sort(anims, (a, b) =>
            {
                var ha = a != null ? a.GetComponent<DogHealthAndStatus>() : null;
                var hb = b != null ? b.GetComponent<DogHealthAndStatus>() : null;
                int sa = ha != null && ha.PlayerSlotIndex > 0 ? ha.PlayerSlotIndex : 99;
                int sb = hb != null && hb.PlayerSlotIndex > 0 ? hb.PlayerSlotIndex : 99;
                if (sa != sb) return sa.CompareTo(sb);
                return string.CompareOrdinal(a != null ? a.name : "", b != null ? b.name : "");
            });

            // Boton discreto arriba a la derecha debajo del boton MENU (ESC)
            Rect toggleRect = new Rect(Screen.width - 178f, 66f, 162f, 32f);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = panelOpen ? new Color(0.18f, 0.72f, 0.95f, 0.95f) : new Color(0.12f, 0.14f, 0.22f, 0.88f);
            if (GUI.Button(toggleRect, panelOpen ? "✕ Cerrar Animación" : "⚙ Animación Perro"))
            {
                panelOpen = !panelOpen;
                if (!panelOpen)
                {
                    for (int i = 0; i < anims.Length; i++)
                        if (anims[i] != null) anims[i].LivePreviewMode = DogProceduralAnimator25D.LiveAnimPreviewMode.None;
                }
            }
            GUI.backgroundColor = prevBg;

            if (!panelOpen) return;

            if (selectedIndex >= anims.Length) selectedIndex = 0;
            var anim = anims[selectedIndex];
            if (anim == null) return;

            float panelW = 324f;
            float panelH = Mathf.Min(Screen.height - 120f, 575f);
            Rect boxRect = new Rect(16f, 70f, panelW, panelH);

            GUI.backgroundColor = new Color(0.08f, 0.10f, 0.16f, 0.94f);
            GUI.Box(boxRect, "");
            GUI.backgroundColor = prevBg;

            GUILayout.BeginArea(new Rect(boxRect.x + 10f, boxRect.y + 8f, boxRect.width - 20f, boxRect.height - 16f));

            GUILayout.Label("<b>AJUSTE DE ANIMACIÓN EN TIEMPO REAL</b>", RichHeaderStyle());

            // Selector de perro si hay varios en la arena
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀", GUILayout.Width(30)))
            {
                anim.LivePreviewMode = DogProceduralAnimator25D.LiveAnimPreviewMode.None;
                selectedIndex = (selectedIndex - 1 + anims.Length) % anims.Length;
                anim = anims[selectedIndex];
            }
            string dogLabel = anim.gameObject.name;
            var hp = anim.GetComponent<DogHealthAndStatus>();
            if (hp != null && !string.IsNullOrWhiteSpace(hp.DisplayName))
            {
                dogLabel = $"P{hp.PlayerSlotIndex} · {hp.DisplayName}";
            }
            GUILayout.Label($"<b>{dogLabel}</b>", RichCenterStyle());
            if (GUILayout.Button("▶", GUILayout.Width(30)))
            {
                anim.LivePreviewMode = DogProceduralAnimator25D.LiveAnimPreviewMode.None;
                selectedIndex = (selectedIndex + 1) % anims.Length;
                anim = anims[selectedIndex];
            }
            GUILayout.EndHorizontal();

            // Botones de Preview en el sitio para ver los cambios de sliders al instante!
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            DrawPreviewButton(anim, "Normal", DogProceduralAnimator25D.LiveAnimPreviewMode.None);
            DrawPreviewButton(anim, "Caminar", DogProceduralAnimator25D.LiveAnimPreviewMode.Walk);
            DrawPreviewButton(anim, "Correr", DogProceduralAnimator25D.LiveAnimPreviewMode.Dash);
            DrawPreviewButton(anim, "Volar", DogProceduralAnimator25D.LiveAnimPreviewMode.EarFlight);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(panelH - 164f));

            anim.CartoonExaggeration = DrawSlider("Exageración Cartoon", anim.CartoonExaggeration, 0.4f, 1.8f);
            anim.MaxSquashStretch = DrawSlider("Squash & Stretch", anim.MaxSquashStretch, 0.0f, 0.30f);
            anim.LegSpeedMultiplier = DrawSlider("Velocidad Patas", anim.LegSpeedMultiplier, 0.4f, 2.5f);
            anim.WalkCyclesPerSecond = DrawSlider("Ciclos Caminar /s", anim.WalkCyclesPerSecond, 0.8f, 4.5f);
            anim.DashCyclesPerSecond = DrawSlider("Ciclos Dash /s", anim.DashCyclesPerSecond, 1.5f, 6.0f);
            anim.WalkStepReach = DrawSlider("Alcance Paso", anim.WalkStepReach, 0.04f, 0.35f);
            anim.DashStepReach = DrawSlider("Alcance Dash", anim.DashStepReach, 0.08f, 0.45f);
            anim.StepClearanceHeight = DrawSlider("Altura Paso", anim.StepClearanceHeight, 0.02f, 0.25f);
            anim.DashStepClearanceHeight = DrawSlider("Altura Dash", anim.DashStepClearanceHeight, 0.04f, 0.32f);
            anim.FrontPawFoldAngle = DrawSlider("Pliegue Zarpa Del.", anim.FrontPawFoldAngle, 0f, 110f);
            anim.BackPawFoldAngle = DrawSlider("Pliegue Zarpa Tras.", anim.BackPawFoldAngle, 0f, 100f);
            anim.PawPushOffAngle = DrawSlider("Empuje Zarpa", anim.PawPushOffAngle, 0f, 80f);

            GUILayout.EndScrollView();

            GUILayout.Space(6);

            GUI.backgroundColor = new Color(0.18f, 0.85f, 0.42f, 1f);
            if (GUILayout.Button("💾 GUARDAR EN PREFAB DEL PERRO", GUILayout.Height(34)))
            {
                if (SaveAnimatorDirectlyToPrefab(anim, out string prefabName, out string err))
                {
                    statusMessage = $"¡Guardado en {prefabName}!";
                    statusIsError = false;
                    statusTimer = 4.0f;
                }
                else
                {
                    statusMessage = err;
                    statusIsError = true;
                    statusTimer = 5.0f;
                }
            }
            GUI.backgroundColor = prevBg;

            if (!string.IsNullOrEmpty(statusMessage))
            {
                Color prevCol = GUI.contentColor;
                GUI.contentColor = statusIsError ? new Color(1f, 0.42f, 0.42f) : new Color(0.35f, 1f, 0.58f);
                GUILayout.Label(statusMessage, RichCenterStyle());
                GUI.contentColor = prevCol;
            }

            GUILayout.EndArea();
        }

        private static void DrawPreviewButton(DogProceduralAnimator25D anim, string label, DogProceduralAnimator25D.LiveAnimPreviewMode mode)
        {
            Color prev = GUI.backgroundColor;
            bool active = anim.LivePreviewMode == mode;
            GUI.backgroundColor = active ? new Color(0.20f, 0.78f, 1.0f, 1f) : new Color(0.22f, 0.25f, 0.34f, 0.9f);
            if (GUILayout.Button(label, GUILayout.Height(24)))
            {
                anim.LivePreviewMode = mode;
            }
            GUI.backgroundColor = prev;
        }

        private static float DrawSlider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(135));
            GUILayout.FlexibleSpace();
            GUILayout.Label(value.ToString("0.00"), GUILayout.Width(42));
            GUILayout.EndHorizontal();
            return GUILayout.HorizontalSlider(value, min, max);
        }

        private static GUIStyle cachedHeaderStyle;
        private static GUIStyle RichHeaderStyle()
        {
            if (cachedHeaderStyle == null)
            {
                cachedHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true,
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 13
                };
            }
            return cachedHeaderStyle;
        }

        private static GUIStyle cachedCenterStyle;
        private static GUIStyle RichCenterStyle()
        {
            if (cachedCenterStyle == null)
            {
                cachedCenterStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
            }
            return cachedCenterStyle;
        }

        private static bool SaveAnimatorDirectlyToPrefab(DogProceduralAnimator25D sourceAnim, out string savedPrefabName, out string errorMsg)
        {
            savedPrefabName = string.Empty;
            errorMsg = string.Empty;

            if (sourceAnim == null)
            {
                errorMsg = "Sin animador seleccionado.";
                return false;
            }

            string prefabPath = ResolveSourcePrefabPath(sourceAnim.gameObject);
            if (string.IsNullOrEmpty(prefabPath))
            {
                errorMsg = $"No se encontró el .prefab de '{sourceAnim.gameObject.name}'.";
                return false;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null)
            {
                errorMsg = $"No se pudo abrir {prefabPath}.";
                return false;
            }

            try
            {
                var targetAnim = prefabRoot.GetComponent<DogProceduralAnimator25D>();
                if (targetAnim == null) targetAnim = prefabRoot.AddComponent<DogProceduralAnimator25D>();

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
                Debug.Log($"[Perretes] Animación guardada desde partida en: {prefabPath}");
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

        private static string ResolveSourcePrefabPath(GameObject runtimeGo)
        {
            if (runtimeGo == null) return null;

            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(runtimeGo);
            if (src != null)
            {
                string p = AssetDatabase.GetAssetPath(src);
                if (!string.IsNullOrEmpty(p) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    return p;
            }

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
}
#endif
