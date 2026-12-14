#if UNITY_EDITOR
using System.Collections.Generic;
using Perretes.AnimationSystem;
using Perretes.CameraSystem;
using Perretes.Core;
using Perretes.Movement;
using Perretes.Rigging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Constructor limpio e idempotente de la escena principal 2.5D de Perretes.
    /// Configura PruebaRig.fbx (Generic + Avatar), crea el escenario 3D URP con StageBounds25D,
    /// instancia al perrete con CharacterController ajustado milimetricamente a sus patas,
    /// auto-vincula DogRigBinder y fija la Main Camera con FightingCamera25D.
    /// </summary>
    public static class PerretesSceneBuilder
    {
        private const string DogModelAssetPath = "Assets/Perros/PruebaRig.fbx";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string MaterialsFolder = "Assets/Materials";
        private const string DogPrefabPath = "Assets/Prefabs/Perro_PruebaRig_25D.prefab";

        [MenuItem("Perretes/Montar Escena Principal 2.5D")]
        public static string BuildMain25DScene()
        {
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets", "Materials");

            // 1. Asegurar configuracion limpia de PruebaRig.fbx (Generic Rig + Avatar)
            ConfigureDogModelImporter(DogModelAssetPath);

            GameObject dogFbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DogModelAssetPath);
            if (dogFbxAsset == null)
            {
                throw new System.InvalidOperationException($"No se encontro el modelo en '{DogModelAssetPath}'.");
            }

            // 2. Crear o actualizar Escenario de Combate 2.5D (suelo + marcadores visuales de esquina + StageBounds25D)
            StageBounds25D stageBounds = SetupFightingStage();

            // 3. Crear o reemplazar instancia limpia del luchador PruebaRig
            GameObject existingFighter = GameObject.Find("Perro_PruebaRig");
            if (existingFighter != null)
            {
                Object.DestroyImmediate(existingFighter);
            }

            GameObject fighterRoot = SetupDogFighter(dogFbxAsset, stageBounds, out Bounds measuredBounds, out bool rigComplete);

            // Guardar tambien como Prefab reutilizable
            PrefabUtility.SaveAsPrefabAssetAndConnect(fighterRoot, DogPrefabPath, InteractionMode.AutomatedAction);

            // 4. Configurar Main Camera fijada al plano 2.5D
            FightingCamera25D fightCam = SetupFightingCamera(stageBounds, fighterRoot.transform, measuredBounds.size.y);

            // 5. Marcar escena sucia y guardar SampleScene
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();

            string summary = $"OK | Escena='{activeScene.name}' | Perro='{fighterRoot.name}' | Altura={measuredBounds.size.y:F2}m | RigCompleto={rigComplete} | Camara='{fightCam.name}' ({fightCam.Mode})";
            Debug.Log("[Perretes 2.5D] " + summary);
            return summary;
        }

        private static void ConfigureDogModelImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static StageBounds25D SetupFightingStage()
        {
            GameObject stageRoot = GameObject.Find("Escenario_Combate25D");
            if (stageRoot != null)
            {
                Object.DestroyImmediate(stageRoot);
            }

            stageRoot = new GameObject("Escenario_Combate25D");
            stageRoot.transform.position = Vector3.zero;

            var bounds = stageRoot.AddComponent<StageBounds25D>();
            bounds.FightPlaneZ = 0f;
            bounds.EnforceSideWalls = true;
            bounds.LeftWallX = -8.0f;
            bounds.RightWallX = 8.0f;

            Material floorMat = CreateOrLoadUrpMaterial(
                $"{MaterialsFolder}/Mat_ArenaFloor.mat",
                new Color(0.18f, 0.21f, 0.27f, 1f),
                0.35f
            );
            Material trimMat = CreateOrLoadUrpMaterial(
                $"{MaterialsFolder}/Mat_ArenaAccent.mat",
                new Color(0.15f, 0.62f, 0.88f, 1f),
                0.5f
            );
            Material backdropMat = CreateOrLoadUrpMaterial(
                $"{MaterialsFolder}/Mat_ArenaBackdrop.mat",
                new Color(0.11f, 0.13f, 0.18f, 1f),
                0.2f
            );

            // Plataforma principal del ring (Y <= 0 para que la superficie superior sea exactamente Y = 0)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Suelo_Ring";
            floor.transform.SetParent(stageRoot.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(18f, 1f, 5f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Linea luminosa sutil marcando el carril exacto Z = 0 de pelea
            GameObject fightLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fightLine.name = "Linea_Plano25D";
            Object.DestroyImmediate(fightLine.GetComponent<Collider>());
            fightLine.transform.SetParent(stageRoot.transform, false);
            fightLine.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            fightLine.transform.localScale = new Vector3(16.0f, 0.01f, 0.08f);
            fightLine.GetComponent<Renderer>().sharedMaterial = trimMat;

            // Postes laterales de referencia en las esquinas del ring (-8 y +8)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = side < 0 ? "Poste_Esquina_Izq" : "Poste_Esquina_Der";
                Object.DestroyImmediate(pillar.GetComponent<Collider>());
                pillar.transform.SetParent(stageRoot.transform, false);
                pillar.transform.localPosition = new Vector3(side * 8.15f, 1.25f, 0.45f);
                pillar.transform.localScale = new Vector3(0.28f, 2.5f, 0.28f);
                pillar.GetComponent<Renderer>().sharedMaterial = trimMat;
            }

            // Marcadores de distancia en el suelo y columnas 3D al fondo para percibir parallax 2.5D (estilo SF6 / Tekken)
            for (int i = -3; i <= 3; i++)
            {
                float xPos = i * 2.5f;

                GameObject tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tick.name = $"Marca_Suelo_{i}";
                Object.DestroyImmediate(tick.GetComponent<Collider>());
                tick.transform.SetParent(stageRoot.transform, false);
                tick.transform.localPosition = new Vector3(xPos, 0.003f, 0f);
                tick.transform.localScale = new Vector3(0.06f, 0.01f, 2.6f);
                tick.GetComponent<Renderer>().sharedMaterial = i == 0 ? trimMat : backdropMat;

                GameObject bgCol = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bgCol.name = $"Columna_Fondo_{i}";
                Object.DestroyImmediate(bgCol.GetComponent<Collider>());
                bgCol.transform.SetParent(stageRoot.transform, false);
                bgCol.transform.localPosition = new Vector3(xPos, 2.2f, 2.85f);
                bgCol.transform.localScale = new Vector3(0.35f, 4.4f, 0.35f);
                bgCol.GetComponent<Renderer>().sharedMaterial = floorMat;
            }

            // Fondo 3D detras del plano Z=0 para dar profundidad limpia
            GameObject backWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backWall.name = "Fondo_Arena3D";
            Object.DestroyImmediate(backWall.GetComponent<Collider>());
            backWall.transform.SetParent(stageRoot.transform, false);
            backWall.transform.localPosition = new Vector3(0f, 2.5f, 3.2f);
            backWall.transform.localScale = new Vector3(26f, 7f, 0.5f);
            backWall.GetComponent<Renderer>().sharedMaterial = backdropMat;

            return bounds;
        }

        private static GameObject SetupDogFighter(
            GameObject dogFbxAsset,
            StageBounds25D stageBounds,
            out Bounds worldBounds,
            out bool rigValid)
        {
            GameObject fighterRoot = new GameObject("Perro_PruebaRig");
            fighterRoot.transform.position = Vector3.zero;
            fighterRoot.transform.rotation = Quaternion.identity;

            // Instanciar el FBX como hijo visual dentro de fighterRoot
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(dogFbxAsset);
            modelInstance.name = "Modelo_PruebaRig";
            modelInstance.transform.SetParent(fighterRoot.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Vincular huesos DogRig_v1 automaticamente
            var rigBinder = fighterRoot.AddComponent<DogRigBinder>();
            rigValid = rigBinder.AutoBind();

            // Calcular orientacion anatomica real (Pelvis -> Head) para calibrar ModelYawOffsetDegrees
            // de modo que FacingSign = +1 SIEMPRE apunte la cabeza hacia +X (derecha de pantalla).
            float yawOffset = 0f;
            if (rigBinder.Pelvis != null && rigBinder.Head != null)
            {
                Vector3 headDir = rigBinder.Head.position - rigBinder.Pelvis.position;
                headDir.y = 0f;
                if (headDir.sqrMagnitude > 0.0001f)
                {
                    // Si el modelo mira a +Z local, atan2(x, z) es 0 grados -> offset 0.
                    // Si el importador FBX lo trajo mirando a -Z (180 grados), offset compensa -180 automaticamente.
                    float naturalYawDeg = Mathf.Atan2(headDir.x, headDir.z) * Mathf.Rad2Deg;
                    yawOffset = -naturalYawDeg;
                }
            }

            // Medir caja envolvente real de todas las mallas del perro
            worldBounds = ComputeRenderBounds(modelInstance);

            // Si el perro es demasiado grande (> 2.5m) o diminuto (< 0.25m), normalizar a ~0.95m de altura de pelea
            if (worldBounds.size.y > 2.5f || worldBounds.size.y < 0.25f)
            {
                float targetHeight = 0.95f;
                float scale = targetHeight / Mathf.Max(0.01f, worldBounds.size.y);
                modelInstance.transform.localScale = Vector3.one * scale;
                worldBounds = ComputeRenderBounds(modelInstance);
            }

            // Ajustar offset local Y del modelo para que las patas descansen exactamente en Y = 0 del fighterRoot
            float bottomY = worldBounds.min.y - fighterRoot.transform.position.y;
            modelInstance.transform.localPosition -= new Vector3(0f, bottomY, 0f);
            worldBounds = ComputeRenderBounds(modelInstance);

            // Configurar CharacterController adaptado al tamano del perro
            var cc = fighterRoot.AddComponent<CharacterController>();
            float dogHeight = Mathf.Max(0.35f, worldBounds.size.y);
            float radius = Mathf.Clamp(dogHeight * 0.28f, 0.12f, 0.45f);
            float height = Mathf.Max(dogHeight, radius * 2.05f);

            cc.skinWidth = 0.02f;
            cc.minMoveDistance = 0f;
            cc.stepOffset = Mathf.Min(0.2f, height * 0.25f);
            cc.radius = radius;
            cc.height = height;
            cc.center = new Vector3(0f, height * 0.5f + cc.skinWidth, 0f);

            // Configurar controlador de movimiento 2.5D
            var movement = fighterRoot.AddComponent<DogFighterMovement25D>();
            movement.StageBounds = stageBounds;
            movement.RigBinder = rigBinder;
            movement.VisualRoot = fighterRoot.transform;
            movement.FacingMode = DogFighterMovement25D.FacingBehavior.FaceMovementDirection;
            movement.FacingSign = 1;
            movement.ModelYawOffsetDegrees = yawOffset;

            // Orientar inicialmente mirando a la derecha (+X) sobre el plano Z = 0
            fighterRoot.transform.position = new Vector3(-1.5f, 0.02f, stageBounds.FightPlaneZ);
            fighterRoot.transform.rotation = Quaternion.Euler(0f, 90f + yawOffset, 0f);

            // Configurar Animador Procedural + Inverse Kinematics (Two-Bone IK)
            var procAnim = fighterRoot.AddComponent<DogProceduralAnimator25D>();
            procAnim.Movement = movement;
            procAnim.RigBinder = rigBinder;
            procAnim.ModelScaleTarget = modelInstance.transform;
            procAnim.LocomotionWeight = 1f;
            procAnim.CartoonExaggeration = 1.15f;

            return fighterRoot;
        }

        private static FightingCamera25D SetupFightingCamera(StageBounds25D stageBounds, Transform dogTarget, float dogHeight)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camObj = GameObject.Find("Main Camera") ?? new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.GetComponent<Camera>() ?? camObj.AddComponent<Camera>();
            }

            var fightCam = mainCam.GetComponent<FightingCamera25D>();
            if (fightCam == null)
            {
                fightCam = mainCam.gameObject.AddComponent<FightingCamera25D>();
            }

            fightCam.Mode = FightingCamera25D.CameraFramingMode.DynamicFighter25D;
            fightCam.StageBounds = stageBounds;
            fightCam.Targets = new List<Transform> { dogTarget };
            fightCam.FieldOfView = 34f;
            fightCam.PitchDownDegrees = 5.5f;
            fightCam.FocusHeightOffset = Mathf.Clamp(dogHeight * 0.9f, 0.65f, 1.35f);
            fightCam.MinDistance = 6.2f;
            fightCam.MaxDistance = 11.5f;
            fightCam.SnapImmediately();

            return fightCam;
        }

        private static Bounds ComputeRenderBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(root.transform.position, Vector3.one);
            }
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static Material CreateOrLoadUrpMaterial(string path, Color baseColor, float smoothness)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.SetColor("_BaseColor", baseColor);
                existing.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            AssetDatabase.CreateAsset(mat, path);
            return mat;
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
