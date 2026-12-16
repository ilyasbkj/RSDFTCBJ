using System.Collections.Generic;
using Perretes.Movement;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.AnimationSystem
{
    /// <summary>
    /// Animador Procedural + Inverse Kinematics (Two-Bone IK) para perros luchadores 2.5D.
    ///
    /// Mejoras biomecanicas caninas incluidas:
    ///   - Bloqueo estricto al suelo en Idle y apoyo (las patas delanteras y traseras nunca
    ///     se despegan del suelo al respirar, garantizando reserva real de flexion en rodillas/codos).
    ///   - Articulacion real de pies/zarpas (muneca delantera y corvejon trasero): impulso de dedos
    ///     al empujar atras (toe-off), recogida/plegado de la zarpa en el aire (carpal fold) y
    ///     apertura suave hacia adelante antes de apoyar.
    ///   - Estabilizacion natural de cuello, cabeza y mandibula al caminar y galopar (correr).
    ///   - Capa aditiva universal de MORDISCO (TriggerProceduralBite) que funciona estando quieto,
    ///     caminando, corriendo o en el aire para cualquier raza de perro.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class DogProceduralAnimator25D : MonoBehaviour
    {
        private struct BoneRestState
        {
            public Transform Bone;
            public Vector3 LocalPos;
            public Quaternion LocalRot;
            public Vector3 LocalScale;
        }

        private class FootIKTracker
        {
            public DogLegLimbRefs Limb;
            public bool IsFrontLeg;
            public bool IsLeftLeg;
            public Vector3 RestRootLocalPawPos;
            public Quaternion RestRootSpacePawRot;
            public float TotalBoneLength;       // Longitud real Hombro->Codo + Codo->Muneca de este perro
            public float PawHeightFromGround;   // Longitud aproximada Muneca/Corvejon -> Almohadillas
            public float PhaseOffset;
            public Vector3 PlantedGroundWorld;
            public bool WasSwingLastFrame;
            public float CurrentLiftY;
            public float CurrentPawPitchDeg;
        }

        [Header("Referencias")]
        public DogFighterMovement25D Movement;
        public DogRigBinder RigBinder;
        [Tooltip("Transform de la malla/modelo hijo para aplicar Squash & Stretch sin deformar el CharacterController.")]
        public Transform ModelScaleTarget;

        [Header("Mezcla Global (Hibrido con Habilidades Manuales)")]
        [Range(0f, 1f)]
        [Tooltip("1 = 100% Locomocion Procedural + IK. Bajar a 0 suavemente cuando se ejecute un AnimationClip completo.")]
        public float LocomotionWeight = 1f;

        [Header("Estilo Caricaturesco (Juice)")]
        [Range(0f, 2f)]
        [Tooltip("0 = Perro realista | 1 = Equilibrio natural + expresivo | 1.6+ = Muy cartoon.")]
        public float CartoonExaggeration = 1.0f;
        public float MaxSquashStretch = 0.14f;

        [Header("Velocidad y Zancada de las Patas (IK)")]
        [Range(0.2f, 2.5f)]
        [Tooltip("Multiplicador directo de velocidad de las patas al caminar y correr.")]
        public float LegSpeedMultiplier = 1.0f;
        [Tooltip("Ciclos completos de paso por segundo al caminar a velocidad maxima.")]
        public float WalkCyclesPerSecond = 1.85f;
        [Tooltip("Ciclos completos de galope por segundo al correr (Dash).")]
        public float DashCyclesPerSecond = 3.05f;
        [Tooltip("Amplitud de zancada al caminar (escala automaticamente con el largo de pata de cada raza).")]
        public float WalkStepReach = 0.16f;
        public float DashStepReach = 0.24f;
        [Tooltip("Altura de elevacion de la pata (escala automaticamente con cada perro).")]
        public float StepClearanceHeight = 0.10f;
        public float DashStepClearanceHeight = 0.16f;

        [Header("Articulacion de Pies / Zarpas")]
        [Range(0f, 90f)]
        [Tooltip("Grados que se recoge/dobla la zarpa hacia atras en el aire al avanzar la pata.")]
        public float FrontPawFoldAngle = 64f;
        [Range(0f, 90f)]
        public float BackPawFoldAngle = 46f;
        [Range(0f, 60f)]
        [Tooltip("Grados de empuje de dedos (heel-off) al final de la pisada.")]
        public float PawPushOffAngle = 34f;

        public enum LiveAnimPreviewMode { None = 0, Walk = 1, Dash = 2, EarFlight = 3 }
        [System.NonSerialized] public LiveAnimPreviewMode LivePreviewMode = LiveAnimPreviewMode.None;

        private readonly List<BoneRestState> allRestBones = new List<BoneRestState>();
        private readonly FootIKTracker[] feet = new FootIKTracker[4];

        private Vector3 baseModelScale = Vector3.one;
        private float dogScaleRef = 0.73f;
        private float avgLegLength = 0.24f;

        // Relojes y resortes de locomocion
        private float idleTime;
        private float gaitCycle;
        private float smoothedSpeedRatio;
        private float smoothedDashBlend;
        private float smoothedAccelTilt;

        // Timers de salto / aterrizaje
        private float jumpLaunchTimer;
        private float doubleJumpTimer;
        private float landingSquashSpring;
        private float landingSquashVel;
        private float currentScaleY = 1f;
        private float scaleYVel;
        private float prevVelX;
        private float lastAirborneVelY;

        // Estado de la capa aditiva universal de MORDISCO (funciona quieto, caminando, corriendo o en el aire)
        private bool biteActive;
        private float biteElapsed;
        private float biteStartup = 0.09f;
        private float biteActiveDur = 0.13f;
        private float biteRecovery = 0.16f;
        private int biteRollSide = 1;

        // Estado de animacion comica de NORDIN (mirar a camara y esconderse tras el juguetito plano)
        private bool nordinHideActive;
        private float nordinHideElapsed;
        private float nordinHideStartup = 0.35f;
        private float nordinHideActiveDur = 0.55f;
        private float nordinHideRecovery = 0.25f;
        private Transform cachedToyHideProp;
        private bool toyHidePropSearched;

        // Estado de animacion Easter-Egg de MODELO_PRUEBARIG ("Error 404: T-Pose Glitch")
        private bool debugGlitchActive;
        private float debugGlitchElapsed;
        private float debugGlitchStartup = 0.22f;
        private float debugGlitchActiveDur = 0.28f;
        private float debugGlitchRecovery = 0.22f;

        // Estado de animacion de NORDIN abriendo su cofre de curacion
        private bool chestOpenActive;
        private float chestOpenElapsed;
        private float chestOpenStartup = 0.32f;
        private float chestOpenActiveDur = 0.35f;
        private float chestOpenRecovery = 0.28f;

        // Suavizado secundario (Follow-Through)
        private float smoothedEarFlapDeg;
        private float smoothedEarPitchDeg;
        private float smoothedTailLiftDeg;
        private float smoothedGroundPinDrop;
        private float groundPinDropVel;
        private float smoothedStrideCrouch;
        private float smoothedStanceDrop;
        private float smoothedPawPitch0, smoothedPawPitch1, smoothedPawPitch2, smoothedPawPitch3;

        // Estado continuo de vuelo canino (salto -> apice -> caida -> recepcion sin cortes)
        private float smoothedAirArc;
        private float smoothedAirBodyPitchDeg;
        private float smoothedLandingProximity;
        private bool wasGroundedLastFrame = true;
        private bool hasLastSolvedLegs;
        private readonly Vector3[] lastSolvedAnkleWorld = new Vector3[4];
        private readonly Vector3[] lastSolvedHipToAnkle = new Vector3[4];
        private readonly Vector3[] smoothedAirHipToPaw = new Vector3[4];
        private bool initialized;

        /// <summary>
        /// Dispara la animacion comica de Nordin: mira a camara, levanta la pata delantera sujetando
        /// el plano "Prop_JuguetitoEscondite" delante de la cara intentando esconderse y luego vuelve a 4 patas.
        /// </summary>
        public void TriggerNordinHideAnimation(float startup = 0.35f, float activeDuration = 0.55f, float recovery = 0.25f)
        {
            nordinHideActive = true;
            nordinHideElapsed = 0f;
            nordinHideStartup = Mathf.Max(0.08f, startup);
            nordinHideActiveDur = Mathf.Max(0.15f, activeDuration);
            nordinHideRecovery = Mathf.Max(0.08f, recovery);
        }

        /// <summary>
        /// Dispara la animacion Easter-Egg de Modelo_PruebaRig: levita ligeramente, se queda en T-Pose rigida
        /// de depuracion con temblor glitch y cabeza girada 90 grados antes de soltar la onda "Error 404".
        /// </summary>
        public void TriggerDebugGlitchAnimation(float startup = 0.22f, float activeDuration = 0.28f, float recovery = 0.22f)
        {
            debugGlitchActive = true;
            debugGlitchElapsed = 0f;
            debugGlitchStartup = Mathf.Max(0.06f, startup);
            debugGlitchActiveDur = Mathf.Max(0.10f, activeDuration);
            debugGlitchRecovery = Mathf.Max(0.06f, recovery);
        }

        /// <summary>
        /// Anima a Nordin inclinándose hacia el cofre, moviendo la cola ilusionado y levantando la pata
        /// delantera para abrir la tapa del cofre.
        /// </summary>
        public void TriggerNordinChestOpenAnimation(float startup = 0.32f, float activeDuration = 0.35f, float recovery = 0.28f)
        {
            chestOpenActive = true;
            chestOpenElapsed = 0f;
            chestOpenStartup = Mathf.Max(0.10f, startup);
            chestOpenActiveDur = Mathf.Max(0.12f, activeDuration);
            chestOpenRecovery = Mathf.Max(0.10f, recovery);
        }

        private Transform FindToyHideProp()
        {
            if (toyHidePropSearched) return cachedToyHideProp;
            toyHidePropSearched = true;
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "Prop_JuguetitoEscondite")
                {
                    cachedToyHideProp = all[i];
                    break;
                }
            }
            return cachedToyHideProp;
        }

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            if (Movement != null)
            {
                Movement.OnGroundJump -= HandleGroundJump;
                Movement.OnGroundJump += HandleGroundJump;
                Movement.OnDoubleJump -= HandleDoubleJump;
                Movement.OnDoubleJump += HandleDoubleJump;
                Movement.OnLanded -= HandleLanded;
                Movement.OnLanded += HandleLanded;
            }
        }

        private void OnDisable()
        {
            if (Movement != null)
            {
                Movement.OnGroundJump -= HandleGroundJump;
                Movement.OnDoubleJump -= HandleDoubleJump;
                Movement.OnLanded -= HandleLanded;
            }
        }

        /// <summary>
        /// Dispara la animacion aditiva universal de Mordisco (anticipa abriendo fauces,
        /// lanza cuello/cabeza adelante cerrando mandibula de golpe y recupera suavemente),
        /// permitiendo morder mientras caminas, corres o saltas.
        /// </summary>
        public void TriggerProceduralBite(float startup = 0.09f, float active = 0.13f, float recovery = 0.16f)
        {
            biteStartup = Mathf.Max(0.03f, startup);
            biteActiveDur = Mathf.Max(0.04f, active);
            biteRecovery = Mathf.Max(0.05f, recovery);
            biteElapsed = 0f;
            biteActive = true;
            biteRollSide = -biteRollSide; // Alterna ligera inclinacion canina izq/der en cada mordisco
        }

        private readonly HashSet<Transform> clipBoneMask = new HashSet<Transform>();

        /// <summary>
        /// Define que huesos estan siendo controlados actualmente por un AnimationClip manual
        /// para que el animador procedural NO los sobrescriba y siga animando el resto del cuerpo.
        /// </summary>
        public void SetClipBoneMask(IEnumerable<Transform> maskedBones)
        {
            clipBoneMask.Clear();
            if (maskedBones == null) return;
            foreach (Transform t in maskedBones)
            {
                if (t != null) clipBoneMask.Add(t);
            }
        }

        public void ClearClipBoneMask()
        {
            clipBoneMask.Clear();
        }

        private bool IsBoneMaskedByClip(Transform bone)
        {
            return bone != null && clipBoneMask.Count > 0 && clipBoneMask.Contains(bone);
        }

        private bool IsLegMaskedByClip(FootIKTracker f)
        {
            if (f == null || clipBoneMask.Count == 0) return false;
            return IsBoneMaskedByClip(f.Limb.UpperLeg)
                || IsBoneMaskedByClip(f.Limb.LowerLeg)
                || IsBoneMaskedByClip(f.Limb.Paw);
        }

        public void InitializeIfNeeded()
        {
            if (initialized) return;

            if (Movement == null) Movement = GetComponent<DogFighterMovement25D>();
            if (RigBinder == null) RigBinder = GetComponentInChildren<DogRigBinder>();
            if (RigBinder == null) return;

            RigBinder.AutoBind();

            if (ModelScaleTarget == null)
            {
                Transform childModel = transform.Find("Modelo_PruebaRig");
                ModelScaleTarget = childModel != null ? childModel : (RigBinder.Root != null ? RigBinder.Root.parent : null);
            }
            if (ModelScaleTarget != null)
            {
                baseModelScale = ModelScaleTarget.localScale;
            }

            CaptureBindPose();
            SetupFootTrackers();
            initialized = true;
        }

        private void CaptureBindPose()
        {
            allRestBones.Clear();
            RegisterRestBone(RigBinder.Root);
            RegisterRestBone(RigBinder.Pelvis);
            RegisterRestBone(RigBinder.Spine01);
            RegisterRestBone(RigBinder.Spine02);
            RegisterRestBone(RigBinder.Chest);
            RegisterRestBone(RigBinder.Neck);
            RegisterRestBone(RigBinder.Head);
            RegisterRestBone(RigBinder.Jaw);
            RegisterRestBone(RigBinder.EarL);
            RegisterRestBone(RigBinder.EarMidL);
            RegisterRestBone(RigBinder.EarTipL);
            RegisterRestBone(RigBinder.EarR);
            RegisterRestBone(RigBinder.EarMidR);
            RegisterRestBone(RigBinder.EarTipR);
            RegisterRestBone(RigBinder.Tail01);
            RegisterRestBone(RigBinder.Tail02);

            RegisterLegRestBones(RigBinder.FrontLegL);
            RegisterLegRestBones(RigBinder.FrontLegR);
            RegisterLegRestBones(RigBinder.BackLegL);
            RegisterLegRestBones(RigBinder.BackLegR);

            if (RigBinder.Pelvis != null)
            {
                Vector3 pelvisRel = transform.InverseTransformPoint(RigBinder.Pelvis.position);
                dogScaleRef = Mathf.Max(0.25f, pelvisRel.y * 1.55f);
            }
        }

        private void RegisterLegRestBones(DogLegLimbRefs limb)
        {
            RegisterRestBone(limb.UpperLeg);
            RegisterRestBone(limb.LowerLeg);
            RegisterRestBone(limb.Paw);
        }

        private void RegisterRestBone(Transform b)
        {
            if (b == null) return;
            allRestBones.Add(new BoneRestState
            {
                Bone = b,
                LocalPos = b.localPosition,
                LocalRot = b.localRotation,
                LocalScale = b.localScale
            });
        }

        private void SetupFootTrackers()
        {
            feet[0] = CreateTracker(RigBinder.FrontLegL, true, true, 0.00f);
            feet[1] = CreateTracker(RigBinder.FrontLegR, true, false, 0.50f);
            feet[2] = CreateTracker(RigBinder.BackLegL, false, true, 0.54f);
            feet[3] = CreateTracker(RigBinder.BackLegR, false, false, 0.04f);

            float sumLen = 0f;
            int validCount = 0;
            for (int i = 0; i < feet.Length; i++)
            {
                if (feet[i] != null && feet[i].TotalBoneLength > 0.01f)
                {
                    sumLen += feet[i].TotalBoneLength;
                    validCount++;
                }
            }
            if (validCount > 0)
            {
                avgLegLength = sumLen / validCount;
            }
        }

        private FootIKTracker CreateTracker(DogLegLimbRefs limb, bool isFront, bool isLeft, float phaseOffset)
        {
            var tracker = new FootIKTracker
            {
                Limb = limb,
                IsFrontLeg = isFront,
                IsLeftLeg = isLeft,
                PhaseOffset = phaseOffset,
                TotalBoneLength = 0.22f,
                PawHeightFromGround = 0.06f
            };

            if (limb.IsValid)
            {
                float l1 = Vector3.Distance(limb.UpperLeg.position, limb.LowerLeg.position);
                float l2 = Vector3.Distance(limb.LowerLeg.position, limb.Paw.position);
                tracker.TotalBoneLength = Mathf.Max(0.05f, l1 + l2);

                tracker.RestRootLocalPawPos = transform.InverseTransformPoint(limb.Paw.position);
                tracker.RestRootSpacePawRot = Quaternion.Inverse(transform.rotation) * limb.Paw.rotation;
                // Altura real en metros mundo sobre los pies (funciona igual si el perro esta escalado ej. 1.18x)
                tracker.PawHeightFromGround = Mathf.Max(0.02f, limb.Paw.position.y - transform.position.y);

                Vector3 worldPaw = limb.Paw.position;
                tracker.PlantedGroundWorld = new Vector3(worldPaw.x, transform.position.y, worldPaw.z);
            }
            return tracker;
        }

        private void HandleGroundJump()
        {
            jumpLaunchTimer = 0.19f;
            scaleYVel = 1.15f * Mathf.Clamp(CartoonExaggeration, 0.5f, 1.3f);
        }

        private void HandleDoubleJump()
        {
            doubleJumpTimer = 0.32f;
            scaleYVel = 1.35f * Mathf.Clamp(CartoonExaggeration, 0.5f, 1.3f);
        }

        private void HandleLanded()
        {
            // Ignorar micro-baches del terreno que no sean un salto/caida real
            if (Mathf.Abs(lastAirborneVelY) < 3.2f) return;

            float impactFactor = Mathf.Clamp01(Mathf.Abs(lastAirborneVelY) / 14f);
            float squashImpulse = Mathf.Lerp(0.38f, 0.88f, impactFactor) * Mathf.Clamp(CartoonExaggeration, 0.6f, 1.35f);

            landingSquashVel = -1.55f * squashImpulse;
            scaleYVel = -1.35f * squashImpulse;

            for (int i = 0; i < feet.Length; i++)
            {
                FootIKTracker f = feet[i];
                if (f == null || !f.Limb.IsValid) continue;

                Vector3 ideal = GetIdealGroundSpotWorld(f, 0f);
                if (hasLastSolvedLegs)
                {
                    // Plantar cada zarpa justo donde apoyo al aterrizar (sin teletransportarla hacia atras)
                    float maxReach = f.TotalBoneLength * 0.34f;
                    float clampedX = Mathf.Clamp(lastSolvedAnkleWorld[i].x, ideal.x - maxReach, ideal.x + maxReach);
                    f.PlantedGroundWorld = new Vector3(clampedX, transform.position.y, ideal.z);
                }
                else
                {
                    f.PlantedGroundWorld = ideal;
                }
                f.WasSwingLastFrame = false;
                f.CurrentLiftY = 0f;
            }
        }

        private void LateUpdate()
        {
            if (!initialized) InitializeIfNeeded();
            if (!initialized || LocomotionWeight <= 0.0001f) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            RestoreBasePose(LocomotionWeight);

            Vector2 vel = Movement != null ? Movement.Velocity : Vector2.zero;
            bool grounded = Movement == null || Movement.IsGroundedForAnimation;
            bool dashing = Movement != null && Movement.IsDashing;
            bool crouching = Movement != null && Movement.IsCrouching;
            bool fastFalling = Movement != null && Movement.IsFastFalling;

            if (LivePreviewMode != LiveAnimPreviewMode.None)
            {
                int sign = Movement != null ? Movement.CurrentFacingSign : 1;
                if (LivePreviewMode == LiveAnimPreviewMode.Walk)
                {
                    grounded = true;
                    dashing = false;
                    crouching = false;
                    fastFalling = false;
                    vel = new Vector2(sign * (Movement != null ? Movement.WalkSpeed : 5.2f), 0f);
                }
                else if (LivePreviewMode == LiveAnimPreviewMode.Dash)
                {
                    grounded = true;
                    dashing = true;
                    crouching = false;
                    fastFalling = false;
                    vel = new Vector2(sign * (Movement != null ? Movement.DashRunSpeed : 8.6f), 0f);
                }
                else if (LivePreviewMode == LiveAnimPreviewMode.EarFlight)
                {
                    grounded = false;
                    dashing = false;
                    crouching = false;
                    fastFalling = false;
                    vel = new Vector2(sign * 2.4f, 0.2f);
                }
            }

            if (!grounded)
            {
                lastAirborneVelY = vel.y;
                if (wasGroundedLastFrame && hasLastSolvedLegs)
                {
                    // Continuidad exacta al despegar desde cualquier fotograma de carrera o reposo
                    for (int i = 0; i < 4; i++)
                    {
                        smoothedAirHipToPaw[i] = lastSolvedHipToAnkle[i];
                    }
                }
            }
            wasGroundedLastFrame = grounded;

            // Arco vertical continuo [-1.15 .. +1.15] y sensor de cercania al suelo para preparar las patas al aterrizar
            float targetAirArc = grounded ? 0f : Mathf.Clamp(vel.y / 11.5f, -1.15f, 1.15f);
            smoothedAirArc = Mathf.Lerp(smoothedAirArc, targetAirArc, dt * 13f);

            float targetProximity = 0f;
            if (!grounded && vel.y < 1.0f)
            {
                float probeDist = Mathf.Max(0.35f, avgLegLength * 2.6f);
                Vector3 probeOrigin = transform.position + Vector3.up * 0.12f;
                if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit hitInfo, probeDist + 0.12f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float h = Mathf.Max(0f, hitInfo.distance - 0.12f);
                    targetProximity = 1f - Mathf.Clamp01(h / probeDist);
                    targetProximity = targetProximity * targetProximity * (3f - 2f * targetProximity);
                }
            }
            smoothedLandingProximity = Mathf.Lerp(smoothedLandingProximity, targetProximity, dt * 16f);

            idleTime += dt;
            if (jumpLaunchTimer > 0f) jumpLaunchTimer = Mathf.Max(0f, jumpLaunchTimer - dt);
            if (doubleJumpTimer > 0f) doubleJumpTimer = Mathf.Max(0f, doubleJumpTimer - dt);

            if (biteActive)
            {
                biteElapsed += dt;
                if (biteElapsed >= (biteStartup + biteActiveDur + biteRecovery))
                {
                    biteActive = false;
                }
            }

            float absVx = Mathf.Abs(vel.x);
            float walkRef = Movement != null ? Mathf.Max(0.5f, Movement.WalkSpeed) : 5.2f;
            float dashRef = Movement != null ? Mathf.Max(1f, Movement.DashRunSpeed) : 8.6f;

            float targetSpeedRatio = grounded ? Mathf.Clamp01(absVx / dashRef) : 0f;
            smoothedSpeedRatio = Mathf.MoveTowards(smoothedSpeedRatio, targetSpeedRatio, dt * 6.5f);
            smoothedDashBlend = Mathf.MoveTowards(smoothedDashBlend, (grounded && dashing && absVx > 0.5f) ? 1f : 0f, dt * 7.0f);

            float accelX = (vel.x - prevVelX) / Mathf.Max(dt, 0.001f);
            prevVelX = vel.x;
            float signedForwardAccel = accelX * (Movement != null ? Movement.CurrentFacingSign : 1f);
            smoothedAccelTilt = Mathf.Lerp(smoothedAccelTilt, Mathf.Clamp(signedForwardAccel * 0.20f, -8f, 8f), dt * 10f);

            // Avanzar reloj de pasos con cadencia natural
            if (grounded && absVx > 0.08f && !crouching)
            {
                float walkHz = WalkCyclesPerSecond * Mathf.Clamp(absVx / walkRef, 0.28f, 1.15f);
                float dashHz = DashCyclesPerSecond * Mathf.Clamp(absVx / dashRef, 0.45f, 1.25f);
                float cyclesPerSec = Mathf.Lerp(walkHz, dashHz, smoothedDashBlend) * LegSpeedMultiplier;
                gaitCycle = Mathf.Repeat(gaitCycle + cyclesPerSec * dt, 1f);
            }

            UpdateLandingSpring(dt);
            UpdateCartoonSquashAndStretch(dt, grounded, crouching, fastFalling, vel.y);

            // 1. Calcular primero donde estaran las 4 patas este frame (para saber cuales estan plantadas en el suelo)
            ComputeFourLegsTargets(dt, vel, grounded, crouching, fastFalling, out Vector3[] ankleTargets, out float[] pawPitches, out bool[] isFootPlanted);

            // 2. Animar Torso, Cuello, Cabeza, Mandibula, Orejas, Cola + Capa Aditiva de Mordisco
            AnimateTorsoHeadTailEarsAndBite(dt, vel, grounded, crouching, fastFalling);

            // 3. GARANTIA ANTI-FLOTACION (en suelo) o POSICIONAMIENTO ATLETICO DE PATAS DESDE HOMBROS/CADERAS (en el aire)
            if (grounded)
            {
                bool isMovingHoriz = Mathf.Abs(vel.x) > 0.12f && !crouching;
                EnforcePlantedPawsGroundLock(dt, ankleTargets, isFootPlanted, isMovingHoriz);
            }
            else
            {
                smoothedGroundPinDrop = Mathf.SmoothDamp(smoothedGroundPinDrop, 0f, ref groundPinDropVel, 0.12f);
                ComputeAirborneLegTargetsFromHips(dt, vel, fastFalling, ankleTargets, pawPitches);
            }

            // 4. Resolver Two-Bone IK y articulacion real de munecas/corvejones/zarpas
            SolveFourLegsIK(dt, ankleTargets, pawPitches);

            // 5. Animacion comica de escondite de Nordin (mirar a camara + plano juguetito delante de la cara)
            if (nordinHideActive)
            {
                ApplyNordinToyHideOverlay(dt);
            }

            // 6. Animacion Easter-Egg de Modelo_PruebaRig (T-Pose glitch de depuracion)
            if (debugGlitchActive)
            {
                ApplyDebugGlitchOverlay(dt);
            }

            // 7. Animacion de Nordin abriendo su cofre de curacion
            if (chestOpenActive)
            {
                ApplyNordinChestOpenOverlay(dt);
            }

            // 8. Animacion cartoon de vuelo con aleteo de orejas (Ilyas - 3 tramos articulados)
            if ((Movement != null && Movement.IsEarFlying) || LivePreviewMode == LiveAnimPreviewMode.EarFlight)
            {
                ApplyEarFlapFlightOverlay(dt);
            }

            // 9. Animacion cartoon de curacion disparando caca hacia atras (Ilias)
            if (poopHealActive)
            {
                ApplyPoopBackHealOverlay(dt);
            }
        }

        private bool poopHealActive;
        private float poopHealElapsed;
        private float poopHealStartup = 0.42f;
        private float poopHealActiveDur = 0.20f;
        private float poopHealRecovery = 0.34f;

        public void TriggerPoopBackHeal(float startup, float activeDur, float recovery)
        {
            poopHealActive = true;
            poopHealElapsed = 0f;
            poopHealStartup = Mathf.Max(0.15f, startup);
            poopHealActiveDur = Mathf.Max(0.10f, activeDur);
            poopHealRecovery = Mathf.Max(0.15f, recovery);
        }

        private void ApplyPoopBackHealOverlay(float dt)
        {
            poopHealElapsed += dt;
            float total = poopHealStartup + poopHealActiveDur + poopHealRecovery;
            if (poopHealElapsed >= total)
            {
                poopHealActive = false;
                return;
            }

            float w = LocomotionWeight;
            if (w <= 0.01f) return;

            Vector3 rootFwd = transform.forward;
            Vector3 rootRight = transform.right;
            Vector3 rootUp = transform.up;

            float strainBlend = 0f;   // 0..1 haciendo fuerza apuntando el culete hacia atras
            float recoilKick = 0f;    // 0..1 retroceso hacia adelante al disparar la caca
            float happyWag = 0f;      // 0..1 alivio feliz al terminar

            if (poopHealElapsed < poopHealStartup)
            {
                float u = poopHealElapsed / poopHealStartup;
                strainBlend = Mathf.SmoothStep(0f, 1f, u);
            }
            else if (poopHealElapsed < poopHealStartup + poopHealActiveDur)
            {
                float u = (poopHealElapsed - poopHealStartup) / poopHealActiveDur;
                strainBlend = 1f - u * 0.55f;
                recoilKick = Mathf.Sin(u * Mathf.PI);
            }
            else
            {
                float u = (poopHealElapsed - poopHealStartup - poopHealActiveDur) / poopHealRecovery;
                strainBlend = (1f - Mathf.SmoothStep(0f, 1f, u)) * 0.45f;
                happyWag = Mathf.Sin(u * Mathf.PI);
            }

            // Ligero temblor comico de esfuerzo justo antes de disparar
            float tremor = strainBlend * (1f - recoilKick) * Mathf.Sin(poopHealElapsed * 56f);

            // Pelvis: se inclina levantando el culete en horizontal hacia atras (NO al suelo!) + retroceso hacia delante al disparar
            if (RigBinder.Pelvis != null && !IsBoneMaskedByClip(RigBinder.Pelvis))
            {
                Vector3 shift = rootUp * (-0.045f * strainBlend + 0.035f * recoilKick)
                              + rootFwd * (0.095f * recoilKick)
                              + rootRight * (tremor * 0.009f);
                RigBinder.Pelvis.position += shift * w;
                // Rotacion positiva en right levanta la parte trasera / baja el pecho (apuntando el culete atras!)
                RotateWorldAxis(RigBinder.Pelvis, rootRight, (24f * strainBlend - 14f * recoilKick) * w);
            }

            // Columna arqueada haciendo fuerza y luego estirandose al disparar
            if (RigBinder.Spine01 != null && !IsBoneMaskedByClip(RigBinder.Spine01))
            {
                RotateWorldAxis(RigBinder.Spine01, rootRight, (-18f * strainBlend + 12f * recoilKick) * w);
            }
            if (RigBinder.Spine02 != null && !IsBoneMaskedByClip(RigBinder.Spine02))
            {
                RotateWorldAxis(RigBinder.Spine02, rootRight, (-14f * strainBlend + 8f * recoilKick) * w);
            }
            if (RigBinder.Chest != null && !IsBoneMaskedByClip(RigBinder.Chest))
            {
                RotateWorldAxis(RigBinder.Chest, rootRight, (10f * strainBlend - 8f * recoilKick) * w);
            }

            // Cabeza apretando con esfuerzo y luego levantandose aliviada
            if (RigBinder.Head != null && !IsBoneMaskedByClip(RigBinder.Head))
            {
                RotateWorldAxis(RigBinder.Head, rootRight, (16f * strainBlend - 22f * recoilKick) * w);
                RotateWorldAxis(RigBinder.Head, rootFwd, tremor * 6f * w);
            }
            if (RigBinder.Jaw != null && !IsBoneMaskedByClip(RigBinder.Jaw))
            {
                RotateWorldAxis(RigBinder.Jaw, rootRight, (24f * recoilKick + 8f * happyWag) * w);
            }

            // Colita bien arriba dejando paso libre al disparo trasero, y luego sacudiendose feliz!
            if (RigBinder.Tail01 != null && !IsBoneMaskedByClip(RigBinder.Tail01))
            {
                RotateWorldAxis(RigBinder.Tail01, rootRight, (68f * strainBlend + 32f * recoilKick) * w);
                RotateWorldAxis(RigBinder.Tail01, rootUp, (Mathf.Sin(poopHealElapsed * 32f) * (10f * strainBlend + 48f * happyWag)) * w);
            }
            if (RigBinder.Tail02 != null && !IsBoneMaskedByClip(RigBinder.Tail02))
            {
                RotateWorldAxis(RigBinder.Tail02, rootRight, (26f * strainBlend) * w);
                RotateWorldAxis(RigBinder.Tail02, rootUp, (Mathf.Sin(poopHealElapsed * 32f - 0.5f) * 52f * happyWag) * w);
            }

            // Orejas tensas hacia los lados al hacer fuerza y echandose atras en el retroceso
            float earTense = (28f * strainBlend + 42f * recoilKick) * w;
            if (RigBinder.EarL != null) RotateWorldAxis(RigBinder.EarL, rootFwd, -earTense);
            if (RigBinder.EarMidL != null) RotateWorldAxis(RigBinder.EarMidL, rootFwd, -earTense * 0.7f);
            if (RigBinder.EarTipL != null) RotateWorldAxis(RigBinder.EarTipL, rootFwd, -earTense * 0.6f);
            if (RigBinder.EarR != null) RotateWorldAxis(RigBinder.EarR, rootFwd, earTense);
            if (RigBinder.EarMidR != null) RotateWorldAxis(RigBinder.EarMidR, rootFwd, earTense * 0.7f);
            if (RigBinder.EarTipR != null) RotateWorldAxis(RigBinder.EarTipR, rootFwd, earTense * 0.6f);

            // Squash & Stretch cartoon en el momento del disparo
            if (ModelScaleTarget != null)
            {
                float sx = 1f + 0.10f * strainBlend - 0.12f * recoilKick;
                float sy = 1f - 0.08f * strainBlend + 0.14f * recoilKick;
                ModelScaleTarget.localScale = new Vector3(
                    baseModelScale.x * sx,
                    baseModelScale.y * sy,
                    baseModelScale.z * (1f + 0.14f * recoilKick));
            }
        }

        private float earFlightAnimTime;

        private void ApplyEarFlapFlightOverlay(float dt)
        {
            earFlightAnimTime += dt;
            float w = LocomotionWeight;
            if (w <= 0.01f) return;

            float ex = Mathf.Clamp(CartoonExaggeration, 0.75f, 1.8f);
            Vector2 vel = Movement != null ? Movement.Velocity : Vector2.zero;
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;
            float forwardSpeed = Mathf.Clamp((vel.x * facing) / 6.5f, -1f, 1f);

            // Frecuencia de aleteo cartoon energico (~3.4 batidos/seg)
            float phase = earFlightAnimTime * 21.4f;

            // Curva muy cartoon (estilo Dumbo / Looney Tunes):
            // subida amplia por encima de la cabeza + golpe rapido y elastico hacia abajo
            float rawSin = Mathf.Sin(phase);
            float powerFlap = rawSin + 0.32f * Mathf.Sin(phase * 2f - 0.55f);
            float midWave = Mathf.Sin(phase - 0.78f) + 0.24f * Mathf.Sin((phase - 0.78f) * 2f);
            float tipWave = Mathf.Sin(phase - 1.48f) + 0.16f * Mathf.Sin((phase - 1.48f) * 2f);

            // Amplitudes amplias y elasticas en los 3 tramos de cada oreja
            float baseFlapDeg = (24f + powerFlap * 68f) * ex * w;
            float midFlapDeg = (midWave * 62f) * ex * w;
            float tipFlapDeg = (tipWave * 74f) * ex * w;

            // Barrido adelante-atras para dar volumen 3D de ala de dibujos animados
            float sweepPitchDeg = Mathf.Cos(phase) * 24f * ex * w;
            float earTwistDeg = Mathf.Sin(phase - 0.4f) * 16f * ex * w;

            Vector3 rootFwd = transform.forward;
            Vector3 rootRight = transform.right;
            Vector3 rootUp = transform.up;

            // Oreja Izquierda (3 tramos conectados con efecto latigo cartoon)
            if (RigBinder.EarL != null && !IsBoneMaskedByClip(RigBinder.EarL))
            {
                RotateWorldAxis(RigBinder.EarL, rootFwd, -baseFlapDeg);
                RotateWorldAxis(RigBinder.EarL, rootRight, sweepPitchDeg * 0.7f);
                RotateWorldAxis(RigBinder.EarL, rootUp, earTwistDeg);
            }
            if (RigBinder.EarMidL != null && !IsBoneMaskedByClip(RigBinder.EarMidL))
            {
                RotateWorldAxis(RigBinder.EarMidL, rootFwd, -midFlapDeg);
                RotateWorldAxis(RigBinder.EarMidL, rootRight, sweepPitchDeg * 0.5f);
            }
            if (RigBinder.EarTipL != null && !IsBoneMaskedByClip(RigBinder.EarTipL))
            {
                RotateWorldAxis(RigBinder.EarTipL, rootFwd, -tipFlapDeg);
                RotateWorldAxis(RigBinder.EarTipL, rootRight, sweepPitchDeg * 0.4f);
            }

            // Oreja Derecha (espejada)
            if (RigBinder.EarR != null && !IsBoneMaskedByClip(RigBinder.EarR))
            {
                RotateWorldAxis(RigBinder.EarR, rootFwd, baseFlapDeg);
                RotateWorldAxis(RigBinder.EarR, rootRight, sweepPitchDeg * 0.7f);
                RotateWorldAxis(RigBinder.EarR, rootUp, -earTwistDeg);
            }
            if (RigBinder.EarMidR != null && !IsBoneMaskedByClip(RigBinder.EarMidR))
            {
                RotateWorldAxis(RigBinder.EarMidR, rootFwd, midFlapDeg);
                RotateWorldAxis(RigBinder.EarMidR, rootRight, sweepPitchDeg * 0.5f);
            }
            if (RigBinder.EarTipR != null && !IsBoneMaskedByClip(RigBinder.EarTipR))
            {
                RotateWorldAxis(RigBinder.EarTipR, rootFwd, tipFlapDeg);
                RotateWorldAxis(RigBinder.EarTipR, rootRight, sweepPitchDeg * 0.4f);
            }

            // Squash & Stretch cartoon en el cuerpo sincronizado con cada batido de orejas
            float bodyBob = Mathf.Sin(phase - 0.68f);
            if (ModelScaleTarget != null)
            {
                float stretchY = 1f + (-bodyBob) * 0.10f * ex * w;
                float squashXZ = 1f / Mathf.Sqrt(Mathf.Max(0.75f, stretchY));
                ModelScaleTarget.localScale = new Vector3(
                    baseModelScale.x * squashXZ,
                    baseModelScale.y * stretchY,
                    baseModelScale.z * squashXZ
                );
            }

            // Cuerpo arqueandose como un superperro/avioncito cartoon + inclinacion al avanzar
            float diveTilt = forwardSpeed * 18f;
            float archWave = bodyBob * 11f * ex;
            if (RigBinder.Pelvis != null && !IsBoneMaskedByClip(RigBinder.Pelvis))
            {
                RigBinder.Pelvis.position += rootUp * (bodyBob * 0.055f * ex * w);
                RotateWorldAxis(RigBinder.Pelvis, rootRight, (-10f + diveTilt + archWave) * w);
                RotateWorldAxis(RigBinder.Pelvis, rootFwd, Mathf.Sin(phase * 0.5f) * 6f * w);
            }
            if (RigBinder.Spine01 != null && !IsBoneMaskedByClip(RigBinder.Spine01))
            {
                RotateWorldAxis(RigBinder.Spine01, rootRight, (-archWave * 0.7f) * w);
            }
            if (RigBinder.Spine02 != null && !IsBoneMaskedByClip(RigBinder.Spine02))
            {
                RotateWorldAxis(RigBinder.Spine02, rootRight, (-archWave * 0.6f) * w);
            }
            if (RigBinder.Chest != null && !IsBoneMaskedByClip(RigBinder.Chest))
            {
                RotateWorldAxis(RigBinder.Chest, rootRight, (10f - archWave * 0.5f) * w);
            }
            if (RigBinder.Neck != null && !IsBoneMaskedByClip(RigBinder.Neck))
            {
                RotateWorldAxis(RigBinder.Neck, rootRight, (-10f - diveTilt * 0.35f) * w);
            }
            if (RigBinder.Head != null && !IsBoneMaskedByClip(RigBinder.Head))
            {
                RotateWorldAxis(RigBinder.Head, rootRight, (-12f - diveTilt * 0.45f + bodyBob * 6f) * w);
                RotateWorldAxis(RigBinder.Head, rootFwd, Mathf.Sin(earFlightAnimTime * 7f) * 7f * w);
            }
            // Boca ligeramente abierta feliz/emocionada al volar
            if (RigBinder.Jaw != null && !IsBoneMaskedByClip(RigBinder.Jaw))
            {
                RotateWorldAxis(RigBinder.Jaw, rootRight, (14f + Mathf.Max(0f, -bodyBob) * 10f) * w);
            }

            // Colita girando rapido como helice/timon feliz!
            if (RigBinder.Tail01 != null && !IsBoneMaskedByClip(RigBinder.Tail01))
            {
                RotateWorldAxis(RigBinder.Tail01, rootRight, (24f + Mathf.Sin(earFlightAnimTime * 28f) * 18f) * w);
                RotateWorldAxis(RigBinder.Tail01, rootUp, Mathf.Sin(earFlightAnimTime * 28f) * 44f * w);
            }
            if (RigBinder.Tail02 != null && !IsBoneMaskedByClip(RigBinder.Tail02))
            {
                RotateWorldAxis(RigBinder.Tail02, rootUp, Mathf.Sin(earFlightAnimTime * 28f - 0.65f) * 52f * w);
            }

            // Patitas cortas de salchicha pedaleando rapido en el aire (estilo Scooby-Doo / nadando en el cielo!)
            float pedA = Mathf.Sin(earFlightAnimTime * 18.5f);
            float pedB = Mathf.Sin(earFlightAnimTime * 18.5f + Mathf.PI);

            if (RigBinder.FrontLegL.UpperLeg != null) RotateWorldAxis(RigBinder.FrontLegL.UpperLeg, rootRight, (34f + pedA * 32f) * w);
            if (RigBinder.FrontLegL.LowerLeg != null) RotateWorldAxis(RigBinder.FrontLegL.LowerLeg, rootRight, (-28f + Mathf.Max(0f, -pedA) * 30f) * w);
            if (RigBinder.FrontLegR.UpperLeg != null) RotateWorldAxis(RigBinder.FrontLegR.UpperLeg, rootRight, (34f + pedB * 32f) * w);
            if (RigBinder.FrontLegR.LowerLeg != null) RotateWorldAxis(RigBinder.FrontLegR.LowerLeg, rootRight, (-28f + Mathf.Max(0f, -pedB) * 30f) * w);

            if (RigBinder.BackLegL.UpperLeg != null) RotateWorldAxis(RigBinder.BackLegL.UpperLeg, rootRight, (-36f + pedB * 26f) * w);
            if (RigBinder.BackLegL.LowerLeg != null) RotateWorldAxis(RigBinder.BackLegL.LowerLeg, rootRight, (26f + Mathf.Max(0f, pedB) * 24f) * w);
            if (RigBinder.BackLegR.UpperLeg != null) RotateWorldAxis(RigBinder.BackLegR.UpperLeg, rootRight, (-36f + pedA * 26f) * w);
            if (RigBinder.BackLegR.LowerLeg != null) RotateWorldAxis(RigBinder.BackLegR.LowerLeg, rootRight, (26f + Mathf.Max(0f, pedA) * 24f) * w);
        }

        private void ApplyNordinChestOpenOverlay(float dt)
        {
            chestOpenElapsed += dt;
            float total = chestOpenStartup + chestOpenActiveDur + chestOpenRecovery;
            if (chestOpenElapsed >= total)
            {
                chestOpenActive = false;
                return;
            }

            float blend;
            float pawFlip = 0f;
            if (chestOpenElapsed < chestOpenStartup)
            {
                float u = chestOpenElapsed / chestOpenStartup;
                blend = Mathf.SmoothStep(0f, 1f, u);
                pawFlip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.45f) / 0.55f));
            }
            else if (chestOpenElapsed < chestOpenStartup + chestOpenActiveDur)
            {
                blend = 1f;
                pawFlip = 1f;
            }
            else
            {
                float u = (chestOpenElapsed - chestOpenStartup - chestOpenActiveDur) / chestOpenRecovery;
                blend = 1f - Mathf.SmoothStep(0f, 1f, u);
                pawFlip = blend;
            }

            Vector3 rootRight = transform.right;
            Vector3 rootUp = transform.up;

            // Se agacha curioso hacia el cofre y levanta la cabeza feliz al ver el brillo
            if (RigBinder.Pelvis != null)
            {
                RigBinder.Pelvis.position += Vector3.down * (0.05f * blend);
                RotateWorldAxis(RigBinder.Pelvis, rootRight, 8f * blend);
            }
            if (RigBinder.Neck != null) RotateWorldAxis(RigBinder.Neck, rootRight, (16f - pawFlip * 26f) * blend);
            if (RigBinder.Head != null) RotateWorldAxis(RigBinder.Head, rootRight, (12f - pawFlip * 22f) * blend);

            // Pata delantera derecha sube para abrir la tapa del cofre!
            if (RigBinder.FrontLegR.IsValid)
            {
                RotateWorldAxis(RigBinder.FrontLegR.UpperLeg, rootRight, -(42f + pawFlip * 48f) * blend);
                RotateWorldAxis(RigBinder.FrontLegR.LowerLeg, rootRight, -(25f + pawFlip * 20f) * blend);
            }

            // Cola moviendose rapidisimo de emocion por el botin
            float wag = Mathf.Sin(chestOpenElapsed * 28f) * 32f * blend;
            if (RigBinder.Tail01 != null) RotateWorldAxis(RigBinder.Tail01, rootUp, wag);
            if (RigBinder.Tail02 != null) RotateWorldAxis(RigBinder.Tail02, rootUp, wag * 0.7f);
        }

        private void ApplyDebugGlitchOverlay(float dt)
        {
            debugGlitchElapsed += dt;
            float total = debugGlitchStartup + debugGlitchActiveDur + debugGlitchRecovery;
            if (debugGlitchElapsed >= total)
            {
                debugGlitchActive = false;
                return;
            }

            float blend;
            if (debugGlitchElapsed < debugGlitchStartup)
            {
                blend = Mathf.SmoothStep(0f, 1f, debugGlitchElapsed / debugGlitchStartup);
            }
            else if (debugGlitchElapsed < debugGlitchStartup + debugGlitchActiveDur)
            {
                blend = 1f;
            }
            else
            {
                float u = (debugGlitchElapsed - debugGlitchStartup - debugGlitchActiveDur) / debugGlitchRecovery;
                blend = 1f - Mathf.SmoothStep(0f, 1f, u);
            }

            Vector3 rootFwd = transform.forward;
            Vector3 rootUp = transform.up;
            Vector3 rootRight = transform.right;

            // Levitacion robotica + micro-jitter de bug de compilacion (sobre Pelvis que siempre se restaura en RestoreBasePose)
            if (RigBinder.Pelvis != null)
            {
                float glitchJitter = Mathf.Sin(debugGlitchElapsed * 75f) * 0.045f * blend;
                RigBinder.Pelvis.position += rootUp * (0.32f * blend) + rootRight * glitchJitter;
            }

            // T-Pose rigida con las 4 patas abiertas en cruz hacia los lados (clasico rig roto en Unity/Blender)
            float splay = 82f * blend;
            if (RigBinder.FrontLegL.IsValid) RotateWorldAxis(RigBinder.FrontLegL.UpperLeg, rootFwd, splay);
            if (RigBinder.FrontLegR.IsValid) RotateWorldAxis(RigBinder.FrontLegR.UpperLeg, rootFwd, -splay);
            if (RigBinder.BackLegL.IsValid) RotateWorldAxis(RigBinder.BackLegL.UpperLeg, rootFwd, splay * 0.88f);
            if (RigBinder.BackLegR.IsValid) RotateWorldAxis(RigBinder.BackLegR.UpperLeg, rootFwd, -splay * 0.88f);

            // Cabeza torcida 90 grados + mandibula abierta en shock "NullReferenceException"
            if (RigBinder.Head != null)
            {
                float headSnap = (78f + Mathf.Sin(debugGlitchElapsed * 55f) * 14f) * blend;
                RotateWorldAxis(RigBinder.Head, rootFwd, headSnap);
            }
            if (RigBinder.Jaw != null)
            {
                RotateWorldAxis(RigBinder.Jaw, rootRight, 34f * blend);
            }
            if (RigBinder.Tail01 != null)
            {
                RotateWorldAxis(RigBinder.Tail01, rootUp, Mathf.Sin(debugGlitchElapsed * 64f) * 45f * blend);
            }
        }

        private void ApplyNordinToyHideOverlay(float dt)
        {
            nordinHideElapsed += dt;
            float total = nordinHideStartup + nordinHideActiveDur + nordinHideRecovery;
            Transform toyProp = FindToyHideProp();

            if (nordinHideElapsed >= total)
            {
                nordinHideActive = false;
                if (toyProp != null) toyProp.gameObject.SetActive(false);
                return;
            }

            float blend;
            float hideDuck = 0f;
            bool showToy = true;

            if (nordinHideElapsed < nordinHideStartup)
            {
                float u = nordinHideElapsed / nordinHideStartup;
                blend = Mathf.SmoothStep(0f, 1f, u);
            }
            else if (nordinHideElapsed < nordinHideStartup + nordinHideActiveDur)
            {
                blend = 1f;
                float u = (nordinHideElapsed - nordinHideStartup) / nordinHideActiveDur;
                hideDuck = Mathf.Sin(u * Mathf.PI);
            }
            else
            {
                float u = (nordinHideElapsed - nordinHideStartup - nordinHideActiveDur) / nordinHideRecovery;
                blend = 1f - Mathf.SmoothStep(0f, 1f, u);
                showToy = u < 0.35f;
            }

            Vector3 rootRight = transform.right;
            Vector3 rootUp = transform.up;
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;

            // 1. Sentarse/incorporarse ligeramente de forma graciosa y luego agacharse tras el juguetito
            if (RigBinder.Pelvis != null)
            {
                RigBinder.Pelvis.position += Vector3.down * ((0.06f + hideDuck * 0.05f) * blend);
                RotateWorldAxis(RigBinder.Pelvis, rootRight, (-16f + hideDuck * 6f) * blend);
            }
            if (RigBinder.Spine01 != null) RotateWorldAxis(RigBinder.Spine01, rootRight, -10f * blend);
            if (RigBinder.Spine02 != null) RotateWorldAxis(RigBinder.Spine02, rootRight, -8f * blend);

            // 2. Girar cuello y cabeza mirando DIRECTAMENTE a la camara (-Z mundo) con mirada traviesa!
            // Si mira a +X (+90 deg Y), girar +80 deg en Y lo enfoca a -Z; si mira a -X (-90 deg Y), girar -80 deg en Y lo enfoca a -Z.
            float lookAtCamYaw = facing >= 0 ? 82f : -82f;
            if (RigBinder.Neck != null)
            {
                RotateWorldAxis(RigBinder.Neck, rootUp, lookAtCamYaw * 0.45f * blend);
                RotateWorldAxis(RigBinder.Neck, rootRight, (14f + hideDuck * 8f) * blend);
            }
            if (RigBinder.Head != null)
            {
                RotateWorldAxis(RigBinder.Head, rootUp, lookAtCamYaw * 0.55f * blend);
                RotateWorldAxis(RigBinder.Head, rootRight, (10f + hideDuck * 6f) * blend);
            }

            // Orejas nerviosas moviendose mientras "se esconde"
            float earWiggle = Mathf.Sin(nordinHideElapsed * 24f) * 14f * blend;
            if (RigBinder.EarL != null) RotateWorldAxis(RigBinder.EarL, transform.forward, earWiggle);
            if (RigBinder.EarR != null) RotateWorldAxis(RigBinder.EarR, transform.forward, -earWiggle);

            // 3. Levantar la pata delantera que da hacia la camara sujetando el juguetito plano delante de su cara
            DogLegLimbRefs holdLeg = facing >= 0 ? RigBinder.FrontLegR : RigBinder.FrontLegL;
            if (holdLeg.IsValid)
            {
                RotateWorldAxis(holdLeg.UpperLeg, rootRight, -78f * blend);
                RotateWorldAxis(holdLeg.UpperLeg, rootUp, (facing >= 0 ? 28f : -28f) * blend);
                RotateWorldAxis(holdLeg.LowerLeg, rootRight, -42f * blend);
                RotateWorldAxis(holdLeg.Paw, rootRight, 25f * blend);
            }

            // 4. Mostrar el plano "Prop_JuguetitoEscondite" justo delante de la cara mirando a camara (-Z)
            if (toyProp != null)
            {
                toyProp.gameObject.SetActive(showToy);
                if (showToy)
                {
                    Transform faceRef = RigBinder.Head != null ? RigBinder.Head : transform;
                    Vector3 facePos = faceRef.position;
                    // Colocarlo un poquito delante de la cara hacia la camara (-Z) para que tape el hocico pero se le vea el cuerpo!
                    toyProp.position = facePos + new Vector3(0f, -0.02f + hideDuck * 0.03f, -0.34f);
                    toyProp.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(nordinHideElapsed * 12f) * 5f * blend);
                }
            }
        }

        private void RestoreBasePose(float w)
        {
            for (int i = 0; i < allRestBones.Count; i++)
            {
                BoneRestState s = allRestBones[i];
                if (s.Bone == null || IsBoneMaskedByClip(s.Bone)) continue;
                if (w >= 0.999f)
                {
                    s.Bone.localPosition = s.LocalPos;
                    s.Bone.localRotation = s.LocalRot;
                }
                else
                {
                    s.Bone.localPosition = Vector3.Lerp(s.Bone.localPosition, s.LocalPos, w);
                    s.Bone.localRotation = Quaternion.Slerp(s.Bone.localRotation, s.LocalRot, w);
                }
            }
        }

        private void UpdateLandingSpring(float dt)
        {
            const float stiffness = 190f;
            const float damping = 18f;
            float force = -stiffness * landingSquashSpring - damping * landingSquashVel;
            landingSquashVel += force * dt;
            landingSquashSpring += landingSquashVel * dt;
            landingSquashSpring = Mathf.Clamp(landingSquashSpring, -0.14f, 0.05f);
        }

        private void UpdateCartoonSquashAndStretch(float dt, bool grounded, bool crouching, bool fastFalling, float velY)
        {
            if (ModelScaleTarget == null) return;

            float targetScaleY = 1f;
            if (!grounded)
            {
                // Elasticidad muy sutil para conservar proporciones caninas naturales (el movimiento real lo lleva el esqueleto)
                float exClamp = Mathf.Clamp(CartoonExaggeration, 0.5f, 1.25f);
                if (fastFalling)
                {
                    targetScaleY = 1f + MaxSquashStretch * 0.38f * exClamp;
                }
                else
                {
                    float airStretch = Mathf.Clamp(Mathf.Abs(velY) / 14f, 0f, 1f) * MaxSquashStretch * 0.24f * exClamp;
                    targetScaleY = 1f + airStretch;
                }
            }
            else if (crouching)
            {
                targetScaleY = 1f - MaxSquashStretch * 0.42f * Mathf.Clamp(CartoonExaggeration, 0.6f, 1.35f);
            }

            float springForce = (targetScaleY - currentScaleY) * 180f - scaleYVel * 16f;
            scaleYVel += springForce * dt;
            currentScaleY += scaleYVel * dt;
            currentScaleY = Mathf.Clamp(currentScaleY, 1f - MaxSquashStretch * 1.15f, 1f + MaxSquashStretch * 1.25f);

            float blendedScaleY = Mathf.Lerp(1f, currentScaleY, LocomotionWeight);
            float invSqrt = 1f / Mathf.Sqrt(Mathf.Max(0.5f, blendedScaleY));
            ModelScaleTarget.localScale = new Vector3(
                baseModelScale.x * invSqrt,
                baseModelScale.y * blendedScaleY,
                baseModelScale.z * invSqrt
            );
        }

        private void ComputeFourLegsTargets(
            float dt,
            Vector2 vel,
            bool grounded,
            bool crouching,
            bool fastFalling,
            out Vector3[] ankleTargets,
            out float[] pawPitches,
            out bool[] isFootPlanted)
        {
            ankleTargets = new Vector3[4];
            pawPitches = new float[4];
            isFootPlanted = new bool[4];

            float absVx = Mathf.Abs(vel.x);
            float ex = Mathf.Clamp(CartoonExaggeration, 0.65f, 1.45f);

            // Fases de trote diagonal vs galope canino de 4 tiempos
            float[] trotPhases = { 0.00f, 0.50f, 0.54f, 0.04f };
            float[] gallopPhases = { 0.50f, 0.64f, 0.00f, 0.14f }; // Traseras impulsan (0.0/0.14) -> Delanteras reciben (0.50/0.64)

            // Escala de usuario relativa a valores por defecto (0.16 / 0.24)
            float userWalkReachScale = WalkStepReach / 0.16f;
            float userDashReachScale = DashStepReach / 0.24f;
            float userWalkLiftScale = StepClearanceHeight / 0.10f;
            float userDashLiftScale = DashStepClearanceHeight / 0.16f;

            for (int i = 0; i < 4; i++)
            {
                FootIKTracker f = feet[i];
                if (f == null || !f.Limb.IsValid || IsLegMaskedByClip(f)) continue;

                if (grounded)
                {
                    // Interpolar desfase suavemente entre trote y galope
                    float phaseOffset = Mathf.Lerp(trotPhases[i], gallopPhases[i], smoothedDashBlend);
                    float legPhase = Mathf.Repeat(gaitCycle + phaseOffset, 1f);

                    if (absVx > 0.12f && !crouching)
                    {
                        float swingDuration = Mathf.Lerp(0.45f, 0.52f, smoothedDashBlend);
                        float moveSign = Mathf.Sign(vel.x);
                        float speedBlend = Mathf.Clamp01(absVx / 1.6f);

                        // Escalar alcance al largo real de ESTA pata, con limite anatomico suave (max 68% del largo total)
                        // para que subir WalkStepReach de zancadas grandes y fluidas sin forzar la cadera a dar saltitos.
                        float walkReach = f.TotalBoneLength * 0.36f * userWalkReachScale;
                        float dashReach = f.TotalBoneLength * 0.52f * userDashReachScale;
                        float reach = Mathf.Min(Mathf.Lerp(walkReach, dashReach, smoothedDashBlend), f.TotalBoneLength * 0.68f) * speedBlend;

                        float foldMax = (f.IsFrontLeg ? FrontPawFoldAngle : BackPawFoldAngle) * Mathf.Lerp(0.85f, 1.15f, smoothedDashBlend);
                        float pushMax = PawPushOffAngle * Mathf.Lerp(0.85f, 1.2f, smoothedDashBlend);
                        const float touchExtendAngle = -15f; // Extiende almohadillas hacia adelante antes de apoyar

                        float offsetX;
                        if (legPhase < swingDuration)
                        {
                            // --- FASE DE VUELO (SWING): La pata se despega, RECOGE la zarpa hacia atras y luego la abre para pisar ---
                            isFootPlanted[i] = false;
                            float u = legPhase / swingDuration; // 0..1
                            float smoothU = u * u * (3f - 2f * u);
                            offsetX = Mathf.Lerp(-reach, reach, smoothU) * moveSign;

                            float walkLift = f.TotalBoneLength * 0.30f * userWalkLiftScale;
                            float dashLift = f.TotalBoneLength * 0.44f * userDashLiftScale;
                            float maxClearance = Mathf.Lerp(walkLift, dashLift, smoothedDashBlend) * ex;

                            // Curva de elevacion natural (sube rapido al recoger la zarpa y desciende suave a la pisada)
                            float liftCurve = Mathf.Sin(Mathf.Pow(u, 0.82f) * Mathf.PI);
                            f.CurrentLiftY = liftCurve * maxClearance * speedBlend;

                            // Articulacion viva del pie en el aire:
                            //   u = 0.00 -> 0.45: pasa del angulo de empuje (+pushMax) a RECOGER la zarpa (+foldMax)
                            //   u = 0.45 -> 1.00: despliega la zarpa hacia adelante hasta touchExtendAngle (-15 grados)
                            if (u < 0.45f)
                            {
                                float tFold = Mathf.Sin((u / 0.45f) * Mathf.PI * 0.5f);
                                pawPitches[i] = Mathf.Lerp(pushMax, foldMax, tFold) * speedBlend;
                            }
                            else
                            {
                                float tOpen = (u - 0.45f) / 0.55f;
                                float smoothOpen = tOpen * tOpen * (3f - 2f * tOpen);
                                pawPitches[i] = Mathf.Lerp(foldMax, touchExtendAngle, smoothOpen) * speedBlend;
                            }
                        }
                        else
                        {
                            // --- FASE DE APOYO (STANCE): Almohadillas reciben, apoyan planas y empujan levantando el talon ---
                            float v = (legPhase - swingDuration) / (1f - swingDuration); // 0..1
                            offsetX = Mathf.Lerp(reach, -reach, v) * moveSign;

                            if (v < 0.24f)
                            {
                                // Recepcion: de -15 grados a 0 grados (plana en el suelo)
                                isFootPlanted[i] = true;
                                float tLand = v / 0.24f;
                                pawPitches[i] = Mathf.Lerp(touchExtendAngle, 0f, tLand) * speedBlend;
                                f.CurrentLiftY = 0f;
                            }
                            else if (v < 0.62f)
                            {
                                // Apoyo pleno sobre las almohadillas
                                isFootPlanted[i] = true;
                                float tMid = (v - 0.24f) / 0.38f;
                                pawPitches[i] = Mathf.Lerp(0f, 6f, tMid) * speedBlend;
                                f.CurrentLiftY = 0f;
                            }
                            else
                            {
                                // Impulso final (Toe-Off / Heel-Off): levanta muneca/corvejon mientras los dedos empujan atras
                                float tPush = (v - 0.62f) / 0.38f;
                                float smoothPush = tPush * tPush;
                                float pushAngle = Mathf.Lerp(6f, pushMax, smoothPush) * speedBlend;
                                pawPitches[i] = pushAngle;

                                // Elevar ligeramente el tobillo/muneca al girar para que los dedos empujen sobre el suelo sin hundirse
                                float heelRise = Mathf.Sin(pushAngle * Mathf.Deg2Rad) * f.PawHeightFromGround * 0.38f;
                                f.CurrentLiftY = heelRise;
                                isFootPlanted[i] = tPush < 0.35f;
                            }
                        }

                        f.PlantedGroundWorld = GetIdealGroundSpotWorld(f, offsetX);
                        f.WasSwingLastFrame = legPhase < swingDuration;
                    }
                    else
                    {
                        // Quieto o agachado: patas 100% plantadas sobre el suelo
                        f.WasSwingLastFrame = false;
                        Vector3 idealRest = GetIdealGroundSpotWorld(f, 0f);
                        float distErr = Vector3.Distance(f.PlantedGroundWorld, idealRest);

                        if (distErr > 0.025f)
                        {
                            f.PlantedGroundWorld = Vector3.MoveTowards(f.PlantedGroundWorld, idealRest, dt * 1.8f);
                            f.CurrentLiftY = Mathf.Sin(Mathf.Clamp01(distErr / 0.14f) * Mathf.PI) * (f.TotalBoneLength * 0.12f);
                            pawPitches[i] = (f.CurrentLiftY > 0.002f) ? 22f : 0f;
                            isFootPlanted[i] = f.CurrentLiftY <= 0.002f;
                        }
                        else
                        {
                            f.PlantedGroundWorld = Vector3.Lerp(f.PlantedGroundWorld, idealRest, dt * 14f);
                            f.CurrentLiftY = 0f;
                            pawPitches[i] = 0f;
                            isFootPlanted[i] = true;
                        }
                        f.PlantedGroundWorld.y = transform.position.y;
                    }

                    ankleTargets[i] = new Vector3(
                        f.PlantedGroundWorld.x,
                        transform.position.y + f.PawHeightFromGround + f.CurrentLiftY,
                        f.PlantedGroundWorld.z
                    );
                }
                else
                {
                    // En el aire los objetivos finales de IK se calculan tras inclinar columna/pecho en ComputeAirborneLegTargetsFromHips
                    isFootPlanted[i] = false;
                    f.WasSwingLastFrame = false;
                    ankleTargets[i] = transform.TransformPoint(f.RestRootLocalPawPos);
                }
            }
        }

        /// <summary>
        /// Posiciona las 4 patas en el aire respecto a la posicion REAL actual de cada hombro y cadera (ya inclinados
        /// por el arco del salto/caida), con transicion continua despegue -> apice -> descenso -> recepcion sin cortes.
        /// </summary>
        private void ComputeAirborneLegTargetsFromHips(
            float dt,
            Vector2 vel,
            bool fastFalling,
            Vector3[] ankleTargets,
            float[] pawPitches)
        {
            Vector3 rootFwd = transform.forward;
            Vector3 rootRight = transform.right;

            float a = smoothedAirArc; // +1 = subida fuerte, 0 = apice ingravido, -1 = caida
            float rise = Mathf.Clamp01(a);
            float fall = Mathf.Clamp01(-a);
            if (fastFalling) fall = Mathf.Clamp01(fall + 0.25f);

            float launchPush = jumpLaunchTimer > 0f
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(jumpLaunchTimer / 0.19f))
                : 0f;

            float djPulse = 0f;
            if (doubleJumpTimer > 0f)
            {
                float djProgress = 1f - Mathf.Clamp01(doubleJumpTimer / 0.32f);
                djPulse = Mathf.Sin(djProgress * Mathf.PI); // 0 -> 1 -> 0 suave sin tirones
            }

            // Ligero factor de avance horizontal para estirar zancada aerea cuando salta corriendo
            float walkRef = Movement != null ? Mathf.Max(0.5f, Movement.WalkSpeed) : 5.2f;
            float fwdSpeedFactor = Mathf.Clamp01(Mathf.Abs(vel.x) / (walkRef * 1.35f));

            for (int i = 0; i < 4; i++)
            {
                FootIKTracker f = feet[i];
                if (f == null || !f.Limb.IsValid || IsLegMaskedByClip(f)) continue;

                float L = f.TotalBoneLength;
                // Asimetria natural canina (pata guia vs pata de apoyo, evita que parezca una rana simetrica)
                float leadSign = f.IsLeftLeg ? 1f : -1f;
                Vector3 restPawFromRoot = transform.TransformPoint(f.RestRootLocalPawPos);
                float lateralOffset = Vector3.Dot(restPawFromRoot - f.Limb.UpperLeg.position, rootRight);

                float downDist;
                float fwdDist;
                float targetPitch;

                if (f.IsFrontLeg)
                {
                    if (a >= 0f)
                    {
                        // Subida -> Apice: manos recogidas con elegancia bajo el pecho
                        downDist = Mathf.Lerp(0.66f, 0.54f, rise) * L;
                        fwdDist = (Mathf.Lerp(0.20f, 0.16f, rise) + fwdSpeedFactor * 0.06f + leadSign * 0.048f) * L;
                        targetPitch = Mathf.Lerp(18f, 48f, rise);
                    }
                    else
                    {
                        // Apice -> Caida / Recepcion: extiende las manos adelante y abajo buscando el suelo
                        float reachT = Mathf.Clamp01(fall * 0.68f + smoothedLandingProximity * 0.48f);
                        downDist = Mathf.Lerp(0.66f, 0.85f, reachT) * L;
                        fwdDist = (Mathf.Lerp(0.20f, 0.29f + fwdSpeedFactor * 0.06f, reachT) + leadSign * 0.042f) * L;
                        targetPitch = Mathf.Lerp(18f, -13f, reachT); // Abre almohadillas listas para amortiguar
                    }

                    // Impulso atletico en doble salto (recoge y proyecta manos arriba-adelante)
                    if (djPulse > 0.001f)
                    {
                        downDist -= 0.09f * L * djPulse;
                        fwdDist += 0.09f * L * djPulse;
                        targetPitch += 18f * djPulse;
                    }
                }
                else
                {
                    // Patas traseras: extension potente de empuje al despegar -> pliegue en apice -> descenso escalonado
                    float tuckDown;
                    float tuckFwd;
                    float tuckPitch;

                    if (a >= 0f)
                    {
                        tuckDown = Mathf.Lerp(0.67f, 0.60f, rise) * L;
                        tuckFwd = (Mathf.Lerp(-0.14f, -0.22f, rise) - fwdSpeedFactor * 0.05f - leadSign * 0.045f) * L;
                        tuckPitch = Mathf.Lerp(16f, 32f, rise);
                    }
                    else
                    {
                        float hindReachT = Mathf.Clamp01(fall * 0.52f + smoothedLandingProximity * 0.56f);
                        tuckDown = Mathf.Lerp(0.67f, 0.85f, hindReachT) * L;
                        tuckFwd = (Mathf.Lerp(-0.14f, -0.22f - fwdSpeedFactor * 0.05f, fall) - leadSign * 0.038f) * L;
                        tuckPitch = Mathf.Lerp(16f, 6f, hindReachT);
                    }

                    // Mezclar suavemente con la patada inicial de despegue desde el suelo
                    float pushDown = 0.73f * L;
                    float pushFwd = (-0.50f - leadSign * 0.04f) * L;
                    float pushPitch = 46f;

                    downDist = Mathf.Lerp(tuckDown, pushDown, launchPush);
                    fwdDist = Mathf.Lerp(tuckFwd, pushFwd, launchPush);
                    targetPitch = Mathf.Lerp(tuckPitch, pushPitch, launchPush);

                    // Patada trasera potente en el doble salto aereo
                    if (djPulse > 0.001f)
                    {
                        downDist = Mathf.Lerp(downDist, 0.72f * L, djPulse * 0.85f);
                        fwdDist -= 0.25f * L * djPulse;
                        targetPitch += 28f * djPulse;
                    }
                }

                Vector3 desiredHipToPaw = rootRight * lateralOffset
                                        + Vector3.down * downDist
                                        + rootFwd * fwdDist;

                // Limitar siempre dentro del alcance anatomico suave (evita piernas rectas bloqueadas)
                float maxLen = L * 0.92f;
                if (desiredHipToPaw.magnitude > maxLen)
                {
                    desiredHipToPaw = desiredHipToPaw.normalized * maxLen;
                }

                smoothedAirHipToPaw[i] = Vector3.Lerp(smoothedAirHipToPaw[i], desiredHipToPaw, dt * 16f);
                ankleTargets[i] = f.Limb.UpperLeg.position + smoothedAirHipToPaw[i];
                pawPitches[i] = targetPitch;
                f.PlantedGroundWorld = new Vector3(ankleTargets[i].x, transform.position.y, ankleTargets[i].z);
            }
        }

        private void AnimateTorsoHeadTailEarsAndBite(
            float dt,
            Vector2 vel,
            bool grounded,
            bool crouching,
            bool fastFalling)
        {
            Vector3 rootRight = transform.right; // -deg sube cabeza/pecho, +deg baja cabeza/abre mandibula/sube cola
            Vector3 rootUp = transform.up;
            Vector3 rootFwd = transform.forward;

            float ex = CartoonExaggeration;
            float w = LocomotionWeight;

            // Flexion natural de reposo + descenso atletico CONSTANTE proporcional a la zancada (sin oscilar en dientes de sierra)
            float userReachScale = Mathf.Lerp(WalkStepReach / 0.16f, DashStepReach / 0.24f, smoothedDashBlend);
            float effectiveReachRatio = Mathf.Clamp(Mathf.Lerp(0.36f, 0.52f, smoothedDashBlend) * userReachScale, 0f, 0.68f);
            float targetStrideCrouch = (grounded && smoothedSpeedRatio > 0.04f && !crouching)
                ? avgLegLength * (1f - Mathf.Sqrt(1f - effectiveReachRatio * effectiveReachRatio)) * 0.48f * Mathf.Clamp01(smoothedSpeedRatio * 1.6f)
                : 0f;
            smoothedStrideCrouch = Mathf.Lerp(smoothedStrideCrouch, targetStrideCrouch, dt * 8f);

            float targetStanceDrop = grounded ? (-avgLegLength * 0.042f - smoothedStrideCrouch) : 0f;
            smoothedStanceDrop = Mathf.Lerp(smoothedStanceDrop, targetStanceDrop, dt * 12f);
            float pelvisOffsetY = smoothedStanceDrop + landingSquashSpring * dogScaleRef;
            float pelvisForwardShift = 0f;
            float pelvisRollDeg = 0f;
            float targetAirBodyPitch = 0f;

            float spineFlexDeg = 0f;
            float chestPitchDeg = 0f;
            float neckPitchDeg = 0f;
            float headPitchDeg = 0f;
            float headRollDeg = 0f;
            float jawOpenDeg = 0f;
            float targetEarFlap = 0f;
            float targetEarPitch = 0f;
            float targetTailLift = 12f;
            float tailWagDeg = 0f;
            float tailWagTipDeg = 0f;

            if (grounded)
            {
                float phaseRad = gaitCycle * Mathf.PI * 2f;

                if (crouching)
                {
                    pelvisOffsetY -= avgLegLength * 0.34f * Mathf.Clamp(ex, 0.7f, 1.35f);
                    spineFlexDeg = 7f * ex;
                    chestPitchDeg = 9f * ex;
                    neckPitchDeg = -13f * ex;
                    headPitchDeg = -7f * ex;
                    targetTailLift = 26f * ex;
                    tailWagDeg = Mathf.Sin(idleTime * 10f) * 18f * ex;
                    tailWagTipDeg = Mathf.Sin(idleTime * 10f - 0.6f) * 26f * ex;
                    targetEarPitch = 14f * ex;
                }
                else if (smoothedSpeedRatio > 0.04f)
                {
                    // Mezcla continua entre Trote (caminar) y Galope (correr/Dash)
                    // 1) Valores de Trote (caminar): desplazamiento fluido y estable sin dar saltitos
                    float trotStepWave = Mathf.Sin(phaseRad * 2f);
                    float trotBounce = trotStepWave * (avgLegLength * 0.014f) * smoothedSpeedRatio;
                    float trotSpine = trotStepWave * 2.2f * smoothedSpeedRatio;
                    // Ligero balanceo lateral (weight shift) muy sutil y organico entre pata izquierda y derecha
                    pelvisRollDeg = Mathf.Sin(phaseRad) * 2.6f * Mathf.Lerp(1f, 0.4f, smoothedDashBlend) * smoothedSpeedRatio;
                    // Cabeza/cuello acompasan cada apoyo delantero con estabilizacion natural de la mirada
                    float trotNeck = trotStepWave * 3.2f * smoothedSpeedRatio - 2.0f;
                    float trotHead = -trotStepWave * 2.6f * smoothedSpeedRatio + 1.5f;
                    float trotJaw = 2.0f * smoothedSpeedRatio;

                    // 2) Valores de Galope (correr): columna se recoge y estira en 1 tiempo, cuello adelantado y mirada estable
                    float gallopWave = Mathf.Sin(phaseRad);
                    float gallopBounce = Mathf.Sin(phaseRad - 0.45f) * (avgLegLength * 0.075f) * ex;
                    float gallopSpine = gallopWave * 11.5f * ex;
                    float gallopChest = -gallopWave * 8.5f * ex + 3.0f;
                    // En galope real el cuello compensa al pecho para mantener la cabeza enfocada al frente
                    float gallopNeck = gallopWave * 7.5f * ex + 5.0f;
                    float gallopHead = -gallopWave * 4.0f * ex - 6.0f;
                    float gallopJaw = (7f + Mathf.Max(0f, -gallopWave) * 8f) * Mathf.Clamp(ex, 0.7f, 1.3f);

                    pelvisOffsetY += Mathf.Lerp(trotBounce, gallopBounce, smoothedDashBlend);
                    spineFlexDeg = Mathf.Lerp(trotSpine, gallopSpine, smoothedDashBlend);
                    chestPitchDeg = Mathf.Lerp(0f, gallopChest, smoothedDashBlend) + smoothedAccelTilt * 0.35f;
                    neckPitchDeg = Mathf.Lerp(trotNeck, gallopNeck, smoothedDashBlend);
                    headPitchDeg = Mathf.Lerp(trotHead, gallopHead, smoothedDashBlend);
                    jawOpenDeg = Mathf.Lerp(trotJaw, gallopJaw, smoothedDashBlend);

                    targetEarPitch = Mathf.Lerp(9f * smoothedSpeedRatio, (24f + gallopWave * 7f) * ex, smoothedDashBlend);
                    targetEarFlap = Mathf.Lerp(6f * smoothedSpeedRatio, 14f * ex, smoothedDashBlend);
                    targetTailLift = Mathf.Lerp(20f, 16f + gallopWave * 11f, smoothedDashBlend);
                    tailWagDeg = Mathf.Lerp(trotStepWave * 15f, Mathf.Sin(phaseRad) * 8f, smoothedDashBlend);
                    tailWagTipDeg = Mathf.Lerp(Mathf.Sin(phaseRad * 2f - 0.5f) * 22f, Mathf.Sin(phaseRad - 0.5f) * 14f, smoothedDashBlend);
                }
                else
                {
                    // IDLE REALISTA: Las 4 patas firmes en el suelo.
                    // La respiracion arquea suavemente las costillas (Spine) y compensa el pecho para NO tirar de los hombros hacia arriba.
                    float breath = (Mathf.Sin(idleTime * 2.5f) - 1f) * 0.5f; // Rango [-1 .. 0]: nunca sube por encima de la postura base
                    pelvisOffsetY += breath * (avgLegLength * 0.018f);

                    float ribBreath = Mathf.Sin(idleTime * 2.5f);
                    spineFlexDeg = ribBreath * 1.6f;
                    chestPitchDeg = -ribBreath * 1.6f; // Compensa exactamente la altura de los hombros delanteros
                    neckPitchDeg = ribBreath * 1.8f;
                    headPitchDeg = -ribBreath * 1.4f + Mathf.Sin(idleTime * 1.3f) * 1.8f;
                    headRollDeg = Mathf.Sin(idleTime * 1.1f) * 3.2f * ex;
                    jawOpenDeg = Mathf.Max(0f, ribBreath) * 3.2f; // Jadeo sutil natural

                    targetEarFlap = Mathf.Max(0f, Mathf.Sin(idleTime * 1.8f)) * 3f;
                    targetTailLift = 16f;
                    tailWagDeg = Mathf.Sin(idleTime * 5.8f) * 14f * ex;
                    tailWagTipDeg = Mathf.Sin(idleTime * 5.8f - 0.65f) * 22f * ex;
                }
            }
            else
            {
                // --- VUELO CANINO CONTINUO (Despegue -> Apice -> Descenso -> Preparacion de aterrizaje, CERO cortes) ---
                float exClamp = Mathf.Clamp(ex, 0.65f, 1.30f);
                float a = smoothedAirArc; // +1 = subida, 0 = apice, -1 = caida
                float rise = Mathf.Clamp01(a);
                float fall = Mathf.Clamp01(-a);
                if (fastFalling) fall = Mathf.Clamp01(fall + 0.25f);

                float walkRef = Movement != null ? Mathf.Max(0.5f, Movement.WalkSpeed) : 5.2f;
                float horizJumpFactor = Mathf.Clamp01(Mathf.Abs(vel.x) / (walkRef * 1.3f));
                float pitchGain = Mathf.Lerp(0.75f, 1.12f, horizJumpFactor) * exClamp;

                if (a >= 0f)
                {
                    // Subida hacia el apice: cuerpo inclinado morro-arriba (-deg), lomo extendido, mirada al frente-arriba
                    targetAirBodyPitch = -17.5f * rise * pitchGain;
                    spineFlexDeg = Mathf.Lerp(2.5f, -7.5f, rise) * exClamp;
                    chestPitchDeg = Mathf.Lerp(1.5f, -6.5f, rise) * exClamp;
                    // Cuello y cabeza compensan ligeramente para no hiperextender la nuca hacia atras
                    neckPitchDeg = Mathf.Lerp(-4.0f, 3.5f, rise);
                    headPitchDeg = Mathf.Lerp(-2.0f, 4.0f, rise);
                    jawOpenDeg = 4.5f * rise;

                    targetEarPitch = 15f * rise;
                    targetEarFlap = Mathf.Lerp(9f, 4f, rise);
                    targetTailLift = Mathf.Lerp(16f, 6f, rise);
                    tailWagDeg = Mathf.Sin(idleTime * 7f) * 5f;
                    tailWagTipDeg = Mathf.Sin(idleTime * 7f - 0.5f) * 9f;
                }
                else
                {
                    // Apice -> Caida: cuerpo inclina suavemente morro-abajo (+deg) apuntando las manos al suelo,
                    // mientras cuello y cabeza se levantan (-deg) estabilizando la mirada en el punto de aterrizaje!
                    float landBlend = Mathf.Clamp01(fall * 0.78f + smoothedLandingProximity * 0.30f);
                    targetAirBodyPitch = 15.5f * landBlend * pitchGain;
                    spineFlexDeg = Mathf.Lerp(2.5f, 7.5f, fall) * exClamp;
                    chestPitchDeg = Mathf.Lerp(1.5f, 5.0f, fall) * exClamp;

                    // Reflejo canino de estabilizacion visual: mantiene la cabeza enfocada adelante-abajo sin clavarla en el pecho
                    neckPitchDeg = Mathf.Lerp(-4.0f, -13.5f, landBlend) * exClamp;
                    headPitchDeg = Mathf.Lerp(-2.0f, -10.5f, landBlend) * exClamp;
                    jawOpenDeg = 2.0f * fall;

                    // El aire que sube levanta con suavidad natural las orejas y la cola como timon de equilibrio
                    targetEarFlap = Mathf.Lerp(9f, 21f, fall) * exClamp;
                    targetEarPitch = Mathf.Lerp(0f, -7f, fall);
                    targetTailLift = Mathf.Lerp(16f, 27f, fall) * exClamp;
                    tailWagDeg = Mathf.Sin(idleTime * 8.5f) * 6f * fall;
                    tailWagTipDeg = Mathf.Sin(idleTime * 8.5f - 0.5f) * 11f * fall;
                }

                // Impulso atletico aditivo en el Doble Salto (curva senoidal suave 0 -> 1 -> 0 sin tirones)
                if (doubleJumpTimer > 0f)
                {
                    float djProgress = 1f - Mathf.Clamp01(doubleJumpTimer / 0.32f);
                    float djPulse = Mathf.Sin(djProgress * Mathf.PI);

                    targetAirBodyPitch -= 11.5f * djPulse * exClamp;
                    spineFlexDeg -= 8.0f * djPulse * exClamp;
                    chestPitchDeg -= 7.0f * djPulse * exClamp;
                    neckPitchDeg += 4.5f * djPulse;
                    headPitchDeg += 3.5f * djPulse;
                    jawOpenDeg += 10f * djPulse;
                    targetTailLift += 10f * djPulse;
                }
            }

            smoothedAirBodyPitchDeg = Mathf.Lerp(smoothedAirBodyPitchDeg, grounded ? 0f : targetAirBodyPitch, dt * 14f);

            // --- CAPA ADITIVA UNIVERSAL DE MORDISCO (Se suma limpiamente encima de caminar, correr, saltar o estar quieto) ---
            if (biteActive)
            {
                ComputeAdditiveBiteOffsets(
                    out float biteLungeFwd,
                    out float biteChestPitch,
                    out float biteNeckPitch,
                    out float biteHeadPitch,
                    out float biteHeadRoll,
                    out float biteJawDeg,
                    out float biteEarPitch
                );

                pelvisForwardShift += biteLungeFwd;
                chestPitchDeg += biteChestPitch;
                neckPitchDeg += biteNeckPitch;
                headPitchDeg += biteHeadPitch;
                headRollDeg += biteHeadRoll;
                jawOpenDeg = Mathf.Max(jawOpenDeg * 0.25f, 0f) + biteJawDeg;
                targetEarPitch += biteEarPitch;
            }

            smoothedEarFlapDeg = Mathf.Lerp(smoothedEarFlapDeg, targetEarFlap, dt * 14f);
            smoothedEarPitchDeg = Mathf.Lerp(smoothedEarPitchDeg, targetEarPitch, dt * 14f);
            smoothedTailLiftDeg = Mathf.Lerp(smoothedTailLiftDeg, targetTailLift, dt * 12f);

            if (RigBinder.Pelvis != null && !IsBoneMaskedByClip(RigBinder.Pelvis))
            {
                RigBinder.Pelvis.position += (Vector3.up * pelvisOffsetY + rootFwd * pelvisForwardShift) * w;
                RotateWorldAxis(RigBinder.Pelvis, rootRight, (spineFlexDeg * 0.30f + smoothedAirBodyPitchDeg) * w);
                if (Mathf.Abs(pelvisRollDeg) > 0.01f)
                {
                    RotateWorldAxis(RigBinder.Pelvis, rootFwd, pelvisRollDeg * w);
                }
            }

            if (!IsBoneMaskedByClip(RigBinder.Spine01)) RotateWorldAxis(RigBinder.Spine01, rootRight, spineFlexDeg * 0.50f * w);
            if (!IsBoneMaskedByClip(RigBinder.Spine02)) RotateWorldAxis(RigBinder.Spine02, rootRight, spineFlexDeg * 0.55f * w);
            if (!IsBoneMaskedByClip(RigBinder.Chest)) RotateWorldAxis(RigBinder.Chest, rootRight, chestPitchDeg * w);
            if (!IsBoneMaskedByClip(RigBinder.Neck)) RotateWorldAxis(RigBinder.Neck, rootRight, neckPitchDeg * w);
            if (!IsBoneMaskedByClip(RigBinder.Head))
            {
                RotateWorldAxis(RigBinder.Head, rootRight, headPitchDeg * w);
                if (Mathf.Abs(headRollDeg) > 0.01f)
                {
                    RotateWorldAxis(RigBinder.Head, rootFwd, headRollDeg * w);
                }
            }

            if (RigBinder.Jaw != null && !IsBoneMaskedByClip(RigBinder.Jaw) && Mathf.Abs(jawOpenDeg) > 0.01f)
            {
                RotateWorldAxis(RigBinder.Jaw, rootRight, jawOpenDeg * w);
            }

            // Onda elastica de rebote en orejas largas (3 tramos) al caminar/correr para perros como Ilyas
            float walkEarBounce = smoothedSpeedRatio > 0.05f ? Mathf.Sin(gaitCycle * Mathf.PI * 4f) * smoothedSpeedRatio * CartoonExaggeration : 0f;
            float walkEarMidWave = smoothedSpeedRatio > 0.05f ? Mathf.Sin(gaitCycle * Mathf.PI * 4f - 0.55f) * smoothedSpeedRatio * CartoonExaggeration : 0f;
            float walkEarTipWave = smoothedSpeedRatio > 0.05f ? Mathf.Sin(gaitCycle * Mathf.PI * 4f - 1.10f) * smoothedSpeedRatio * CartoonExaggeration : 0f;

            if (RigBinder.EarL != null && !IsBoneMaskedByClip(RigBinder.EarL))
            {
                RotateWorldAxis(RigBinder.EarL, rootFwd, -(smoothedEarFlapDeg + walkEarBounce * 10f) * w);
                RotateWorldAxis(RigBinder.EarL, rootRight, -smoothedEarPitchDeg * w);
            }
            if (RigBinder.EarMidL != null && !IsBoneMaskedByClip(RigBinder.EarMidL))
            {
                RotateWorldAxis(RigBinder.EarMidL, rootFwd, -(smoothedEarFlapDeg * 0.65f + walkEarMidWave * 15f) * w);
                RotateWorldAxis(RigBinder.EarMidL, rootRight, -smoothedEarPitchDeg * 0.55f * w);
            }
            if (RigBinder.EarTipL != null && !IsBoneMaskedByClip(RigBinder.EarTipL))
            {
                RotateWorldAxis(RigBinder.EarTipL, rootFwd, -(smoothedEarFlapDeg * 0.45f + walkEarTipWave * 18f) * w);
                RotateWorldAxis(RigBinder.EarTipL, rootRight, -smoothedEarPitchDeg * 0.40f * w);
            }
            if (RigBinder.EarR != null && !IsBoneMaskedByClip(RigBinder.EarR))
            {
                RotateWorldAxis(RigBinder.EarR, rootFwd, (smoothedEarFlapDeg + walkEarBounce * 10f) * w);
                RotateWorldAxis(RigBinder.EarR, rootRight, -smoothedEarPitchDeg * w);
            }
            if (RigBinder.EarMidR != null && !IsBoneMaskedByClip(RigBinder.EarMidR))
            {
                RotateWorldAxis(RigBinder.EarMidR, rootFwd, (smoothedEarFlapDeg * 0.65f + walkEarMidWave * 15f) * w);
                RotateWorldAxis(RigBinder.EarMidR, rootRight, -smoothedEarPitchDeg * 0.55f * w);
            }
            if (RigBinder.EarTipR != null && !IsBoneMaskedByClip(RigBinder.EarTipR))
            {
                RotateWorldAxis(RigBinder.EarTipR, rootFwd, (smoothedEarFlapDeg * 0.45f + walkEarTipWave * 18f) * w);
                RotateWorldAxis(RigBinder.EarTipR, rootRight, -smoothedEarPitchDeg * 0.40f * w);
            }

            if (RigBinder.Tail01 != null && !IsBoneMaskedByClip(RigBinder.Tail01))
            {
                RotateWorldAxis(RigBinder.Tail01, rootRight, smoothedTailLiftDeg * w);
                RotateWorldAxis(RigBinder.Tail01, rootUp, tailWagDeg * w);
            }
            if (RigBinder.Tail02 != null && !IsBoneMaskedByClip(RigBinder.Tail02))
            {
                RotateWorldAxis(RigBinder.Tail02, rootRight, smoothedTailLiftDeg * 0.45f * w);
                RotateWorldAxis(RigBinder.Tail02, rootUp, tailWagTipDeg * w);
            }
        }

        private void ComputeAdditiveBiteOffsets(
            out float lungeFwd,
            out float chestPitch,
            out float neckPitch,
            out float headPitch,
            out float headRoll,
            out float jawDeg,
            out float earPitch)
        {
            float t = biteElapsed;
            float maxLunge = avgLegLength * 0.24f; // Avance proporcional al tamano real del perro

            if (t < biteStartup)
            {
                // 1. ANTICIPACION: Echa ligeramente el cuello atras, ladea un poco el hocico y ABRE LAS FAUCES
                float u = t / biteStartup;
                float ease = Mathf.Sin(u * Mathf.PI * 0.5f);

                lungeFwd = -maxLunge * 0.35f * ease;
                chestPitch = -5f * ease;
                neckPitch = -16f * ease;
                headPitch = -8f * ease;
                headRoll = 13f * biteRollSide * ease;
                jawDeg = 44f * ease; // Abre grande la mandibula
                earPitch = 24f * ease;
            }
            else if (t < biteStartup + biteActiveDur)
            {
                // 2. ATAQUE / MORDISCO: Estocada explosiva de cuello/cabeza adelante y CIERRE SECO de mandibula
                float u = (t - biteStartup) / biteActiveDur;
                float lungeCurve = Mathf.Sin(Mathf.Min(1f, u * 1.4f) * Mathf.PI * 0.5f);

                lungeFwd = Mathf.Lerp(-maxLunge * 0.35f, maxLunge, lungeCurve);
                chestPitch = Mathf.Lerp(-5f, 7f, lungeCurve);
                neckPitch = Mathf.Lerp(-16f, 22f, lungeCurve);   // Proyecta el cuello hacia la presa
                headPitch = Mathf.Lerp(-8f, -12f, lungeCurve);   // Mantiene el hocico alineado al frente al estirar el cuello
                headRoll = 15f * biteRollSide * (1f - u * 0.3f);

                // Cierre explosivo ("snap") de las fauces en el primer 45% de la ventana activa
                if (u < 0.45f)
                {
                    float snapU = u / 0.45f;
                    jawDeg = Mathf.Lerp(44f, -2f, snapU * snapU);
                }
                else
                {
                    jawDeg = Mathf.Lerp(-2f, 2f, (u - 0.45f) / 0.55f);
                }

                earPitch = 28f;
            }
            else
            {
                // 3. RECUPERACION: Regresa suavemente a la postura de caminar/correr/idle sin cortes
                float u = Mathf.Clamp01((t - biteStartup - biteActiveDur) / biteRecovery);
                float easeBack = 1f - (u * u * (3f - 2f * u));

                lungeFwd = maxLunge * easeBack;
                chestPitch = 7f * easeBack;
                neckPitch = 22f * easeBack;
                headPitch = -12f * easeBack;
                headRoll = 10f * biteRollSide * easeBack;
                jawDeg = 2f * easeBack;
                earPitch = 28f * easeBack;
            }
        }

        /// <summary>
        /// Verifica la distancia real entre cada hombro/cadera y su tobillo plantado en el suelo.
        /// Si la columna o la respiracion subieron algun hombro mas alla del 97.5% de la longitud de esa pata,
        /// baja ligeramente la Pelvis para que la pata JAMAS se despegue del suelo.
        /// </summary>
        private void EnforcePlantedPawsGroundLock(float dt, Vector3[] ankleTargets, bool[] isFootPlanted, bool isMovingHoriz)
        {
            if (RigBinder.Pelvis == null || IsBoneMaskedByClip(RigBinder.Pelvis)) return;

            float requiredDownShift = 0f;

            for (int i = 0; i < 4; i++)
            {
                if (!isFootPlanted[i]) continue;
                FootIKTracker f = feet[i];
                if (f == null || !f.Limb.IsValid || IsLegMaskedByClip(f)) continue;

                Vector3 shoulderOrHip = f.Limb.UpperLeg.position;
                Vector3 target = ankleTargets[i];
                // En movimiento dejamos un poco mas de margen natural (Soft-IK absorbe la extension sin bajar la cadera a golpes)
                float maxAllowedDist = f.TotalBoneLength * (isMovingHoriz ? 0.992f : 0.975f);

                Vector3 delta = shoulderOrHip - target;
                float dist = delta.magnitude;
                if (dist > maxAllowedDist)
                {
                    float horizSq = delta.x * delta.x + delta.z * delta.z;
                    float maxSq = maxAllowedDist * maxAllowedDist;
                    float neededDrop;
                    if (horizSq >= maxSq)
                    {
                        neededDrop = Mathf.Max(0f, delta.y) + 0.004f;
                    }
                    else
                    {
                        float maxAllowedDy = Mathf.Sqrt(maxSq - horizSq);
                        neededDrop = Mathf.Max(0f, delta.y - maxAllowedDy);
                    }

                    if (neededDrop > requiredDownShift)
                    {
                        requiredDownShift = neededDrop;
                    }
                }
            }

            if (isMovingHoriz)
            {
                // Al caminar/correr: filtro SmoothDamp suave y tope moderado -> CERO saltitos incluso con zancadas muy largas
                float clampedDrop = Mathf.Min(requiredDownShift, avgLegLength * 0.08f);
                smoothedGroundPinDrop = Mathf.SmoothDamp(smoothedGroundPinDrop, clampedDrop, ref groundPinDropVel, 0.14f);
            }
            else
            {
                // En Idle: sujecion instantanea para que las patas delanteras jamas floten al respirar
                if (requiredDownShift > smoothedGroundPinDrop)
                {
                    smoothedGroundPinDrop = requiredDownShift;
                    groundPinDropVel = 0f;
                }
                else
                {
                    smoothedGroundPinDrop = Mathf.SmoothDamp(smoothedGroundPinDrop, requiredDownShift, ref groundPinDropVel, 0.10f);
                }
            }

            if (smoothedGroundPinDrop > 0.0001f)
            {
                RigBinder.Pelvis.position -= Vector3.up * smoothedGroundPinDrop;
            }
        }

        private void SolveFourLegsIK(float dt, Vector3[] ankleTargets, float[] pawPitches)
        {
            Vector3 rootFwd = transform.forward;
            Vector3 rootRight = transform.right;

            float[] smoothedArr = { smoothedPawPitch0, smoothedPawPitch1, smoothedPawPitch2, smoothedPawPitch3 };

            for (int i = 0; i < 4; i++)
            {
                FootIKTracker f = feet[i];
                if (f == null || !f.Limb.IsValid || IsLegMaskedByClip(f)) continue;

                smoothedArr[i] = Mathf.Lerp(smoothedArr[i], pawPitches[i], dt * 22f);

                Vector3 poleDir = f.IsFrontLeg
                    ? (-rootFwd + Vector3.down * 0.15f).normalized
                    : (rootFwd + Vector3.up * 0.15f).normalized;

                TwoBoneIKSolver.Solve(
                    f.Limb.UpperLeg,
                    f.Limb.LowerLeg,
                    f.Limb.Paw,
                    ankleTargets[i],
                    poleDir,
                    LocomotionWeight,
                    0.992f
                );

                Quaternion desiredPawWorldRot = transform.rotation * f.RestRootSpacePawRot;
                if (Mathf.Abs(smoothedArr[i]) > 0.01f)
                {
                    desiredPawWorldRot = Quaternion.AngleAxis(smoothedArr[i], rootRight) * desiredPawWorldRot;
                }
                f.Limb.Paw.rotation = Quaternion.Slerp(f.Limb.Paw.rotation, desiredPawWorldRot, LocomotionWeight);

                lastSolvedAnkleWorld[i] = ankleTargets[i];
                lastSolvedHipToAnkle[i] = ankleTargets[i] - f.Limb.UpperLeg.position;
            }
            hasLastSolvedLegs = true;

            smoothedPawPitch0 = smoothedArr[0];
            smoothedPawPitch1 = smoothedArr[1];
            smoothedPawPitch2 = smoothedArr[2];
            smoothedPawPitch3 = smoothedArr[3];
        }

        private Vector3 GetIdealGroundSpotWorld(FootIKTracker f, float extraWorldX)
        {
            Vector3 worldRest = transform.TransformPoint(new Vector3(
                f.RestRootLocalPawPos.x,
                0f,
                f.RestRootLocalPawPos.z
            ));
            worldRest.x += extraWorldX;
            worldRest.y = transform.position.y;
            return worldRest;
        }

        private static void RotateWorldAxis(Transform bone, Vector3 worldAxis, float angleDeg)
        {
            if (bone == null || Mathf.Abs(angleDeg) < 0.001f) return;
            bone.rotation = Quaternion.AngleAxis(angleDeg, worldAxis) * bone.rotation;
        }
    }
}
