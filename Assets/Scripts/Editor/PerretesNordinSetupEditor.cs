#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Perretes.Combat;
using Perretes.Networking;
using Perretes.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Configura al Bull Terrier como "Nordin" con su habilidad especial de Invisibilidad (5s),
    /// su plano "Prop_JuguetitoEscondite" listo para que el usuario le ponga su textura/juguetito,
    /// su Prefab de Red (Nordin_NetFighter.prefab) y su tarjeta en el Menu Principal.
    /// </summary>
    public static class PerretesNordinSetupEditor
    {
        private static readonly string[] PreferredNordinSources =
        {
            "Assets/Prefabs/Network/bull_terrier_3d_model_1_1_NetFighter.prefab",
            "Assets/Prefabs/bull_terrier_3d_model_DogRig 1 1 1.prefab",
            "Assets/Prefabs/Network/Nordin_NetFighter.prefab",
            "Assets/Prefabs/Network/bull_terrier_3d_model_1_NetFighter.prefab",
            "Assets/Prefabs/Network/bull_terrier_3d_model_NetFighter.prefab",
            "Assets/Perros/Nordin/bull_terrier_3d_model_DogRig.fbx"
        };
        private const string InvNordAnimPath = "Assets/Data/Combat/InvNord.anim";
        private const string NordinNetPrefabPath = "Assets/Prefabs/Network/Nordin_NetFighter.prefab";
        private const string NordinProfilePath = "Assets/Data/Combat/Perfil_Nordin.asset";
        private const string NordinAbilityPath = "Assets/Data/Combat/Habilidad_NordinInvisible.asset";
        private const string NetworkListAssetPath = "Assets/Data/PerretesNetworkPrefabs.asset";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string NeonScenePath = "Assets/Scenes/Arena_ColiseoNocturno.unity";

        [MenuItem("Perretes/Configurar a Nordin (Bull Terrier + Invisibilidad 5s)", false, 22)]
        public static void SetupNordinFighterComplete()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Combat");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Fighters");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Network");

            // 1. Cargar InvNord.anim (animacion manual del usuario con Dog_Armature/Palmerita_3D)
            AnimationClip invNordClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(InvNordAnimPath);
            if (invNordClip != null)
            {
                // Quitar solo m_LocalPosition en el root (path "") si se grabo por accidente la posicion de escena,
                // para que Nordin no se teletransporte a (-2.96, 0, -0.36) al lanzar la habilidad!
                // Mantenemos intacta su rotacion (y: 180 mirando a camara), todos los huesos y Palmerita_3D.
                var bindings = AnimationUtility.GetCurveBindings(invNordClip);
                bool strippedRootPos = false;
                for (int b = 0; b < bindings.Length; b++)
                {
                    if (string.IsNullOrEmpty(bindings[b].path) &&
                        bindings[b].type == typeof(Transform) &&
                        bindings[b].propertyName.StartsWith("m_LocalPosition"))
                    {
                        AnimationUtility.SetEditorCurve(invNordClip, bindings[b], null);
                        strippedRootPos = true;
                    }
                }
                if (strippedRootPos)
                {
                    EditorUtility.SetDirty(invNordClip);
                    Debug.Log("[PerretesNordinSetup] Eliminada curva accidental m_LocalPosition del root en InvNord.anim para que Nordin no se teletransporte.");
                }
            }
            float clipLen = invNordClip != null && invNordClip.length > 0.05f ? invNordClip.length : 0.4833f;

            // 2. Crear o actualizar la Habilidad Especial de Nordin: "Escondite" (5s Invisible + InvNord.anim)
            DogAbilitySO hideAbility = AssetDatabase.LoadAssetAtPath<DogAbilitySO>(NordinAbilityPath);
            if (hideAbility == null)
            {
                hideAbility = ScriptableObject.CreateInstance<DogAbilitySO>();
                AssetDatabase.CreateAsset(hideAbility, NordinAbilityPath);
            }
            hideAbility.AbilityName = "Escondite";
            hideAbility.Description = "Se esconde detrás de su Palmerita de cartón y se vuelve invisible durante 5 segundos.";
            hideAbility.UiBadgeColor = new Color(0.14f, 0.88f, 0.98f, 1f);
            hideAbility.StartupDuration = clipLen * 0.90f;
            hideAbility.ActiveDuration = 0.06f;
            hideAbility.RecoveryDuration = 0.06f;
            hideAbility.Cooldown = 9.0f;
            hideAbility.LockMovement = true;
            hideAbility.EffectType = DogAbilityEffectType.SelfInvisibility;
            hideAbility.Damage = 0f;
            hideAbility.HealAmount = 0f;
            hideAbility.InvisibilityDuration = 5.0f;
            hideAbility.Clip = invNordClip;
            hideAbility.UseNordinToyHideAnimation = invNordClip == null;
            hideAbility.UseProceduralUniversalBite = false;
            hideAbility.BlendClipWithLocomotion = false;
            EditorUtility.SetDirty(hideAbility);

            // 3. Crear o actualizar Perfil_Nordin.asset
            DogFighterProfileSO profile = AssetDatabase.LoadAssetAtPath<DogFighterProfileSO>(NordinProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<DogFighterProfileSO>();
                AssetDatabase.CreateAsset(profile, NordinProfilePath);
            }
            profile.FighterName = "Nordin";
            profile.PlayerAccentColor = new Color(0.14f, 0.88f, 0.98f, 1f);
            profile.MaxHealth = 105f;
            profile.KnockbackResistance = 1.05f;
            profile.BasicAttack = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_MordiscoBasico.asset");
            profile.SpecialAbility = hideAbility;
            profile.HealAbility = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_FumarCigarroCurar.asset");
            EditorUtility.SetDirty(profile);

            // 4. Buscar el prefab mas reciente del Bull Terrier que contiene Dog_Armature/Palmerita_3D
            GameObject srcPrefab = null;
            string chosenPath = null;
            for (int i = 0; i < PreferredNordinSources.Length; i++)
            {
                GameObject cand = AssetDatabase.LoadAssetAtPath<GameObject>(PreferredNordinSources[i]);
                if (cand == null) continue;
                if (cand.transform.Find("Dog_Armature/Palmerita_3D") != null)
                {
                    srcPrefab = cand;
                    chosenPath = PreferredNordinSources[i];
                    break;
                }
                if (srcPrefab == null)
                {
                    srcPrefab = cand;
                    chosenPath = PreferredNordinSources[i];
                }
            }

            if (srcPrefab == null)
            {
                Debug.LogError("[PerretesNordinSetup] No se encontro ningun prefab ni FBX del Bull Terrier.");
                return;
            }

            GameObject temp = Object.Instantiate(srcPrefab);
            temp.name = "Nordin";
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;

            // Restaurar la Bind Pose limpia y 100% simetrica de todos los huesos desde el FBX original
            // (corrige patas delanteras torcidas por haber guardado el prefab con una pose de animacion,
            //  manteniendo intacta Dog_Armature/Palmerita_3D!)
            RestoreCleanBindPoseFromFbx(temp, "Assets/Perros/Nordin/bull_terrier_3d_model_DogRig.fbx");

            PerretesAutoDogBuilderEditor.ConfigureDogFighterInstance(temp, addNetworkComponents: true, upgradeCartoonMaterials: true);

            var hp = temp.GetComponent<DogHealthAndStatus>();
            if (hp != null)
            {
                hp.Profile = profile;
                hp.FallbackFighterName = "Nordin";
                hp.FallbackAccentColor = new Color(0.14f, 0.88f, 0.98f, 1f);
            }
            var combat = temp.GetComponent<DogCombatController>();
            if (combat != null)
            {
                combat.Profile = profile;
                combat.SpecialAbilityOverride = hideAbility;
            }

            // Quitar el Quad temporal si existia y asegurar que Palmerita_3D empiece oculta (InvNord.anim la muestra!)
            Transform oldQuad = temp.transform.Find("Prop_JuguetitoEscondite");
            if (oldQuad != null) Object.DestroyImmediate(oldQuad.gameObject);

            Transform palmerita = temp.transform.Find("Dog_Armature/Palmerita_3D");
            if (palmerita != null)
            {
                palmerita.gameObject.SetActive(false);
            }

            GameObject nordinPrefab = PrefabUtility.SaveAsPrefabAsset(temp, NordinNetPrefabPath);
            Object.DestroyImmediate(temp);

            // 5. Registrar Nordin_NetFighter.prefab en PerretesNetworkPrefabs.asset
            var prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkListAssetPath);
            if (prefabsList != null && nordinPrefab != null)
            {
                bool found = false;
                foreach (var np in prefabsList.PrefabList)
                {
                    if (np.Prefab == nordinPrefab) { found = true; break; }
                }
                if (!found)
                {
                    prefabsList.Add(new NetworkPrefab { Prefab = nordinPrefab });
                    EditorUtility.SetDirty(prefabsList);
                }
            }

            AssetDatabase.SaveAssets();

            // 6. Registrar a Nordin en MainMenuScene y Arenas (reemplazando cualquier entrada vieja "bull_terrier*")
            RegisterNordinInAllScenes(nordinPrefab);

            Debug.Log($"[PerretesNordinSetup] ¡Nordin configurado desde '{chosenPath}' con '{(invNordClip != null ? invNordClip.name : "procedural")}' (duracion {clipLen:F2}s), Palmerita_3D intacta y añadido al Menú!");
        }

        private static void RegisterNordinInAllScenes(GameObject nordinPrefab)
        {
            if (nordinPrefab == null) return;

            string initialScenePath = SceneManager.GetActiveScene().path;
            Selection.activeObject = null;

            string[] scenes = { MainMenuScenePath, SampleScenePath, NeonScenePath };
            DogCharacterEntry[] sharedCatalog = null;

            for (int i = 0; i < scenes.Length; i++)
            {
                if (!File.Exists(scenes[i])) continue;
                Scene sc = EditorSceneManager.OpenScene(scenes[i], OpenSceneMode.Single);

                var mm = Object.FindFirstObjectByType<PerretesMatchManager>();
                if (mm != null)
                {
                    if (sharedCatalog == null)
                        sharedCatalog = BuildCatalogWithNordin(mm.Characters, nordinPrefab);
                    mm.Characters = sharedCatalog;
                    EditorUtility.SetDirty(mm);
                }

                if (scenes[i] == MainMenuScenePath)
                {
                    // Limpiar cualquier instancia suelta de bull_terrier que quedara en MainMenuScene
                    var roots = sc.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        if (roots[r].name.ToLowerInvariant().Contains("bull_terrier"))
                            Object.DestroyImmediate(roots[r]);
                    }

                    var menuUi = Object.FindFirstObjectByType<PerretesMainMenuUI>();
                    if (menuUi != null)
                    {
                        menuUi.BuildCanvasInEditor();
                        EditorUtility.SetDirty(menuUi.gameObject);
                    }
                }

                EditorSceneManager.SaveScene(sc);
            }

            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(initialScenePath) && File.Exists(initialScenePath))
            {
                EditorSceneManager.OpenScene(initialScenePath, OpenSceneMode.Single);
            }
        }

        private static DogCharacterEntry[] BuildCatalogWithNordin(DogCharacterEntry[] current, GameObject nordinPrefab)
        {
            var list = new List<DogCharacterEntry>();
            if (current != null)
            {
                for (int i = 0; i < current.Length; i++)
                {
                    string n = (current[i].DisplayName ?? "").ToLowerInvariant();
                    if (n.Contains("bull_terrier") || n == "nordin") continue;
                    list.Add(current[i]);
                }
            }

            var usedIds = new HashSet<DogCharacterId>();
            for (int i = 0; i < list.Count; i++) usedIds.Add(list[i].Id);

            DogCharacterId nordinId = DogCharacterId.Custom01;
            for (byte b = 2; b <= 11; b++)
            {
                if (!usedIds.Contains((DogCharacterId)b))
                {
                    nordinId = (DogCharacterId)b;
                    break;
                }
            }

            list.Add(new DogCharacterEntry
            {
                Id = nordinId,
                DisplayName = "Nordin",
                BreedLabel = "Bull Terrier",
                FighterClass = DogFighterClass.Assassin,
                ClassDisplayLabel = "SIGILO",
                Description = "El maestro del camuflaje callejero. Mira a cámara, se esconde detrás de un juguetito minúsculo y se vuelve invisible durante 5 segundos.",
                MovesSummary = "KIT: Mordisco · Escondite Invisible (5s) · Curación",
                StatPower = 8,
                StatSpeed = 9,
                StatTankiness = 7,
                MasteryLevel = 10,
                ThemeColor = new Color(0.14f, 0.88f, 0.98f, 1f),
                SecondaryColor = new Color(0.75f, 0.98f, 1.0f, 1f),
                FighterPrefab = nordinPrefab
            });

            return list.ToArray();
        }

        private static void RestoreCleanBindPoseFromFbx(GameObject targetRoot, string cleanFbxPath)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(cleanFbxPath);
            if (fbxAsset == null || targetRoot == null) return;

            var cleanBones = new Dictionary<string, Transform>();
            var fbxTransforms = fbxAsset.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < fbxTransforms.Length; i++)
            {
                Transform t = fbxTransforms[i];
                if (t == fbxAsset.transform) continue;
                if (!cleanBones.ContainsKey(t.name))
                    cleanBones[t.name] = t;
            }

            var targetTransforms = targetRoot.GetComponentsInChildren<Transform>(true);
            int restored = 0;
            for (int i = 0; i < targetTransforms.Length; i++)
            {
                Transform t = targetTransforms[i];
                if (t == targetRoot.transform) continue;
                if (t.name.Contains("Palmerita")) continue;
                if (cleanBones.TryGetValue(t.name, out Transform clean))
                {
                    t.localPosition = clean.localPosition;
                    t.localRotation = clean.localRotation;
                    t.localScale = clean.localScale;
                    restored++;
                }
            }
            Debug.Log($"[PerretesNordinSetup] Bind Pose limpia y simetrica restaurada en {restored} huesos desde {cleanFbxPath}.");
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
