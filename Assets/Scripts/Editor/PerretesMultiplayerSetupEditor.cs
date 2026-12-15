#if UNITY_EDITOR
using System.Collections.Generic;
using Perretes.CameraSystem;
using Perretes.Combat;
using Perretes.Core;
using Perretes.Networking;
using Perretes.UI;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Configura toda la arquitectura Multi-Escena + Diorama 3D del Saloon ("Rachidia Street Dog Fights Torre Curis Battle Jumpers"):
    ///   - Escena 0: MainMenuScene.unity (Saloon Last Chance, Molino, Montanas de Canon, props Southern-Gothic,
    ///     letrero 3D integrado en el Saloon con el titulo completo del juego y Menu Comic/MultiVersus).
    ///   - Escena 1: SampleScene.unity (Arena 1: Canon del Desierto).
    ///   - Escena 2: Arena_ColiseoNocturno.unity (Arena 2: Coliseo Neon Nocturno).
    ///   - Actualiza el contorno cartoon de los proyectiles verde Faber-Castell de Dafne.
    /// </summary>
    public static class PerretesMultiplayerSetupEditor
    {
        private const string LolaSourcePrefab = "Assets/Prefabs/labrador 1 1.prefab";
        private const string DafneSourcePrefab = "Assets/Prefabs/dafne 1.prefab";
        private const string LolaNetPrefabPath = "Assets/Prefabs/Network/Lola_NetFighter.prefab";
        private const string DafneNetPrefabPath = "Assets/Prefabs/Network/Dafne_NetFighter.prefab";
        private const string OnlineLobbyPrefabPath = "Assets/Prefabs/Network/PerretesOnlineLobby.prefab";
        private const string NetworkListAssetPath = "Assets/Data/PerretesNetworkPrefabs.asset";

        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CanyonArenaScenePath = "Assets/Scenes/SampleScene.unity";
        private const string NightArenaScenePath = "Assets/Scenes/Arena_ColiseoNocturno.unity";
        private const string ShowroomMatDir = "Assets/Materials/Showroom";

        [MenuItem("Perretes/Configurar Menú Saloon 3D, Proyectiles Cartoon y Arenas")]
        public static string SetupMenuAndMultiplayer()
        {
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Network");
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Combat");
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Showroom");
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Fonts");
            EnsureFolder("Assets/Resources", "UI");
            EnsureFolder("Assets/Resources", "VFX");

            // -2. Hornear Sprites UI 9-slice + Textura/Material de humo cartoon en Resources/ para que todos los Canvas editables persistan al guardar escena!
            Material bluntEmberMat = BakePersistentUiAndVfxAssets();

            // -1. Generar FontAssets dinamicos TMP con soporte completo de acentos espanoles (Bangers, Anton, Oswald, Roboto)
            EnsureSpanishDynamicTmpFonts();

            // 0. Aplicar contorno comic/cartoon y verde Faber-Castell nitido a los 3 proyectiles de Dafne
            PolishFaberCastellCartoonProjectiles();

            // 1. Abrir SampleScene (Arena 1) para actualizar prefabs, anadir humo del porro y hornear Canvas editables
            var canyonScene = EditorSceneManager.OpenScene(CanyonArenaScenePath, OpenSceneMode.Single);

            var basicBite = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_MordiscoBasico.asset");
            var bookSleep = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_LeerLibroDormir.asset");
            var libroLola = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_LibroLola.asset");
            if (libroLola == null) libroLola = bookSleep;

            var porroLola = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_PorroLola.asset");
            if (porroLola == null)
                porroLola = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_FumarCigarroCurar.asset");
            var smokeHeal = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_FumarCigarroCurar.asset");
            var dafneDrawing = AssetDatabase.LoadAssetAtPath<DogAbilitySO>("Assets/Data/Combat/Habilidad_DibujoTecnicoDafne.asset");
            if (dafneDrawing == null) dafneDrawing = bookSleep;

            var perfilLola = CreateOrUpdateProfile(
                "Assets/Data/Combat/Perfil_Lola.asset",
                "Lola",
                new Color(0.96f, 0.66f, 0.12f, 1f),
                110f, 1.1f,
                basicBite, libroLola, porroLola
            );

            var perfilDafne = CreateOrUpdateProfile(
                "Assets/Data/Combat/Perfil_Dafne.asset",
                "Dafne",
                new Color(0.95f, 0.24f, 0.38f, 1f),
                90f, 0.85f,
                basicBite, dafneDrawing, smokeHeal
            );

            // 2. Equipar humo cartoon del porro en prefabs base primero y limpiar posibles duplicados en la instancia de escena
            AttachBluntSmokeToPrefabAsset(LolaSourcePrefab, bluntEmberMat);
            AttachBluntSmokeToPrefabAsset(DafneSourcePrefab, bluntEmberMat);

            GameObject lolaSource = GameObject.Find("labrador 1 1");
            if (lolaSource == null) lolaSource = GameObject.Find("labrador 1");
            if (lolaSource != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(lolaSource))
                    RemoveDuplicateAddedVfxOverrides(lolaSource);
                else
                    AttachBluntSmokeToDogRoot(lolaSource, bluntEmberMat);
            }

            if (lolaSource == null) lolaSource = AssetDatabase.LoadAssetAtPath<GameObject>(LolaSourcePrefab);
            GameObject dafneSource = AssetDatabase.LoadAssetAtPath<GameObject>(DafneSourcePrefab);

            GameObject lolaNetPrefab = BuildNetworkFighterPrefab(lolaSource, LolaNetPrefabPath, perfilLola, libroLola, porroLola, bluntEmberMat);
            GameObject dafneNetPrefab = BuildNetworkFighterPrefab(dafneSource, DafneNetPrefabPath, perfilDafne, dafneDrawing, null, bluntEmberMat);
            GameObject onlineLobbyPrefab = BuildOnlineLobbyNetworkPrefab(OnlineLobbyPrefabPath);

            var prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkListAssetPath);
            if (prefabsList == null)
            {
                prefabsList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(prefabsList, NetworkListAssetPath);
            }
            EnsurePrefabInNetworkList(prefabsList, lolaNetPrefab);
            EnsurePrefabInNetworkList(prefabsList, dafneNetPrefab);
            EnsurePrefabInNetworkList(prefabsList, onlineLobbyPrefab);
            EditorUtility.SetDirty(prefabsList);

            DogCharacterEntry[] characterCatalog = BuildCharacterCatalog(lolaNetPrefab, dafneNetPrefab);
            PerretesArenaEntry[] arenaCatalog = BuildArenaCatalog();

            // 3. Limpiar menu incrustado en SampleScene, construir Canvas editables del HUD y Overlay, y guardar Arena 1
            var oldMenusInArena = Object.FindObjectsByType<PerretesMainMenuUI>(FindObjectsSortMode.None);
            for (int i = 0; i < oldMenusInArena.Length; i++) Object.DestroyImmediate(oldMenusInArena[i].gameObject);
            GameObject oldNamedMenu = GameObject.Find("Menu_Principal");
            if (oldNamedMenu != null) Object.DestroyImmediate(oldNamedMenu);

            EnsureEditableArenaCanvasesInScene();
            ConfigureNetworkAndMatchManagerInScene(prefabsList, characterCatalog, arenaCatalog);
            EnsureInputSystemEventSystem();
            EditorSceneManager.MarkSceneDirty(canyonScene);
            EditorSceneManager.SaveScene(canyonScene);

            // 4. Construir Arena 2: Coliseo Neon Nocturno completo con modelos 3D descargados, plataformas y neones
            BuildNeonColiseumArenaScene(prefabsList, characterCatalog, arenaCatalog);

            // 5. Construir el Diorama 3D del Saloon con Canvas_MenuPrincipal 100% editable en MainMenuScene!
            BuildSaloonDioramaMainMenuScene(prefabsList, characterCatalog, arenaCatalog);

            // 6. Asegurar escenas en Build Settings
            RegisterScenesInBuildSettings(new[]
            {
                MainMenuScenePath,
                CanyonArenaScenePath,
                NightArenaScenePath
            });

            AssetDatabase.SaveAssets();
            return "OK | Canvas editables en MainMenu + Arenas, Sprites persistentes y Humo Cartoon en el Porro de Lola listos!";
        }

        // =====================================================================
        // PROYECTILES VERDE FABER-CASTELL CON CONTORNO CARTOON DE TINTA
        // =====================================================================
        public static void PolishFaberCastellCartoonProjectiles()
        {
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit == null) urpUnlit = Shader.Find("Unlit/Color");

            // Material de contorno tinta verde-oscuro estilo comic (Hi-Fi Rush / Borderlands)
            Material inkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Projectiles/Mat_FaberCartoonInk.mat");
            if (inkMat == null)
            {
                inkMat = new Material(urpUnlit);
                AssetDatabase.CreateAsset(inkMat, "Assets/Materials/Projectiles/Mat_FaberCartoonInk.mat");
            }
            else inkMat.shader = urpUnlit;
            if (inkMat.HasProperty("_BaseColor")) inkMat.SetColor("_BaseColor", new Color(0.03f, 0.14f, 0.06f, 1f));
            if (inkMat.HasProperty("_Color")) inkMat.SetColor("_Color", new Color(0.03f, 0.14f, 0.06f, 1f));
            inkMat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(inkMat);

            // Hacer el verde Faber-Castell un poco mas saturado y legible contra fondos claros/oscuros
            string[] matPaths =
            {
                "Assets/Materials/Projectiles/Mat_FaberCastell_Triangulo.mat",
                "Assets/Materials/Projectiles/Mat_FaberCastell_Regla.mat"
            };
            for (int i = 0; i < matPaths.Length; i++)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(matPaths[i]);
                if (m == null) continue;
                m.SetColor("_BaseColor", new Color(0.20f, 1.00f, 0.38f, 0.93f));
                m.SetColor("_EmissionColor", new Color(0.04f, 0.34f, 0.11f, 1f));
                m.SetFloat("_Smoothness", 0.72f);
                EditorUtility.SetDirty(m);
            }

            string[] prefabPaths =
            {
                "Assets/Prefabs/Projectiles/Proyectil_Escuadra.prefab",
                "Assets/Prefabs/Projectiles/Proyectil_Cartabon.prefab",
                "Assets/Prefabs/Projectiles/Proyectil_Regla.prefab"
            };
            Vector3[] outlineScales =
            {
                new Vector3(1.07f, 1.07f, 1.07f),
                new Vector3(1.06f, 1.06f, 1.08f),
                new Vector3(1.035f, 1.10f, 1.18f)
            };

            for (int i = 0; i < prefabPaths.Length; i++)
            {
                if (!System.IO.File.Exists(prefabPaths[i])) continue;
                var root = PrefabUtility.LoadPrefabContents(prefabPaths[i]);
                if (root == null) continue;

                Transform vis = root.transform.Find("Visual");
                if (vis != null)
                {
                    var mf = vis.GetComponent<MeshFilter>();
                    Transform oldOut = root.transform.Find("CartoonInkOutline");
                    if (oldOut != null) Object.DestroyImmediate(oldOut.gameObject);

                    if (mf != null && mf.sharedMesh != null)
                    {
                        var outGo = new GameObject("CartoonInkOutline", typeof(MeshFilter), typeof(MeshRenderer));
                        outGo.transform.SetParent(root.transform, false);
                        outGo.transform.localPosition = new Vector3(0f, 0f, 0.015f); // Justo detras para enmarcar silueta comic!
                        outGo.transform.localRotation = vis.localRotation;
                        outGo.transform.localScale = outlineScales[i];
                        outGo.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        var mr = outGo.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = inkMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPaths[i]);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =====================================================================
        // ARENA 2: COLISEO NEON NOCTURNO (MODELOS 3D URBANOS + PLATAFORMAS + NEONES)
        // =====================================================================
        private static void BuildNeonColiseumArenaScene(
            NetworkPrefabsList prefabsList,
            DogCharacterEntry[] characters,
            PerretesArenaEntry[] arenas)
        {
            EnsureFolder("Assets/Materials", "NeonArena");
            const string neonMatDir = "Assets/Materials/NeonArena";
            const string neonModelsDir = "Assets/Models/NeonCity";

            var nightScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Atmosfera nocturna cyberpunk con niebla azul-violeta profunda
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.14f, 0.34f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.12f, 0.40f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.08f, 0.18f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.07f, 0.05f, 0.17f, 1f);
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 78f;

            // Materiales URP del Coliseo Neon
            Material asphaltMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonAsphalt.mat", new Color(0.09f, 0.10f, 0.16f), Color.black, 0.62f);
            Material platformDarkMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonPlatformBase.mat", new Color(0.11f, 0.12f, 0.22f), new Color(0.03f, 0.04f, 0.10f), 0.72f);
            Material metalDarkMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonMetalDark.mat", new Color(0.08f, 0.08f, 0.14f), Color.black, 0.55f);
            Material roadSideMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonStreetBg.mat", new Color(0.06f, 0.07f, 0.12f), Color.black, 0.45f);

            Material neonCyan = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_GlowCyan.mat", new Color(0.05f, 0.92f, 1f), new Color(0.1f, 2.8f, 3.6f), 0.9f);
            Material neonMagenta = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_GlowMagenta.mat", new Color(1f, 0.14f, 0.64f), new Color(3.4f, 0.25f, 1.8f), 0.9f);
            Material neonGold = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_GlowGold.mat", new Color(1f, 0.80f, 0.14f), new Color(3.2f, 2.1f, 0.25f), 0.9f);
            Material neonGreen = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_GlowGreen.mat", new Color(0.14f, 1f, 0.46f), new Color(0.25f, 3.0f, 1.1f), 0.9f);
            Material neonViolet = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_GlowViolet.mat", new Color(0.62f, 0.24f, 1f), new Color(1.9f, 0.5f, 3.4f), 0.9f);
            Material skyBackdropMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonSkyBackdrop.mat", new Color(0.04f, 0.03f, 0.12f), new Color(0.07f, 0.03f, 0.18f), 0f);

            // Paleta cyberpunk nocturna para los edificios y coches 3D descargados (evita gris claro sin textura)
            Material bldgNavy = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberBldg_Navy.mat", new Color(0.07f, 0.09f, 0.19f), new Color(0.02f, 0.03f, 0.08f), 0.42f);
            Material bldgIndigo = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberBldg_Indigo.mat", new Color(0.12f, 0.08f, 0.22f), new Color(0.04f, 0.02f, 0.09f), 0.46f);
            Material bldgSlate = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberBldg_Slate.mat", new Color(0.09f, 0.12f, 0.18f), new Color(0.01f, 0.04f, 0.06f), 0.50f);
            Material carCyberBody = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberCar_Cyan.mat", new Color(0.08f, 0.18f, 0.30f), new Color(0.02f, 0.10f, 0.16f), 0.78f);
            Material carPoliceBody = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberCar_Police.mat", new Color(0.10f, 0.10f, 0.18f), new Color(0.04f, 0.03f, 0.08f), 0.74f);
            Material carTaxiBody = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberCar_Taxi.mat", new Color(0.42f, 0.30f, 0.06f), new Color(0.12f, 0.08f, 0.01f), 0.68f);
            Material carSportsBody = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_CyberCar_Magenta.mat", new Color(0.30f, 0.06f, 0.20f), new Color(0.14f, 0.02f, 0.09f), 0.78f);
            Material coneOrangeMat = CreateOrUpdateUrpMaterial($"{neonMatDir}/Mat_NeonCone.mat", new Color(0.95f, 0.36f, 0.06f), new Color(0.45f, 0.14f, 0.02f), 0.45f);

            // 2. Camara de Combate 2.5D con encuadre amplio que muestra plataformas, arco neon y skyline desde el inicio!
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData), typeof(FightingCamera25D));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.10f, 1f);
            cam.fieldOfView = 38f;
            var urpCam = camGo.GetComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            var fcam = camGo.GetComponent<FightingCamera25D>();
            fcam.AlwaysKeepAllFightersVisible = true;
            fcam.FieldOfView = 38f;
            fcam.FocusHeightOffset = 1.65f;
            fcam.MinDistance = 11.8f;
            fcam.MaxDistance = 44f;
            fcam.HorizontalPadding = 2.8f;
            fcam.VerticalPaddingTop = 1.8f;
            fcam.VerticalPaddingBottom = 2.2f;

            // Global Volume con Bloom URP para brillo neon real
            var volGo = new GameObject("NeonPostFX_Volume", typeof(UnityEngine.Rendering.Volume));
            var vol = volGo.GetComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>($"{neonMatDir}/NeonColiseum_PostFX.asset");
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                AssetDatabase.CreateAsset(profile, $"{neonMatDir}/NeonColiseum_PostFX.asset");
            }
            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.68f);
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(profile);

            // 3. Iluminacion nocturna: luna fria + focos neon para rim-light nitido en Lola y Dafne
            var moonGo = new GameObject("NeonMoon_DirectionalLight", typeof(Light), typeof(UniversalAdditionalLightData));
            var moon = moonGo.GetComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.68f, 0.80f, 1.00f);
            moon.intensity = 1.35f;
            moon.shadows = LightShadows.Soft;
            moonGo.transform.rotation = Quaternion.Euler(34f, -26f, 0f);

            CreateArenaPointLight("NeonLight_LeftCyan", new Vector3(-6.2f, 4.2f, -2.4f), new Color(0.10f, 0.90f, 1.0f), 11f, 18f);
            CreateArenaPointLight("NeonLight_RightMagenta", new Vector3(6.2f, 4.2f, -2.4f), new Color(1.0f, 0.22f, 0.68f), 11f, 18f);
            CreateArenaPointLight("NeonLight_TopGold", new Vector3(0.0f, 6.8f, -1.5f), new Color(1.0f, 0.84f, 0.30f), 9.5f, 16f);
            CreateArenaPointLight("NeonLight_FrontFill", new Vector3(0.0f, 2.8f, -4.8f), new Color(0.88f, 0.92f, 1.0f), 6.5f, 18f);

            // 4. Limites de la Arena (StageBounds25D)
            var boundsGo = new GameObject("StageBounds25D", typeof(StageBounds25D));
            var stageBounds = boundsGo.GetComponent<StageBounds25D>();
            stageBounds.FightPlaneZ = 0f;
            stageBounds.EnforceSideWalls = true;
            stageBounds.LeftWallX = -9.0f;
            stageBounds.RightWallX = 9.0f;
            stageBounds.BlastZoneBottomY = -6f;
            stageBounds.CeilingY = 12f;
            fcam.StageBounds = stageBounds;

            var arenaRoot = new GameObject("Arena_ColiseoNeon_3D");

            // 5. PISTA PRINCIPAL DE COMBATE (Y = 0) CON COLISIONADOR SOLIDO Y RIBETES NEON
            GameObject mainFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mainFloor.name = "MainFightFloor";
            mainFloor.transform.SetParent(arenaRoot.transform, false);
            mainFloor.transform.position = new Vector3(0f, -0.5f, 0f);
            mainFloor.transform.localScale = new Vector3(19.6f, 1.0f, 4.8f);
            mainFloor.GetComponent<Renderer>().sharedMaterial = asphaltMat;

            // Ribetes neon luminosos frontal, trasero y laterales de la pista
            CreateDecorCube(arenaRoot.transform, "FloorEdge_FrontCyan", new Vector3(0f, 0.01f, -2.35f), new Vector3(19.4f, 0.08f, 0.14f), neonCyan);
            CreateDecorCube(arenaRoot.transform, "FloorEdge_BackMagenta", new Vector3(0f, 0.01f, 2.35f), new Vector3(19.4f, 0.08f, 0.14f), neonMagenta);
            CreateDecorCube(arenaRoot.transform, "FloorEdge_Left", new Vector3(-9.75f, 0.01f, 0f), new Vector3(0.16f, 0.08f, 4.8f), neonCyan);
            CreateDecorCube(arenaRoot.transform, "FloorEdge_Right", new Vector3(9.75f, 0.01f, 0f), new Vector3(0.16f, 0.08f, 4.8f), neonMagenta);

            // Lineas callejeras centrales + circulo central del ring
            for (int d = -3; d <= 3; d++)
            {
                if (d == 0) continue;
                CreateDecorCube(arenaRoot.transform, $"RoadDash_{d}", new Vector3(d * 2.4f, 0.008f, 0f), new Vector3(1.1f, 0.02f, 0.16f), neonGold);
            }
            GameObject centerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            centerRing.name = "CenterNeonRing";
            centerRing.transform.SetParent(arenaRoot.transform, false);
            centerRing.transform.position = new Vector3(0f, 0.006f, 0f);
            centerRing.transform.localScale = new Vector3(2.8f, 0.008f, 2.8f);
            centerRing.GetComponent<Renderer>().sharedMaterial = neonCyan;
            Object.DestroyImmediate(centerRing.GetComponent<Collider>());

            GameObject centerInner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            centerInner.name = "CenterRingCore";
            centerInner.transform.SetParent(arenaRoot.transform, false);
            centerInner.transform.position = new Vector3(0f, 0.010f, 0f);
            centerInner.transform.localScale = new Vector3(2.45f, 0.008f, 2.45f);
            centerInner.GetComponent<Renderer>().sharedMaterial = asphaltMat;
            Object.DestroyImmediate(centerInner.GetComponent<Collider>());

            // Calzada trasera y acera donde descansan los coches y el skyline
            CreateDecorCube(arenaRoot.transform, "CityGroundBase", new Vector3(0f, -0.58f, 18f), new Vector3(95f, 0.5f, 52f), roadSideMat);

            // 6. TRES PLATAFORMAS NEON SALTABLES (LAYOUT ESTILO BATTLEFIELD SMASH BROS!)
            CreateNeonBattlePlatform(arenaRoot.transform, "Plat_Neon_Left", new Vector3(-5.0f, 1.95f, 0f), 3.6f, platformDarkMat, neonCyan);
            CreateNeonBattlePlatform(arenaRoot.transform, "Plat_Neon_Right", new Vector3(5.0f, 1.95f, 0f), 3.6f, platformDarkMat, neonMagenta);
            CreateNeonBattlePlatform(arenaRoot.transform, "Plat_Neon_Top", new Vector3(0.0f, 3.70f, 0f), 3.8f, platformDarkMat, neonGold);

            // 7. ARCO CYBERPUNK CENTRAL + CARTELES HOLOGRAFICOS 3D DETRAS DEL RING (PERFECTAMENTE LEGIBLES EN CAMARA!)
            BuildNeonArenaArchwayAndSigns(arenaRoot.transform, metalDarkMat, neonCyan, neonMagenta, neonGold, neonGreen);

            // 8. VEHICULOS Y PROPS URBANOS 3D DESCARGADOS CON ESTETICA CYBERPUNK OSCURA + NEONES
            GameObject cFut = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonCar_Future.fbx", "StreetCar_Future_L", new Vector3(-6.2f, -0.32f, 5.2f), 114f, targetHeight: 1.25f);
            TintHierarchyMaterial(cFut, carCyberBody);
            GameObject cPol = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonCar_Police.fbx", "StreetCar_Police_R", new Vector3(6.4f, -0.32f, 5.3f), -116f, targetHeight: 1.32f);
            TintHierarchyMaterial(cPol, carPoliceBody);
            GameObject cTax = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonCar_Taxi.fbx", "StreetCar_Taxi_FarL", new Vector3(-12.2f, -0.32f, 6.2f), 76f, targetHeight: 1.30f);
            TintHierarchyMaterial(cTax, carTaxiBody);
            GameObject cSpt = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonCar_Sports.fbx", "StreetCar_Sports_FarR", new Vector3(12.2f, -0.32f, 6.0f), -74f, targetHeight: 1.24f);
            TintHierarchyMaterial(cSpt, carSportsBody);

            // Neones bajo los coches + sirena policia brillante!
            CreateDecorCube(arenaRoot.transform, "Underglow_L", new Vector3(-6.2f, -0.29f, 5.2f), new Vector3(2.5f, 0.05f, 1.25f), neonCyan);
            CreateDecorCube(arenaRoot.transform, "Underglow_R", new Vector3(6.4f, -0.29f, 5.3f), new Vector3(2.5f, 0.05f, 1.25f), neonMagenta);
            CreateDecorCube(arenaRoot.transform, "PoliceSiren_Cyan", new Vector3(6.25f, 1.04f, 5.3f), new Vector3(0.32f, 0.14f, 0.22f), neonCyan);
            CreateDecorCube(arenaRoot.transform, "PoliceSiren_Pink", new Vector3(6.60f, 1.04f, 5.3f), new Vector3(0.32f, 0.14f, 0.22f), neonMagenta);

            // Conos y vallas urbanas en los laterales del escenario
            GameObject cnL = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonProp_Cone.fbx", "StreetCone_L1", new Vector3(-8.8f, 0f, 1.85f), 15f, targetHeight: 0.56f);
            TintHierarchyMaterial(cnL, coneOrangeMat);
            GameObject cnR = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonProp_Cone.fbx", "StreetCone_R1", new Vector3(8.8f, 0f, 1.85f), -22f, targetHeight: 0.56f);
            TintHierarchyMaterial(cnR, coneOrangeMat);
            GameObject fnL = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonProp_Fence.fbx", "StreetFence_L", new Vector3(-8.4f, -0.32f, 3.2f), 0f, targetHeight: 0.95f);
            TintHierarchyMaterial(fnL, metalDarkMat);
            GameObject fnR = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/NeonProp_Fence.fbx", "StreetFence_R", new Vector3(8.4f, -0.32f, 3.2f), 0f, targetHeight: 0.95f);
            TintHierarchyMaterial(fnR, metalDarkMat);

            // Farolas cyberpunk con tubos verticales de neon flanqueando la arena
            CreateNeonStreetLamp(arenaRoot.transform, "NeonLamp_L1", new Vector3(-9.4f, 0f, 2.3f), metalDarkMat, neonCyan);
            CreateNeonStreetLamp(arenaRoot.transform, "NeonLamp_R1", new Vector3(9.4f, 0f, 2.3f), metalDarkMat, neonMagenta);
            CreateNeonStreetLamp(arenaRoot.transform, "NeonLamp_L2", new Vector3(-13.8f, -0.32f, 7.6f), metalDarkMat, neonViolet);
            CreateNeonStreetLamp(arenaRoot.transform, "NeonLamp_R2", new Vector3(13.8f, -0.32f, 7.6f), metalDarkMat, neonGreen);

            // 9. SKYLINE 3D DE EDIFICIOS Y RASCACIELOS CYBERPUNK (ALEJADOS PARA ABRIR EL CIELO NOCTURNO Y EL ARCO NEON!)
            Material[] bldgPalette = { bldgNavy, bldgIndigo, bldgSlate };
            var skylineRow1 = new[]
            {
                ("NeonBuilding_A.fbx", -21.5f, 17.5f, 9.2f,  neonCyan),
                ("NeonBuilding_C.fbx", -15.2f, 16.8f, 10.5f, neonMagenta),
                ("NeonBuilding_E.fbx", -9.8f,  18.5f, 11.4f, neonViolet),
                ("NeonBuilding_K.fbx",  9.8f,  18.2f, 11.2f, neonGold),
                ("NeonBuilding_M.fbx", 15.4f,  16.9f, 9.8f,  neonGreen),
                ("NeonBuilding_A.fbx", 21.8f,  17.6f, 9.2f,  neonCyan),
            };
            for (int i = 0; i < skylineRow1.Length; i++)
            {
                var item = skylineRow1[i];
                GameObject bObj = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/{item.Item1}", $"NeonCity_Mid_{i}", new Vector3(item.Item2, -0.32f, item.Item3), (i % 2 == 0) ? 0f : 180f, targetHeight: item.Item4);
                TintHierarchyMaterial(bObj, bldgPalette[i % bldgPalette.Length]);
                AddNeonRoofTrimToBuilding(bObj, item.Item5);
            }

            var skylineRow2 = new[]
            {
                ("NeonSkyscraper_A.fbx", -26.0f, 26.5f, 19.0f, neonViolet),
                ("NeonSkyscraper_B.fbx", -17.8f, 28.0f, 22.5f, neonCyan),
                ("NeonSkyscraper_C.fbx", -9.5f,  29.5f, 25.0f, neonMagenta),
                ("NeonSkyscraper_D.fbx", -1.5f,  31.5f, 23.0f, neonGold),
                ("NeonSkyscraper_E.fbx",  6.8f,  30.0f, 24.5f, neonCyan),
                ("NeonSkyscraper_A.fbx", 15.2f,  28.2f, 22.0f, neonMagenta),
                ("NeonSkyscraper_C.fbx", 24.2f,  26.8f, 19.5f, neonGreen),
            };
            for (int i = 0; i < skylineRow2.Length; i++)
            {
                var item = skylineRow2[i];
                GameObject bObj = PlaceScaledGroundedProp(arenaRoot.transform, $"{neonModelsDir}/{item.Item1}", $"NeonCity_Tower_{i}", new Vector3(item.Item2, -0.32f, item.Item3), (i % 2 == 0) ? 90f : -90f, targetHeight: item.Item4);
                TintHierarchyMaterial(bObj, bldgPalette[(i + 1) % bldgPalette.Length]);
                AddNeonRoofTrimToBuilding(bObj, item.Item5);
            }

            // Pared panoramica nocturna + luna/sol synthwave gigante en el fondo central!
            GameObject skyQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            skyQuad.name = "NeonNightHorizon";
            skyQuad.transform.SetParent(arenaRoot.transform, false);
            skyQuad.transform.position = new Vector3(0f, 16f, 48f);
            skyQuad.transform.localScale = new Vector3(150f, 52f, 1f);
            skyQuad.GetComponent<Renderer>().sharedMaterial = skyBackdropMat;
            Object.DestroyImmediate(skyQuad.GetComponent<Collider>());

            GameObject synthMoon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            synthMoon.name = "SynthwaveMoon";
            synthMoon.transform.SetParent(arenaRoot.transform, false);
            synthMoon.transform.position = new Vector3(0f, 9.5f, 41f);
            synthMoon.transform.localScale = new Vector3(9.5f, 9.5f, 0.5f);
            synthMoon.GetComponent<Renderer>().sharedMaterial = neonMagenta;
            Object.DestroyImmediate(synthMoon.GetComponent<Collider>());

            // 10. Particulas ambientales de chispas/luciernagas neon flotando
            CreateNeonSparksParticles(arenaRoot.transform);

            // 11. Canvas Editables (HUD Combate 4P + Overlay Arena), Red y EventSystem
            EnsureEditableArenaCanvasesInScene();
            ConfigureNetworkAndMatchManagerInScene(prefabsList, characters, arenas);
            EnsureInputSystemEventSystem();

            EditorSceneManager.SaveScene(nightScene, NightArenaScenePath);
        }

        private static void CreateNeonBattlePlatform(Transform parent, string name, Vector3 pos, float width, Material baseMat, Material glowMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            // Cuerpo solido colisionable sobre el que aterrizan los perros
            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "PlatformDeck";
            deck.transform.SetParent(root.transform, false);
            deck.transform.localPosition = new Vector3(0f, -0.14f, 0f);
            deck.transform.localScale = new Vector3(width, 0.28f, 2.2f);
            deck.GetComponent<Renderer>().sharedMaterial = baseMat;

            // Ribetes neon brillantes (frente, atras y laterales)
            CreateDecorCube(root.transform, "NeonTrim_Front", new Vector3(0f, -0.14f, -1.12f), new Vector3(width + 0.08f, 0.12f, 0.08f), glowMat);
            CreateDecorCube(root.transform, "NeonTrim_Back", new Vector3(0f, -0.14f, 1.12f), new Vector3(width + 0.08f, 0.12f, 0.08f), glowMat);
            CreateDecorCube(root.transform, "NeonUnderGlow", new Vector3(0f, -0.30f, 0f), new Vector3(width * 0.72f, 0.04f, 0.55f), glowMat);
        }

        private static void BuildNeonArenaArchwayAndSigns(Transform parent, Material metalMat, Material cyanMat, Material magentaMat, Material goldMat, Material greenMat)
        {
            var arch = new GameObject("NeonColiseum_Archway");
            arch.transform.SetParent(parent, false);
            arch.transform.position = new Vector3(0f, 0f, 9.2f);

            // Dos pilares metalicos con tubos neon verticales encuadrando la arena
            CreateDecorCube(arch.transform, "Pillar_L", new Vector3(-6.8f, 3.3f, 0f), new Vector3(0.55f, 6.6f, 0.55f), metalMat);
            CreateDecorCube(arch.transform, "Pillar_R", new Vector3(6.8f, 3.3f, 0f), new Vector3(0.55f, 6.6f, 0.55f), metalMat);
            CreateDecorCube(arch.transform, "PillarNeon_L", new Vector3(-6.5f, 3.3f, -0.25f), new Vector3(0.12f, 6.0f, 0.12f), cyanMat);
            CreateDecorCube(arch.transform, "PillarNeon_R", new Vector3(6.5f, 3.3f, -0.25f), new Vector3(0.12f, 6.0f, 0.12f), magentaMat);

            // Travesano superior a altura perfecta (Y=6.1) para leerse entero en combate!
            CreateDecorCube(arch.transform, "TopBeam", new Vector3(0f, 6.1f, 0f), new Vector3(14.4f, 1.35f, 0.45f), metalMat);
            CreateDecorCube(arch.transform, "TopNeonBar_Hi", new Vector3(0f, 6.82f, -0.22f), new Vector3(14.6f, 0.12f, 0.12f), cyanMat);
            CreateDecorCube(arch.transform, "TopNeonBar_Lo", new Vector3(0f, 5.38f, -0.22f), new Vector3(14.6f, 0.12f, 0.12f), magentaMat);

            TMP_FontAsset bangers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Bangers_ES_SDF.asset");
            TMP_FontAsset anton = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Anton_ES_SDF.asset");

            CreateNeon3DSignText(arch.transform, "Sign_MainTitle", "COLISEO NEÓN · RACHIDIA", new Vector3(0f, 6.12f, -0.28f), new Vector2(13.4f, 1.15f), 7.4f, new Color(0.35f, 0.96f, 1.0f), bangers);

            // Cartel lateral izquierdo vertical estilo Tokio/Cyberpunk
            CreateDecorCube(arch.transform, "SideBoard_L", new Vector3(-8.2f, 3.6f, 0.2f), new Vector3(2.1f, 3.8f, 0.22f), metalMat);
            CreateDecorCube(arch.transform, "SideFrame_L", new Vector3(-8.2f, 3.6f, 0.14f), new Vector3(2.24f, 3.94f, 0.10f), magentaMat);
            CreateNeon3DSignText(arch.transform, "Sign_SideL", "PERRETES\nFIGHT\nCLUB", new Vector3(-8.2f, 3.6f, 0.06f), new Vector2(1.9f, 3.5f), 3.8f, new Color(1.0f, 0.35f, 0.78f), anton != null ? anton : bangers);

            // Cartel lateral derecho vertical
            CreateDecorCube(arch.transform, "SideBoard_R", new Vector3(8.2f, 3.6f, 0.2f), new Vector3(2.1f, 3.8f, 0.22f), metalMat);
            CreateDecorCube(arch.transform, "SideFrame_R", new Vector3(8.2f, 3.6f, 0.14f), new Vector3(2.24f, 3.94f, 0.10f), greenMat);
            CreateNeon3DSignText(arch.transform, "Sign_SideR", "TORRE\nCURIS\n24H", new Vector3(8.2f, 3.6f, 0.06f), new Vector2(1.9f, 3.5f), 3.8f, new Color(0.28f, 1.0f, 0.56f), anton != null ? anton : bangers);
        }

        private static void TintHierarchyMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            var rends = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                int count = Mathf.Max(1, rends[i].sharedMaterials.Length);
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                rends[i].sharedMaterials = mats;
            }
        }

        private static void CreateNeon3DSignText(Transform parent, string name, string text, Vector3 localPos, Vector2 size, float fontSize, Color col, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.GetComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = col;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(8, 6, 18, 255);
            tmp.rectTransform.sizeDelta = size;
        }

        private static void CreateNeonStreetLamp(Transform parent, string name, Vector3 pos, Material metalMat, Material glowMat)
        {
            var lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = pos;
            CreateDecorCube(lamp.transform, "Pole", new Vector3(0f, 2.4f, 0f), new Vector3(0.18f, 4.8f, 0.18f), metalMat);
            CreateDecorCube(lamp.transform, "GlowTube", new Vector3(0f, 3.6f, -0.12f), new Vector3(0.10f, 2.1f, 0.10f), glowMat);
            CreateDecorCube(lamp.transform, "Head", new Vector3(0f, 4.85f, -0.25f), new Vector3(0.55f, 0.16f, 0.72f), metalMat);
            CreateDecorCube(lamp.transform, "HeadLight", new Vector3(0f, 4.74f, -0.30f), new Vector3(0.45f, 0.08f, 0.52f), glowMat);
        }

        private static void AddNeonRoofTrimToBuilding(GameObject buildingHolder, Material glowMat)
        {
            if (buildingHolder == null || glowMat == null) return;
            var rends = buildingHolder.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            Vector3 localTopCenter = buildingHolder.transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.min.z));
            float width = Mathf.Clamp(b.size.x * 0.92f, 1.5f, 8.5f);
            CreateDecorCube(buildingHolder.transform, "NeonRoofLine", new Vector3(localTopCenter.x, localTopCenter.y - 0.15f, localTopCenter.z - 0.06f), new Vector3(width, 0.22f, 0.18f), glowMat);
            CreateDecorCube(buildingHolder.transform, "NeonMidStripe", new Vector3(localTopCenter.x, localTopCenter.y * 0.62f, localTopCenter.z - 0.06f), new Vector3(width * 0.85f, 0.14f, 0.14f), glowMat);
        }

        private static GameObject PlaceScaledGroundedProp(Transform parent, string assetPath, string name, Vector3 worldPos, float yawDeg, float targetHeight)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = worldPos;
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) inst = Object.Instantiate(prefab);
            inst.transform.SetParent(holder.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Object.DestroyImmediate(cols[i]);

            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                if (b.size.y > 0.001f && targetHeight > 0.01f)
                {
                    float scaleFactor = targetHeight / b.size.y;
                    inst.transform.localScale *= scaleFactor;
                }

                // Recalcular bounds tras escalar para apoyar exactamente en Y = 0 local
                b = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                Vector3 localCenter = holder.transform.InverseTransformPoint(b.center);
                float localMinY = holder.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
                inst.transform.localPosition -= new Vector3(localCenter.x, localMinY, localCenter.z);
            }

            return holder;
        }

        private static void CreateArenaPointLight(string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name, typeof(Light), typeof(UniversalAdditionalLightData));
            go.transform.position = pos;
            var l = go.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
        }

        private static void CreateNeonSparksParticles(Transform parent)
        {
            var go = new GameObject("NeonAmbientSparks", typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 3.8f, 2.5f);

            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.10f, 0.94f, 1f, 0.70f), new Color(1f, 0.18f, 0.72f, 0.65f));
            main.gravityModifier = -0.05f;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 7.5f, 8f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Material dustMat = GetOrCreateParticleDustMaterial();
            if (dustMat != null) rend.sharedMaterial = dustMat;
        }

        private static Material GetOrCreateParticleDustMaterial()
        {
            const string path = "Assets/Materials/Showroom/Mat_ParticleDust.mat";
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Showroom");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (s == null) return null;
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // DIORAMA 3D DEL SALOON + PROPS DESCARGADOS + TITULO EN EL FONDO 3D
        // =====================================================================
        private static void BuildSaloonDioramaMainMenuScene(
            NetworkPrefabsList prefabsList,
            DogCharacterEntry[] characters,
            PerretesArenaEntry[] arenas)
        {
            var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Atardecer Desertico Calido (Golden-Hour Western Cartoon)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.42f, 0.62f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.76f, 0.50f, 0.34f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.20f, 0.16f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.38f, 0.28f, 1f);
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 48f;

            // Materiales del Diorama
            Texture2D deckTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Props/southern-gothic-scene-props/textures/Deck_Tilable_BaseColor.png");
            Texture2D deckNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Props/southern-gothic-scene-props/textures/Deck_Tilable_Normal.png");
            Material desertFloorMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_DesertStreet.mat", new Color(0.74f, 0.50f, 0.33f), Color.black, 0.15f);
            Material woodBoardMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_MarqueeWood.mat", new Color(0.24f, 0.13f, 0.08f), Color.black, 0.22f);
            if (deckTex != null && woodBoardMat.HasProperty("_BaseMap")) woodBoardMat.SetTexture("_BaseMap", deckTex);
            if (deckNorm != null && woodBoardMat.HasProperty("_BumpMap")) woodBoardMat.SetTexture("_BumpMap", deckNorm);

            Material subPlankMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_MarqueeSubPlank.mat", new Color(0.11f, 0.16f, 0.24f), Color.black, 0.28f);
            if (deckTex != null && subPlankMat.HasProperty("_BaseMap")) subPlankMat.SetTexture("_BaseMap", deckTex);

            Material brassTrimMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_MarqueeBrass.mat", new Color(0.95f, 0.68f, 0.14f), new Color(0.45f, 0.28f, 0.04f), 0.72f);
            Material bulbWarmMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_MarqueeBulb.mat", new Color(1f, 0.90f, 0.58f), new Color(2.6f, 1.8f, 0.55f), 0.9f);
            Material chalkGoldMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_ChalkGold.mat", new Color(1f, 0.74f, 0.12f), new Color(1.4f, 0.9f, 0.1f), 0.5f);
            Material chalkCyanMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_ChalkCyan.mat", new Color(0.02f, 0.84f, 1f), new Color(0.0f, 1.4f, 1.9f), 0.6f);
            Material chalkCoralMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_ChalkCoral.mat", new Color(1f, 0.22f, 0.44f), new Color(1.8f, 0.25f, 0.65f), 0.6f);
            Material skyBackdropMat = CreateOrUpdateUrpMaterial($"{ShowroomMatDir}/Mat_SunsetSkyWall.mat", new Color(0.92f, 0.64f, 0.48f), new Color(0.32f, 0.18f, 0.16f), 0.0f);
            Texture2D bgMountainsTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fondo/montañasFondo.png");
            if (bgMountainsTex != null && skyBackdropMat.HasProperty("_BaseMap")) skyBackdropMat.SetTexture("_BaseMap", bgMountainsTex);

            // 2. Camara Principal + Controlador de Diorama vivo
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.28f, 0.17f, 0.27f, 1f); // Cielo atardecer calido
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(-0.95f, 1.85f, -7.45f);
            cam.transform.rotation = Quaternion.Euler(-3.2f, 8.5f, 0f);

            // 3. Iluminacion de Atardecer Western + Faroles Calidos + Rim Light Cinematografico
            var sunGo = new GameObject("Sunset_DirectionalLight", typeof(Light), typeof(UniversalAdditionalLightData));
            var sun = sunGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.78f, 0.52f);
            sun.intensity = 1.95f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(24f, -38f, 0f);

            var coolRimGo = new GameObject("Sunset_CoolRimLight", typeof(Light), typeof(UniversalAdditionalLightData));
            var coolRim = coolRimGo.GetComponent<Light>();
            coolRim.type = LightType.Point;
            coolRim.color = new Color(0.22f, 0.78f, 1.0f);
            coolRim.intensity = 4.2f;
            coolRim.range = 14f;
            coolRimGo.transform.position = new Vector3(-3.8f, 2.4f, -1.2f);

            var lanternLeftGo = new GameObject("Saloon_PorchLantern_L", typeof(Light), typeof(UniversalAdditionalLightData));
            var lanternL = lanternLeftGo.GetComponent<Light>();
            lanternL.type = LightType.Point;
            lanternL.color = new Color(1.0f, 0.68f, 0.24f);
            lanternL.intensity = 5.5f;
            lanternL.range = 10f;
            lanternLeftGo.transform.position = new Vector3(-0.8f, 3.6f, 2.2f);

            var lanternRightGo = new GameObject("Saloon_PorchLantern_R", typeof(Light), typeof(UniversalAdditionalLightData));
            var lanternR = lanternRightGo.GetComponent<Light>();
            lanternR.type = LightType.Point;
            lanternR.color = new Color(1.0f, 0.64f, 0.20f);
            lanternR.intensity = 5.5f;
            lanternR.range = 10f;
            lanternRightGo.transform.position = new Vector3(3.0f, 3.6f, 2.2f);

            // 4. Raiz del Escenario 3D
            var stageRoot = new GameObject("Showroom_Multiversus3D");
            var dioramaCtrl = stageRoot.AddComponent<MainMenuDioramaController>();
            dioramaCtrl.TargetCamera = cam;
            dioramaCtrl.WarmLanternLights = new[] { lanternL, lanternR };

            // Suelo desertico calido
            CreateDecorCube(stageRoot.transform, "DesertGround", new Vector3(0f, -0.25f, 8f), new Vector3(68f, 0.5f, 54f), desertFloorMat);

            // Fondo panoramico lejano con montañasFondo.png para cerrar el horizonte con color
            GameObject horizonQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            horizonQuad.name = "HorizonMountainsBackdrop";
            horizonQuad.transform.SetParent(stageRoot.transform, false);
            horizonQuad.transform.position = new Vector3(4f, 10.5f, 34f);
            horizonQuad.transform.localScale = new Vector3(115f, 28f, 1f);
            horizonQuad.GetComponent<Renderer>().sharedMaterial = skyBackdropMat;
            Object.DestroyImmediate(horizonQuad.GetComponent<Collider>());

            // 5. MONTANAS DE CANON 3D (Assets/Props/InfinitaStudio - Mountains)
            PlaceGroundedProp(stageRoot.transform, "Assets/Props/InfinitaStudio - Mountains/Prefabs/Fbx/mountain_canyon_05.prefab", "CanyonMesa_Left", new Vector3(-13.5f, -0.1f, 18.5f), 14f, 1.05f);
            PlaceGroundedProp(stageRoot.transform, "Assets/Props/InfinitaStudio - Mountains/Prefabs/Fbx/mountain_canyon_03.prefab", "CanyonMesa_CenterBack", new Vector3(0.5f, -0.1f, 24.0f), -8f, 1.15f);
            PlaceGroundedProp(stageRoot.transform, "Assets/Props/InfinitaStudio - Mountains/Prefabs/Fbx/mountain_canyon_01.prefab", "CanyonMesa_Right", new Vector3(13.5f, -0.1f, 17.0f), -22f, 1.10f);
            PlaceGroundedProp(stageRoot.transform, "Assets/Props/InfinitaStudio - Mountains/Prefabs/Fbx/mountain_canyon_02.prefab", "CanyonMesa_FarRight", new Vector3(21.0f, -0.1f, 23.0f), 18f, 1.15f);

            // 6. MOLINO DE VIENTO DESERTICO (Assets/Props/lowpoly-windmill)
            GameObject windmillObj = PlaceGroundedProp(
                stageRoot.transform,
                "Assets/Props/lowpoly-windmill/source/WindMill_ForMarmoset.fbx",
                "DesertWindmill",
                new Vector3(7.4f, 0f, 9.8f),
                -34f,
                0.92f
            );

            // 7. STAR BUILDING: LAST CHANCE SALOON (Scooby-Doo) CON TEXTURA caseta.mat!
            GameObject saloonObj = PlaceGroundedProp(
                stageRoot.transform,
                "Assets/Props/last-chance-saloon-from-scooby-doo/source/1_Last_chance_saloon_LP.fbx",
                "LastChanceSaloon",
                new Vector3(1.15f, 0f, 6.2f),
                172f,
                1.0f
            );
            Material casetaMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Props/last-chance-saloon-from-scooby-doo/textures/caseta.mat");
            if (saloonObj != null && casetaMat != null)
            {
                var salRends = saloonObj.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < salRends.Length; r++) salRends[r].sharedMaterial = casetaMat;
            }

            // 8. LETRERO 3D DIEGETICO INTEGRADO EN LA FACHADA DEL SALOON:
            //    "RACHIDIA STREET DOG FIGHTS" + Tablon colgante "TORRE CURIS BATTLE JUMPERS"!
            Transform marqueeAnchor = BuildDiegeticSaloonTitleSign(
                stageRoot.transform,
                saloonObj,
                woodBoardMat,
                subPlankMat,
                brassTrimMat,
                bulbWarmMat,
                out Transform hangingSubPlank
            );
            dioramaCtrl.HangingSubSign = hangingSubPlank;

            // Posicionar los faroles justo debajo del letrero para iluminar las letras 3D con calidez!
            if (marqueeAnchor != null)
            {
                lanternLeftGo.transform.position = marqueeAnchor.TransformPoint(new Vector3(-2.1f, -0.8f, -1.1f));
                lanternRightGo.transform.position = marqueeAnchor.TransformPoint(new Vector3(2.1f, -0.8f, -1.1f));
            }

            // 9. PROPS SOUTHERN-GOTHIC ALREDEDOR DE LA CALLE Y EL PORCHE DEL SALOON
            string sg = "Assets/Props/southern-gothic-scene-props/Prefabs/";
            // Barriles junto al porche izquierdo y derecho
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Barrell.prefab", "Prop_Barrel_R1", new Vector3(3.65f, 0f, 2.55f), 25f, 1.0f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Barrell_1.prefab", "Prop_Barrel_R2", new Vector3(4.30f, 0f, 2.95f), -40f, 0.96f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Barrell_2.prefab", "Prop_Barrel_L1", new Vector3(-2.85f, 0f, 3.10f), 15f, 1.0f);

            // Rueda de carro apoyada junto a los barriles derechos
            GameObject wheel = PlaceGroundedProp(stageRoot.transform, sg + "SM_Wheel_Solo.prefab", "Prop_WagonWheel", new Vector3(3.85f, 0f, 1.92f), -18f, 0.92f);
            if (wheel != null) wheel.transform.Rotate(14f, 0f, 0f, Space.Self);

            // Carreta rota en el lateral derecho desertico
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Cart_Broken.prefab", "Prop_BrokenCart", new Vector3(6.85f, 0f, 4.4f), -52f, 0.72f);

            // Mesa, taburete, cubo y mecedora rota en el porche callejero
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Table.prefab", "Prop_StreetTable", new Vector3(2.80f, 0f, 3.70f), 12f, 0.92f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Stool.prefab", "Prop_StreetStool", new Vector3(2.22f, 0f, 3.20f), -25f, 1.0f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Bucket.prefab", "Prop_Bucket", new Vector3(-2.25f, 0f, 2.45f), 30f, 1.05f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Rocking_Chair_Broken.prefab", "Prop_RockingChair", new Vector3(-2.15f, 0f, 3.90f), 32f, 0.92f);

            // Sacos de arena y caja con cuerda en los bordes
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Sandbag.prefab", "Prop_Sandbag_L", new Vector3(-3.85f, 0f, 1.35f), 18f, 0.85f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Sandbag1.prefab", "Prop_Sandbag_R", new Vector3(4.55f, 0f, 1.15f), -22f, 0.85f);
            PlaceGroundedProp(stageRoot.transform, sg + "SM_Crate_Roped.prefab", "Prop_CrateStack_L", new Vector3(-4.15f, 0f, 3.65f), 26f, 0.78f);

            // Valla de madera al fondo izquierdo para cerrar la calle western
            PlaceGroundedProp(stageRoot.transform, sg + "Fence.prefab", "Prop_BackFence_L", new Vector3(-7.6f, 0f, 8.2f), 12f, 0.88f);

            // 10. PODIOS DE MADERA CALLEJEROS (Cajas reales SM_Crate + aros pintados en el suelo)
            GameObject podiumHome = BuildCrateStreetPodium(stageRoot.transform, "Podium_Home", new Vector3(1.18f, 0f, -0.35f), sg + "SM_Crate.prefab", chalkGoldMat, 0.86f, out Transform spotHome);
            GameObject podium1P = BuildCrateStreetPodium(stageRoot.transform, "Podium_1P", new Vector3(-0.78f, 0f, -0.15f), sg + "SM_Crate.prefab", chalkCyanMat, 0.74f, out Transform spot1P);
            GameObject podium2P = BuildCrateStreetPodium(stageRoot.transform, "Podium_2P", new Vector3(0.78f, 0f, -0.15f), sg + "SM_Crate.prefab", chalkCoralMat, 0.74f, out Transform spot2P);

            // 11. Motas de polvo dorado flotando al sol del atardecer
            CreateSunsetDustParticles(stageRoot.transform);

            // 12. NetworkManager + PerretesMatchManager + EventSystem + UI Comic/MultiVersus
            var mm = ConfigureNetworkAndMatchManagerInScene(prefabsList, characters, arenas);
            EnsureInputSystemEventSystem();

            var menuObj = new GameObject("Canvas_MenuPrincipal", typeof(PerretesMainMenuUI));
            var menuUi = menuObj.GetComponent<PerretesMainMenuUI>();
            menuUi.MatchManager = mm;
            menuUi.DioramaController = dioramaCtrl;
            menuUi.PodiumBaseHome = podiumHome;
            menuUi.PodiumSpotHome = spotHome;
            menuUi.PodiumBaseP1 = podium1P;
            menuUi.PodiumSpotP1 = spot1P;
            menuUi.PodiumBaseP2 = podium2P;
            menuUi.PodiumSpotP2 = spot2P;
            // Construir toda la jerarquia UI en Edit Mode dentro del Canvas para que sea 100% editable en Unity!
            menuUi.BuildCanvasInEditor();
            EditorUtility.SetDirty(menuUi);

            EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);
        }

        private static Transform BuildDiegeticSaloonTitleSign(
            Transform stageRoot,
            GameObject saloonObj,
            Material woodBoardMat,
            Material subPlankMat,
            Material brassTrimMat,
            Material bulbMat,
            out Transform hangingPlankPivot)
        {
            // Calcular la ubicacion exacta de la fachada frontal del Saloon (encima del toldo Tent_LP)
            Vector3 anchorPos = new Vector3(1.15f, 3.65f, 2.35f);
            Quaternion anchorRot = Quaternion.Euler(0f, -8f, 0f);

            if (saloonObj != null)
            {
                Transform tentTr = null;
                Transform upTr = null;
                var allTr = saloonObj.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTr.Length; i++)
                {
                    if (allTr[i].name == "Tent_LP") tentTr = allTr[i];
                    else if (allTr[i].name == "Up_LP") upTr = allTr[i];
                }

                if (tentTr != null && upTr != null)
                {
                    var rTent = tentTr.GetComponent<Renderer>();
                    var rUp = upTr.GetComponent<Renderer>();
                    if (rTent != null && rUp != null)
                    {
                        // Justo en el borde delantero del tejadillo/fachada frontal mirando a camara!
                        float frontZ = Mathf.Min(rTent.bounds.min.z, rUp.bounds.min.z) + 0.25f;
                        anchorPos = new Vector3(rUp.bounds.center.x + 0.15f, rTent.bounds.max.y + 0.48f, frontZ);
                    }
                }
                // La fachada del Saloon esta rotada 172 grados -> su frente mira a -8 grados hacia la camara (-Z)
                anchorRot = saloonObj.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            }

            var signRoot = new GameObject("SaloonMarquee_Title3D");
            signRoot.transform.SetParent(stageRoot, false);
            signRoot.transform.position = anchorPos;
            signRoot.transform.rotation = anchorRot;
            signRoot.transform.localScale = Vector3.one * 0.80f;

            // Tablon principal de madera envejecida estilo letrero western + marco dorado
            CreateDecorCube(signRoot.transform, "MainWoodBoard", Vector3.zero, new Vector3(5.65f, 1.06f, 0.16f), woodBoardMat);
            CreateDecorCube(signRoot.transform, "FrameTop", new Vector3(0f, 0.54f, -0.02f), new Vector3(5.82f, 0.09f, 0.22f), brassTrimMat);
            CreateDecorCube(signRoot.transform, "FrameBot", new Vector3(0f, -0.54f, -0.02f), new Vector3(5.82f, 0.09f, 0.22f), brassTrimMat);
            CreateDecorCube(signRoot.transform, "FrameL", new Vector3(-2.86f, 0f, -0.02f), new Vector3(0.10f, 1.15f, 0.22f), brassTrimMat);
            CreateDecorCube(signRoot.transform, "FrameR", new Vector3(2.86f, 0f, -0.02f), new Vector3(0.10f, 1.15f, 0.22f), brassTrimMat);

            // Bombillas calidas vintage bordeando el letrero (arriba y abajo)
            for (int i = 0; i < 11; i++)
            {
                float bx = Mathf.Lerp(-2.55f, 2.55f, i / 10f);
                CreateBulbSphere(signRoot.transform, $"BulbTop_{i}", new Vector3(bx, 0.54f, -0.14f), 0.075f, bulbMat);
                CreateBulbSphere(signRoot.transform, $"BulbBot_{i}", new Vector3(bx, -0.54f, -0.14f), 0.075f, bulbMat);
            }

            TMP_FontAsset bangers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Bangers_ES_SDF.asset");
            if (bangers == null) bangers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Bangers SDF.asset");
            TMP_FontAsset anton = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Anton_ES_SDF.asset");
            if (anton == null) anton = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Anton SDF.asset");

            // Texto 3D principal pintado en el tablon: "RACHIDIA STREET DOG FIGHTS"
            var mainTxtGo = new GameObject("Title3D_Main", typeof(TextMeshPro));
            mainTxtGo.transform.SetParent(signRoot.transform, false);
            mainTxtGo.transform.localPosition = new Vector3(0f, 0.03f, -0.095f);
            var mainTmp = mainTxtGo.GetComponent<TextMeshPro>();
            if (bangers != null) mainTmp.font = bangers;
            mainTmp.text = "RACHIDIA STREET DOG FIGHTS";
            mainTmp.fontSize = 5.4f;
            mainTmp.alignment = TextAlignmentOptions.Center;
            mainTmp.color = new Color(1.00f, 0.87f, 0.36f, 1f);
            mainTmp.outlineWidth = 0.24f;
            mainTmp.outlineColor = new Color32(28, 12, 6, 255);
            mainTmp.rectTransform.sizeDelta = new Vector2(5.45f, 0.92f);

            // Tablon colgante inferior que se balancea suavemente en la brisa: "TORRE CURIS BATTLE JUMPERS"
            var hangPivotGo = new GameObject("HangingSubPlank_Pivot");
            hangPivotGo.transform.SetParent(signRoot.transform, false);
            hangPivotGo.transform.localPosition = new Vector3(0f, -0.56f, -0.02f);
            hangingPlankPivot = hangPivotGo.transform;

            // Dos eslabones/cadenas metalicas colgando del tablon principal
            CreateDecorCube(hangPivotGo.transform, "ChainL", new Vector3(-1.75f, -0.14f, 0f), new Vector3(0.05f, 0.28f, 0.05f), brassTrimMat);
            CreateDecorCube(hangPivotGo.transform, "ChainR", new Vector3(1.75f, -0.14f, 0f), new Vector3(0.05f, 0.28f, 0.05f), brassTrimMat);

            // Tablon inferior pintado en azul petroleo callejero con texto turquesa/crema
            CreateDecorCube(hangPivotGo.transform, "SubPlankWood", new Vector3(0f, -0.50f, 0f), new Vector3(4.35f, 0.56f, 0.12f), subPlankMat);
            CreateDecorCube(hangPivotGo.transform, "SubPlankTrim", new Vector3(0f, -0.50f, 0.01f), new Vector3(4.46f, 0.64f, 0.08f), brassTrimMat);

            var subTxtGo = new GameObject("Title3D_Sub", typeof(TextMeshPro));
            subTxtGo.transform.SetParent(hangPivotGo.transform, false);
            subTxtGo.transform.localPosition = new Vector3(0f, -0.50f, -0.075f);
            var subTmp = subTxtGo.GetComponent<TextMeshPro>();
            if (anton != null) subTmp.font = anton;
            else if (bangers != null) subTmp.font = bangers;
            subTmp.text = "- TORRE CURIS BATTLE JUMPERS -";
            subTmp.fontSize = 2.65f;
            subTmp.alignment = TextAlignmentOptions.Center;
            subTmp.color = new Color(0.45f, 0.96f, 1.00f, 1f);
            subTmp.outlineWidth = 0.22f;
            subTmp.outlineColor = new Color32(10, 12, 24, 255);
            subTmp.rectTransform.sizeDelta = new Vector2(4.20f, 0.50f);

            return signRoot.transform;
        }

        private static GameObject BuildCrateStreetPodium(
            Transform parent,
            string name,
            Vector3 worldPos,
            string cratePrefabPath,
            Material chalkRingMat,
            float crateScale,
            out Transform dogSpot)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            float topY = 0.34f;
            GameObject crateVisual = PlaceGroundedProp(root.transform, cratePrefabPath, "CrateBase", Vector3.zero, name.Contains("1P") ? 12f : -14f, crateScale);
            if (crateVisual != null)
            {
                // Achatar ligeramente la caja en Y para que funcione como tarima callejera comoda y legible
                crateVisual.transform.localScale = new Vector3(1.0f, 0.44f, 1.0f);
                var rends = crateVisual.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    topY = b.max.y - root.transform.position.y;
                }
            }

            // Aro luminoso estilo tiza/pintura callejera rodeando la caja en el suelo
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "StreetChalkRing";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            ring.transform.localScale = new Vector3(1.52f * crateScale, 0.012f, 1.52f * crateScale);
            ring.GetComponent<Renderer>().sharedMaterial = chalkRingMat;
            Object.DestroyImmediate(ring.GetComponent<Collider>());

            var spotGo = new GameObject("DogSpawnSpot");
            spotGo.transform.SetParent(root.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, topY, 0f);
            spotGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            dogSpot = spotGo.transform;
            return root;
        }

        /// <summary>
        /// Instancia cualquier prop de Assets/Props centrado en XZ y apoyado exactamente en Y = targetPos.y,
        /// corrigiendo automaticamente pivotes descentrados de packs descargados.
        /// </summary>
        private static GameObject PlaceGroundedProp(Transform parent, string assetPath, string name, Vector3 localPos, float yawDeg, float uniformScale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) inst = Object.Instantiate(prefab);
            inst.transform.SetParent(holder.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            // Multiplicar (NO sobrescribir!) para conservar la escala nativa (ej. 0.01 cm->m) de cada FBX/Prefab!
            inst.transform.localScale *= uniformScale;

            // Quitar colliders innecesarios en el diorama del menu
            var cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Object.DestroyImmediate(cols[i]);

            // Calcular bounds en espacio local del holder para centrar XZ y apoyar minY = 0
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                Vector3 localCenter = holder.transform.InverseTransformPoint(b.center);
                float localMinY = holder.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
                inst.transform.localPosition -= new Vector3(localCenter.x, localMinY, localCenter.z);
            }

            return holder;
        }

        private static void CreateSunsetDustParticles(Transform parent)
        {
            var go = new GameObject("SunsetDustMotes", typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.5f, 2.2f, 2.5f);

            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.55f, 0.45f), new Color(1f, 0.65f, 0.35f, 0.25f));
            main.maxParticles = 80;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, 4.5f, 8f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Material dustMat = GetOrCreateParticleDustMaterial();
            if (dustMat != null) rend.sharedMaterial = dustMat;
        }

        private static void CreateBulbSphere(Transform parent, string name, Vector3 localPos, float scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void CreateDecorCube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static Material CreateOrUpdateUrpMaterial(string assetPath, Color baseCol, Color emissionCol, float smoothness)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else mat.shader = urpLit;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emissionCol.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionCol);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static DogCharacterEntry[] BuildCharacterCatalog(GameObject lolaPrefab, GameObject dafnePrefab)
        {
            return new[]
            {
                new DogCharacterEntry
                {
                    Id = DogCharacterId.Lola,
                    DisplayName = "Lola",
                    BreedLabel = "Labrador",
                    FighterClass = DogFighterClass.Tank,
                    ClassDisplayLabel = "TANQUE / SOPORTE",
                    Description = "Relajada, carismática y dura como una roca. Duerme a sus rivales leyendo filosofía a ladridos y se cura caminando.",
                    MovesSummary = "KIT: Mordisco · Leer Libro (Duerme) · Porro en Movimiento",
                    StatPower = 8, StatSpeed = 9, StatTankiness = 9, MasteryLevel = 15,
                    ThemeColor = new Color(0.96f, 0.66f, 0.12f, 1f),
                    SecondaryColor = new Color(0.00f, 0.84f, 1.00f, 1f),
                    FighterPrefab = lolaPrefab
                },
                new DogCharacterEntry
                {
                    Id = DogCharacterId.Dafne,
                    DisplayName = "Dafne",
                    BreedLabel = "Chihuahua",
                    FighterClass = DogFighterClass.Assassin,
                    ClassDisplayLabel = "PROF. DIBUJO TÉCNICO",
                    Description = "Profesora de Dibujo Técnico con 100% de nervio concentrado. Lanza escuadras, cartabones y reglas verde Faber-Castell.",
                    MovesSummary = "KIT: Mordisco · Escuadra / Cartabón / Regla · Cigarrillo",
                    StatPower = 7, StatSpeed = 10, StatTankiness = 5, MasteryLevel = 12,
                    ThemeColor = new Color(0.95f, 0.24f, 0.38f, 1f),
                    SecondaryColor = new Color(0.65f, 0.32f, 1.00f, 1f),
                    FighterPrefab = dafnePrefab
                }
            };
        }

        private static PerretesArenaEntry[] BuildArenaCatalog()
        {
            return new[]
            {
                new PerretesArenaEntry
                {
                    SceneName = "SampleScene",
                    DisplayName = "CAÑÓN DEL DESIERTO",
                    Subtitle = "Rocas rojizas · Día soleado · Escenario Clásico",
                    PrimaryColor = new Color(0.78f, 0.42f, 0.24f, 1f),
                    AccentColor = new Color(1.00f, 0.72f, 0.10f, 1f)
                },
                new PerretesArenaEntry
                {
                    SceneName = "Arena_ColiseoNocturno",
                    DisplayName = "COLISEO NEÓN NOCTURNO",
                    Subtitle = "Plataforma obsidiana · Luces Arcade · Noche",
                    PrimaryColor = new Color(0.10f, 0.16f, 0.36f, 1f),
                    AccentColor = new Color(0.00f, 0.84f, 1.00f, 1f)
                }
            };
        }

        private static PerretesMatchManager ConfigureNetworkAndMatchManagerInScene(
            NetworkPrefabsList prefabsList,
            DogCharacterEntry[] characters,
            PerretesArenaEntry[] arenas)
        {
            var nm = Object.FindFirstObjectByType<NetworkManager>();
            GameObject nmObj = nm != null ? nm.gameObject : new GameObject("NetworkManager");
            if (nm == null) nm = nmObj.AddComponent<NetworkManager>();

            var transport = nmObj.GetComponent<UnityTransport>();
            if (transport == null) transport = nmObj.AddComponent<UnityTransport>();

            nm.NetworkConfig = nm.NetworkConfig ?? new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.EnableSceneManagement = true;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.PlayerPrefab = null;
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);
            EditorUtility.SetDirty(nm);

            var mm = Object.FindFirstObjectByType<PerretesMatchManager>();
            GameObject mmObj = mm != null ? mm.gameObject : new GameObject("PerretesMatchManager");
            if (mm == null) mm = mmObj.AddComponent<PerretesMatchManager>();

            mm.MainMenuSceneName = "MainMenuScene";
            mm.OnlineLobbyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OnlineLobbyPrefabPath);
            mm.StageBounds = Object.FindFirstObjectByType<StageBounds25D>();
            mm.FightingCamera = Object.FindFirstObjectByType<FightingCamera25D>();
            if (mm.FightingCamera != null)
            {
                mm.FightingCamera.AlwaysKeepAllFightersVisible = true;
                mm.FightingCamera.MaxDistance = 42f;
                mm.FightingCamera.HorizontalPadding = 2.6f;
                mm.FightingCamera.VerticalPaddingTop = 1.6f;
                mm.FightingCamera.VerticalPaddingBottom = 2.1f;
                EditorUtility.SetDirty(mm.FightingCamera);
            }
            mm.SmashHUD = Object.FindFirstObjectByType<SmashFighterHUD>();
            mm.Characters = characters;
            mm.Arenas = arenas;
            EditorUtility.SetDirty(mm);
            return mm;
        }

        private static GameObject BuildOnlineLobbyNetworkPrefab(string savePath)
        {
            GameObject temp = new GameObject("PerretesOnlineLobby", typeof(NetworkObject), typeof(PerretesOnlineLobbyState));
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, savePath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static void EnsureInputSystemEventSystem()
        {
            var evSys = Object.FindFirstObjectByType<EventSystem>();
            GameObject evObj = evSys != null ? evSys.gameObject : new GameObject("EventSystem");
            if (evSys == null) evObj.AddComponent<EventSystem>();
            var oldStandalone = evObj.GetComponent<StandaloneInputModule>();
            if (oldStandalone != null) Object.DestroyImmediate(oldStandalone);
            if (evObj.GetComponent<InputSystemUIInputModule>() == null)
                evObj.AddComponent<InputSystemUIInputModule>();
        }

        private static void RegisterScenesInBuildSettings(string[] scenePaths)
        {
            var list = new List<EditorBuildSettingsScene>();
            var added = new HashSet<string>();
            for (int i = 0; i < scenePaths.Length; i++)
                if (added.Add(scenePaths[i])) list.Add(new EditorBuildSettingsScene(scenePaths[i], true));

            var existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
                if (!string.IsNullOrEmpty(existing[i].path) && added.Add(existing[i].path))
                    list.Add(existing[i]);

            EditorBuildSettings.scenes = list.ToArray();
        }

        private static GameObject BuildNetworkFighterPrefab(
            GameObject sourceObj,
            string savePath,
            DogFighterProfileSO profile,
            DogAbilitySO specialOverride,
            DogAbilitySO healOverride,
            Material bluntEmberMat)
        {
            if (sourceObj == null)
                throw new System.InvalidOperationException($"No se encontro origen para {savePath}");

            GameObject temp = Object.Instantiate(sourceObj);
            temp.name = System.IO.Path.GetFileNameWithoutExtension(savePath);
            temp.transform.position = Vector3.zero;

            if (temp.GetComponent<NetworkObject>() == null) temp.AddComponent<NetworkObject>();
            if (temp.GetComponent<DogNetworkFighter>() == null) temp.AddComponent<DogNetworkFighter>();

            var anim = temp.GetComponent<Animator>();
            if (anim != null) anim.runtimeAnimatorController = null;

            AttachBluntSmokeToDogRoot(temp, bluntEmberMat);

            var blunt = temp.transform.Find("Blunt");
            if (blunt != null) blunt.gameObject.SetActive(false);
            var libro = temp.transform.Find("Libro");
            if (libro != null) libro.gameObject.SetActive(false);

            var hp = temp.GetComponent<DogHealthAndStatus>();
            if (hp == null) hp = temp.AddComponent<DogHealthAndStatus>();
            hp.Profile = profile;
            hp.IsTrainingDummy = false;

            var combat = temp.GetComponent<DogCombatController>();
            if (combat == null) combat = temp.AddComponent<DogCombatController>();
            combat.Profile = profile;
            if (specialOverride != null) combat.SpecialAbilityOverride = specialOverride;
            if (healOverride != null) combat.HealAbilityOverride = healOverride;

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(temp, savePath);
            Object.DestroyImmediate(temp);
            return savedPrefab;
        }

        // =====================================================================
        // HORNEADO DE SPRITES UI PERSISTENTES, CANVAS EDITABLES Y HUMO DEL PORRO
        // =====================================================================
        private static Material BakePersistentUiAndVfxAssets()
        {
            SavePngSprite("Assets/Resources/UI/UI_ComicCard.png", PerretesCartoonUIArt.BuildChamferedCardTexture(), new Vector4(22, 22, 22, 22), TextureWrapMode.Clamp);
            SavePngSprite("Assets/Resources/UI/UI_ComicFrame.png", PerretesCartoonUIArt.BuildChamferedFrameTexture(), new Vector4(22, 22, 22, 22), TextureWrapMode.Clamp);
            SavePngSprite("Assets/Resources/UI/UI_SkewedPill.png", PerretesCartoonUIArt.BuildSkewedPillTexture(), new Vector4(20, 8, 20, 8), TextureWrapMode.Clamp);
            SavePngSprite("Assets/Resources/UI/UI_Halftone.png", PerretesCartoonUIArt.BuildHalftoneTexture(), Vector4.zero, TextureWrapMode.Repeat);

            // Textura + Material de humo cartoon persistente en Resources/VFX/
            string smokeTexPath = "Assets/Resources/VFX/VFX_CartoonSmokePuff.png";
            Texture2D smokeTexRuntime = DogSmokeEffectController.BuildRuntimeSmokePuffTexture();
            System.IO.File.WriteAllBytes(smokeTexPath, smokeTexRuntime.EncodeToPNG());
            Object.DestroyImmediate(smokeTexRuntime);
            AssetDatabase.ImportAsset(smokeTexPath, ImportAssetOptions.ForceUpdate);

            var smokeImp = AssetImporter.GetAtPath(smokeTexPath) as TextureImporter;
            if (smokeImp != null)
            {
                smokeImp.textureType = TextureImporterType.Default;
                smokeImp.alphaIsTransparency = true;
                smokeImp.wrapMode = TextureWrapMode.Clamp;
                smokeImp.mipmapEnabled = false;
                smokeImp.SaveAndReimport();
            }

            Texture2D smokeTexAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(smokeTexPath);
            string smokeMatPath = "Assets/Resources/VFX/Mat_CartoonSmokePuff.mat";
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Sprites/Default");

            Material smokeMat = AssetDatabase.LoadAssetAtPath<Material>(smokeMatPath);
            if (smokeMat == null)
            {
                smokeMat = new Material(particleShader);
                AssetDatabase.CreateAsset(smokeMat, smokeMatPath);
            }
            else smokeMat.shader = particleShader;

            if (smokeMat.HasProperty("_BaseMap")) smokeMat.SetTexture("_BaseMap", smokeTexAsset);
            smokeMat.mainTexture = smokeTexAsset;
            if (smokeMat.HasProperty("_BaseColor")) smokeMat.SetColor("_BaseColor", Color.white);
            if (smokeMat.HasProperty("_Surface")) smokeMat.SetFloat("_Surface", 1f);
            if (smokeMat.HasProperty("_Blend")) smokeMat.SetFloat("_Blend", 0f);
            if (smokeMat.HasProperty("_SrcBlend")) smokeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (smokeMat.HasProperty("_DstBlend")) smokeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (smokeMat.HasProperty("_ZWrite")) smokeMat.SetFloat("_ZWrite", 0f);
            smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smokeMat.SetOverrideTag("RenderType", "Transparent");
            smokeMat.renderQueue = 3000;
            EditorUtility.SetDirty(smokeMat);

            // Brasa encendida naranja-roja para la punta del porro
            Material emberMat = CreateOrUpdateUrpMaterial(
                "Assets/Resources/VFX/Mat_BluntEmberGlow.mat",
                new Color(1.00f, 0.34f, 0.04f, 1f),
                new Color(4.5f, 1.35f, 0.14f, 1f),
                0.25f
            );

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            PerretesCartoonUIArt.ClearSpriteCache();
            DogSmokeEffectController.ClearMaterialCache();
            return emberMat;
        }

        private static void SavePngSprite(string assetPath, Texture2D runtimeTex, Vector4 border, TextureWrapMode wrapMode)
        {
            if (runtimeTex == null) return;
            System.IO.File.WriteAllBytes(assetPath, runtimeTex.EncodeToPNG());
            Object.DestroyImmediate(runtimeTex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = border;
                imp.alphaIsTransparency = true;
                imp.wrapMode = wrapMode;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }
        }

        private static void EnsureEditableArenaCanvasesInScene()
        {
            // 1. Canvas_HUDCombate (SmashFighterHUD con 4 tarjetas editables + guia de controles)
            var hud = Object.FindFirstObjectByType<SmashFighterHUD>();
            if (hud == null)
            {
                var hudObj = new GameObject("Canvas_HUDCombate", typeof(SmashFighterHUD));
                hud = hudObj.GetComponent<SmashFighterHUD>();
            }
            else
            {
                hud.gameObject.name = "Canvas_HUDCombate";
            }
            hud.BuildCanvasInEditor();
            EditorUtility.SetDirty(hud);

            // 2. Canvas_OverlayArena (Boton Menu, insignia de Arena/Modo y barra de Entrenamiento editables)
            var overlay = Object.FindFirstObjectByType<PerretesArenaOverlayUI>();
            if (overlay == null)
            {
                var ovObj = new GameObject("Canvas_OverlayArena", typeof(PerretesArenaOverlayUI));
                overlay = ovObj.GetComponent<PerretesArenaOverlayUI>();
            }
            else
            {
                overlay.gameObject.name = "Canvas_OverlayArena";
            }
            overlay.BuildCanvasInEditor();
            EditorUtility.SetDirty(overlay);
        }

        private static void AttachBluntSmokeToPrefabAsset(string prefabPath, Material emberMat)
        {
            if (!System.IO.File.Exists(prefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            AttachBluntSmokeToDogRoot(root, emberMat);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void AttachBluntSmokeToDogRoot(GameObject dogRoot, Material emberMat)
        {
            if (dogRoot == null) return;

            // 1. Controlador de bocanada de humo por la boca al curarse (Lola y Dafne)
            var smokeCtrl = dogRoot.GetComponent<DogSmokeEffectController>();
            if (smokeCtrl == null) smokeCtrl = dogRoot.AddComponent<DogSmokeEffectController>();
            smokeCtrl.ExhaleDelaySeconds = 0.28f;
            smokeCtrl.PuffCloudCount = 18;
            smokeCtrl.PuffSpeed = 1.65f;
            smokeCtrl.PuffSize = 0.26f;
            smokeCtrl.SmokeColor = new Color(0.92f, 0.94f, 0.97f, 0.80f);

            // Pre-construir el emisor de la boca en Socket_Mouth para que sea visible y editable en Unity!
            Transform mouthSock = FindChildRecursive(dogRoot.transform, "Socket_Mouth");
            if (mouthSock != null)
            {
                RemoveAllChildrenNamed(mouthSock, "VFX_MouthSmokeExhale");

                var mouthGo = new GameObject("VFX_MouthSmokeExhale");
                mouthGo.transform.SetParent(mouthSock, false);
                mouthGo.transform.localPosition = new Vector3(0f, 0f, 0.04f);
                mouthGo.transform.localRotation = Quaternion.identity;
                DogSmokeEffectController.ConfigureSmokeParticleSystem(
                    mouthGo,
                    continuousRate: 0f,
                    startSpeedMin: smokeCtrl.PuffSpeed * 0.65f,
                    startSpeedMax: smokeCtrl.PuffSpeed * 1.25f,
                    startSizeMin: smokeCtrl.PuffSize * 0.55f,
                    startSizeMax: smokeCtrl.PuffSize * 1.15f,
                    lifetimeMin: 0.95f,
                    lifetimeMax: 1.55f,
                    coneAngle: 24f,
                    coneRadius: 0.03f,
                    gravityMod: -0.14f,
                    smokeColor: smokeCtrl.SmokeColor
                );
            }

            // 2. Si el perro tiene Blunt (Lola), colocar brasa encendida + humo continuo en el extremo exterior ancho (min.z)
            Transform blunt = dogRoot.transform.Find("Blunt");
            if (blunt != null)
            {
                Vector3 tipLocalPos = new Vector3(0f, 0f, -0.038f);
                var mf = blunt.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    var verts = mf.sharedMesh.vertices;
                    float rMin = 0f; int cMin = 0;
                    float rMax = 0f; int cMax = 0;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        float r = Mathf.Sqrt(verts[i].x * verts[i].x + verts[i].y * verts[i].y);
                        if (verts[i].z < b.min.z + b.size.z * 0.2f) { rMin += r; cMin++; }
                        if (verts[i].z > b.max.z - b.size.z * 0.2f) { rMax += r; cMax++; }
                    }
                    float avgMin = cMin > 0 ? rMin / cMin : 0f;
                    float avgMax = cMax > 0 ? rMax / cMax : 0f;
                    float tipZ = avgMin >= avgMax ? b.min.z : b.max.z;
                    tipLocalPos = new Vector3(b.center.x, b.center.y, tipZ);
                }

                // Brasa luminosa naranja en la punta del porro
                RemoveAllChildrenNamed(blunt, "BluntEmberTip");
                GameObject ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ember.name = "BluntEmberTip";
                ember.transform.SetParent(blunt, false);
                ember.transform.localPosition = tipLocalPos;
                ember.transform.localScale = new Vector3(0.015f, 0.015f, 0.015f);
                Object.DestroyImmediate(ember.GetComponent<Collider>());
                if (emberMat != null) ember.GetComponent<Renderer>().sharedMaterial = emberMat;

                // Humo continuo cartoon elevandose desde la punta encendida
                RemoveAllChildrenNamed(blunt, "VFX_BluntTipSmoke");
                var tipSmokeGo = new GameObject("VFX_BluntTipSmoke");
                tipSmokeGo.transform.SetParent(blunt, false);
                tipSmokeGo.transform.localPosition = tipLocalPos;
                tipSmokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                DogSmokeEffectController.ConfigureSmokeParticleSystem(
                    tipSmokeGo,
                    continuousRate: 18f,
                    startSpeedMin: 0.18f,
                    startSpeedMax: 0.42f,
                    startSizeMin: 0.07f,
                    startSizeMax: 0.15f,
                    lifetimeMin: 0.85f,
                    lifetimeMax: 1.35f,
                    coneAngle: 18f,
                    coneRadius: 0.012f,
                    gravityMod: -0.20f,
                    smokeColor: new Color(0.90f, 0.92f, 0.96f, 0.72f)
                );
            }

            EditorUtility.SetDirty(dogRoot);
        }

        private static void RemoveAllChildrenNamed(Transform parent, string targetName)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName) Object.DestroyImmediate(c.gameObject);
            }
        }

        private static void RemoveDuplicateAddedVfxOverrides(GameObject prefabInstanceRoot)
        {
            if (prefabInstanceRoot == null) return;
            string[] vfxNames = { "VFX_MouthSmokeExhale", "BluntEmberTip", "VFX_BluntTipSmoke" };
            var all = prefabInstanceRoot.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                if (all[i] == null) continue;
                bool match = false;
                for (int n = 0; n < vfxNames.Length; n++)
                    if (all[i].name == vfxNames[n]) { match = true; break; }
                if (match && PrefabUtility.IsAddedGameObjectOverride(all[i].gameObject))
                    Object.DestroyImmediate(all[i].gameObject);
            }
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName) return c;
                Transform deeper = FindChildRecursive(c, targetName);
                if (deeper != null) return deeper;
            }
            return null;
        }

        private static void EnsurePrefabInNetworkList(NetworkPrefabsList list, GameObject prefab)
        {
            if (prefab == null) return;
            foreach (var item in list.PrefabList)
                if (item.Prefab == prefab) return;
            list.Add(new NetworkPrefab { Prefab = prefab });
        }

        private static DogFighterProfileSO CreateOrUpdateProfile(
            string path, string name, Color color, float maxHp, float kbResist,
            DogAbilitySO basic, DogAbilitySO special, DogAbilitySO heal)
        {
            var p = AssetDatabase.LoadAssetAtPath<DogFighterProfileSO>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<DogFighterProfileSO>();
                AssetDatabase.CreateAsset(p, path);
            }
            p.FighterName = name;
            p.PlayerAccentColor = color;
            p.MaxHealth = maxHp;
            p.KnockbackResistance = kbResist;
            p.BasicAttack = basic;
            p.SpecialAbility = special;
            p.HealAbility = heal;
            EditorUtility.SetDirty(p);
            return p;
        }

        private static void EnsureSpanishDynamicTmpFonts()
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            CreateDynamicTmpFont("Assets/TextMesh Pro/Examples & Extras/Fonts/Bangers.ttf", "Assets/Resources/Fonts/Bangers_ES_SDF.asset", fallback);
            CreateDynamicTmpFont("Assets/TextMesh Pro/Examples & Extras/Fonts/Anton.ttf", "Assets/Resources/Fonts/Anton_ES_SDF.asset", fallback);
            CreateDynamicTmpFont("Assets/TextMesh Pro/Examples & Extras/Fonts/Oswald-Bold.ttf", "Assets/Resources/Fonts/Oswald_ES_SDF.asset", fallback);
            CreateDynamicTmpFont("Assets/TextMesh Pro/Examples & Extras/Fonts/Roboto-Bold.ttf", "Assets/Resources/Fonts/Roboto_ES_SDF.asset", fallback);
        }

        private static void CreateDynamicTmpFont(string ttfPath, string outAssetPath, TMP_FontAsset fallback)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outAssetPath);
            if (existing != null) return;

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null) return;

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont);
            if (fontAsset == null) return;

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            if (fallback != null)
            {
                if (fontAsset.fallbackFontAssetTable == null)
                    fontAsset.fallbackFontAssetTable = new List<TMP_FontAsset>();
                fontAsset.fallbackFontAssetTable.Add(fallback);
            }

            AssetDatabase.CreateAsset(fontAsset, outAssetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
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
