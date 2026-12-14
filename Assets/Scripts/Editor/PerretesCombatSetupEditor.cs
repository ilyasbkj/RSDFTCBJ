#if UNITY_EDITOR
using System.Collections.Generic;
using Perretes.AnimationSystem;
using Perretes.CameraSystem;
using Perretes.Combat;
using Perretes.Core;
using Perretes.Movement;
using Perretes.Rigging;
using Perretes.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Monta automaticamente el ecosistema de Combate Modular + HUD Smash (4 jugadores max)
    /// usando tus dos prefabs (dafne.prefab como P1 Jugador y Perro_PruebaRig_25D.prefab como P2 Maniqui).
    /// </summary>
    public static class PerretesCombatSetupEditor
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/dafne.prefab";
        private const string DummyPrefabPath = "Assets/Prefabs/Perro_PruebaRig_25D.prefab";
        private const string CombatDataRoot = "Assets/Data/Combat";

        [MenuItem("Perretes/Montar Combate y HUD Smash 2.5D")]
        public static string BuildCombatArenaAndHUD()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Combat");

            // 1. Crear ScriptableObjects modulares de ejemplo (editables 100% en el Inspector)
            DogAbilitySO basicBite = CreateOrLoadAbility(
                $"{CombatDataRoot}/Habilidad_MordiscoBasico.asset",
                "Mordisco",
                "Ataque rapido universal de mordisco que puede usarse caminando, corriendo o en el aire.",
                new Color(0.95f, 0.45f, 0.16f, 1f),
                DogAbilityEffectType.MeleeHit,
                damage: 12f,
                heal: 0f,
                knockback: new Vector2(4.6f, 2.3f),
                offset: new Vector3(0f, 0.35f, 0.58f),
                radius: 0.58f,
                startup: 0.09f,
                active: 0.13f,
                recovery: 0.16f,
                cooldown: 0.38f,
                status: DogStatusType.None,
                statusDuration: 0f,
                socket: DogSocketSlot.Mouth
            );
            basicBite.LockMovement = false;
            basicBite.UseProceduralUniversalBite = true;
            EditorUtility.SetDirty(basicBite);

            DogAbilitySO bookSleep = CreateOrLoadAbility(
                $"{CombatDataRoot}/Habilidad_LeerLibroDormir.asset",
                "Leer Libro",
                "Lee un libro ladrando y duerme a los perros cercanos durante 3 segundos.",
                new Color(0.55f, 0.30f, 0.95f, 1f),
                DogAbilityEffectType.AreaEffect,
                damage: 6f,
                heal: 0f,
                knockback: new Vector2(1.2f, 0.8f),
                offset: new Vector3(0f, 0.45f, 1.15f),
                radius: 2.35f,
                startup: 0.22f,
                active: 0.25f,
                recovery: 0.28f,
                cooldown: 5.0f,
                status: DogStatusType.Sleep,
                statusDuration: 3.0f,
                socket: DogSocketSlot.PropL
            );

            DogAbilitySO smokeHeal = CreateOrLoadAbility(
                $"{CombatDataRoot}/Habilidad_FumarCigarroCurar.asset",
                "Cigarrillo",
                "Se fuma un cigarro tranquilamente y recupera 25 puntos de vida.",
                new Color(0.14f, 0.78f, 0.46f, 1f),
                DogAbilityEffectType.SelfHeal,
                damage: 0f,
                heal: 25f,
                knockback: Vector2.zero,
                offset: Vector3.zero,
                radius: 0.4f,
                startup: 0.25f,
                active: 0.30f,
                recovery: 0.25f,
                cooldown: 6.0f,
                status: DogStatusType.None,
                statusDuration: 0f,
                socket: DogSocketSlot.Mouth
            );

            DogFighterProfileSO profileP1 = CreateOrLoadProfile(
                $"{CombatDataRoot}/Perfil_P1_Dafne.asset",
                "Dafne",
                new Color(0.93f, 0.26f, 0.27f, 1f),
                100f,
                1.0f,
                basicBite,
                bookSleep,
                smokeHeal
            );

            DogFighterProfileSO profileP2 = CreateOrLoadProfile(
                $"{CombatDataRoot}/Perfil_P2_Maniqui.asset",
                "Doberman",
                new Color(0.23f, 0.51f, 0.96f, 1f),
                100f,
                1.0f,
                basicBite,
                bookSleep,
                smokeHeal
            );

            // 2. Asegurar StageBounds25D existente en la escena
            StageBounds25D stageBounds = Object.FindFirstObjectByType<StageBounds25D>();
            if (stageBounds == null)
            {
                PerretesSceneBuilder.BuildMain25DScene();
                stageBounds = Object.FindFirstObjectByType<StageBounds25D>();
            }

            // Limpiar instancias previas de perros para dejar exactamente P1 (Jugador) y P2 (Maniqui)
            var existingMovers = Object.FindObjectsByType<DogFighterMovement25D>(FindObjectsSortMode.None);
            for (int i = 0; i < existingMovers.Length; i++)
            {
                Object.DestroyImmediate(existingMovers[i].gameObject);
            }

            // 3. Instanciar P1 (dafne.prefab) y P2 Maniqui (Perro_PruebaRig_25D.prefab)
            GameObject p1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)
                                 ?? AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
            GameObject p2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath)
                                 ?? AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);

            GameObject p1 = SpawnConfiguredFighter(
                p1Asset,
                "P1_Dafne",
                slotIndex: 1,
                isPlayer: true,
                isDummy: false,
                spawnX: -2.2f,
                facingSign: 1,
                stageBounds: stageBounds,
                profile: profileP1
            );

            GameObject p2 = SpawnConfiguredFighter(
                p2Asset,
                "P2_Maniqui",
                slotIndex: 2,
                isPlayer: false,
                isDummy: true,
                spawnX: 2.2f,
                facingSign: -1,
                stageBounds: stageBounds,
                profile: profileP2
            );

            // 4. Configurar Camara 2.5D para encuadrar a ambos luchadores
            FightingCamera25D fightCam = Object.FindFirstObjectByType<FightingCamera25D>();
            if (fightCam != null)
            {
                fightCam.Targets = new List<Transform> { p1.transform, p2.transform };
                fightCam.AutoFindFighters = true;
                fightCam.SnapImmediately();
            }

            // 5. Crear o reemplazar HUD Smash Bros (4 jugadores max)
            var oldHud = Object.FindFirstObjectByType<SmashFighterHUD>();
            if (oldHud != null)
            {
                Object.DestroyImmediate(oldHud.gameObject);
            }

            GameObject hudObj = new GameObject("HUD_SmashCombate");
            hudObj.AddComponent<SmashFighterHUD>();

            // 6. Guardar escena y assets
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();

            string msg = $"OK | P1='{p1.name}' | P2='{p2.name}' (Maniqui) | HUD='HUD_SmashCombate' (4 slots max) | Assets en '{CombatDataRoot}'";
            Debug.Log("[Perretes Combate] " + msg);
            return msg;
        }

        private static GameObject SpawnConfiguredFighter(
            GameObject prefabAsset,
            string instanceName,
            int slotIndex,
            bool isPlayer,
            bool isDummy,
            float spawnX,
            int facingSign,
            StageBounds25D stageBounds,
            DogFighterProfileSO profile)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
            go.name = instanceName;

            float planeZ = stageBounds != null ? stageBounds.FightPlaneZ : 0f;
            go.transform.position = new Vector3(spawnX, 0.02f, planeZ);

            var rigBinder = GetOrAdd<DogRigBinder>(go);
            rigBinder.AutoBind();

            var cc = go.GetComponent<CharacterController>();
            if (cc == null)
            {
                cc = go.AddComponent<CharacterController>();
                cc.radius = 0.22f;
                cc.height = 0.75f;
                cc.center = new Vector3(0f, 0.39f, 0f);
                cc.skinWidth = 0.02f;
            }

            var movement = GetOrAdd<DogFighterMovement25D>(go);
            movement.StageBounds = stageBounds;
            movement.RigBinder = rigBinder;
            movement.VisualRoot = go.transform;
            movement.IsPlayerControlled = isPlayer;
            movement.FacingSign = facingSign;
            go.transform.rotation = Quaternion.Euler(0f, (facingSign >= 0 ? 90f : -90f) + movement.ModelYawOffsetDegrees, 0f);

            var procAnim = GetOrAdd<DogProceduralAnimator25D>(go);
            procAnim.Movement = movement;
            procAnim.RigBinder = rigBinder;

            var health = GetOrAdd<DogHealthAndStatus>(go);
            health.PlayerSlotIndex = slotIndex;
            health.Profile = profile;
            health.IsTrainingDummy = isDummy;
            health.InitializeStats();

            var audio = GetOrAdd<AudioSource>(go);
            audio.playOnAwake = false;

            var combat = GetOrAdd<DogCombatController>(go);
            combat.Profile = profile;
            combat.Movement = movement;
            combat.HealthAndStatus = health;
            combat.ProceduralAnimator = procAnim;
            combat.AudioSource = audio;

            return go;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = go.AddComponent<T>();
            }
            return comp;
        }

        private static DogAbilitySO CreateOrLoadAbility(
            string path,
            string name,
            string desc,
            Color color,
            DogAbilityEffectType effectType,
            float damage,
            float heal,
            Vector2 knockback,
            Vector3 offset,
            float radius,
            float startup,
            float active,
            float recovery,
            float cooldown,
            DogStatusType status,
            float statusDuration,
            DogSocketSlot socket)
        {
            var existing = AssetDatabase.LoadAssetAtPath<DogAbilitySO>(path);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<DogAbilitySO>();
            asset.AbilityName = name;
            asset.Description = desc;
            asset.UiBadgeColor = color;
            asset.EffectType = effectType;
            asset.Damage = damage;
            asset.HealAmount = heal;
            asset.KnockbackForce = knockback;
            asset.HitboxLocalOffset = offset;
            asset.HitboxRadius = radius;
            asset.StartupDuration = startup;
            asset.ActiveDuration = active;
            asset.RecoveryDuration = recovery;
            asset.Cooldown = cooldown;
            asset.InflictedStatus = status;
            asset.StatusDuration = statusDuration;
            asset.PropSocket = socket;

            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static DogFighterProfileSO CreateOrLoadProfile(
            string path,
            string fighterName,
            Color accent,
            float maxHp,
            float kbResist,
            DogAbilitySO basic,
            DogAbilitySO special,
            DogAbilitySO heal)
        {
            var existing = AssetDatabase.LoadAssetAtPath<DogFighterProfileSO>(path);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<DogFighterProfileSO>();
            asset.FighterName = fighterName;
            asset.PlayerAccentColor = accent;
            asset.MaxHealth = maxHp;
            asset.KnockbackResistance = kbResist;
            asset.BasicAttack = basic;
            asset.SpecialAbility = special;
            asset.HealAbility = heal;

            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
#endif
