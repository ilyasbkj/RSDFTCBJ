using Perretes.AnimationSystem;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    [DefaultExecutionOrder(10000)]
    internal sealed class DirectorChalkboardCast : MonoBehaviour
    {
        private DogCombatController combat;
        private DogRigBinder rig;
        private DirectorChalkboardWave board;
        private Transform[] spine;
        private Quaternion[] spinePose;
        private Limb frontLeft, frontRight, rearLeft, rearRight;
        private Vector3 pelvisPosition;
        private float startTime, throwTime, endTime, duration;
        private bool released;
        internal float BadgeLift { get; private set; }

        internal void Begin(DogCombatController owner, DogAbilitySO ability)
        {
            combat = owner;
            rig = owner.Movement != null ? owner.Movement.RigBinder : GetComponent<DogRigBinder>();
            startTime = Time.time;
            throwTime = ability.StartupDuration;
            endTime = throwTime + ability.ActiveDuration + ability.RecoveryDuration;
            duration = ability.StatusDuration;
            board = DirectorChalkboardWave.Create();
            board.transform.position = transform.position + transform.forward * 0.26f + Vector3.up * 0.17f;
            board.transform.localScale = Vector3.zero;

            if (rig == null || rig.Pelvis == null || rig.Chest == null) return;
            spine = new[] { rig.Pelvis, rig.Spine01, rig.Spine02, rig.Chest, rig.Neck, rig.Head };
            spinePose = System.Array.ConvertAll(spine, bone => bone != null ? bone.localRotation : Quaternion.identity);
            pelvisPosition = rig.Pelvis.localPosition;
            frontLeft = new Limb(rig.FrontLegL, transform);
            frontRight = new Limb(rig.FrontLegR, transform);
            rearLeft = new Limb(rig.BackLegL, transform);
            rearRight = new Limb(rig.BackLegR, transform);
        }

        internal void Release(bool authoritative)
        {
            if (released || board == null) return;
            released = true;
            board.transform.localScale = Vector3.one;
            int facing = combat.Movement != null ? combat.Movement.CurrentFacingSign : 1;
            board.Throw(combat, facing, duration, authoritative);
        }

        private void LateUpdate()
        {
            float t = Time.time - startTime;
            float rise = Ease(t, 0.10f, throwTime - 0.09f) * (1f - Ease(t, throwTime, endTime - 0.03f));
            float crouch = Ease(t, 0f, 0.15f) * (1f - Ease(t, 0.15f, 0.40f));
            float reach = Ease(t, 0.05f, 0.26f);
            float release = Ease(t, throwTime - 0.20f, throwTime) * (1f - Ease(t, throwTime, throwTime + 0.18f));
            BadgeLift = rise * 0.85f;
            Vector3 forward = transform.forward;
            Vector3 side = transform.right;
            Vector3 up = Vector3.up;
            Vector3 center = transform.position + forward * 0.27f + up * 0.18f;
            if (spine != null)
            {
                RestoreSpine();
                rig.Pelvis.localPosition += rig.Pelvis.parent.InverseTransformVector(
                    -forward * (0.15f * rise + 0.035f * crouch) + up * (0.035f * rise - 0.06f * crouch));
                rig.Pelvis.rotation = Quaternion.AngleAxis(-53f * rise, side) * rig.Pelvis.rotation;
                Pitch(1, 4f * rise, side);
                Pitch(2, 4f * rise, side);
                Pitch(4, -15f * rise, side);
                Pitch(5, -12f * rise, side);

                rearLeft.Place(transform, rearLeft.RestFoot(transform), forward, Mathf.Max(rise, crouch));
                rearRight.Place(transform, rearRight.RestFoot(transform), forward, Mathf.Max(rise, crouch));
                Vector3 lifted = rig.Chest.position + forward * 0.15f - up * 0.10f + up * (0.28f * release);
                center = Vector3.Lerp(center, lifted, Ease(t, 0.10f, throwTime - 0.18f));
                float grip = reach * (1f - Ease(t, throwTime + 0.06f, endTime - 0.03f));
                frontLeft.Place(transform, center - side * 0.23f, -forward - side * 0.25f, grip);
                frontRight.Place(transform, center + side * 0.23f, -forward + side * 0.25f, grip);
            }

            if (!released && board != null)
            {
                board.transform.SetPositionAndRotation(center,
                    Quaternion.Slerp(Quaternion.LookRotation(forward, up),
                        DirectorChalkboardWave.CameraFacing(), 0.23f + 0.38f * release));
                board.transform.localScale = Vector3.one * Ease(t, 0.05f, 0.28f);
            }
        }

        private void Pitch(int index, float angle, Vector3 axis)
        {
            Transform bone = spine[index];
            if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        private void RestoreSpine()
        {
            if (spine == null) return;
            rig.Pelvis.localPosition = pelvisPosition;
            for (int i = 0; i < spine.Length; i++)
                if (spine[i] != null) spine[i].localRotation = spinePose[i];
        }

        internal void EndPose()
        {
            enabled = false;
            Destroy(this);
        }

        private void OnDisable()
        {
            RestoreSpine();
            frontLeft.Restore();
            frontRight.Restore();
            rearLeft.Restore();
            rearRight.Restore();
            if (!released && board != null) Destroy(board.gameObject);
        }

        private static float Ease(float t, float begin, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, end, t));

        private readonly struct Limb
        {
            private readonly DogLegLimbRefs bones;
            private readonly Vector3 foot;
            private readonly Quaternion upper, lower, paw, worldPawLocal;

            internal Limb(DogLegLimbRefs bones, Transform fighter)
            {
                this.bones = bones;
                foot = bones.IsValid ? fighter.InverseTransformPoint(bones.Paw.position) : Vector3.zero;
                upper = bones.IsValid ? bones.UpperLeg.localRotation : Quaternion.identity;
                lower = bones.IsValid ? bones.LowerLeg.localRotation : Quaternion.identity;
                paw = bones.IsValid ? bones.Paw.localRotation : Quaternion.identity;
                worldPawLocal = bones.IsValid ? Quaternion.Inverse(fighter.rotation) * bones.Paw.rotation : Quaternion.identity;
            }

            internal Vector3 RestFoot(Transform root) => root.TransformPoint(foot);

            internal void Restore()
            {
                if (!bones.IsValid) return;
                bones.UpperLeg.localRotation = upper;
                bones.LowerLeg.localRotation = lower;
                bones.Paw.localRotation = paw;
            }

            internal void Place(Transform root, Vector3 target, Vector3 pole, float weight)
            {
                if (!bones.IsValid || weight <= 0f) return;
                Restore();
                TwoBoneIKSolver.Solve(bones.UpperLeg, bones.LowerLeg, bones.Paw, target, pole, weight);
                bones.Paw.rotation = Quaternion.Slerp(bones.Paw.rotation, root.rotation * worldPawLocal, weight);
            }
        }
    }
}
