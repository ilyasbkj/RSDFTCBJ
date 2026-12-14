using Perretes.AnimationSystem;
using Perretes.Movement;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>Special move used only by Suneo: draws and injects insulin, then grants a timed combat boost.</summary>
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

        private Quaternion spine01Rest, spine02Rest, chestRest, neckRest, headRest;
        private Quaternion frontUpperLRest, frontLowerLRest, frontPawLRest;
        private Quaternion frontUpperRRest, frontLowerRRest, frontPawRRest;
        private Quaternion tailRest;
        private Vector3 frontPawLRestRoot, frontPawRRestRoot;
        private bool hasPose;
        private bool proceduralWasEnabled;
        private bool hasProceduralState;
        private bool isSubscribed;
        private bool sequenceActive;
        private bool buffActive;
        private bool syringeReleased;
        private float sequenceTime;
        private float buffRemaining;

        private float baseWalkSpeed, baseBackwardSpeed, baseDashSpeed, baseDashBurst, baseAirSpeed;
        private GameObject syringeInstance;
        private Transform syringeTransform;
        private Vector3 thrownVelocity;
        private float thrownRemaining;

        public float OutgoingDamageMultiplier => buffActive ? DamageMultiplier : 1f;
        public float BuffTimeRemaining => buffActive ? buffRemaining : 0f;
        public bool IsPlayingSpecial => sequenceActive;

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
            DestroySyringe();
        }

        private void OnDisable()
        {
            UnsubscribeFromCombat();
            sequenceActive = false;
            RestorePose();
            RestoreBuff();
            RestoreAnimationSystems();
            DestroySyringe();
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

            UpdateThrownSyringe(dt);
            if (!sequenceActive) return;

            sequenceTime += dt;
            ApplySpecialPose(sequenceTime);
            UpdateSyringe(sequenceTime);

            if (sequenceTime >= SequenceDuration)
            {
                sequenceActive = false;
                RestorePose();
                RestoreAnimationSystems();
            }
        }

        private void HandleAbilityTriggered(DogAbilitySlot slot)
        {
            if (slot != DogAbilitySlot.Special || sequenceActive) return;
            BeginSpecial();
        }

        private void BeginSpecial()
        {
            if (!hasPose) CacheRestPose();
            sequenceTime = 0f;
            sequenceActive = true;
            buffActive = false;
            syringeReleased = false;
            if (proceduralAnimator != null && !proceduralAnimator.enabled) proceduralAnimator.enabled = true;
            proceduralWasEnabled = proceduralAnimator != null && proceduralAnimator.enabled;
            hasProceduralState = proceduralAnimator != null;
            if (proceduralAnimator != null) proceduralAnimator.enabled = false;

            if (syringeInstance != null) Destroy(syringeInstance);
            syringeInstance = SyringePrefab != null ? Instantiate(SyringePrefab) : null;
            if (syringeInstance != null)
            {
                syringeInstance.name = "Suneo_InsulinSyringe";
                syringeInstance.transform.localScale *= SyringeScale;
                syringeTransform = syringeInstance.transform;
                syringeInstance.SetActive(false);
            }
        }

        private void CacheRestPose()
        {
            if (rig == null) rig = GetComponentInChildren<DogRigBinder>();
            if (rig == null) return;
            rig.AutoBind();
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

            float rise = Smooth(t, 0.22f, 0.78f) * (1f - Smooth(t, 1.66f, 2.16f));
            float tuck = Smooth(t, 0.10f, 0.60f) * (1f - Smooth(t, 1.63f, 2.12f));

            SetRotation(rig.Spine01, spine01Rest, 20f * rise, 0f, 0f);
            SetRotation(rig.Spine02, spine02Rest, 28f * rise, 0f, 0f);
            SetRotation(rig.Chest, chestRest, 10f * rise, 0f, 0f);
            // Counter-rotate the neck and head so the dog keeps its face level while rearing up.
            SetRotation(rig.Neck, neckRest, -34f * rise, 0f, 0f);
            SetRotation(rig.Head, headRest, -24f * rise, 0f, 0f);
            SetRotation(rig.Tail01, tailRest, -12f * rise, 0f, 0f);

            Vector3 restPawR = transform.TransformPoint(frontPawRRestRoot);
            Vector3 restPawL = transform.TransformPoint(frontPawLRestRoot);
            Vector3 bellyHand = transform.TransformPoint(new Vector3(0.12f, 0.52f, 0.18f));
            Vector3 injectionHand = transform.TransformPoint(new Vector3(0.12f, 0.68f, 0.23f));
            Vector3 rightTarget;
            if (t < 1.08f)
            {
                rightTarget = Vector3.Lerp(restPawR, bellyHand, Smooth(t, 0.08f, 0.58f));
            }
            else if (t < 1.30f)
            {
                rightTarget = Vector3.Lerp(bellyHand, injectionHand, Smooth(t, 1.08f, 1.30f));
            }
            else if (t < 1.56f)
            {
                rightTarget = injectionHand;
            }
            else if (t < 1.84f)
            {
                rightTarget = Vector3.Lerp(injectionHand, bellyHand, Smooth(t, 1.56f, 1.84f));
            }
            else
            {
                rightTarget = Vector3.Lerp(bellyHand, restPawR, Smooth(t, 1.84f, 2.16f));
            }

            Vector3 leftChest = transform.TransformPoint(new Vector3(-0.12f, 0.64f, 0.15f));
            Vector3 leftTarget = Vector3.Lerp(restPawL, leftChest, rise);
            Vector3 elbowPole = -transform.forward + transform.up * 0.65f;
            Perretes.AnimationSystem.TwoBoneIKSolver.Solve(
                rig.FrontLegR.UpperLeg, rig.FrontLegR.LowerLeg, rig.FrontLegR.Paw,
                rightTarget, elbowPole, tuck);
            Perretes.AnimationSystem.TwoBoneIKSolver.Solve(
                rig.FrontLegL.UpperLeg, rig.FrontLegL.LowerLeg, rig.FrontLegL.Paw,
                leftTarget, elbowPole, rise);
        }

        private static void SetRotation(Transform bone, Quaternion rest, float x, float y, float z)
        {
            if (bone != null) bone.localRotation = rest * Quaternion.Euler(x, y, z);
        }

        private void RestorePose()
        {
            if (!hasPose || rig == null) return;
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
            if (syringeTransform == null) return;
            if (t >= ThrowAt && !syringeReleased)
            {
                ThrowSyringe();
                return;
            }

            if (t < DrawAt)
            {
                syringeInstance.SetActive(false);
                return;
            }

            syringeInstance.SetActive(true);
            Vector3 belly = transform.TransformPoint(new Vector3(0.10f, 0.48f, 0.04f));
            Vector3 paw = rig != null && rig.SocketPropR != null
                ? rig.SocketPropR.position
                : transform.TransformPoint(new Vector3(0.12f, 0.82f, 0.18f));
            Vector3 injection = transform.TransformPoint(new Vector3(0.12f, 0.62f, 0.22f));
            float grabEnd = Mathf.Max(DrawAt + 0.05f, GrabAt);
            float injectStart = 1.08f;
            float injectEnd = Mathf.Max(injectStart + 0.05f, InjectAt);

            if (t < grabEnd)
            {
                syringeTransform.position = Vector3.Lerp(belly, paw, Smooth(t, DrawAt, grabEnd));
            }
            else if (t < injectStart)
            {
                syringeTransform.position = paw;
            }
            else if (t < injectEnd)
            {
                syringeTransform.position = Vector3.Lerp(paw, injection, Smooth(t, injectStart, injectEnd));
            }
            else if (t < 1.56f)
            {
                syringeTransform.position = injection;
                if (!buffActive) ApplyBuff();
            }
            else if (t < 1.84f)
            {
                syringeTransform.position = Vector3.Lerp(injection, paw, Smooth(t, 1.56f, 1.84f));
            }
            else
            {
                syringeTransform.position = paw;
            }

            syringeTransform.rotation = Quaternion.LookRotation(-transform.forward, Vector3.up);
        }

        private void ApplyBuff()
        {
            if (buffActive) return;
            buffActive = true;
            buffRemaining = BuffDuration;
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

        private void ThrowSyringe()
        {
            if (syringeTransform == null || syringeReleased) return;
            syringeReleased = true;
            syringeTransform.SetParent(null, true);
            thrownVelocity = transform.forward * 3.2f + Vector3.up * 1.9f;
            thrownRemaining = 1.4f;
        }

        private void UpdateThrownSyringe(float dt)
        {
            if (!syringeReleased || syringeTransform == null) return;
            thrownRemaining -= dt;
            thrownVelocity += Physics.gravity * 0.45f * dt;
            syringeTransform.position += thrownVelocity * dt;
            syringeTransform.Rotate(transform.right, 540f * dt, Space.World);
            if (thrownRemaining <= 0f) DestroySyringe();
        }

        private void DestroySyringe()
        {
            if (syringeInstance != null) Destroy(syringeInstance);
            syringeInstance = null;
            syringeTransform = null;
            syringeReleased = false;
            thrownRemaining = 0f;
        }

        private void RestoreAnimationSystems()
        {
            if (proceduralAnimator != null) proceduralAnimator.enabled = true;
            proceduralWasEnabled = true;
            hasProceduralState = false;
        }

        private static float Smooth(float value, float start, float end)
        {
            if (end <= start) return value >= end ? 1f : 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((value - start) / (end - start)));
        }
    }
}
