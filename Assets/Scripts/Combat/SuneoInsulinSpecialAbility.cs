using Perretes.AnimationSystem;
using Perretes.Movement;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>Animates Suneo’s insulin boost and Coca-Cola heal.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    public sealed class SuneoInsulinSpecialAbility : MonoBehaviour
    {
        [Header("Insulin")]
        public GameObject SyringePrefab;
        [Min(0.1f)] public float BuffDuration = 15f;
        [Min(1f)] public float DamageMultiplier = 2f;
        [Min(0f)] public float SpeedBonus = 1.5f;
        [Min(0.1f)] public float SyringeScale = 0.8f;

        [Header("Coca-Cola")]
        public GameObject ColaPrefab;
        private const float ColaThrowAt = 2.26f;
        private const float ColaSequenceDuration = 2.76f;
        private bool drinkingCola;
        private DogAbilitySO sequenceAbility;
        private Transform bottleCap;

        [Header("Animation timing")]
        public float DrawAt = 0.36f;
        public float GrabAt = 0.64f;
        public float InjectAt = 1.30f;
        public float ThrowAt = 1.92f;
        public float SequenceDuration = 2.35f;

        private DogCombatController combat;
        private DogFighterMovement25D movement;
        private DogProceduralAnimator25D proceduralAnimator;
        private DogRigBinder rig;

        private Quaternion pelvisRest;
        private Vector3 pelvisPositionRest;
        private PlantedLeg rearLeft, rearRight;
        private Perretes.VFX.SuneoBoostAura aura;
        private Quaternion spine01Rest, spine02Rest, chestRest, neckRest, headRest;
        private Quaternion frontUpperLRest, frontLowerLRest, frontPawLRest;
        private Quaternion frontUpperRRest, frontLowerRRest, frontPawRRest;
        private Quaternion tailRest;
        private Vector3 frontPawLRestRoot, frontPawRRestRoot;
        private bool hasPose;
        private bool isSubscribed;
        private bool sequenceActive;
        private bool buffActive;
        private bool propReleased;
        private float sequenceTime;
        private float buffRemaining;

        private float baseWalkSpeed, baseBackwardSpeed, baseDashSpeed, baseDashBurst, baseAirSpeed;
        private GameObject propInstance;
        private Transform propTransform;
        private Vector3 thrownVelocity;
        private float thrownRemaining;

        public float OutgoingDamageMultiplier => buffActive ? DamageMultiplier : 1f;
        public float BuffTimeRemaining => buffActive ? buffRemaining : 0f;
        public bool IsPlayingSpecial => sequenceActive;
        public bool IsBoosted => buffActive;
        public float OverheadBadgeLift { get; private set; }

        private void OnEnable()
        {
            if (proceduralAnimator == null) proceduralAnimator = GetComponent<DogProceduralAnimator25D>();
            if (proceduralAnimator != null && !proceduralAnimator.enabled) proceduralAnimator.enabled = true;
            SubscribeToCombat();
        }

        private void Start()
        {
            combat = GetComponent<DogCombatController>();
            movement = GetComponent<DogFighterMovement25D>();
            proceduralAnimator = GetComponent<DogProceduralAnimator25D>();
            rig = GetComponentInChildren<DogRigBinder>();
            if (rig != null) rig.AutoBind();

            CacheRestPose();
            if (movement != null)
            {
                baseWalkSpeed = movement.WalkSpeed;
                baseBackwardSpeed = movement.WalkBackwardSpeed;
                baseDashSpeed = movement.DashRunSpeed;
                baseDashBurst = movement.DashInitialBurst;
                baseAirSpeed = movement.AirMaxHorizontalSpeed;
            }

            SubscribeToCombat();
        }

        private void SubscribeToCombat()
        {
            if (combat == null) combat = GetComponent<DogCombatController>();
            if (!isSubscribed && combat != null)
            {
                combat.OnAbilityTriggered += HandleAbilityTriggered;
                isSubscribed = true;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFromCombat();
            sequenceActive = false;
            RestorePose();
            RestoreBuff();
            RestoreAnimationSystems();
            DestroyProp();
        }

        private void OnDisable()
        {
            UnsubscribeFromCombat();
            sequenceActive = false;
            RestorePose();
            RestoreBuff();
            RestoreAnimationSystems();
            DestroyProp();
        }

        private void UnsubscribeFromCombat()
        {
            if (isSubscribed && combat != null)
            {
                combat.OnAbilityTriggered -= HandleAbilityTriggered;
                isSubscribed = false;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (buffActive)
            {
                buffRemaining -= dt;
                if (buffRemaining <= 0f) RestoreBuff();
            }

            UpdateThrownProp(dt);
            if (!sequenceActive) return;

            if (combat.CurrentAbility != sequenceAbility)
            {
                sequenceActive = false;
                RestorePose();
                RestoreAnimationSystems();
                if (!propReleased) DestroyProp();
                return;
            }

            sequenceTime += dt;
            ApplySpecialPose(sequenceTime);
            if (drinkingCola) UpdateBottle(sequenceTime);
            else
            {
                if (sequenceTime >= InjectAt && !buffActive) ApplyBuff();
                UpdateSyringe(sequenceTime);
            }

            if (sequenceTime >= (drinkingCola ? ColaSequenceDuration : SequenceDuration))
            {
                sequenceActive = false;
                RestorePose();
                RestoreAnimationSystems();
            }
        }

        private void HandleAbilityTriggered(DogAbilitySlot slot)
        {
            bool isCola = slot == DogAbilitySlot.Heal && ColaPrefab != null
                && combat.CurrentAbility.EffectType == DogAbilityEffectType.InstantSelfHeal;
            if (slot != DogAbilitySlot.Special && !isCola) return;
            if (sequenceActive) RestorePose();
            BeginSequence(isCola);
        }

        private void BeginSequence(bool isCola)
        {
            if (!hasPose) CacheRestPose();
            sequenceTime = 0f;
            sequenceActive = true;
            drinkingCola = isCola;
            sequenceAbility = combat.CurrentAbility;
            if (!isCola) RestoreBuff();
            propReleased = false;
            if (proceduralAnimator != null) proceduralAnimator.enabled = false;

            DestroyProp();
            GameObject prefab = isCola ? ColaPrefab : SyringePrefab;
            propInstance = prefab != null ? Instantiate(prefab) : null;
            if (propInstance != null)
            {
                propInstance.name = isCola ? "Suneo_ColaBottle" : "Suneo_InsulinSyringe";
                if (isCola)
                {
                    foreach (Transform child in propInstance.GetComponentsInChildren<Transform>())
                        if (child.name == "tappo") { bottleCap = child; break; }
                }
                else propInstance.transform.localScale *= SyringeScale;
                propTransform = propInstance.transform;
                propInstance.SetActive(false);
            }
        }

        private void CacheRestPose()
        {
            if (rig == null) rig = GetComponentInChildren<DogRigBinder>();
            if (rig == null) return;
            rig.AutoBind();
            if (rig.Pelvis == null || !rig.FrontLegR.IsValid || !rig.FrontLegL.IsValid) return;
            pelvisRest = rig.Pelvis.localRotation;
            pelvisPositionRest = rig.Pelvis.localPosition;
            rearLeft = new PlantedLeg(rig.BackLegL, transform);
            rearRight = new PlantedLeg(rig.BackLegR, transform);
            spine01Rest = LocalRotation(rig.Spine01);
            spine02Rest = LocalRotation(rig.Spine02);
            chestRest = LocalRotation(rig.Chest);
            neckRest = LocalRotation(rig.Neck);
            headRest = LocalRotation(rig.Head);
            frontUpperLRest = LocalRotation(rig.FrontLegL.UpperLeg);
            frontLowerLRest = LocalRotation(rig.FrontLegL.LowerLeg);
            frontPawLRest = LocalRotation(rig.FrontLegL.Paw);
            frontUpperRRest = LocalRotation(rig.FrontLegR.UpperLeg);
            frontLowerRRest = LocalRotation(rig.FrontLegR.LowerLeg);
            frontPawRRest = LocalRotation(rig.FrontLegR.Paw);
            frontPawLRestRoot = transform.InverseTransformPoint(rig.FrontLegL.Paw.position);
            frontPawRRestRoot = transform.InverseTransformPoint(rig.FrontLegR.Paw.position);
            tailRest = LocalRotation(rig.Tail01);
            hasPose = rig.Spine01 != null && rig.Spine02 != null && rig.Chest != null
                && rig.FrontLegR.IsValid && rig.FrontLegL.IsValid;
        }

        private static Quaternion LocalRotation(Transform bone)
        {
            return bone != null ? bone.localRotation : Quaternion.identity;
        }

        private void ApplySpecialPose(float t)
        {
            if (!hasPose || rig == null) return;

            float end = drinkingCola ? ColaSequenceDuration : SequenceDuration;
            float throwTime = drinkingCola ? ColaThrowAt : ThrowAt;
            float landing = end - 0.06f;
            float rise = Smooth(t, 0.12f, 0.81f) * (1f - Smooth(t, throwTime - 0.05f, landing));
            OverheadBadgeLift = rise * 0.68f;
            float crouch = Smooth(t, 0f, 0.14f) * (1f - Smooth(t, 0.14f, 0.36f));
            float settle = Smooth(t, throwTime + 0.10f, landing) * (1f - Smooth(t, landing, end));
            float sip = drinkingCola ? ColaSip(t) : 0f;
            float windupStart = drinkingCola ? 1.94f : InjectAt + 0.23f;
            float windup = Smooth(t, windupStart, throwTime - 0.12f) * (1f - Smooth(t, throwTime - 0.12f, throwTime));
            float release = Smooth(t, throwTime - 0.12f, throwTime) * (1f - Smooth(t, throwTime + 0.06f, landing));
            float reach = Smooth(t, 0.10f, GrabAt) * (1f - Smooth(t, throwTime + 0.06f, landing));
            Vector3 forward = transform.forward;
            Vector3 up = transform.up;
            Vector3 right = transform.right;

            // Shift the hips over the planted hind paws before straightening the torso.
            Transform pelvis = rig.Pelvis;
            Vector3 shift = up * (0.025f * rise - 0.07f * crouch - 0.04f * settle)
                - forward * (0.21f * rise + 0.045f * crouch);
            pelvis.localPosition = pelvisPositionRest + pelvis.parent.InverseTransformVector(shift);
            pelvis.rotation = Quaternion.AngleAxis(-44f * rise, right) * pelvis.parent.rotation * pelvisRest;
            SetRotation(rig.Spine01, spine01Rest, 5f * rise, 0f, 0f);
            SetRotation(rig.Spine02, spine02Rest, 7f * rise, 0f, 0f);
            SetRotation(rig.Chest, chestRest, 3f * rise, -7f * windup + 5f * release, 0f);
            SetRotation(rig.Neck, neckRest, -21f * rise, 0f, 0f);
            SetRotation(rig.Head, headRest, -16f * rise + 14f * sip, 0f, 0f);
            SetRotation(rig.Tail01, tailRest, -28f * rise, 7f * windup, 0f);

            float support = Smooth(t, 0f, 0.12f) * (1f - Smooth(t, landing, end));
            rearLeft.Plant(transform, support);
            rearRight.Plant(transform, support);
            rig.FrontLegR.UpperLeg.localRotation = frontUpperRRest;
            rig.FrontLegR.LowerLeg.localRotation = frontLowerRRest;
            rig.FrontLegR.Paw.localRotation = frontPawRRest;
            rig.FrontLegL.UpperLeg.localRotation = frontUpperLRest;
            rig.FrontLegL.LowerLeg.localRotation = frontLowerLRest;
            rig.FrontLegL.Paw.localRotation = frontPawLRest;

            Vector3 chest = rig.Chest.position;
            Vector3 bellyHand = Vector3.Lerp(pelvis.position, chest, 0.57f)
                + right * 0.24f + forward * 0.075f - up * 0.045f;
            Vector3 injectionHand = chest + right * 0.24f + forward * 0.135f - up * 0.18f;
            Vector3 rightTarget = drinkingCola
                ? Vector3.Lerp(bellyHand, BottleAtMouth(t) - right * 0.065f - up * 0.03f, sip)
                : Vector3.Lerp(bellyHand, injectionHand, InjectionPress(t));
            rightTarget += (right * 0.13f - forward * 0.17f + up * 0.09f) * windup;
            rightTarget += (right * 0.13f + forward * 0.39f - up * 0.04f) * release;
            Vector3 leftTarget = chest - right * 0.17f + forward * 0.20f - up * 0.24f;
            TwoBoneIKSolver.Solve(rig.FrontLegR.UpperLeg, rig.FrontLegR.LowerLeg, rig.FrontLegR.Paw,
                Vector3.Lerp(transform.TransformPoint(frontPawRRestRoot), rightTarget, reach), -forward + right * 0.25f, support);
            TwoBoneIKSolver.Solve(rig.FrontLegL.UpperLeg, rig.FrontLegL.LowerLeg, rig.FrontLegL.Paw,
                Vector3.Lerp(transform.TransformPoint(frontPawLRestRoot), leftTarget, rise), -forward - right * 0.25f, support);
        }

        private float InjectionPress(float t)
        {
            return Smooth(t, InjectAt - 0.30f, InjectAt)
                * (1f - Smooth(t, InjectAt + 0.19f, ThrowAt - 0.14f));
        }

        private struct PlantedLeg
        {
            private readonly DogLegLimbRefs bones;
            private readonly Quaternion thigh, shin, paw, pawFacing;
            private readonly Vector3 foot, kneePole;

            public PlantedLeg(DogLegLimbRefs bones, Transform fighter)
            {
                this.bones = bones;
                thigh = LocalRotation(bones.UpperLeg);
                shin = LocalRotation(bones.LowerLeg);
                paw = LocalRotation(bones.Paw);
                pawFacing = bones.IsValid ? Quaternion.Inverse(fighter.rotation) * bones.Paw.rotation : Quaternion.identity;
                foot = bones.IsValid ? fighter.InverseTransformPoint(bones.Paw.position) : Vector3.zero;
                kneePole = bones.IsValid ? fighter.InverseTransformDirection(bones.LowerLeg.position -
                    Vector3.Lerp(bones.UpperLeg.position, bones.Paw.position, 0.5f)) : Vector3.forward;
            }

            public void Plant(Transform fighter, float weight)
            {
                if (!bones.IsValid) return;
                Restore();
                TwoBoneIKSolver.Solve(bones.UpperLeg, bones.LowerLeg, bones.Paw,
                    fighter.TransformPoint(foot), fighter.TransformDirection(kneePole), weight);
                bones.Paw.rotation = Quaternion.Slerp(bones.Paw.rotation, fighter.rotation * pawFacing, weight);
            }

            public void Restore()
            {
                if (!bones.IsValid) return;
                bones.UpperLeg.localRotation = thigh;
                bones.LowerLeg.localRotation = shin;
                bones.Paw.localRotation = paw;
            }
        }

        private static void SetRotation(Transform bone, Quaternion rest, float x, float y, float z)
        {
            if (bone != null) bone.localRotation = rest * Quaternion.Euler(x, y, z);
        }

        private void RestorePose()
        {
            OverheadBadgeLift = 0f;
            if (!hasPose || rig == null) return;
            rig.Pelvis.localPosition = pelvisPositionRest;
            rig.Pelvis.localRotation = pelvisRest;
            rearLeft.Restore();
            rearRight.Restore();
            SetRotation(rig.Spine01, spine01Rest, 0f, 0f, 0f);
            SetRotation(rig.Spine02, spine02Rest, 0f, 0f, 0f);
            SetRotation(rig.Chest, chestRest, 0f, 0f, 0f);
            SetRotation(rig.Neck, neckRest, 0f, 0f, 0f);
            SetRotation(rig.Head, headRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegR.UpperLeg, frontUpperRRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegR.LowerLeg, frontLowerRRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegR.Paw, frontPawRRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegL.UpperLeg, frontUpperLRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegL.LowerLeg, frontLowerLRest, 0f, 0f, 0f);
            SetRotation(rig.FrontLegL.Paw, frontPawLRest, 0f, 0f, 0f);
            SetRotation(rig.Tail01, tailRest, 0f, 0f, 0f);
        }

        private void UpdateSyringe(float t)
        {
            if (propTransform == null || propReleased) return;
            propInstance.SetActive(t >= DrawAt);
            if (t < DrawAt) return;

            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            Vector3 up = transform.up;
            Vector3 chest = hasPose ? rig.Chest.position : transform.position + up * 0.65f;
            Vector3 belly = hasPose ? Vector3.Lerp(rig.Pelvis.position, chest, 0.48f) + right * 0.17f : chest;
            Vector3 paw = hasPose ? rig.FrontLegR.Paw.position : chest + right * 0.25f;
            Vector3 grip = paw + right * 0.055f + up * 0.035f;
            Vector3 contact = chest + right * 0.14f + forward * 0.075f - up * 0.20f;
            Vector3 axis = Vector3.Lerp((forward + up * 0.45f).normalized, (contact - grip).normalized, InjectionPress(t));
            propTransform.SetPositionAndRotation(
                Vector3.Lerp(belly, grip + axis * 0.035f, Smooth(t, DrawAt, GrabAt)),
                Quaternion.LookRotation(axis, up));
            if (t >= ThrowAt) ThrowProp();
        }

        private static float ColaSip(float t)
        {
            return Smooth(t, 0.79f, 1.24f) * (1f - Smooth(t, 1.82f, 2.07f));
        }

        private Vector3 BottleAxis(float t)
        {
            // The mouth of the bottle leads while its base lifts for the sip.
            return Vector3.Lerp(transform.up, (-transform.forward - transform.up * 0.33f).normalized, ColaSip(t)).normalized;
        }

        private Vector3 BottleAtMouth(float t)
        {
            Vector3 mouth = rig.SocketMouth != null ? rig.SocketMouth.position : rig.Head.position + transform.forward * 0.14f;
            return mouth + transform.right * 0.078f - BottleAxis(t) * 0.195f;
        }

        private void UpdateBottle(float t)
        {
            if (propTransform == null || propReleased) return;
            propInstance.SetActive(t >= 0.33f);
            if (t < 0.33f) return;
            if (bottleCap != null && t >= 0.98f) bottleCap.gameObject.SetActive(false);

            Vector3 center = transform.position + transform.up * 0.60f + transform.right * 0.21f;
            if (hasPose)
            {
                Vector3 belly = Vector3.Lerp(rig.Pelvis.position, rig.Chest.position, 0.50f)
                    + transform.right * 0.17f;
                Vector3 hand = rig.FrontLegR.Paw.position + transform.right * 0.085f + transform.up * 0.035f;
                center = Vector3.Lerp(belly, hand, Smooth(t, 0.33f, GrabAt));
                center = Vector3.Lerp(center, BottleAtMouth(t), ColaSip(t));
            }

            propTransform.SetPositionAndRotation(center,
                Quaternion.LookRotation(transform.right, BottleAxis(t)));
            if (t >= ColaThrowAt) ThrowProp();
        }

        private void ApplyBuff()
        {
            if (buffActive) return;
            buffActive = true;
            buffRemaining = BuffDuration;
            if (aura == null) aura = gameObject.AddComponent<Perretes.VFX.SuneoBoostAura>();
            aura.enabled = true;
            if (movement != null)
            {
                movement.WalkSpeed = baseWalkSpeed + SpeedBonus;
                movement.WalkBackwardSpeed = baseBackwardSpeed + SpeedBonus;
                movement.DashRunSpeed = baseDashSpeed + SpeedBonus;
                movement.DashInitialBurst = baseDashBurst + SpeedBonus;
                movement.AirMaxHorizontalSpeed = baseAirSpeed + SpeedBonus;
                movement.SetTemporaryAirJumpBonus(1);
            }
        }

        private void RestoreBuff()
        {
            if (!buffActive) return;
            buffActive = false;
            buffRemaining = 0f;
            if (aura != null) aura.enabled = false;
            if (movement != null)
            {
                movement.WalkSpeed = baseWalkSpeed;
                movement.WalkBackwardSpeed = baseBackwardSpeed;
                movement.DashRunSpeed = baseDashSpeed;
                movement.DashInitialBurst = baseDashBurst;
                movement.AirMaxHorizontalSpeed = baseAirSpeed;
                movement.SetTemporaryAirJumpBonus(0);
            }
        }

        private void ThrowProp()
        {
            if (propTransform == null || propReleased) return;
            propReleased = true;
            propTransform.SetParent(null, true);
            thrownVelocity = transform.forward * 4.7f + Vector3.up * 1.8f;
            thrownRemaining = 1.4f;
        }

        private void UpdateThrownProp(float dt)
        {
            if (!propReleased || propTransform == null) return;
            thrownRemaining -= dt;
            thrownVelocity += Physics.gravity * 0.45f * dt;
            propTransform.position += thrownVelocity * dt;
            propTransform.Rotate(transform.right, 540f * dt, Space.World);
            if (thrownRemaining <= 0f) DestroyProp();
        }

        private void DestroyProp()
        {
            if (propInstance != null) Destroy(propInstance);
            propInstance = null;
            propTransform = null;
            bottleCap = null;
            propReleased = false;
            thrownRemaining = 0f;
        }

        private void RestoreAnimationSystems()
        {
            if (proceduralAnimator != null) proceduralAnimator.enabled = true;
        }

        private static float Smooth(float value, float start, float end)
        {
            if (end <= start) return value >= end ? 1f : 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((value - start) / (end - start)));
        }
    }
}
