using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perretes.Rigging
{
    /// <summary>
    /// Nombres canonicos de huesos y sockets generados por DogAutoRigger (Esquema DogRig_v1).
    /// Compartidos por todo el ecosistema de movimiento, IK y habilidades.
    /// </summary>
    public static class DogRigBoneNames
    {
        public const string SchemaVersion = "1.0.0";
        public const string ArmatureName = "Dog_Armature";

        // Raiz y Columna
        public const string Root = "Dog_Root";
        public const string Pelvis = "Dog_Pelvis";
        public const string Spine01 = "Dog_Spine_01";
        public const string Spine02 = "Dog_Spine_02";
        public const string Chest = "Dog_Chest";

        // Cabeza y Expresion
        public const string Neck = "Dog_Neck";
        public const string Head = "Dog_Head";
        public const string Jaw = "Dog_Jaw";
        public const string EarL = "Dog_Ear_L";
        public const string EarMidL = "Dog_Ear_02_L";
        public const string EarTipL = "Dog_Ear_03_L";
        public const string EarR = "Dog_Ear_R";
        public const string EarMidR = "Dog_Ear_02_R";
        public const string EarTipR = "Dog_Ear_03_R";

        // Cola
        public const string Tail01 = "Dog_Tail_01";
        public const string Tail02 = "Dog_Tail_02";

        // Patas Delanteras (Two-Bone IK: Upper -> Lower -> Paw)
        public const string FrontUpperLegL = "Dog_FrontUpperLeg_L";
        public const string FrontLowerLegL = "Dog_FrontLowerLeg_L";
        public const string FrontPawL = "Dog_FrontPaw_L";

        public const string FrontUpperLegR = "Dog_FrontUpperLeg_R";
        public const string FrontLowerLegR = "Dog_FrontLowerLeg_R";
        public const string FrontPawR = "Dog_FrontPaw_R";

        // Patas Traseras (Two-Bone IK: Upper -> Lower -> Paw)
        public const string BackUpperLegL = "Dog_BackUpperLeg_L";
        public const string BackLowerLegL = "Dog_BackLowerLeg_L";
        public const string BackPawL = "Dog_BackPaw_L";

        public const string BackUpperLegR = "Dog_BackUpperLeg_R";
        public const string BackLowerLegR = "Dog_BackLowerLeg_R";
        public const string BackPawR = "Dog_BackPaw_R";

        // Sockets de Gameplay (no deforman malla)
        public const string SocketMouth = "Socket_Mouth";
        public const string SocketHeadTop = "Socket_HeadTop";
        public const string SocketPropL = "Socket_Prop_L";
        public const string SocketPropR = "Socket_Prop_R";
        public const string SocketBack = "Socket_Back";

        public static readonly string[] RequiredCoreBones =
        {
            Root, Pelvis, Spine01, Spine02, Chest, Neck, Head,
            FrontUpperLegL, FrontLowerLegL, FrontPawL,
            FrontUpperLegR, FrontLowerLegR, FrontPawR,
            BackUpperLegL, BackLowerLegL, BackPawL,
            BackUpperLegR, BackLowerLegR, BackPawR
        };
    }

    [Serializable]
    public struct DogLegLimbRefs
    {
        public Transform UpperLeg;
        public Transform LowerLeg;
        public Transform Paw;

        public bool IsValid => UpperLeg != null && LowerLeg != null && Paw != null;
    }

    /// <summary>
    /// Vincula automaticamente todos los huesos y sockets de cualquier perro exportado
    /// desde DogAutoRigger (como PruebaRig) sin arrastrar referencias manualmente.
    /// </summary>
    [DisallowMultipleComponent]
    public class DogRigBinder : MonoBehaviour
    {
        [Header("Columna y Cabeza")]
        public Transform Root;
        public Transform Pelvis;
        public Transform Spine01;
        public Transform Spine02;
        public Transform Chest;
        public Transform Neck;
        public Transform Head;
        public Transform Jaw;
        public Transform EarL;
        public Transform EarMidL;
        public Transform EarTipL;
        public Transform EarR;
        public Transform EarMidR;
        public Transform EarTipR;

        [Header("Cola")]
        public Transform Tail01;
        public Transform Tail02;

        [Header("Patas (Listas para TwoBoneIK y Movimiento)")]
        public DogLegLimbRefs FrontLegL;
        public DogLegLimbRefs FrontLegR;
        public DogLegLimbRefs BackLegL;
        public DogLegLimbRefs BackLegR;

        [Header("Sockets de Habilidades y VFX")]
        public Transform SocketMouth;
        public Transform SocketHeadTop;
        public Transform SocketPropL;
        public Transform SocketPropR;
        public Transform SocketBack;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            if (Pelvis == null || Head == null)
            {
                AutoBind();
            }
        }

        [ContextMenu("Auto-Vincular Huesos DogRig_v1")]
        public bool AutoBind()
        {
            var map = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!map.ContainsKey(t.name))
                {
                    map.Add(t.name, t);
                }
            }

            map.TryGetValue(DogRigBoneNames.Root, out Root);
            map.TryGetValue(DogRigBoneNames.Pelvis, out Pelvis);
            map.TryGetValue(DogRigBoneNames.Spine01, out Spine01);
            map.TryGetValue(DogRigBoneNames.Spine02, out Spine02);
            map.TryGetValue(DogRigBoneNames.Chest, out Chest);
            map.TryGetValue(DogRigBoneNames.Neck, out Neck);
            map.TryGetValue(DogRigBoneNames.Head, out Head);
            map.TryGetValue(DogRigBoneNames.Jaw, out Jaw);
            map.TryGetValue(DogRigBoneNames.EarL, out EarL);
            map.TryGetValue(DogRigBoneNames.EarMidL, out EarMidL);
            map.TryGetValue(DogRigBoneNames.EarTipL, out EarTipL);
            map.TryGetValue(DogRigBoneNames.EarR, out EarR);
            map.TryGetValue(DogRigBoneNames.EarMidR, out EarMidR);
            map.TryGetValue(DogRigBoneNames.EarTipR, out EarTipR);
            map.TryGetValue(DogRigBoneNames.Tail01, out Tail01);
            map.TryGetValue(DogRigBoneNames.Tail02, out Tail02);

            FrontLegL = BindLeg(map, DogRigBoneNames.FrontUpperLegL, DogRigBoneNames.FrontLowerLegL, DogRigBoneNames.FrontPawL);
            FrontLegR = BindLeg(map, DogRigBoneNames.FrontUpperLegR, DogRigBoneNames.FrontLowerLegR, DogRigBoneNames.FrontPawR);
            BackLegL = BindLeg(map, DogRigBoneNames.BackUpperLegL, DogRigBoneNames.BackLowerLegL, DogRigBoneNames.BackPawL);
            BackLegR = BindLeg(map, DogRigBoneNames.BackUpperLegR, DogRigBoneNames.BackLowerLegR, DogRigBoneNames.BackPawR);

            map.TryGetValue(DogRigBoneNames.SocketMouth, out SocketMouth);
            map.TryGetValue(DogRigBoneNames.SocketHeadTop, out SocketHeadTop);
            map.TryGetValue(DogRigBoneNames.SocketPropL, out SocketPropL);
            map.TryGetValue(DogRigBoneNames.SocketPropR, out SocketPropR);
            map.TryGetValue(DogRigBoneNames.SocketBack, out SocketBack);

            return ValidateRig(out _);
        }

        public bool ValidateRig(out List<string> missingBones)
        {
            missingBones = new List<string>();
            var map = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                map.Add(t.name);
            }

            foreach (var req in DogRigBoneNames.RequiredCoreBones)
            {
                if (!map.Contains(req))
                {
                    missingBones.Add(req);
                }
            }

            return missingBones.Count == 0;
        }

        private static DogLegLimbRefs BindLeg(Dictionary<string, Transform> map, string upper, string lower, string paw)
        {
            map.TryGetValue(upper, out var u);
            map.TryGetValue(lower, out var l);
            map.TryGetValue(paw, out var p);
            return new DogLegLimbRefs { UpperLeg = u, LowerLeg = l, Paw = p };
        }
    }
}
