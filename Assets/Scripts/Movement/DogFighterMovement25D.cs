using Perretes.Audio;
using Perretes.Core;
using Perretes.Rigging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Perretes.Movement
{
    /// <summary>
    /// Controlador de movimiento 2.5D para perros de pelea inspirado en Super Smash Bros.,
    /// Street Fighter y Tekken (sin animaciones todavia, listo para conectar Animator despues).
    ///
    /// Caracteristicas clave de Fighting Game implementadas:
    ///   - Bloqueo estricto al plano 2.5D (Z = StageBounds25D.FightPlaneZ).
    ///   - Aceleracion y traccion instantanea en suelo (sin patinaje flotante).
    ///   - Walk + Dash explosivo (con Shift o doble toque rapido <- <- / -> ->).
    ///   - Salto con Gravedad Asimetrica (subida agil y caida firme), Short-Hop al soltar
    ///     pronto el boton de salto, y Fast-Fall al pulsar Abajo en el aire (estilo Smash Bros).
    ///   - Coyote Time y Jump Buffer para respuesta perfecta al tocar el suelo.
    ///   - Giro 2.5D (Turnaround): modo libre estilo Smash o auto-encarar al rival estilo SF/Tekken.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DogFighterMovement25D : MonoBehaviour
    {
        public enum FacingBehavior
        {
            FaceMovementDirection, // Estilo Super Smash Bros (gira hacia donde caminas en el suelo; conserva direccion en el aire)
            AutoFaceOpponent       // Estilo Street Fighter / Tekken (mira siempre al rival en el suelo; caminar atras retrocede)
        }

        public enum FighterInputScheme
        {
            AllDevices = 0,     // Online / 1 Jugador: acepta WASD, Flechas y Mando 1
            Player1_WASD = 1,   // Local 2P (Jugador 1): WASD + Espacio + LeftShift + Mando 1
            Player2_Arrows = 2  // Local 2P (Jugador 2): Flechas + RightShift + Mando 2
        }

        [Header("Control y Combate")]
        [Tooltip("Desactivalo en un Maniqui de pruebas o jugador remoto Online para que no lea teclado local.")]
        public bool IsPlayerControlled = true;
        [Tooltip("Esquema de teclas/mando para permitir 2 jugadores en el mismo teclado en modo Local.")]
        public FighterInputScheme InputScheme = FighterInputScheme.AllDevices;

        [Header("Referencias del Ecosistema")]
        public StageBounds25D StageBounds;
        public DogRigBinder RigBinder;
        [Tooltip("Opcional: Raiz visual del modelo si deseas rotar solo el modelo o todo el objeto.")]
        public Transform VisualRoot;
        [Tooltip("Opcional: Rival para modo AutoFaceOpponent (estilo Street Fighter / Tekken).")]
        public Transform OpponentTarget;

        [Header("Movimiento Horizontal (Plano X)")]
        public float WalkSpeed = 5.2f;
        public float WalkBackwardSpeed = 3.8f;
        public float DashRunSpeed = 8.6f;
        public float DashInitialBurst = 10.5f;
        public float GroundAcceleration = 65f;
        public float GroundDeceleration = 75f;
        public float AirAcceleration = 32f;
        public float AirMaxHorizontalSpeed = 6.8f;
        [Tooltip("Ventana en segundos para activar Dash con doble pulsacion (<- <- o -> ->).")]
        public float DoubleTapDashWindow = 0.24f;

        [Header("Salto, Doble Salto y Gravedad (Eje Y)")]
        public float JumpHeight = 2.35f;
        public float TimeToJumpApex = 0.34f;
        [Tooltip("Numero de saltos extra en el aire (1 = Doble Salto estandar; 2 = Triple Salto para perros agiles).")]
        [Min(0)]
        public int MaxAirJumps = 1;
        [Tooltip("Altura del doble salto en proporcion al salto normal (en Smash suele ser ~0.9x - 1.0x).")]
        [Range(0.5f, 1.3f)]
        public float DoubleJumpHeightMultiplier = 0.92f;
        [Tooltip("Permite redirigir al instante la inercia horizontal y el giro al hacer el doble salto en el aire.")]
        public bool RedirectMomentumOnDoubleJump = true;
        [Tooltip("Multiplicador de gravedad al caer (mayor que al subir para evitar sensacion flotante).")]
        public float FallGravityMultiplier = 1.65f;
        [Tooltip("Corte de velocidad vertical al soltar Salto temprano en salto desde suelo (Short-Hop estilo Smash).")]
        [Range(0.25f, 0.9f)]
        public float ShortHopVelocityCut = 0.5f;
        [Tooltip("Velocidad de caida rapida al pulsar Abajo tras el pico del salto (Fast-Fall estilo Smash).")]
        public float FastFallSpeed = 14.5f;
        public float MaxFallSpeed = 18f;
        public float CoyoteTime = 0.08f;
        public float JumpBufferTime = 0.10f;

        [Header("Orientacion 2.5D (Izquierda / Derecha)")]
        public FacingBehavior FacingMode = FacingBehavior.FaceMovementDirection;
        [Tooltip("1 = empieza mirando a la derecha (+X), -1 = empieza mirando a la izquierda (-X).")]
        public int FacingSign = 1;
        [Tooltip("En Smash Bros no cambias de lado en mitad de un salto solo por mover el stick.")]
        public bool LockFacingInAir = true;
        [Tooltip("Velocidad de giro visual en grados/seg (ej. 1080 = giro muy rapido pero con volumen 3D visible).")]
        public float TurnSpeedDegrees = 1080f;
        [Tooltip("Offset extra en Y por si algun FBX no viniera mirando a +Z.")]
        public float ModelYawOffsetDegrees = 0f;

        [Header("Estado de Lectura (Debug / Futuro Animator)")]
        [SerializeField] private Vector2 currentVelocity;
        [SerializeField] private bool isGrounded;
        [SerializeField] private bool isDashing;
        [SerializeField] private bool isFastFalling;
        [SerializeField] private bool isCrouching;
        [SerializeField] private int airJumpsRemaining;

        private CharacterController controller;
        private Perretes.Combat.DogHealthAndStatus health;
        private float GroundSpeedMultiplier => health != null ? health.GroundSpeedMultiplier : 1f;
        private int baseMaxAirJumps;
        private float currentYaw;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private bool jumpReleasedSinceLaunch;
        private bool currentJumpAllowsShortHop;
        private bool wasGroundedLastFrame;
        private float airborneTime;

        // Deteccion de doble toque para Dash (<- <- / -> ->)
        private int lastTapDir;
        private float lastTapTime = -10f;
        private int prevDigitalHorizDir;

        // Eventos listos para conectar el sistema de animaciones (Salto, Doble Salto, Aterrizaje)
        public event System.Action OnGroundJump;
        public event System.Action OnDoubleJump;
        public event System.Action OnLanded;

        public Vector2 Velocity => currentVelocity;
        public bool IsGrounded => isGrounded;
        /// <summary>True si esta en el suelo o en un micro-bache de menos de 0.08s sin haber saltado (evita saltitos falsos en terrenos 3D).</summary>
        public bool IsGroundedForAnimation => isGrounded || (coyoteTimer > 0f && currentVelocity.y <= 0.1f);
        public bool IsDashing => isDashing;
        public bool IsFastFalling => isFastFalling;
        public bool IsCrouching => isCrouching;
        public int AirJumpsRemaining => airJumpsRemaining;
        public int CurrentFacingSign => FacingSign >= 0 ? 1 : -1;
        public bool IsEarFlying => earFlightRemaining > 0f;
        public float EarFlightRemaining => Mathf.Max(0f, earFlightRemaining);

        private float earFlightRemaining;

        /// <summary>Activa el modo vuelo con orejas durante duration segundos (Ilyas).</summary>
        public void StartEarFlight(float duration)
        {
            earFlightRemaining = Mathf.Max(earFlightRemaining, Mathf.Max(0.5f, duration));
            isFastFalling = false;
            isGrounded = false;
            wasGroundedLastFrame = false;
            coyoteTimer = 0f;
            currentVelocity.y = Mathf.Max(currentVelocity.y, 6.0f);
        }

        public void StopEarFlight()
        {
            earFlightRemaining = 0f;
        }

        /// <summary>Bloquea input de movimiento temporalmente durante habilidades o estados (Dormido/Aturdido).</summary>
        public bool IsMovementLocked { get; set; }

        /// <summary>Applies an extra temporary air jump without losing unused jumps when activated airborne.</summary>
        public void SetTemporaryAirJumpBonus(int bonus)
        {
            MaxAirJumps = Mathf.Max(0, baseMaxAirJumps + bonus);
            airJumpsRemaining = bonus > 0
                ? Mathf.Max(airJumpsRemaining, MaxAirJumps)
                : Mathf.Min(airJumpsRemaining, MaxAirJumps);
        }

        /// <summary>Aplica un empujon externo (Knockback) respetando la fisica 2.5D.</summary>
        public void ApplyExternalImpulse(Vector2 impulse)
        {
            currentVelocity.x = impulse.x;
            if (impulse.y > 0.05f)
            {
                currentVelocity.y = impulse.y;
                isGrounded = false;
                wasGroundedLastFrame = false;
                coyoteTimer = 0f;
                isFastFalling = false;
                currentJumpAllowsShortHop = false;
            }
            else if (impulse.y < -0.05f)
            {
                currentVelocity.y = Mathf.Min(currentVelocity.y, impulse.y);
            }
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Perretes.Combat.DogHealthAndStatus>();
            baseMaxAirJumps = Mathf.Max(0, MaxAirJumps);
            if (RigBinder == null)
            {
                RigBinder = GetComponentInChildren<DogRigBinder>();
            }
            if (StageBounds == null)
            {
                StageBounds = FindFirstObjectByType<StageBounds25D>();
            }

            FacingSign = FacingSign >= 0 ? 1 : -1;
            airJumpsRemaining = MaxAirJumps;
            currentYaw = GetTargetYawForFacing(FacingSign);
            ApplyVisualRotationImmediate();

            if (PlayerPrefs.GetInt("Perretes_AutoFaceOpponent", 0) == 1)
                FacingMode = FacingBehavior.AutoFaceOpponent;
            if (PlayerPrefs.GetInt("Perretes_DoubleTapDash", 1) == 0)
                DoubleTapDashWindow = 0f;
        }

        /// <summary>True si este perro representa a un jugador remoto en Online (su posicion llega por red).</summary>
        public bool IsRemoteNetworkProxy { get; set; }

        private Vector3 lastReceivedNetPos;
        private bool hasReceivedNetPos;
        private float timeSinceNetPacket;

        /// <summary>Actualiza el estado de movimiento de un jugador remoto para que su IK procedural anime localmente.</summary>
        public void ApplyRemoteNetworkMotion(Vector3 targetPos, Vector2 vel, bool grounded, bool dashing, bool crouching, bool fastFalling, int facingSign, float dt)
        {
            // En suelo, anular cualquier velocidad Y negativa (empuje de CharacterController) para no hundir al perro bajo el suelo
            float cleanVelY = grounded && vel.y < 0f ? 0f : vel.y;
            currentVelocity = new Vector2(vel.x, cleanVelY);
            isGrounded = grounded;
            isDashing = dashing;
            isCrouching = crouching;
            isFastFalling = fastFalling;
            FacingSign = facingSign >= 0 ? 1 : -1;

            if (controller != null && controller.enabled)
            {
                controller.enabled = false;
            }

            if (!hasReceivedNetPos)
            {
                hasReceivedNetPos = true;
                lastReceivedNetPos = targetPos;
                timeSinceNetPacket = 0f;
                transform.position = targetPos;
                currentYaw = GetTargetYawForFacing(FacingSign);
                ApplyVisualRotationImmediate();
                return;
            }

            if ((targetPos - lastReceivedNetPos).sqrMagnitude > 0.000001f)
            {
                lastReceivedNetPos = targetPos;
                timeSinceNetPacket = 0f;
            }
            else
            {
                timeSinceNetPacket = Mathf.Min(timeSinceNetPacket + dt, 0.06f);
            }

            // Extrapolacion acotada al tiempo real desde el ultimo paquete (max 35ms) y NUNCA en Y cuando esta en el suelo
            float lead = Mathf.Min(timeSinceNetPacket, 0.035f);
            Vector3 predicted = new Vector3(
                targetPos.x + vel.x * lead,
                grounded ? targetPos.y : (targetPos.y + cleanVelY * lead),
                targetPos.z
            );

            float distSq = (predicted - transform.position).sqrMagnitude;
            if (distSq > 16f)
            {
                transform.position = targetPos;
            }
            else
            {
                float tx = 1f - Mathf.Exp(-26f * dt);
                float ty = 1f - Mathf.Exp(-30f * dt);
                Vector3 cur = transform.position;
                float nextX = Mathf.Lerp(cur.x, predicted.x, tx);
                float nextY = Mathf.Lerp(cur.y, predicted.y, ty);
                if (grounded && nextY < targetPos.y)
                {
                    nextY = targetPos.y;
                }
                transform.position = new Vector3(nextX, nextY, targetPos.z);
            }

            if (!IsMovementLocked)
            {
                SmoothVisualTurnaround(dt);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (earFlightRemaining > 0f)
            {
                earFlightRemaining = Mathf.Max(0f, earFlightRemaining - dt);
            }

            if (IsRemoteNetworkProxy) return;
            // Si el CharacterController esta desactivado (ej. durante el vuelo de K.O. estilo Smash Bros.), no pisar su vuelo ni rotacion!
            if (controller == null || !controller.enabled) return;

            if (dt <= 0f) return;

            float moveX = 0f;
            bool downHeld = false;
            bool downPressedThisFrame = false;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool jumpReleased = false;
            bool sprintHeld = false;

            if (IsPlayerControlled && !IsMovementLocked)
            {
                ReadFighterInputs(
                    out moveX,
                    out downHeld,
                    out downPressedThisFrame,
                    out jumpPressed,
                    out jumpHeld,
                    out jumpReleased,
                    out sprintHeld
                );
            }

            UpdateGroundedTimers(dt, jumpPressed);
            UpdateDashTrigger(moveX, sprintHeld);
            UpdateFacingDirection(moveX);
            UpdateHorizontalVelocity(dt, moveX, downHeld);
            UpdateVerticalVelocity(dt, moveX, jumpPressed, jumpHeld, downHeld, downPressedThisFrame, jumpReleased);
            MoveIn25DPlane(dt);
            SmoothVisualTurnaround(dt);
        }

        private void ReadFighterInputs(
            out float moveX,
            out bool downHeld,
            out bool downPressedThisFrame,
            out bool jumpPressed,
            out bool jumpHeld,
            out bool jumpReleased,
            out bool sprintHeld)
        {
            moveX = 0f;
            downHeld = false;
            downPressedThisFrame = false;
            jumpPressed = false;
            jumpHeld = false;
            jumpReleased = false;
            sprintHeld = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                bool useWasd = InputScheme == FighterInputScheme.AllDevices || InputScheme == FighterInputScheme.Player1_WASD;
                bool useArrows = InputScheme == FighterInputScheme.AllDevices || InputScheme == FighterInputScheme.Player2_Arrows;

                if (useWasd)
                {
                    Key kLeft = PerretesControlBindings.GetKey(1, DogControlAction.MoveLeft);
                    Key kRight = PerretesControlBindings.GetKey(1, DogControlAction.MoveRight);
                    Key kDown = PerretesControlBindings.GetKey(1, DogControlAction.Crouch);
                    Key kJump = PerretesControlBindings.GetKey(1, DogControlAction.Jump);

                    if (kb[kLeft].isPressed) moveX -= 1f;
                    if (kb[kRight].isPressed) moveX += 1f;
                    downHeld |= kb[kDown].isPressed;
                    downPressedThisFrame |= kb[kDown].wasPressedThisFrame;
                    jumpPressed |= kb[kJump].wasPressedThisFrame || (kJump == Key.Space && kb.wKey.wasPressedThisFrame);
                    jumpHeld |= kb[kJump].isPressed || (kJump == Key.Space && kb.wKey.isPressed);
                    jumpReleased |= kb[kJump].wasReleasedThisFrame || (kJump == Key.Space && kb.wKey.wasReleasedThisFrame);
                    sprintHeld |= kb.leftShiftKey.isPressed;
                }

                if (useArrows)
                {
                    Key kLeft2 = PerretesControlBindings.GetKey(2, DogControlAction.MoveLeft);
                    Key kRight2 = PerretesControlBindings.GetKey(2, DogControlAction.MoveRight);
                    Key kDown2 = PerretesControlBindings.GetKey(2, DogControlAction.Crouch);
                    Key kJump2 = PerretesControlBindings.GetKey(2, DogControlAction.Jump);

                    if (kb[kLeft2].isPressed) moveX -= 1f;
                    if (kb[kRight2].isPressed) moveX += 1f;
                    downHeld |= kb[kDown2].isPressed;
                    downPressedThisFrame |= kb[kDown2].wasPressedThisFrame;
                    jumpPressed |= kb[kJump2].wasPressedThisFrame || (InputScheme == FighterInputScheme.Player2_Arrows && kb.numpad0Key.wasPressedThisFrame);
                    jumpHeld |= kb[kJump2].isPressed || (InputScheme == FighterInputScheme.Player2_Arrows && kb.numpad0Key.isPressed);
                    jumpReleased |= kb[kJump2].wasReleasedThisFrame || (InputScheme == FighterInputScheme.Player2_Arrows && kb.numpad0Key.wasReleasedThisFrame);
                    sprintHeld |= kb.rightShiftKey.isPressed;
                }
            }

            Gamepad gp = null;
            if (Gamepad.all.Count > 0)
            {
                if (InputScheme == FighterInputScheme.Player2_Arrows)
                    gp = Gamepad.all.Count >= 2 ? Gamepad.all[1] : null;
                else
                    gp = Gamepad.all[0];
            }
            if (gp != null)
            {
                float stickX = gp.leftStick.x.ReadValue();
                float dpadX = gp.dpad.x.ReadValue();
                if (Mathf.Abs(stickX) > 0.18f) moveX += stickX;
                if (Mathf.Abs(dpadX) > 0.18f) moveX += dpadX;

                float stickY = gp.leftStick.y.ReadValue();
                downHeld |= stickY < -0.55f || gp.dpad.down.isPressed;
                downPressedThisFrame |= gp.dpad.down.wasPressedThisFrame;

                jumpPressed |= gp.buttonSouth.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame;
                jumpHeld |= gp.buttonSouth.isPressed || gp.buttonNorth.isPressed || stickY > 0.55f || gp.dpad.up.isPressed;
                jumpReleased |= gp.buttonSouth.wasReleasedThisFrame || gp.buttonNorth.wasReleasedThisFrame;

                sprintHeld |= gp.rightTrigger.isPressed || gp.leftStickButton.isPressed;
            }

            moveX = Mathf.Clamp(moveX, -1f, 1f);
        }

        private void UpdateGroundedTimers(float dt, bool jumpPressed)
        {
            isGrounded = controller.isGrounded;
            if (isGrounded)
            {
                if (!wasGroundedLastFrame && airborneTime > 0.12f)
                {
                    OnLanded?.Invoke();
                    PerretesAudioManager.Instance?.PlayLand();
                }
                airborneTime = 0f;
                coyoteTimer = CoyoteTime;
                airJumpsRemaining = MaxAirJumps;
                isFastFalling = false;
            }
            else
            {
                airborneTime += dt;
                coyoteTimer -= dt;
            }
            wasGroundedLastFrame = isGrounded;

            if (jumpPressed)
            {
                jumpBufferTimer = JumpBufferTime;
            }
            else
            {
                jumpBufferTimer -= dt;
            }
        }

        private void UpdateDashTrigger(float moveX, bool sprintHeld)
        {
            int digitalDir = moveX > 0.45f ? 1 : (moveX < -0.45f ? -1 : 0);

            // Detectar doble toque rapido <- <- o -> -> (clasico de Street Fighter / Tekken / Smash)
            if (digitalDir != 0 && prevDigitalHorizDir == 0 && isGrounded)
            {
                if (digitalDir == lastTapDir && (Time.time - lastTapTime) <= DoubleTapDashWindow)
                {
                    if (!isDashing) PerretesAudioManager.Instance?.PlayDash();
                    isDashing = true;
                    currentVelocity.x = digitalDir * DashInitialBurst * GroundSpeedMultiplier;
                }
                lastTapDir = digitalDir;
                lastTapTime = Time.time;
            }
            prevDigitalHorizDir = digitalDir;

            if (sprintHeld && Mathf.Abs(moveX) > 0.2f && isGrounded)
            {
                isDashing = true;
            }

            if (Mathf.Abs(moveX) < 0.1f)
            {
                isDashing = false;
            }
        }

        private void UpdateFacingDirection(float moveX)
        {
            if (!isGrounded && LockFacingInAir && !IsEarFlying)
            {
                return;
            }

            if (FacingMode == FacingBehavior.AutoFaceOpponent && OpponentTarget != null)
            {
                float dx = OpponentTarget.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.05f)
                {
                    FacingSign = dx >= 0f ? 1 : -1;
                }
            }
            else
            {
                if (moveX > 0.1f) FacingSign = 1;
                else if (moveX < -0.1f) FacingSign = -1;
            }
        }

        private void UpdateHorizontalVelocity(float dt, float moveX, bool downHeld)
        {
            isCrouching = isGrounded && downHeld && Mathf.Abs(moveX) < 0.2f;

            if (isGrounded)
            {
                if (isCrouching || Mathf.Abs(moveX) < 0.05f)
                {
                    currentVelocity.x = Mathf.MoveTowards(currentVelocity.x, 0f, GroundDeceleration * dt);
                }
                else
                {
                    bool movingBackward = (FacingMode == FacingBehavior.AutoFaceOpponent && OpponentTarget != null)
                                          && (Mathf.Sign(moveX) != FacingSign);

                    float targetSpeed = isDashing && !movingBackward
                        ? DashRunSpeed
                        : (movingBackward ? WalkBackwardSpeed : WalkSpeed);

                    float targetVelX = moveX * targetSpeed * GroundSpeedMultiplier;
                    currentVelocity.x = Mathf.MoveTowards(currentVelocity.x, targetVelX, GroundAcceleration * dt);
                }
            }
            else
            {
                // Air-drift estilo Super Smash Bros (aun mas agil mientras vuela con las orejas!)
                float maxAirX = IsEarFlying ? AirMaxHorizontalSpeed * 1.25f : AirMaxHorizontalSpeed;
                float airAccel = IsEarFlying ? AirAcceleration * 1.5f : AirAcceleration;
                if (Mathf.Abs(moveX) > 0.05f)
                {
                    currentVelocity.x = Mathf.MoveTowards(currentVelocity.x, moveX * maxAirX, airAccel * dt);
                }
                else if (IsEarFlying)
                {
                    currentVelocity.x = Mathf.MoveTowards(currentVelocity.x, 0f, airAccel * 0.65f * dt);
                }
            }
        }

        private void UpdateVerticalVelocity(
            float dt,
            float moveX,
            bool jumpPressedThisFrame,
            bool jumpHeld,
            bool downHeld,
            bool downPressedThisFrame,
            bool jumpReleased)
        {
            // MODO VUELO CON OREJAS (Ilyas): control aereo libre 2.5D con flotacion suave
            if (IsEarFlying)
            {
                isFastFalling = false;
                float targetVy;
                if (jumpHeld)
                {
                    targetVy = 5.8f;
                }
                else if (downHeld)
                {
                    targetVy = -6.2f;
                }
                else
                {
                    // Flotacion suave acompasada con el aleteo de las orejas
                    targetVy = Mathf.Sin(Time.time * 16f) * 0.75f + 0.15f;
                }

                float maxCeiling = StageBounds != null ? Mathf.Max(6.5f, StageBounds.CeilingY - 1.2f) : 8.5f;
                if (transform.position.y >= maxCeiling && targetVy > 0f)
                {
                    targetVy = 0f;
                }

                currentVelocity.y = Mathf.MoveTowards(currentVelocity.y, targetVy, 24f * dt);
                return;
            }

            // Gravedad base derivada exactamente de JumpHeight y TimeToJumpApex: g = 2*h / t^2, v0 = g * t
            float baseGravity = (2f * JumpHeight) / Mathf.Max(0.05f, TimeToJumpApex * TimeToJumpApex);
            float jumpVelocity = baseGravity * TimeToJumpApex;

            // 1. Salto desde el suelo (o dentro de CoyoteTime)
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                currentVelocity.y = jumpVelocity;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                isGrounded = false;
                wasGroundedLastFrame = false;
                isFastFalling = false;
                jumpReleasedSinceLaunch = false;
                currentJumpAllowsShortHop = true;
                OnGroundJump?.Invoke();
                PerretesAudioManager.Instance?.PlayJump(isDoubleJump: false);
                return;
            }

            // 2. Doble Salto en el aire (estilo Super Smash Bros)
            if (jumpPressedThisFrame && !isGrounded && coyoteTimer <= 0f && airJumpsRemaining > 0)
            {
                airJumpsRemaining--;
                float doubleJumpVel = jumpVelocity * Mathf.Sqrt(Mathf.Max(0.1f, DoubleJumpHeightMultiplier));
                currentVelocity.y = doubleJumpVel;
                jumpBufferTimer = 0f;
                isFastFalling = false;
                jumpReleasedSinceLaunch = false;
                // En Smash Bros, el doble salto siempre tiene altura completa (sin corte por Short-Hop accidental)
                currentJumpAllowsShortHop = false;

                if (RedirectMomentumOnDoubleJump && Mathf.Abs(moveX) > 0.15f)
                {
                    currentVelocity.x = moveX * AirMaxHorizontalSpeed;
                    if (FacingMode == FacingBehavior.FaceMovementDirection)
                    {
                        FacingSign = moveX > 0f ? 1 : -1;
                    }
                }

                OnDoubleJump?.Invoke();
                PerretesAudioManager.Instance?.PlayJump(isDoubleJump: true);
                return;
            }

            if (jumpReleased)
            {
                jumpReleasedSinceLaunch = true;
            }

            if (isGrounded && currentVelocity.y <= 0f)
            {
                // Empuje firme hacia el suelo para que CharacterController no pierda contacto en terrenos 3D con relieve
                currentVelocity.y = -5.5f;
                return;
            }

            // Short-Hop (solo en el primer salto desde suelo): si suelta Salto subiendo, recortar impulso
            if (currentJumpAllowsShortHop && currentVelocity.y > 0f && jumpReleasedSinceLaunch)
            {
                currentVelocity.y *= ShortHopVelocityCut;
                jumpReleasedSinceLaunch = false;
            }

            // Fast-Fall estilo Super Smash Bros: pulsar Abajo en el apice o cayendo acelera al suelo
            if (!isGrounded && currentVelocity.y <= 1.2f && (downPressedThisFrame || (downHeld && currentVelocity.y < 0f)))
            {
                isFastFalling = true;
            }

            if (isFastFalling)
            {
                currentVelocity.y = -FastFallSpeed;
            }
            else
            {
                float gravityMult = currentVelocity.y > 0f ? 1f : FallGravityMultiplier;
                currentVelocity.y -= baseGravity * gravityMult * dt;
                currentVelocity.y = Mathf.Max(currentVelocity.y, -MaxFallSpeed);
            }
        }

        private void MoveIn25DPlane(float dt)
        {
            float targetPlaneZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;
            float zCorrection = targetPlaneZ - transform.position.z;

            Vector3 delta = new Vector3(
                currentVelocity.x * dt,
                currentVelocity.y * dt,
                zCorrection
            );

            CollisionFlags flags = controller.Move(delta);

            // Si choca con un techo, frenar subida
            if ((flags & CollisionFlags.Above) != 0 && currentVelocity.y > 0f)
            {
                currentVelocity.y = 0f;
            }

            // Clamping estricto de muros laterales del ring (Street Fighter / Tekken) y plano Z
            Vector3 pos = transform.position;
            pos.z = targetPlaneZ;

            if (StageBounds != null)
            {
                float clampedX = StageBounds.ClampFighterX(pos.x, controller.radius);
                if (!Mathf.Approximately(clampedX, pos.x))
                {
                    pos.x = clampedX;
                    currentVelocity.x = 0f;
                }

                // Si cae a la Blast Zone inferior (modo plataforma Smash), reaparecer en el centro del ring
                if (pos.y < StageBounds.BlastZoneBottomY)
                {
                    RespawnAtStageCenter();
                    return;
                }
            }

            transform.position = pos;
        }

        private void RespawnAtStageCenter()
        {
            Vector3 deathPos = transform.position;
            var vfxAgent = GetComponent<Perretes.VFX.DogSmashVisualAgent>();
            var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
            if (feelDir != null)
            {
                Color beamCol = vfxAgent != null ? vfxAgent.CurrentSlotColor : new Color(0.93f, 0.26f, 0.27f, 1f);
                feelDir.TriggerBlastZoneKOExplosion(deathPos, beamCol);
            }
            if (PerretesAudioManager.Instance != null)
            {
                PerretesAudioManager.Instance.PlayKO();
            }

            controller.enabled = false;
            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;
            transform.position = new Vector3(0f, 2.0f, planeZ);
            currentVelocity = Vector2.zero;
            isFastFalling = false;
            controller.enabled = true;
        }

        private float GetTargetYawForFacing(int sign)
        {
            // Nuestro modelo DogRig_v1 mira hacia +Z local:
            // +90 grados en Y = mira a la derecha (+X); -90 grados en Y = mira a la izquierda (-X).
            return (sign >= 0 ? 90f : -90f) + ModelYawOffsetDegrees;
        }

        private void SmoothVisualTurnaround(float dt)
        {
            float targetYaw = GetTargetYawForFacing(FacingSign);
            currentYaw = Mathf.MoveTowardsAngle(currentYaw, targetYaw, TurnSpeedDegrees * dt);
            Transform targetTransform = VisualRoot != null ? VisualRoot : transform;
            targetTransform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        }

        /// <summary>Alinea al instante la rotacion visual del perro con su FacingSign actual.</summary>
        public void SnapVisualFacingImmediate()
        {
            FacingSign = FacingSign >= 0 ? 1 : -1;
            currentYaw = GetTargetYawForFacing(FacingSign);
            ApplyVisualRotationImmediate();
        }

        /// <summary>Restaura posicion, rotacion, velocidad y CharacterController limpiamente al revivir (Modo Cadenas).</summary>
        public void ResetForRespawn(Vector3 spawnPos, int facingSign, bool enableController)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;

            transform.position = spawnPos;
            FacingSign = facingSign >= 0 ? 1 : -1;
            currentYaw = GetTargetYawForFacing(FacingSign);
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            ApplyVisualRotationImmediate();

            currentVelocity = Vector2.zero;
            isGrounded = false;
            wasGroundedLastFrame = false;
            isDashing = false;
            isCrouching = false;
            isFastFalling = false;
            airborneTime = 0f;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            airJumpsRemaining = MaxAirJumps;
            IsMovementLocked = false;
            earFlightRemaining = 0f;

            if (controller != null && enableController)
            {
                controller.enabled = true;
            }
        }

        private void ApplyVisualRotationImmediate()
        {
            Transform targetTransform = VisualRoot != null ? VisualRoot : transform;
            targetTransform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        }
    }
}
