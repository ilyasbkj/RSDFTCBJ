#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Perretes.AnimationSystem;
using Perretes.Combat;
using Perretes.Core;
using Perretes.Movement;
using Perretes.Networking;
using Perretes.Rigging;
using Perretes.UI;
using Perretes.VFX;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Herramienta de 1 clic para convertir cualquier modelo 3D importado (FBX/GLB de DogAutoRigger o descargado)
    /// en un Perro Luchador 100% funcional (Movimiento 2.5D, IK Procedural, Combate, Shader Cartoon Smash y Red NGO).
    ///
    /// Accesos disponibles en Unity:
    ///   - Clic derecho en la Jerarquia -> Perretes -> Convertir en Perro Luchador (Auto-Setup Completo)
    ///   - Clic derecho en la Jerarquia -> Perretes -> Convertir y Guardar Prefab de Red (Listo para Online)
    ///   - Clic derecho en Project (sobre FBX/Prefab) -> Perretes -> Crear Prefab de Perro Luchador
    ///   - Barra superior -> Perretes -> Convertir Seleccion en Perro Luchador
    /// </summary>
    public static class PerretesAutoDogBuilderEditor
    {
        private const string CombatDataDir = "Assets/Data/Combat";
        private const string FighterMatDir = "Assets/Materials/Fighters";
        private const string NetworkPrefabDir = "Assets/Prefabs/Network";
        private const string NetworkListAssetPath = "Assets/Data/PerretesNetworkPrefabs.asset";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string NeonScenePath = "Assets/Scenes/Arena_ColiseoNocturno.unity";

        private static readonly Color[] AutoRosterColors =
        {
            new Color(0.20f, 0.86f, 0.62f, 1f),
            new Color(0.68f, 0.38f, 1.00f, 1f),
            new Color(1.00f, 0.48f, 0.16f, 1f),
            new Color(0.18f, 0.76f, 1.00f, 1f),
            new Color(0.96f, 0.30f, 0.72f, 1f),
            new Color(0.94f, 0.84f, 0.18f, 1f)
        };

        [MenuItem("GameObject/Perretes/Convertir en Perro Luchador y Añadir al Menú (1 Clic)", false, 0)]
        [MenuItem("Perretes/Convertir Selección en Perro Luchador y Añadir al Menú (1 Clic)", false, 20)]
        public static void ConvertSelectedHierarchyObjectToFighter()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog(
                    "Perretes Auto-Setup",
                    "Selecciona primero el modelo del perro en la Jerarquía (o arrastra el FBX a la escena y haz clic derecho sobre él).",
                    "Entendido"
                );
                return;
            }

            if (PrefabUtility.IsPartOfPrefabAsset(selected))
            {
                CreateFighterPrefabFromAsset(selected);
                return;
            }

            string fighterName = CleanFighterName(selected.name);

            // 1. Configurar el perro en la escena actual sin conflictos de Undo/OpenScene
            ConfigureDogFighterInstance(selected, addNetworkComponents: true, upgradeCartoonMaterials: true);
            EditorUtility.SetDirty(selected);

            // 2. Crear el Prefab de Red desde un clon temporal limpio (nunca directamente desde una instancia de prefab viva!)
            string savedPath = SaveCleanNetworkFighterPrefabClone(selected, fighterName);
            GameObject savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(savedPath);

            // 3. Registrar en el catalogo de la seleccion de personajes de forma segura (diferida fuera del clic derecho)
            string currentScenePath = SceneManager.GetActiveScene().path;
            EditorApplication.delayCall += () =>
            {
                RegisterFighterInMainMenuRosterSafe(fighterName, savedPrefab, currentScenePath);
                EditorUtility.DisplayDialog(
                    "¡Perro Luchador Listo en el Menú!",
                    $"'{fighterName}' ya tiene todos los scripts, shader cartoon, Prefab de Red ({savedPath}) y ha sido añadido automáticamente a la Selección de Personajes del Menú Principal.",
                    "¡Genial!"
                );
                Debug.Log($"[PerretesAutoDogBuilder] ¡'{fighterName}' convertido en Perro Luchador y añadido a la Selección de Personajes!");
            };
        }

        [MenuItem("GameObject/Perretes/Solo Configurar Scripts en Escena (Sin añadir al Menú)", false, 1)]
        public static void ConvertSelectedOnlyInScene()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null || PrefabUtility.IsPartOfPrefabAsset(selected))
            {
                EditorUtility.DisplayDialog("Perretes Auto-Setup", "Selecciona el perro en la Jerarquía.", "Entendido");
                return;
            }

            ConfigureDogFighterInstance(selected, addNetworkComponents: true, upgradeCartoonMaterials: true);
            EditorUtility.SetDirty(selected);
            Debug.Log($"[PerretesAutoDogBuilder] Scripts configurados en '{selected.name}'.");
        }

        [MenuItem("Assets/Perretes/Crear Perro Luchador y Añadir al Menú (1 Clic)", false, 20)]
        public static void ConvertSelectedProjectAssetToFighterPrefab()
        {
            GameObject asset = Selection.activeObject as GameObject;
            if (asset == null)
            {
                EditorUtility.DisplayDialog(
                    "Perretes Auto-Setup",
                    "Selecciona un archivo .fbx, .glb o Prefab en la ventana Project.",
                    "Entendido"
                );
                return;
            }
            CreateFighterPrefabFromAsset(asset);
        }

        [MenuItem("Assets/Perretes/Crear Perro Luchador y Añadir al Menú (1 Clic)", true)]
        private static bool ValidateSelectedProjectAsset()
        {
            return Selection.activeObject is GameObject && AssetDatabase.Contains(Selection.activeObject);
        }

        public static GameObject CreateFighterPrefabFromAsset(GameObject modelAsset)
        {
            if (modelAsset == null) return null;

            GameObject temp = Object.Instantiate(modelAsset);
            string fighterName = CleanFighterName(modelAsset.name);
            temp.name = fighterName;
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;

            ConfigureDogFighterInstance(temp, addNetworkComponents: true, upgradeCartoonMaterials: true);
            string savedPath = SaveAsNetworkFighterPrefabAndRegister(temp);
            Object.DestroyImmediate(temp);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(savedPath);
            string currentScenePath = SceneManager.GetActiveScene().path;

            EditorApplication.delayCall += () =>
            {
                RegisterFighterInMainMenuRosterSafe(fighterName, prefabAsset, currentScenePath);
                if (prefabAsset != null)
                {
                    Selection.activeObject = prefabAsset;
                    EditorGUIUtility.PingObject(prefabAsset);
                }
                Debug.Log($"[PerretesAutoDogBuilder] Prefab creado, registrado en red y añadido a la Selección de Personajes: {savedPath}");
            };

            return prefabAsset;
        }

        private static string SaveCleanNetworkFighterPrefabClone(GameObject sourceInScene, string fighterName)
        {
            GameObject clone = Object.Instantiate(sourceInScene);
            clone.name = fighterName;
            clone.transform.position = Vector3.zero;
            clone.transform.rotation = Quaternion.identity;

            string savedPath = SaveAsNetworkFighterPrefabAndRegister(clone);
            Object.DestroyImmediate(clone);
            return savedPath;
        }

        /// <summary>
        /// Registra o actualiza automaticamente el nuevo perro dentro de PerretesMatchManager.Characters
        /// sin recargar innecesariamente la escena ya abierta y limpiando Selection antes de cambiar de escena.
        /// </summary>
        private static void RegisterFighterInMainMenuRosterSafe(string fighterName, GameObject fighterPrefab, string initialScenePath)
        {
            if (fighterPrefab == null || string.IsNullOrWhiteSpace(fighterName)) return;

            Scene active = SceneManager.GetActiveScene();
            bool alreadyInMainMenu = string.Equals(active.path, MainMenuScenePath, System.StringComparison.OrdinalIgnoreCase);

            DogCharacterEntry[] updatedCatalog = null;

            if (alreadyInMainMenu)
            {
                // Actualizar directamente la escena MainMenuScene ya abierta (cero OpenScene, cero riesgo de crash!)
                var mm = Object.FindFirstObjectByType<PerretesMatchManager>();
                if (mm != null)
                {
                    updatedCatalog = UpsertFighterInCatalog(mm.Characters, fighterName, fighterPrefab);
                    mm.Characters = updatedCatalog;
                    EditorUtility.SetDirty(mm);
                }
                var menuUi = Object.FindFirstObjectByType<PerretesMainMenuUI>();
                if (menuUi != null)
                {
                    menuUi.BuildCanvasInEditor();
                    EditorUtility.SetDirty(menuUi.gameObject);
                }
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
            }
            else if (File.Exists(MainMenuScenePath))
            {
                if (active.isDirty && !string.IsNullOrEmpty(active.path))
                {
                    EditorSceneManager.SaveScene(active);
                }

                Selection.activeObject = null;
                Scene menuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
                var mm = Object.FindFirstObjectByType<PerretesMatchManager>();
                if (mm != null)
                {
                    updatedCatalog = UpsertFighterInCatalog(mm.Characters, fighterName, fighterPrefab);
                    mm.Characters = updatedCatalog;
                    EditorUtility.SetDirty(mm);
                }
                var menuUi = Object.FindFirstObjectByType<PerretesMainMenuUI>();
                if (menuUi != null)
                {
                    menuUi.BuildCanvasInEditor();
                    EditorUtility.SetDirty(menuUi.gameObject);
                }
                EditorSceneManager.SaveScene(menuScene);

                if (!string.IsNullOrEmpty(initialScenePath) && File.Exists(initialScenePath))
                {
                    EditorSceneManager.OpenScene(initialScenePath, OpenSceneMode.Single);
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static DogCharacterEntry[] UpsertFighterInCatalog(DogCharacterEntry[] current, string fighterName, GameObject fighterPrefab)
        {
            var list = new List<DogCharacterEntry>();
            if (current != null) list.AddRange(current);

            // Si ya existe un luchador con el mismo nombre o prefab, actualizarlo en su sitio
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].DisplayName, fighterName, System.StringComparison.OrdinalIgnoreCase) ||
                    list[i].FighterPrefab == fighterPrefab)
                {
                    var e = list[i];
                    e.DisplayName = fighterName;
                    e.FighterPrefab = fighterPrefab;
                    list[i] = e;
                    return list.ToArray();
                }
            }

            // Buscar el siguiente DogCharacterId libre (Custom01..Custom10)
            var usedIds = new HashSet<DogCharacterId>();
            for (int i = 0; i < list.Count; i++) usedIds.Add(list[i].Id);

            DogCharacterId nextId = DogCharacterId.Custom01;
            for (byte b = 2; b <= 11; b++)
            {
                DogCharacterId cand = (DogCharacterId)b;
                if (!usedIds.Contains(cand))
                {
                    nextId = cand;
                    break;
                }
            }

            Color themeCol = AutoRosterColors[list.Count % AutoRosterColors.Length];
            list.Add(new DogCharacterEntry
            {
                Id = nextId,
                DisplayName = fighterName,
                BreedLabel = "CALLEJERO",
                FighterClass = DogFighterClass.Tank,
                ClassDisplayLabel = "LUCHADOR",
                Description = $"{fighterName} se une al ring callejero de Rachidia listo para repartir mordiscos y habilidades especiales.",
                MovesSummary = "KIT: Mordisco · Habilidad Especial · Curación",
                StatPower = 8,
                StatSpeed = 8,
                StatTankiness = 8,
                MasteryLevel = 1,
                ThemeColor = themeCol,
                SecondaryColor = Color.Lerp(themeCol, Color.white, 0.35f),
                FighterPrefab = fighterPrefab
            });

            return list.ToArray();
        }

        /// <summary>
        /// Configura todos los componentes, huesos, colisionador, perfil de combate y shader cartoon
        /// sobre cualquier GameObject de perro en escena o temporal.
        /// </summary>
        public static void ConfigureDogFighterInstance(GameObject root, bool addNetworkComponents, bool upgradeCartoonMaterials)
        {
            if (root == null) return;

            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Combat");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Fighters");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Network");

            string fighterName = CleanFighterName(root.name);

            // 1. Medir bounds reales para ajustar el CharacterController a las patas y altura del modelo
            Bounds bounds = CalculateWorldBounds(root);
            float height = Mathf.Clamp(bounds.size.y > 0.05f ? bounds.size.y * 0.96f : 0.95f, 0.55f, 1.80f);
            float width = Mathf.Max(bounds.size.x, bounds.size.z);
            float radius = Mathf.Clamp(width > 0.05f ? width * 0.34f : 0.34f, 0.22f, 0.58f);
            if (height < radius * 2.05f) height = radius * 2.05f;

            var cc = root.GetComponent<CharacterController>();
            if (cc == null) cc = root.AddComponent<CharacterController>();
            cc.radius = radius;
            cc.height = height;
            cc.center = new Vector3(0f, height * 0.5f, 0f);
            cc.skinWidth = Mathf.Clamp(radius * 0.12f, 0.03f, 0.08f);
            cc.stepOffset = Mathf.Min(0.28f, height * 0.35f);

            // 2. DogRigBinder -> auto-enlazar los 29 huesos y sockets DogRig_v1
            var binder = root.GetComponent<DogRigBinder>();
            if (binder == null) binder = root.AddComponent<DogRigBinder>();
            binder.AutoBind();

            // 3. Asegurar Animator habilitado sin Controller (necesario para PlayableGraph de AnimationClips manuales)
            var anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.enabled = true;
            anim.runtimeAnimatorController = null;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // 4. DogFighterMovement25D
            var mov = root.GetComponent<DogFighterMovement25D>();
            if (mov == null) mov = root.AddComponent<DogFighterMovement25D>();
            mov.RigBinder = binder;
            if (mov.StageBounds == null) mov.StageBounds = Object.FindFirstObjectByType<StageBounds25D>();
            mov.IsPlayerControlled = true;
            mov.FacingSign = 1;

            // 5. DogProceduralAnimator25D (IK de 4 patas, respiracion, salto y mordisco)
            var procAnim = root.GetComponent<DogProceduralAnimator25D>();
            if (procAnim == null) procAnim = root.AddComponent<DogProceduralAnimator25D>();
            procAnim.RigBinder = binder;
            procAnim.Movement = mov;

            // 6. AudioSource para ladridos y golpes
            var audioSrc = root.GetComponent<AudioSource>();
            if (audioSrc == null) audioSrc = root.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.spatialBlend = 0.25f;

            // 7. Perfil de Combate ScriptableObject (crea uno propio con Mordisco + Especial + Curar listos)
            DogFighterProfileSO profile = GetOrCreateDefaultProfile(fighterName);

            // 8. DogHealthAndStatus
            var health = root.GetComponent<DogHealthAndStatus>();
            if (health == null) health = root.AddComponent<DogHealthAndStatus>();
            health.Profile = profile;
            health.FallbackFighterName = fighterName;
            health.IsTrainingDummy = false;

            // 9. DogCombatController
            var combat = root.GetComponent<DogCombatController>();
            if (combat == null) combat = root.AddComponent<DogCombatController>();
            combat.Profile = profile;
            combat.Movement = mov;
            combat.HealthAndStatus = health;
            combat.ProceduralAnimator = procAnim;
            combat.AudioSource = audioSrc;

            // 10. DogSmashVisualAgent + Shader Cartoon Perretes/SmashFighter (con reborde negro en cuerpo y limpio en detalles diminutos)
            var smashAgent = root.GetComponent<DogSmashVisualAgent>();
            if (smashAgent == null) smashAgent = root.AddComponent<DogSmashVisualAgent>();
            if (upgradeCartoonMaterials)
            {
                UpgradeCharacterMaterialsToSmashCartoon(root, fighterName);
            }

            // 11. Componentes de Red Netcode for GameObjects (listo para Online 4P)
            if (addNetworkComponents)
            {
                if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
                if (root.GetComponent<DogNetworkFighter>() == null) root.AddComponent<DogNetworkFighter>();
            }
        }

        private static DogFighterProfileSO GetOrCreateDefaultProfile(string fighterName)
        {
            string safe = SanitizeFileName(fighterName);
            string profilePath = $"{CombatDataDir}/Perfil_{safe}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<DogFighterProfileSO>(profilePath);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<DogFighterProfileSO>();
            profile.FighterName = fighterName;
            profile.PlayerAccentColor = new Color(0.24f, 0.78f, 0.96f, 1f);
            profile.MaxHealth = 100f;
            profile.KnockbackResistance = 1.0f;

            profile.BasicAttack = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_MordiscoBasico.asset");
            profile.SpecialAbility = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_LeerLibroDormir.asset");
            profile.HealAbility = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_FumarCigarroCurar.asset");

            AssetDatabase.CreateAsset(profile, profilePath);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void UpgradeCharacterMaterialsToSmashCartoon(GameObject root, string fighterName)
        {
            Shader smashShader = Shader.Find("Perretes/SmashFighter");
            if (smashShader == null) return;

            string safe = SanitizeFileName(fighterName);
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null) continue;

                bool isTinyDetail = smr.sharedMesh != null && smr.sharedMesh.bounds.size.magnitude < 0.28f;
                Material src = smr.sharedMaterial;
                if (src != null && src.shader == smashShader) continue;

                string suffix = smrs.Length > 1 ? $"_{i}" : "";
                string matPath = $"{FighterMatDir}/Mat_{safe}{(isTinyDetail ? "_Details" : "")}{suffix}_SmashFighter.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(smashShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = smashShader;
                }

                if (src != null)
                {
                    string texProp = src.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                    Texture tex = src.HasProperty(texProp) ? src.GetTexture(texProp) : null;
                    Vector2 scale = src.HasProperty(texProp) ? src.GetTextureScale(texProp) : Vector2.one;
                    Vector2 offset = src.HasProperty(texProp) ? src.GetTextureOffset(texProp) : Vector2.zero;
                    Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                        : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);

                    if (tex != null)
                    {
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetTextureScale("_BaseMap", scale);
                        mat.SetTextureOffset("_BaseMap", offset);
                    }
                    mat.SetColor("_BaseColor", col);
                }

                mat.SetColor("_ShadowTint", new Color(0.58f, 0.53f, 0.74f, 1f));
                mat.SetFloat("_MinCharacterLight", 0.58f);
                mat.SetFloat("_RimIntensity", 0.88f);
                mat.SetFloat("_RimPower", 3.0f);
                mat.SetColor("_OutlineColor", new Color(0.09f, 0.06f, 0.12f, 1f));
                mat.SetFloat("_OutlineWidth", isTinyDetail ? 0.0f : 1.38f);
                mat.SetFloat("_OutlineZPush", 0.020f);
                EditorUtility.SetDirty(mat);

                smr.sharedMaterial = mat;
            }
        }

        private static string SaveAsNetworkFighterPrefabAndRegister(GameObject instance)
        {
            string safe = SanitizeFileName(CleanFighterName(instance.name));
            string savePath = $"{NetworkPrefabDir}/{safe}_NetFighter.prefab";

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(instance, savePath);

            var prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkListAssetPath);
            if (prefabsList != null && savedPrefab != null)
            {
                bool alreadyRegistered = false;
                foreach (var np in prefabsList.PrefabList)
                {
                    if (np.Prefab == savedPrefab)
                    {
                        alreadyRegistered = true;
                        break;
                    }
                }
                if (!alreadyRegistered)
                {
                    prefabsList.Add(new NetworkPrefab { Prefab = savedPrefab });
                    EditorUtility.SetDirty(prefabsList);
                }
            }

            AssetDatabase.SaveAssets();
            return savePath;
        }

        private static Bounds CalculateWorldBounds(GameObject root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(root.transform.position + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.9f));

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            }
            return b;
        }

        private static string CleanFighterName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "NuevoPerrete";
            string s = raw.Replace("_DogRig", "").Replace("_NetFighter", "").Replace("(Clone)", "").Trim();
            return string.IsNullOrWhiteSpace(s) ? "NuevoPerrete" : s;
        }

        private static string SanitizeFileName(string raw)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                raw = raw.Replace(c, '_');
            return raw.Replace(' ', '_');
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(combined))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
#endif
