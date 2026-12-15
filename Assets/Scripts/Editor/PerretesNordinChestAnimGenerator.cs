#if UNITY_EDITOR
using System.IO;
using Perretes.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Perretes.EditorTools
{
    /// <summary>
    /// Convierte la animacion procedural de Nordin abriendo su cofre en un archivo .anim nativo y editable
    /// (Assets/Data/Combat/CurarCofreNordin.anim) usando la Bind Pose exacta de Nordin_NetFighter.prefab,
    /// lo asigna automaticamente a Habilidad_CofreCuracionNordin.asset, y configura un AnimatorController
    /// (Nordin_EditorAnim.controller con estado por defecto vacio) en Nordin_NetFighter.prefab para que
    /// puedas editar CurarCofreNordin e InvNord directamente en la ventana Animation de Unity!
    /// </summary>
    [InitializeOnLoad]
    public static class PerretesNordinChestAnimGenerator
    {
        private const string ClipPath = "Assets/Data/Combat/CurarCofreNordin.anim";
        private const string InvNordClipPath = "Assets/Data/Combat/InvNord.anim";
        private const string ControllerPath = "Assets/Data/Combat/Nordin_EditorAnim.controller";
        private const string AbilityPath = "Assets/Data/Combat/Habilidad_CofreCuracionNordin.asset";
        private const string NordinPrefabPath = "Assets/Prefabs/Network/Nordin_NetFighter.prefab";
        private const string ChestFbxPath = "Assets/Resources/VFX/Cofre_Nordin.fbx";

        static PerretesNordinChestAnimGenerator()
        {
            EditorApplication.delayCall += AutoGenerateIfMissing;
        }

        private static void AutoGenerateIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject nordin = AssetDatabase.LoadAssetAtPath<GameObject>(NordinPrefabPath);
            bool hasEmbeddedChest = nordin != null && nordin.transform.Find("Cofre_Nordin") != null;
            if (!File.Exists(ClipPath) || !hasEmbeddedChest)
            {
                GenerateNordinChestAnim();
            }
            else if (!File.Exists(ControllerPath))
            {
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
                AssignEditorControllerToNordinPrefab(clip);
            }
        }

        [MenuItem("Perretes/Regenerar CurarCofreNordin.anim", false, 24)]
        public static void GenerateNordinChestAnim()
        {
            GameObject nordinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NordinPrefabPath);
            if (nordinPrefab == null)
            {
                Debug.LogWarning($"[PerretesNordinChestAnim] No se encontro {NordinPrefabPath}.");
                return;
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = "CurarCofreNordin" };
                AssetDatabase.CreateAsset(clip, ClipPath);
            }
            else
            {
                clip.ClearCurves();
            }

            clip.frameRate = 60f;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            // Tiempos de keyframes (0.95s total):
            // 0.00s = reposo | 0.16s = se inclina curioso | 0.32s = levanta pata y abre tapa | 0.58s = mira el tesoro feliz | 0.82s = baja pata | 0.95s = reposo
            float[] times = { 0.00f, 0.16f, 0.32f, 0.58f, 0.82f, 0.95f };

            const string PelvisPath = "Dog_Armature/Dog_Root/Dog_Pelvis";
            const string NeckPath = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Spine_01/Dog_Spine_02/Dog_Chest/Dog_Neck";
            const string HeadPath = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Spine_01/Dog_Spine_02/Dog_Chest/Dog_Neck/Dog_Head";
            const string UpperLegRPath = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Spine_01/Dog_Spine_02/Dog_Chest/Dog_FrontUpperLeg_R";
            const string LowerLegRPath = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Spine_01/Dog_Spine_02/Dog_Chest/Dog_FrontUpperLeg_R/Dog_FrontLowerLeg_R";
            const string Tail01Path = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Tail_01";
            const string Tail02Path = "Dog_Armature/Dog_Root/Dog_Pelvis/Dog_Tail_01/Dog_Tail_02";

            // Pelvis: se agacha ligeramente al inclinarse hacia el cofre
            AddBonePosOffset(clip, nordinPrefab.transform, PelvisPath, times, new[]
            {
                Vector3.zero,
                new Vector3(0f, -0.04f, 0f),
                new Vector3(0f, -0.05f, 0f),
                new Vector3(0f, -0.03f, 0f),
                new Vector3(0f, -0.01f, 0f),
                Vector3.zero
            });

            AddBoneEulerOffset(clip, nordinPrefab.transform, PelvisPath, times, new[]
            {
                Vector3.zero,
                new Vector3(7f, 0f, 0f),
                new Vector3(9f, 0f, 0f),
                new Vector3(6f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                Vector3.zero
            });

            // Cuello y Cabeza: mira abajo al cofre -> sube feliz al abrirse!
            AddBoneEulerOffset(clip, nordinPrefab.transform, NeckPath, times, new[]
            {
                Vector3.zero,
                new Vector3(16f, 0f, 0f),
                new Vector3(-8f, 0f, 0f),
                new Vector3(-12f, 0f, 0f),
                new Vector3(-4f, 0f, 0f),
                Vector3.zero
            });

            AddBoneEulerOffset(clip, nordinPrefab.transform, HeadPath, times, new[]
            {
                Vector3.zero,
                new Vector3(14f, 0f, 0f),
                new Vector3(-10f, 0f, 0f),
                new Vector3(-14f, 0f, 0f),
                new Vector3(-4f, 0f, 0f),
                Vector3.zero
            });

            // Pata delantera derecha: sube para abrir la tapa del cofre!
            AddBoneEulerOffset(clip, nordinPrefab.transform, UpperLegRPath, times, new[]
            {
                Vector3.zero,
                new Vector3(-38f, 0f, 0f),
                new Vector3(-88f, 0f, 0f),
                new Vector3(-76f, 0f, 0f),
                new Vector3(-24f, 0f, 0f),
                Vector3.zero
            });

            AddBoneEulerOffset(clip, nordinPrefab.transform, LowerLegRPath, times, new[]
            {
                Vector3.zero,
                new Vector3(-22f, 0f, 0f),
                new Vector3(-44f, 0f, 0f),
                new Vector3(-36f, 0f, 0f),
                new Vector3(-12f, 0f, 0f),
                Vector3.zero
            });

            // Cola moviendose rapido de emocion por el botin!
            AddBoneEulerOffset(clip, nordinPrefab.transform, Tail01Path, times, new[]
            {
                Vector3.zero,
                new Vector3(0f, 28f, 0f),
                new Vector3(0f, -30f, 0f),
                new Vector3(0f, 32f, 0f),
                new Vector3(0f, -18f, 0f),
                Vector3.zero
            });

            AddBoneEulerOffset(clip, nordinPrefab.transform, Tail02Path, times, new[]
            {
                Vector3.zero,
                new Vector3(0f, 20f, 0f),
                new Vector3(0f, -24f, 0f),
                new Vector3(0f, 24f, 0f),
                new Vector3(0f, -12f, 0f),
                Vector3.zero
            });

            // 1. Meter Cofre_Nordin dentro de Nordin_NetFighter.prefab (desactivado por defecto) para poder animarlo directamente!
            EnsureEmbeddedChestOnNordinPrefab();

            // 2. Curvas editables del Cofre (IsActive, Escala pop-in y Rotacion de la tapa Chest_LidPivot!)
            var activeCurve = new AnimationCurve(
                new Keyframe(0.00f, 1f),
                new Keyframe(0.93f, 1f),
                new Keyframe(0.95f, 0f)
            );
            for (int k = 0; k < activeCurve.length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(activeCurve, k, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(activeCurve, k, AnimationUtility.TangentMode.Constant);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Cofre_Nordin", typeof(GameObject), "m_IsActive"), activeCurve);

            var scaleCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.05f),
                new Keyframe(0.16f, 1.12f),
                new Keyframe(0.24f, 1.00f),
                new Keyframe(0.84f, 1.00f),
                new Keyframe(0.94f, 0.05f)
            );
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Cofre_Nordin", typeof(Transform), "m_LocalScale.x"), scaleCurve);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Cofre_Nordin", typeof(Transform), "m_LocalScale.y"), scaleCurve);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Cofre_Nordin", typeof(Transform), "m_LocalScale.z"), scaleCurve);

            // Buscar ruta exacta de Chest_LidPivot dentro de Cofre_Nordin
            GameObject refreshedNordin = AssetDatabase.LoadAssetAtPath<GameObject>(NordinPrefabPath);
            Transform chestTr = refreshedNordin != null ? refreshedNordin.transform.Find("Cofre_Nordin") : null;
            Transform lidTr = chestTr != null ? FindDeepChild(chestTr, "Chest_LidPivot") : null;
            if (lidTr != null)
            {
                string lidRelPath = AnimationUtility.CalculateTransformPath(lidTr, refreshedNordin.transform);
                Vector3 baseLidEuler = lidTr.localEulerAngles;
                float[] lidTimes = { 0.00f, 0.26f, 0.44f, 0.56f, 0.85f, 0.95f };
                float[] lidOpenX = { 0f, 0f, -116f, -104f, -104f, 0f };
                var lx = new AnimationCurve();
                var ly = new AnimationCurve();
                var lz = new AnimationCurve();
                for (int i = 0; i < lidTimes.Length; i++)
                {
                    lx.AddKey(lidTimes[i], baseLidEuler.x + lidOpenX[i]);
                    ly.AddKey(lidTimes[i], baseLidEuler.y);
                    lz.AddKey(lidTimes[i], baseLidEuler.z);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(lidRelPath, typeof(Transform), "localEulerAnglesRaw.x"), lx);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(lidRelPath, typeof(Transform), "localEulerAnglesRaw.y"), ly);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(lidRelPath, typeof(Transform), "localEulerAnglesRaw.z"), lz);
            }

            EditorUtility.SetDirty(clip);

            // Asignar automaticamente a Habilidad_CofreCuracionNordin.asset
            DogAbilitySO ability = AssetDatabase.LoadAssetAtPath<DogAbilitySO>(AbilityPath);
            if (ability != null)
            {
                ability.Clip = clip;
                ability.RefreshClipBonePaths();
                EditorUtility.SetDirty(ability);
            }

            AssetDatabase.SaveAssets();
            AssignEditorControllerToNordinPrefab(clip);
            Debug.Log($"[PerretesNordinChestAnim] ¡Animacion editable creada en '{ClipPath}', asignada a '{AbilityPath}' y vinculada a '{NordinPrefabPath}'!");
        }

        private static void AssignEditorControllerToNordinPrefab(AnimationClip chestClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            var sm = controller.layers[0].stateMachine;
            sm.states = new ChildAnimatorState[0];

            // Estado por defecto VACIO para que en Play Mode no interfiera con el movimiento procedural ni con PlayableGraph!
            AnimatorState emptyIdle = sm.AddState("Empty_Idle", new Vector3(240f, 40f, 0f));
            emptyIdle.motion = null;
            sm.defaultState = emptyIdle;

            if (chestClip != null)
            {
                AnimatorState chestState = sm.AddState("CurarCofreNordin", new Vector3(240f, 120f, 0f));
                chestState.motion = chestClip;
            }

            AnimationClip invNordClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(InvNordClipPath);
            if (invNordClip != null)
            {
                AnimatorState invState = sm.AddState("InvNord", new Vector3(240f, 200f, 0f));
                invState.motion = invNordClip;
            }

            EditorUtility.SetDirty(controller);

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(NordinPrefabPath);
            if (prefabRoot != null)
            {
                Animator anim = prefabRoot.GetComponent<Animator>();
                if (anim == null) anim = prefabRoot.AddComponent<Animator>();
                anim.enabled = true;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, NordinPrefabPath);
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[PerretesNordinChestAnim] AnimatorController '{ControllerPath}' asignado a '{NordinPrefabPath}' (puedes editar CurarCofreNordin e InvNord en la ventana Animation!).");
        }

        private static void EnsureEmbeddedChestOnNordinPrefab()
        {
            GameObject chestFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ChestFbxPath);
            if (chestFbx == null) return;

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(NordinPrefabPath);
            if (prefabRoot == null) return;

            Transform existing = prefabRoot.transform.Find("Cofre_Nordin");
            if (existing == null)
            {
                GameObject chestInst = (GameObject)PrefabUtility.InstantiatePrefab(chestFbx, prefabRoot.transform);
                chestInst.name = "Cofre_Nordin";
                // Justo delante de Nordin (+Z local = hacia su hocico) y ligeramente girado para ver cerradura y tapa!
                chestInst.transform.localPosition = new Vector3(0f, 0f, 0.88f);
                chestInst.transform.localRotation = Quaternion.Euler(0f, 155f, 0f);
                chestInst.transform.localScale = Vector3.one;
                chestInst.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, NordinPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName) return c;
                Transform f = FindDeepChild(c, targetName);
                if (f != null) return f;
            }
            return null;
        }

        private static void AddBonePosOffset(AnimationClip clip, Transform root, string relPath, float[] times, Vector3[] offsets)
        {
            Transform bone = root.Find(relPath);
            if (bone == null) return;
            Vector3 basePos = bone.localPosition;

            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            for (int i = 0; i < times.Length; i++)
            {
                Vector3 p = basePos + offsets[i];
                cx.AddKey(times[i], p.x);
                cy.AddKey(times[i], p.y);
                cz.AddKey(times[i], p.z);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "m_LocalPosition.x"), cx);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "m_LocalPosition.y"), cy);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "m_LocalPosition.z"), cz);
        }

        private static void AddBoneEulerOffset(AnimationClip clip, Transform root, string relPath, float[] times, Vector3[] eulerOffsets)
        {
            Transform bone = root.Find(relPath);
            if (bone == null) return;
            Vector3 baseEuler = bone.localEulerAngles;

            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            for (int i = 0; i < times.Length; i++)
            {
                Vector3 e = baseEuler + eulerOffsets[i];
                cx.AddKey(times[i], e.x);
                cy.AddKey(times[i], e.y);
                cz.AddKey(times[i], e.z);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "localEulerAnglesRaw.x"), cx);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "localEulerAnglesRaw.y"), cy);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(relPath, typeof(Transform), "localEulerAnglesRaw.z"), cz);
        }
    }
}
#endif
