using System.Collections.Generic;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.UI
{
    // Poses the presentation rig. The match fighter and its animator never receive these poses.
    internal sealed class VictoryDogDances
    {
        internal const float Duration = 1.18f;

        private readonly Transform dog;
        private readonly Vector3 stand;
        private readonly Quaternion facing;
        private readonly Vector3 hindSupport, modelRight;
        private readonly BonePose head, tail, tailTip, hips, earL, earR;
        private readonly BonePose frontL, frontR, frontLowerL, frontLowerR;
        private readonly BonePose rearL, rearR, rearFootL, rearFootR;

        internal VictoryDogDances(Transform dog, float deckHeight)
        {
            this.dog = dog;
            stand = dog.localPosition;
            facing = dog.localRotation;
            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in dog.GetComponentsInChildren<Transform>())
                if (!bones.ContainsKey(bone.name)) bones.Add(bone.name, bone);

            Transform headBone = Find(bones, DogRigBoneNames.Head);
            Transform hipsBone = Find(bones, DogRigBoneNames.Pelvis);
            Vector3 modelForward = headBone != null && hipsBone != null
                ? Vector3.ProjectOnPlane(dog.InverseTransformDirection(headBone.position - hipsBone.position), Vector3.up).normalized
                : Vector3.forward;
            if (modelForward.sqrMagnitude < 0.01f) modelForward = Vector3.forward;
            modelRight = Vector3.Cross(Vector3.up, modelForward);
            Quaternion anatomy = dog.rotation * Quaternion.LookRotation(modelForward, Vector3.up);
            BonePose Bind(string name) => new BonePose(Find(bones, name), anatomy);

            Transform rearPawL = Find(bones, DogRigBoneNames.BackPawL);
            Transform rearPawR = Find(bones, DogRigBoneNames.BackPawR);
            if (rearPawL != null && rearPawR != null)
            {
                Vector3 supportPoint = dog.parent.InverseTransformPoint((rearPawL.position + rearPawR.position) * 0.5f);
                supportPoint.y = deckHeight;
                hindSupport = Quaternion.Inverse(facing) * (supportPoint - stand);
            }
            else hindSupport = Vector3.up * (deckHeight - stand.y) - modelForward * 0.38f;

            head = Bind(DogRigBoneNames.Head);
            tail = Bind(DogRigBoneNames.Tail01);
            tailTip = Bind(DogRigBoneNames.Tail02);
            hips = Bind(DogRigBoneNames.Pelvis);
            earL = Bind(DogRigBoneNames.EarL);
            earR = Bind(DogRigBoneNames.EarR);
            frontL = Bind(DogRigBoneNames.FrontUpperLegL);
            frontR = Bind(DogRigBoneNames.FrontUpperLegR);
            frontLowerL = Bind(DogRigBoneNames.FrontLowerLegL);
            frontLowerR = Bind(DogRigBoneNames.FrontLowerLegR);
            rearL = Bind(DogRigBoneNames.BackUpperLegL);
            rearR = Bind(DogRigBoneNames.BackUpperLegR);
            rearFootL = Bind(DogRigBoneNames.BackPawL);
            rearFootR = Bind(DogRigBoneNames.BackPawR);
        }

        internal void Pose(float elapsed, byte dance, float t)
        {
            float introHop = Mathf.Sin(Mathf.Clamp01((elapsed - 0.28f) / 0.52f) * Mathf.PI);
            dog.SetLocalPositionAndRotation(stand + Vector3.up * (0.13f * introHop), facing);
            head.Rotate(-9f * introHop + 3f * Mathf.Sin(elapsed * 3f), 0f, 0f);
            tail.Rotate(0f, 14f * Mathf.Sin(elapsed * 10f), 0f);
            tailTip.Rotate();
            hips.Rotate();
            earL.Rotate();
            earR.Rotate();
            frontL.Rotate();
            frontR.Rotate();
            frontLowerL.Rotate();
            frontLowerR.Rotate();
            rearL.Rotate();
            rearR.Rotate();
            rearFootL.Rotate();
            rearFootR.Rotate();

            if (dance == 0) return;
            float rise = Mathf.SmoothStep(0f, 1f, t / 0.19f);
            float recover = Mathf.SmoothStep(0f, 1f, (Duration - t) / 0.22f);
            float weight = rise * recover;
            switch (dance)
            {
                case 1: PawWave(t, weight); break;
                case 2: TailWiggle(t, weight); break;
                case 3: SideHops(t, weight); break;
            }
        }

        private void PawWave(float time, float weight)
        {
            float beat = Mathf.Sin(time * 16f) * weight;
            Quaternion reared = facing * Quaternion.AngleAxis(-52f * weight, modelRight);
            dog.SetLocalPositionAndRotation(stand + facing * hindSupport - reared * hindSupport, reared);
            head.Rotate(31f * weight, 8f * beat, 0f);
            rearFootL.Rotate(48f * weight);
            rearFootR.Rotate(48f * weight);
            frontL.Rotate(-42f * weight + 24f * beat, 0f, 13f * weight);
            frontR.Rotate(-42f * weight - 24f * beat, 0f, -13f * weight);
            frontLowerL.Rotate(24f * weight - 11f * beat);
            frontLowerR.Rotate(24f * weight + 11f * beat);
            tail.Rotate(-19f * weight, 29f * beat, 0f);
        }

        private void TailWiggle(float time, float weight)
        {
            float sway = Mathf.Sin(time * 22f) * weight;
            Vector3 side = facing * modelRight;
            dog.SetLocalPositionAndRotation(stand + side * (0.09f * sway) - Vector3.up * (0.046f * weight),
                facing * Quaternion.AngleAxis(13f * sway, Vector3.up) * Quaternion.AngleAxis(4f * weight, modelRight));
            hips.Rotate(0f, -15f * sway, 0f);
            tail.Rotate(16f * weight, 53f * sway, 0f);
            tailTip.Rotate(0f, -19f * sway, 0f);
            head.Rotate(9f * weight, -14f * sway, -8f * sway);
        }

        private void SideHops(float time, float weight)
        {
            float cycle = Mathf.Clamp01(time / Duration);
            float hop = Mathf.Abs(Mathf.Sin(cycle * Mathf.PI * 3f));
            float step = Mathf.Sin(cycle * Mathf.PI * 2f);
            dog.SetLocalPositionAndRotation(stand - Vector3.right * (0.27f * Mathf.Abs(step) * weight)
                + Vector3.up * (0.21f * hop * weight),
                facing * Quaternion.AngleAxis(-14f * step * weight, Vector3.up) * Quaternion.AngleAxis(7f * hop * weight, modelRight));
            head.Rotate(-13f * hop * weight, 0f, -9f * step * weight);
            frontL.Rotate(-23f * hop * weight);
            frontR.Rotate(-23f * hop * weight);
            rearL.Rotate(18f * hop * weight);
            rearR.Rotate(18f * hop * weight);
            earL.Rotate(18f * hop * weight, 0f, -13f * step * weight);
            earR.Rotate(18f * hop * weight, 0f, 13f * step * weight);
            tail.Rotate(0f, 35f * step * weight, 0f);
        }

        private static Transform Find(Dictionary<string, Transform> bones, string name)
            => bones.TryGetValue(name, out var bone) ? bone : null;

        private readonly struct BonePose
        {
            private readonly Transform bone;
            private readonly Quaternion rest, axes;

            internal BonePose(Transform bone, Quaternion anatomy)
            {
                this.bone = bone;
                rest = bone != null ? bone.localRotation : Quaternion.identity;
                axes = bone != null ? Quaternion.Inverse(bone.rotation) * anatomy : Quaternion.identity;
            }

            internal void Rotate(float x = 0f, float y = 0f, float z = 0f)
            {
                if (bone != null) bone.localRotation = rest * axes * Quaternion.Euler(x, y, z) * Quaternion.Inverse(axes);
            }
        }
    }
}
