#if UNITY_EDITOR
using System.Collections.Generic;
using Perretes.Combat;
using Perretes.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Perretes.EditorTools
{
    public static class PerretesSmashVisualSetupEditor
    {
        private const string ResVfxDir = "Assets/Resources/SmashVFX";
        private const string FighterMatDir = "Assets/Materials/Fighters";

        [MenuItem("Perretes/Aplicar Estilo Visual Super Smash Bros (Completo)")]
        public static void ApplyCompleteSmashVisualOverhaul()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "SmashVFX");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Fighters");
            EnsureFolder("Assets/Materials", "Volumes");

            // 1. Materiales persistentes en Resources/SmashVFX (evita shader stripping en builds .exe)
            CreateOrUpdateVfxMaterials(out Material finishZoomMat);

            // 2. Registrar SmashFinishZoomRendererFeature en PC_Renderer.asset
            RegisterFinishZoomRendererFeature(finishZoomMat);

            // 3. Actualizar Prefabs de red de Lola y Dafne con Shader Perretes/SmashFighter (reborde cartoon en cuerpo + sin reborde en bigotes/ojos)
            UpgradeFighterPrefab("Assets/Prefabs/Network/Lola_NetFighter.prefab", $"{FighterMatDir}/Mat_Lola_SmashFighter.mat", $"{FighterMatDir}/Mat_Lola_Details_SmashFighter.mat", out Material lolaBodyMat, out Material lolaDetailMat);
            UpgradeFighterPrefab("Assets/Prefabs/Network/Dafne_NetFighter.prefab", $"{FighterMatDir}/Mat_Dafne_SmashFighter.mat", $"{FighterMatDir}/Mat_Dafne_Details_SmashFighter.mat", out Material dafneBodyMat, out Material dafneDetailMat);

            // 3.5. Hornear Sprites persistentes del nuevo HUD Canino Hibrido (Smash x SF6 x Tekken) en Resources/UI/HUD
            BakeHudSpritesToResources();

            // 4. Configurar Arenas (Global Volume URP + renderPostProcessing + SmashVisualFeelDirector + HUD v2 editable + luchadores en escena)
            string initialScene = SceneManager.GetActiveScene().path;
            ConfigureArenaScene("Assets/Scenes/SampleScene.unity", "Assets/Materials/Volumes/Profile_SmashDesert.asset", isNeonNight: false, lolaBodyMat, lolaDetailMat, dafneBodyMat, dafneDetailMat);
            ConfigureArenaScene("Assets/Scenes/Arena_ColiseoNocturno.unity", "Assets/Materials/Volumes/Profile_SmashNeon.asset", isNeonNight: true, lolaBodyMat, lolaDetailMat, dafneBodyMat, dafneDetailMat);

            // 5. Activar post-procesado suave tambien en la camara del Menu Principal para que los perros del podio luzcan vivos
            ConfigureMainMenuCameraPostFx("Assets/Scenes/MainMenuScene.unity", "Assets/Materials/Volumes/Profile_SmashMenu.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(initialScene) && System.IO.File.Exists(initialScene))
            {
                EditorSceneManager.OpenScene(initialScene, OpenSceneMode.Single);
            }

            Debug.Log("[PerretesSmashVisualSetup] Estilo visual Super Smash Bros. Ultimate aplicado con exito en prefabs, shaders, RendererFeature y las 3 escenas!");
        }

        [MenuItem("Perretes/Actualizar HUD de Combate Canino (Editable en Arenas)")]
        public static void RebuildEditableCombatHudInArenas()
        {
            string initialScene = SceneManager.GetActiveScene().path;

            BakeHudSpritesToResources();

            string[] arenaPaths =
            {
                "Assets/Scenes/SampleScene.unity",
                "Assets/Scenes/Arena_ColiseoNocturno.unity"
            };

            for (int i = 0; i < arenaPaths.Length; i++)
            {
                if (!System.IO.File.Exists(arenaPaths[i])) continue;
                Scene scene = EditorSceneManager.OpenScene(arenaPaths[i], OpenSceneMode.Single);
                EnsureEditableCombatHudInActiveScene();
                EditorSceneManager.SaveScene(scene);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(initialScene) && System.IO.File.Exists(initialScene))
            {
                EditorSceneManager.OpenScene(initialScene, OpenSceneMode.Single);
            }

            Debug.Log("[PerretesSmashVisualSetup] Canvas_HUDCombate (Smash x SF6 x Tekken v2) reconstruido y guardado como jerarquia editable en todas las arenas!");
        }

        private static void BakeHudSpritesToResources()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "UI");
            EnsureFolder("Assets/Resources/UI", "HUD");

            const string hudDir = "Assets/Resources/UI/HUD";

            SaveGeneratedHudPng($"{hudDir}/UI_HudCollarRing.png", Perretes.UI.PerretesSmashHudArt.BuildCollarMedallionTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudCircleFill.png", Perretes.UI.PerretesSmashHudArt.BuildCircleFillTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudGraffitiSplash.png", Perretes.UI.PerretesSmashHudArt.BuildPaintSplatterTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudBoneTag.png", Perretes.UI.PerretesSmashHudArt.BuildBoneTagTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudPawPrint.png", Perretes.UI.PerretesSmashHudArt.BuildPawPrintTexture(64));
            SaveGeneratedHudPng($"{hudDir}/UI_HudSkewBarFrame.png", Perretes.UI.PerretesSmashHudArt.BuildSkewedBarFrameTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudSkewBarFill.png", Perretes.UI.PerretesSmashHudArt.BuildSkewedBarFillTexture());
            SaveGeneratedHudPng($"{hudDir}/UI_HudHazardRibbon.png", Perretes.UI.PerretesSmashHudArt.BuildHazardRibbonTexture());
            for (int i = 0; i < 4; i++)
            {
                SaveGeneratedHudPng($"{hudDir}/UI_HudSkillIcon_{i}.png", Perretes.UI.PerretesSmashHudArt.BuildSkillIconTexture(i));
            }

            AssetDatabase.Refresh();

            string[] allHudPngGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { hudDir });
            for (int i = 0; i < allHudPngGuids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(allHudPngGuids[i]);
                ConfigureHudSpriteImporter(assetPath);
            }

            // Asegurar tambien los 4 retratos generados de Lola y Dafne como Sprite Single sin mipmaps
            string[] portraits =
            {
                $"{hudDir}/Portrait_Lola_Normal.png",
                $"{hudDir}/Portrait_Lola_Rage.png",
                $"{hudDir}/Portrait_Dafne_Normal.png",
                $"{hudDir}/Portrait_Dafne_Rage.png"
            };
            for (int i = 0; i < portraits.Length; i++)
            {
                if (System.IO.File.Exists(portraits[i]))
                    ConfigureHudSpriteImporter(portraits[i]);
            }

            Perretes.UI.PerretesSmashHudArt.ClearSpriteCache();
            Perretes.UI.PerretesCartoonUIArt.ClearSpriteCache();
        }

        private static void SaveGeneratedHudPng(string assetPath, Texture2D tex)
        {
            if (tex == null) return;
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (png != null && png.Length > 0)
            {
                System.IO.File.WriteAllBytes(assetPath, png);
            }
        }

        private static void ConfigureHudSpriteImporter(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void EnsureEditableCombatHudInActiveScene()
        {
            var hud = Object.FindFirstObjectByType<Perretes.UI.SmashFighterHUD>();
            if (hud == null)
            {
                var go = new GameObject("Canvas_HUDCombate", typeof(Perretes.UI.SmashFighterHUD));
                hud = go.GetComponent<Perretes.UI.SmashFighterHUD>();
            }
            hud.BuildCanvasInEditor();
            EditorUtility.SetDirty(hud.gameObject);

            var mm = Object.FindFirstObjectByType<Perretes.Networking.PerretesMatchManager>();
            if (mm != null && mm.SmashHUD != hud)
            {
                mm.SmashHUD = hud;
                EditorUtility.SetDirty(mm);
            }
        }

        [MenuItem("Perretes/Actualizar Canvas del Menu Principal (Editable)")]
        public static void RebuildEditableMainMenuCanvas()
        {
            const string menuPath = "Assets/Scenes/MainMenuScene.unity";
            if (!System.IO.File.Exists(menuPath)) return;

            Scene scene = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
            var menuUi = Object.FindFirstObjectByType<Perretes.UI.PerretesMainMenuUI>();
            if (menuUi != null)
            {
                menuUi.BuildCanvasInEditor();
                EditorUtility.SetDirty(menuUi.gameObject);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[PerretesSmashVisualSetup] Canvas_MenuPrincipal reconstruido y guardado con los nuevos Ajustes Graficos Avanzados editables!");
            }
        }

        private static void CreateOrUpdateVfxMaterials(out Material finishZoomMat)
        {
            Shader smokeSh = Shader.Find("Perretes/CartoonSmokeVoronoi");
            Shader impactSh = Shader.Find("Perretes/SmashImpactFX");
            Shader blobSh = Shader.Find("Perretes/SmashBlobShadow");
            Shader fzSh = Shader.Find("Perretes/SmashFinishZoomFS");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            Material smokeMat = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashCartoonSmoke.mat", smokeSh);
            if (smokeMat != null)
            {
                smokeMat.SetColor("_LightColor", new Color(0.99f, 0.97f, 0.93f, 1f));
                smokeMat.SetColor("_MidColor", new Color(0.84f, 0.80f, 0.88f, 1f));
                smokeMat.SetColor("_EdgeColor", new Color(0.20f, 0.16f, 0.28f, 1f));
                smokeMat.SetFloat("_CellDensity", 7.5f);
                EditorUtility.SetDirty(smokeMat);
            }

            Material airRing = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashAirRing.mat", impactSh);
            if (airRing != null)
            {
                airRing.SetFloat("_ShapeMode", 0f);
                airRing.SetColor("_CoreColor", new Color(2.1f, 2.3f, 2.5f, 1f));
                airRing.SetColor("_OuterColor", new Color(0.18f, 0.88f, 1.0f, 1f));
                airRing.SetFloat("_HdrBoost", 1.75f);
                EditorUtility.SetDirty(airRing);
            }

            Material hitStar = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashHitStar.mat", impactSh);
            if (hitStar != null)
            {
                hitStar.SetFloat("_ShapeMode", 1f);
                hitStar.SetColor("_CoreColor", new Color(2.4f, 2.25f, 1.95f, 1f));
                hitStar.SetColor("_OuterColor", new Color(1.0f, 0.58f, 0.14f, 1f));
                hitStar.SetFloat("_HdrBoost", 1.95f);
                EditorUtility.SetDirty(hitStar);
            }

            Material biteSlash = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashBiteSlash.mat", impactSh);
            if (biteSlash != null)
            {
                biteSlash.SetFloat("_ShapeMode", 2f);
                biteSlash.SetColor("_CoreColor", new Color(2.3f, 2.2f, 1.95f, 1f));
                biteSlash.SetColor("_OuterColor", new Color(1.0f, 0.65f, 0.18f, 1f));
                biteSlash.SetFloat("_HdrBoost", 1.85f);
                EditorUtility.SetDirty(biteSlash);
            }

            Material redLight = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashRedLightning.mat", impactSh);
            if (redLight != null)
            {
                redLight.SetFloat("_ShapeMode", 3f);
                redLight.SetColor("_OuterColor", new Color(1.0f, 0.06f, 0.20f, 1f));
                redLight.SetColor("_InkColor", new Color(0.03f, 0.01f, 0.04f, 1f));
                redLight.SetFloat("_HdrBoost", 2.35f);
                EditorUtility.SetDirty(redLight);
            }

            Material blobMat = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashBlobShadow.mat", blobSh);
            if (blobMat != null) EditorUtility.SetDirty(blobMat);

            finishZoomMat = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashFinishZoomFS.mat", fzSh);
            if (finishZoomMat != null) EditorUtility.SetDirty(finishZoomMat);

            Material sleepBubble = CreateOrLoadMat($"{ResVfxDir}/Mat_SmashSleepBubble.mat", urpLit);
            if (sleepBubble != null)
            {
                sleepBubble.SetFloat("_Surface", 1f); // Transparent
                sleepBubble.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                sleepBubble.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                sleepBubble.SetInt("_ZWrite", 0);
                sleepBubble.renderQueue = (int)RenderQueue.Transparent;
                sleepBubble.SetColor("_BaseColor", new Color(0.78f, 0.58f, 1.0f, 0.42f));
                sleepBubble.EnableKeyword("_EMISSION");
                sleepBubble.SetColor("_EmissionColor", new Color(0.55f, 0.30f, 0.95f, 1f));
                EditorUtility.SetDirty(sleepBubble);
            }
        }

        private static void RegisterFinishZoomRendererFeature(Material finishZoomMat)
        {
            const string rendererPath = "Assets/Settings/PC_Renderer.asset";
            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            if (rendererData == null) return;

            SmashFinishZoomRendererFeature existing = null;
            foreach (var rf in rendererData.rendererFeatures)
            {
                if (rf is SmashFinishZoomRendererFeature fz)
                {
                    existing = fz;
                    break;
                }
            }

            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<SmashFinishZoomRendererFeature>();
                existing.name = "SmashFinishZoomRendererFeature";
                AssetDatabase.AddObjectToAsset(existing, rendererData);

                var so = new SerializedObject(rendererData);
                var featuresProp = so.FindProperty("m_RendererFeatures");
                var mapProp = so.FindProperty("m_RendererFeatureMap");

                int idx = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(idx);
                featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = existing;

                if (mapProp != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing, out string guid, out long localId))
                {
                    mapProp.InsertArrayElementAtIndex(mapProp.arraySize);
                    mapProp.GetArrayElementAtIndex(mapProp.arraySize - 1).longValue = localId;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            existing.FinishZoomMaterial = finishZoomMat;
            existing.SetActive(true);
            EditorUtility.SetDirty(existing);
            EditorUtility.SetDirty(rendererData);
        }

        private static void UpgradeFighterPrefab(
            string prefabPath,
            string bodyMatPath,
            string detailMatPath,
            out Material bodyMat,
            out Material detailMat)
        {
            bodyMat = null;
            detailMat = null;
            Shader smashShader = Shader.Find("Perretes/SmashFighter");
            if (smashShader == null || !System.IO.File.Exists(prefabPath)) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            bodyMat = CreateOrLoadMat(bodyMatPath, smashShader);
            detailMat = CreateOrLoadMat(detailMatPath, smashShader);

            // Si es Lola, leer siempre escala/offset originales de gltf_embedded_0.mat (UV flip vertical Y=-1, Offset Y=1)
            Material originalRefMat = null;
            if (prefabPath.ToLowerInvariant().Contains("lola"))
            {
                originalRefMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Perros/labrador/Materials/gltf_embedded_0.mat");
            }

            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null) continue;

                Material src = originalRefMat != null ? originalRefMat : smr.sharedMaterial;
                // Submallas faciales diminutas (< 0.28m, como bigotes/dientes Object_18 de Lola u ojos Object001 de Dafne)
                // usan el material sin reborde negro para que el hocico quede limpio, mientras el cuerpo entero lleva reborde cartoon!
                bool isFacialDetail = smr.sharedMesh != null && smr.sharedMesh.bounds.size.magnitude < 0.28f;
                Material targetMat = isFacialDetail ? detailMat : bodyMat;

                ConfigureDogSmashMaterial(targetMat, src, outlineWidth: isFacialDetail ? 0.0f : 1.38f);
                smr.sharedMaterial = targetMat;
            }

            if (root.GetComponent<DogSmashVisualAgent>() == null)
            {
                root.AddComponent<DogSmashVisualAgent>();
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void ConfigureDogSmashMaterial(Material targetMat, Material src, float outlineWidth)
        {
            if (targetMat == null) return;

            if (src != null && src != targetMat)
            {
                string texProp = src.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                Texture tex = src.HasProperty(texProp) ? src.GetTexture(texProp) : null;
                Vector2 texScale = src.HasProperty(texProp) ? src.GetTextureScale(texProp) : Vector2.one;
                Vector2 texOffset = src.HasProperty(texProp) ? src.GetTextureOffset(texProp) : Vector2.zero;
                Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                    : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);

                if (tex != null)
                {
                    targetMat.SetTexture("_BaseMap", tex);
                    targetMat.SetTextureScale("_BaseMap", texScale);
                    targetMat.SetTextureOffset("_BaseMap", texOffset);
                }
                targetMat.SetColor("_BaseColor", col);
            }

            targetMat.SetColor("_ShadowTint", new Color(0.58f, 0.53f, 0.74f, 1f));
            targetMat.SetFloat("_MinCharacterLight", 0.58f);
            targetMat.SetFloat("_RimIntensity", 0.88f);
            targetMat.SetFloat("_RimPower", 3.0f);
            targetMat.SetColor("_OutlineColor", new Color(0.09f, 0.06f, 0.12f, 1f));
            targetMat.SetFloat("_OutlineWidth", outlineWidth);
            targetMat.SetFloat("_OutlineZPush", 0.020f);
            EditorUtility.SetDirty(targetMat);
        }

        private static void ConfigureArenaScene(
            string scenePath,
            string profileAssetPath,
            bool isNeonNight,
            Material lolaBodyMat,
            Material lolaDetailMat,
            Material dafneBodyMat,
            Material dafneDetailMat)
        {
            if (!System.IO.File.Exists(scenePath)) return;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // 1. Camara Principal con renderPostProcessing = true
            Camera mainCam = Camera.main;
            if (mainCam == null) mainCam = Object.FindFirstObjectByType<Camera>();
            if (mainCam != null)
            {
                var camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
            }

            // 2. Global Volume URP calibrado con receta Stylized/Vibrant Smash Ultimate
            EnsureSmashGlobalVolume(profileAssetPath, isNeonNight);

            // 3. SmashVisualFeelDirector presente en la escena
            if (Object.FindFirstObjectByType<SmashVisualFeelDirector>() == null)
            {
                new GameObject("SmashVisualFeelDirector", typeof(SmashVisualFeelDirector));
            }

            // 3.5. Canvas_HUDCombate editable v2 (Smash x SF6 x Tekken)
            EnsureEditableCombatHudInActiveScene();

            // 4. Actualizar luchadores pre-colocados en la escena (ej. Maniqui / P1 en SampleScene)
            var fighters = Object.FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < fighters.Length; i++)
            {
                DogHealthAndStatus f = fighters[i];
                if (f.GetComponent<DogSmashVisualAgent>() == null)
                    f.gameObject.AddComponent<DogSmashVisualAgent>();

                bool isLola = f.DisplayName.ToLowerInvariant().Contains("lola") || f.gameObject.name.ToLowerInvariant().Contains("lola") || f.gameObject.name.ToLowerInvariant().Contains("labrador");
                Material bodyTarget = isLola ? lolaBodyMat : dafneBodyMat;
                Material detailTarget = isLola ? lolaDetailMat : dafneDetailMat;
                if (bodyTarget != null)
                {
                    var smrs = f.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    for (int s = 0; s < smrs.Length; s++)
                    {
                        bool isDetail = smrs[s].sharedMesh != null && smrs[s].sharedMesh.bounds.size.magnitude < 0.28f;
                        smrs[s].sharedMaterial = (isDetail && detailTarget != null) ? detailTarget : bodyTarget;
                    }
                }
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static void ConfigureMainMenuCameraPostFx(string scenePath, string profileAssetPath)
        {
            if (!System.IO.File.Exists(scenePath)) return;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
            }

            EnsureSmashGlobalVolume(profileAssetPath, isNeonNight: false);
            EditorSceneManager.SaveScene(scene);
        }

        private static void EnsureSmashGlobalVolume(string profileAssetPath, bool isNeonNight)
        {
            Volume globalVol = null;
            var volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].isGlobal)
                {
                    globalVol = volumes[i];
                    break;
                }
            }

            if (globalVol == null)
            {
                var go = new GameObject("GlobalVolume_SmashVisuals", typeof(Volume));
                globalVol = go.GetComponent<Volume>();
                globalVol.isGlobal = true;
                globalVol.priority = 5f;
            }

            VolumeProfile profile = globalVol.sharedProfile;
            if (profile == null)
            {
                profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profileAssetPath);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    AssetDatabase.CreateAsset(profile, profileAssetPath);
                }
                globalVol.sharedProfile = profile;
            }

            // Receta oficial urp-postprocessing + craft-game-floors (overrideState = true obligatorio!)
            if (!profile.TryGet<Tonemapping>(out var tone))
                tone = profile.Add<Tonemapping>(false);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral; // Neutral conserva colores vivos caricaturescos sin apagarlos

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(false);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = isNeonNight ? 0.95f : 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = isNeonNight ? 0.90f : 0.60f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(false);
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 14f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 9f;

            if (!profile.TryGet<Vignette>(out var vig))
                vig = profile.Add<Vignette>(false);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.18f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.42f;

            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(globalVol);
        }

        private static Material CreateOrLoadMat(string path, Shader sh)
        {
            if (sh == null) return null;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = sh;
            }
            return m;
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
