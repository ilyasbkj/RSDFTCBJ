using System.Collections.Generic;
using Perretes.Combat;
using Perretes.Movement;
using Perretes.Rigging;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.VFX
{
    /// <summary>
    /// Agente visual individual estilo Super Smash Bros. Ultimate para cada perro luchador.
    /// Gestiona con 0 allocaciones por frame:
    ///   1. Material estilizado Perretes/SmashFighter + Hit-Flash instantaneo via MaterialPropertyBlock.
    ///   2. Vibracion asimetrica de Hitlag a 58 Hz solo en el modelo visual del defensor.
    ///   3. Exageracion cartoon (Smear de mandibula/cabeza durante los frames activos del mordisco).
    ///   4. Sombra de contacto vertical (Grounded Blob Shadow) sobre suelo y plataformas flotantes.
    ///   5. Indicador triangular flotante P1..P4 (con el color oficial Smash del puerto del jugador).
    ///   6. Burbuja comica de sueno (Zzz) cuando Lola duerme al rival con el libro.
    ///   7. Estela parabolica de humo celular Voronoi cuando el perro sale volando por Knockback.
    /// </summary>
    [DisallowMultipleComponent]
    public class DogSmashVisualAgent : MonoBehaviour
    {
        private static readonly int PropHitFlashAmount = Shader.PropertyToID("_HitFlashAmount");
        private static readonly int PropHitFlashColor = Shader.PropertyToID("_HitFlashColor");
        private static readonly int PropPlayerAccent = Shader.PropertyToID("_PlayerAccentColor");
        private static readonly int PropRingColor = Shader.PropertyToID("_RingColor");
        private static readonly int PropShadowColor = Shader.PropertyToID("_ShadowColor");

        private static readonly Color[] SmashSlotColors =
        {
            new Color(0.93f, 0.26f, 0.27f, 1f), // P1 Rojo
            new Color(0.23f, 0.51f, 0.96f, 1f), // P2 Azul
            new Color(0.96f, 0.68f, 0.12f, 1f), // P3 Amarillo
            new Color(0.13f, 0.77f, 0.45f, 1f)  // P4 Verde
        };

        [Header("Opciones Visuales Smash Bros")]
        public bool EnableGroundedBlobShadow = true;
        public bool EnableOverheadPlayerBadge = true;
        public bool EnableBiteHeadSmear = true;
        public float BlobShadowBaseWidth = 0.88f;
        public float BlobShadowBaseDepth = 0.54f;
        public float OverheadBadgeHeight = 1.12f;

        private DogFighterMovement25D movement;
        private DogHealthAndStatus health;
        private DogCombatController combat;
        private DogRigBinder rigBinder;

        private readonly List<Renderer> bodyRenderers = new List<Renderer>();
        private readonly List<Material[]> originalBodyMaterials = new List<Material[]>();
        private readonly List<Material[]> stealthGhostMaterials = new List<Material[]>();
        private bool stealthVisualActive;
        private float stealthFootstepTimer;
        private MaterialPropertyBlock mpb;

        // Hit-Flash
        private float hitFlashTimer;
        private float hitFlashDuration = 0.055f;
        private Color hitFlashColor = new Color(2.0f, 1.95f, 1.85f, 1f);

        // Vibracion asimetrica de Hitlag (solo VisualRoot)
        private Transform shakeTarget;
        private Vector3 shakeBaseLocalPos;
        private bool shakeBaseCaptured;
        private float hitlagShakeRemaining;
        private float hitlagShakeAmplitude;
        private Vector2 hitlagShakeAxis = Vector2.right;

        // Smear de cabeza al morder
        private Vector3 headBaseScale = Vector3.one;
        private bool headScaleCaptured;
        private float currentHeadSmear = 1f;

        // Sombra vertical Blob Shadow
        private Transform blobShadowTransform;
        private MeshRenderer blobShadowRenderer;
        private MaterialPropertyBlock blobMpb;

        // Indicador flotante P1..P4
        private Transform badgeRoot;
        private TextMeshPro badgeLabelTmp;
        private TextMeshPro badgeArrowTmp;
        private int lastRenderedSlot = -99;
        private bool lastRenderedDummy;

        // Burbuja de sueno Zzz + Estrellas giratorias de Aturdimiento (Stun) + Aura de Furia Canina
        private GameObject sleepBubbleRoot;
        private float sleepZzzEmitTimer;
        private GameObject stunStarsRoot;
        private Transform[] stunStarTransforms;
        private TextMeshPro stunLabelTmp;
        private float rageAuraTimer;

        // Estela de humo Voronoi en lanzamientos fuertes + deteccion de Fast-Fall y Dash/Skid
        private float knockbackTrailWindow;
        private Vector3 lastKnockbackSmokePos;
        private bool prevWasDashing;
        private bool prevWasFastFalling;
        private float prevVelXForSkid;
        private float skidCooldown;
        private float lastAirborneVelY;

        // Animacion de K.O. saliendo volando de la arena (estilo Super Smash Bros. + Star-KO)
        private bool isKOFlyingOut;
        private bool isStarKOFlight;
        private Vector3 preKOScale = Vector3.one;
        private bool koVisualsHidden;
        private float koFlyElapsed;
        private float koSmokeEmitTimer;
        private Vector3 koFlyVelocity;
        private Vector3 koSpinEulerPerSec;
        private CharacterController cachedController;

        private bool isShowroomScene;

        public Color CurrentSlotColor
        {
            get
            {
                if (health == null) return SmashSlotColors[0];
                int idx = Mathf.Clamp(health.PlayerSlotIndex - 1, 0, SmashSlotColors.Length - 1);
                return SmashSlotColors[idx];
            }
        }

        private void Awake()
        {
            movement = GetComponent<DogFighterMovement25D>();
            health = GetComponent<DogHealthAndStatus>();
            combat = GetComponent<DogCombatController>();
            rigBinder = GetComponentInChildren<DogRigBinder>();
            cachedController = GetComponent<CharacterController>();
            mpb = new MaterialPropertyBlock();
            blobMpb = new MaterialPropertyBlock();

            string sceneName = SceneManager.GetActiveScene().name;
            isShowroomScene = sceneName.Contains("MainMenu");

            CacheAndUpgradeBodyRenderers();
            CaptureShakeAndHeadTargets();

            if (!isShowroomScene)
            {
                if (EnableGroundedBlobShadow) BuildBlobShadow();
                if (EnableOverheadPlayerBadge) BuildOverheadBadge();
                BuildSleepBubble();
            }
        }

        private void OnEnable()
        {
            if (movement != null)
            {
                movement.OnGroundJump += HandleGroundJump;
                movement.OnDoubleJump += HandleDoubleJump;
                movement.OnLanded += HandleLanded;
            }
            if (health != null)
            {
                health.OnDamaged += HandleDamaged;
                health.OnHealed += HandleHealed;
                health.OnStatusChanged += HandleStatusChanged;
                health.OnKO += HandleKO;
            }
        }

        private void OnDisable()
        {
            if (movement != null)
            {
                movement.OnGroundJump -= HandleGroundJump;
                movement.OnDoubleJump -= HandleDoubleJump;
                movement.OnLanded -= HandleLanded;
            }
            if (health != null)
            {
                health.OnDamaged -= HandleDamaged;
                health.OnHealed -= HandleHealed;
                health.OnStatusChanged -= HandleStatusChanged;
                health.OnKO -= HandleKO;
            }
            ResetVisualOffsetsImmediate();
        }

        private void CacheAndUpgradeBodyRenderers()
        {
            bodyRenderers.Clear();
            Shader smashShader = Shader.Find("Perretes/SmashFighter");

            var allRends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                string n = r.gameObject.name;
                if (n.Contains("Blunt") || n.Contains("Libro") || n.Contains("Book") || n.Contains("BlobShadow") || n.Contains("Sleep"))
                    continue;

                // Solo cuerpos/mallas del perro (SkinnedMeshRenderer o mallas del rig)
                if (r is SkinnedMeshRenderer smr)
                {
                    bodyRenderers.Add(r);

                    // Detectar si es una submalla diminuta de bigotes/dientes/ojos (< 0.28m) para no ponerle reborde negro
                    bool isTinyFacialDetail = smr.sharedMesh != null && smr.sharedMesh.bounds.size.magnitude < 0.28f;

                    // Si un prefab nuevo aun tiene URP/Lit, actualizar instancia limpia al shader SmashFighter conservando su textura
                    Material shared = r.sharedMaterial;
                    if (smashShader != null && shared != null && shared.shader != smashShader)
                    {
                        string texProp = shared.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        Texture baseTex = shared.HasProperty(texProp) ? shared.GetTexture(texProp) : null;
                        Vector2 texScale = shared.HasProperty(texProp) ? shared.GetTextureScale(texProp) : Vector2.one;
                        Vector2 texOffset = shared.HasProperty(texProp) ? shared.GetTextureOffset(texProp) : Vector2.zero;
                        Color baseCol = shared.HasProperty("_BaseColor") ? shared.GetColor("_BaseColor")
                            : (shared.HasProperty("_Color") ? shared.GetColor("_Color") : Color.white);

                        var upgraded = new Material(smashShader)
                        {
                            name = shared.name + (isTinyFacialDetail ? "_SmashDetailRuntime" : "_SmashBodyRuntime")
                        };
                        if (baseTex != null)
                        {
                            upgraded.SetTexture("_BaseMap", baseTex);
                            upgraded.SetTextureScale("_BaseMap", texScale);
                            upgraded.SetTextureOffset("_BaseMap", texOffset);
                        }
                        upgraded.SetColor("_BaseColor", baseCol);
                        upgraded.SetFloat("_OutlineWidth", isTinyFacialDetail ? 0.0f : 1.38f);
                        r.sharedMaterial = upgraded;
                    }
                }
            }

            ApplyMaterialPropertyBlock(0f, hitFlashColor);
        }

        private void CaptureShakeAndHeadTargets()
        {
            if (movement != null && movement.VisualRoot != null && movement.VisualRoot != transform)
            {
                shakeTarget = movement.VisualRoot;
            }
            else if (rigBinder != null && rigBinder.transform != transform)
            {
                shakeTarget = rigBinder.transform;
            }
            else if (transform.childCount > 0)
            {
                shakeTarget = transform.GetChild(0);
            }

            if (shakeTarget != null)
            {
                shakeBaseLocalPos = shakeTarget.localPosition;
                shakeBaseCaptured = true;
            }

            if (rigBinder != null && rigBinder.Head != null)
            {
                headBaseScale = rigBinder.Head.localScale;
                headScaleCaptured = true;
            }
        }

        public void TriggerHitFlash(Color flashCol, float duration = 0.055f)
        {
            hitFlashColor = flashCol;
            hitFlashDuration = Mathf.Max(0.02f, duration);
            hitFlashTimer = hitFlashDuration;
            ApplyMaterialPropertyBlock(1f, hitFlashColor);
        }

        public void StartHitlagVibration(float durationUnscaled, float amplitude, Vector2 hitDirection)
        {
            hitlagShakeRemaining = Mathf.Max(hitlagShakeRemaining, durationUnscaled);
            hitlagShakeAmplitude = Mathf.Max(hitlagShakeAmplitude, amplitude);
            if (hitDirection.sqrMagnitude > 0.001f)
                hitlagShakeAxis = hitDirection.normalized;
            else
                hitlagShakeAxis = Vector2.right;
        }

        public void EnableKnockbackSmokeWindow(float duration = 0.55f)
        {
            knockbackTrailWindow = Mathf.Max(knockbackTrailWindow, duration);
            lastKnockbackSmokePos = transform.position;
        }

        private void ResetVisualOffsetsImmediate()
        {
            if (shakeTarget != null && shakeBaseCaptured)
                shakeTarget.localPosition = shakeBaseLocalPos;
            if (rigBinder != null && rigBinder.Head != null && headScaleCaptured)
                rigBinder.Head.localScale = headBaseScale;
            ApplyMaterialPropertyBlock(0f, hitFlashColor);
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            float dt = Time.deltaTime;

            // 0. Animacion de K.O. saliendo volando fuera de la arena (estilo Super Smash Bros.)
            if (isKOFlyingOut)
            {
                if (health != null && !health.IsKO)
                {
                    RestoreAfterKOFlyOut();
                }
                else
                {
                    UpdateSmashKOFlyOut(dt);
                    return;
                }
            }
            if (koVisualsHidden)
            {
                if (health != null && !health.IsKO)
                {
                    RestoreAfterKOFlyOut();
                }
                return;
            }

            // 1. Hit-Flash (usa tiempo unscaled para brillar justo en los primeros 2 frames del Hitlag!)
            UpdateStealthInvisibilityVisuals();

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= udt;
                float amt = hitFlashTimer > 0f ? Mathf.Clamp01(hitFlashTimer / hitFlashDuration) : 0f;
                ApplyMaterialPropertyBlock(amt > 0.25f ? 1f : amt * 2f, hitFlashColor);
            }

            // 2. Vibracion asimetrica de Hitlag (58 Hz en el defensor mientras el tiempo esta congelado)
            if (hitlagShakeRemaining > 0f)
            {
                hitlagShakeRemaining -= udt;
                if (shakeTarget != null && shakeBaseCaptured)
                {
                    if (hitlagShakeRemaining > 0f)
                    {
                        float wave = Mathf.Sin(Time.unscaledTime * 365f);
                        Vector3 worldOffset = new Vector3(hitlagShakeAxis.x, hitlagShakeAxis.y * 0.35f, 0f) * (wave * hitlagShakeAmplitude);
                        Vector3 localOffset = shakeTarget.parent != null
                            ? shakeTarget.parent.InverseTransformVector(worldOffset)
                            : worldOffset;
                        shakeTarget.localPosition = shakeBaseLocalPos + localOffset;
                    }
                    else
                    {
                        shakeTarget.localPosition = shakeBaseLocalPos;
                        hitlagShakeAmplitude = 0f;
                    }
                }
            }

            if (isShowroomScene || dt <= 0f) return;

            // 3. Detectar eventos continuos de movimiento (Dash Burst, Pivot Skid, Fast-Fall Spark, Knockback Smoke)
            UpdateMovementVfxTriggers(dt);

            // 4. Burbuja y Zzz de estado Dormido + Estrellas de Aturdimiento + Aura de Furia Canina / Muerte Subita
            UpdateSleepBubbleVfx(dt);
            UpdateStunOrbitVfx(dt);
            UpdateRageAndSuddenDeathAura(dt);
        }

        private void LateUpdate()
        {
            // 1. Smear cartoon de cabeza durante frames activos de mordisco basico
            if (EnableBiteHeadSmear && rigBinder != null && rigBinder.Head != null && headScaleCaptured)
            {
                bool bitingActive = combat != null
                                    && combat.CurrentPhase == CombatActionPhase.Active
                                    && combat.CurrentAbility != null
                                    && combat.CurrentAbility.EffectType == DogAbilityEffectType.MeleeHit;

                float targetSmear = bitingActive ? 1.20f : 1.0f;
                currentHeadSmear = Mathf.Lerp(currentHeadSmear, targetSmear, Time.unscaledDeltaTime * 28f);
                rigBinder.Head.localScale = headBaseScale * currentHeadSmear;
            }

            if (isShowroomScene) return;

            // 2. Actualizar sombra vertical Blob Shadow sobre suelo / plataformas flotantes
            UpdateBlobShadow();

            // 3. Actualizar indicador flotante P1..P4 siempre derecho (sin rotar con el giro del perro)
            UpdateOverheadBadge();
        }

        private void UpdateMovementVfxTriggers(float dt)
        {
            if (movement == null) return;

            if (!movement.IsGrounded)
            {
                lastAirborneVelY = movement.Velocity.y;
            }

            // A) Inicio de Dash (cono de polvo trasero estilo Smash)
            bool dashingNow = movement.IsDashing && movement.IsGrounded && Mathf.Abs(movement.Velocity.x) > 3.5f;
            if (dashingNow && !prevWasDashing)
            {
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null) dir.SpawnDashDust(transform.position, movement.CurrentFacingSign);
            }
            prevWasDashing = dashingNow;

            // B) Frenazo / Pivot Skid al cambiar bruscamente de direccion corriendo
            if (skidCooldown > 0f) skidCooldown -= dt;
            if (movement.IsGrounded && skidCooldown <= 0f)
            {
                float vx = movement.Velocity.x;
                if (Mathf.Abs(prevVelXForSkid) > 6.2f && Mathf.Abs(vx) < Mathf.Abs(prevVelXForSkid) - 1.8f && (vx * prevVelXForSkid <= 0.5f))
                {
                    skidCooldown = 0.28f;
                    int skidDir = prevVelXForSkid >= 0f ? 1 : -1;
                    var dir = SmashVisualFeelDirector.EnsureInstance();
                    if (dir != null) dir.SpawnPivotSkidDust(transform.position, skidDir);
                }
            }
            prevVelXForSkid = movement.Velocity.x;

            // C) Fast-Fall Spark (estrella brillante de 4 puntas en el hombro al pulsar Abajo en el aire)
            bool fastFallNow = movement.IsFastFalling && !movement.IsGrounded;
            if (fastFallNow && !prevWasFastFalling)
            {
                Vector3 sparkPos = transform.position + new Vector3(movement.CurrentFacingSign * 0.22f, 0.58f, -0.25f);
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null) dir.SpawnFastFallSpark(sparkPos);
            }
            prevWasFastFalling = fastFallNow;

            // D) Estela parabolica de humo Voronoi al salir volando por Knockback
            if (knockbackTrailWindow > 0f)
            {
                knockbackTrailWindow -= dt;
                float speed = movement.Velocity.magnitude;
                if (speed > 7.2f)
                {
                    float dist = Vector3.Distance(transform.position, lastKnockbackSmokePos);
                    if (dist >= 0.34f)
                    {
                        lastKnockbackSmokePos = transform.position;
                        var dir = SmashVisualFeelDirector.EnsureInstance();
                        if (dir != null)
                        {
                            dir.SpawnKnockbackSmokePuff(
                                transform.position + Vector3.up * 0.38f,
                                -movement.Velocity.normalized,
                                Mathf.Clamp01((speed - 6f) / 14f)
                            );
                        }
                    }
                }
            }
        }

        private void HandleGroundJump()
        {
            if (isShowroomScene) return;
            float horizSpeed = movement != null ? movement.Velocity.x : 0f;
            var dir = SmashVisualFeelDirector.EnsureInstance();
            if (dir != null) dir.SpawnGroundJumpDust(transform.position, horizSpeed);
        }

        private void HandleDoubleJump()
        {
            if (isShowroomScene) return;
            var dir = SmashVisualFeelDirector.EnsureInstance();
            if (dir != null) dir.SpawnDoubleJumpAirRing(transform.position + Vector3.up * 0.08f, CurrentSlotColor);
        }

        private void HandleLanded()
        {
            if (isShowroomScene) return;
            float impactSpeed = Mathf.Abs(lastAirborneVelY);
            var dir = SmashVisualFeelDirector.EnsureInstance();
            if (dir != null) dir.SpawnLandingDustRing(transform.position, impactSpeed);
            lastAirborneVelY = 0f;
        }

        private void HandleDamaged(DogHealthAndStatus target, float damageAmount)
        {
            TriggerHitFlash(new Color(2.2f, 2.05f, 1.85f, 1f), 0.06f);
            EnableKnockbackSmokeWindow(0.60f);
        }

        private void HandleHealed(DogHealthAndStatus target, float healedAmount)
        {
            TriggerHitFlash(new Color(0.45f, 1.85f, 0.85f, 1f), 0.10f);
            if (!isShowroomScene)
            {
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null) dir.SpawnHealSparkles(transform.position + Vector3.up * 0.45f);
                DogCartoonPopVfx.SpawnHealCallout(transform.position + Vector3.up * 0.85f, healedAmount);
            }
        }

        private void HandleStatusChanged(DogHealthAndStatus target, DogStatusType status, float duration)
        {
            if (sleepBubbleRoot != null)
            {
                bool sleeping = status == DogStatusType.Sleep;
                if (sleepBubbleRoot.activeSelf && !sleeping && !isShowroomScene)
                {
                    var dir = SmashVisualFeelDirector.EnsureInstance();
                    if (dir != null) dir.SpawnFastFallSpark(sleepBubbleRoot.transform.position);
                }
                sleepBubbleRoot.SetActive(sleeping);
            }
        }

        private void HandleKO(DogHealthAndStatus target)
        {
            if (isShowroomScene) return;
            var dir = SmashVisualFeelDirector.EnsureInstance();

            // En Maniqui de Entrenamiento mantener explosion instantanea y respawn rapido en el sitio
            if (target != null && target.IsTrainingDummy)
            {
                if (dir != null) dir.TriggerBlastZoneKOExplosion(transform.position, CurrentSlotColor);
                return;
            }

            // En partida real (Local / Online): lanzar al perro volando fuera de la arena como en Super Smash Bros!
            StartSmashKOFlyOut(target != null ? target.LastKnockbackDir : new Vector2(0.8f, 0.6f));
        }

        private void StartSmashKOFlyOut(Vector2 launchDir2D)
        {
            if (isKOFlyingOut || koVisualsHidden) return;

            isKOFlyingOut = true;
            isStarKOFlight = Random.value < 0.35f;
            preKOScale = transform.localScale;
            koFlyElapsed = 0f;
            koSmokeEmitTimer = 0f;

            if (movement != null)
            {
                movement.IsMovementLocked = true;
            }
            if (cachedController == null) cachedController = GetComponent<CharacterController>();
            if (cachedController != null) cachedController.enabled = false;

            if (blobShadowRenderer != null) blobShadowRenderer.enabled = false;
            if (badgeRoot != null) badgeRoot.gameObject.SetActive(false);
            if (sleepBubbleRoot != null) sleepBubbleRoot.SetActive(false);
            if (stunStarsRoot != null) stunStarsRoot.SetActive(false);

            Vector2 norm = launchDir2D.sqrMagnitude > 0.001f ? launchDir2D.normalized : new Vector2(0.8f, 0.6f);
            float sx = Mathf.Abs(norm.x) < 0.25f ? (Random.value >= 0.5f ? 0.78f : -0.78f) : norm.x;
            float sy = Mathf.Clamp(norm.y, 0.45f, 0.90f);
            Vector2 finalDir = new Vector2(sx, sy).normalized;

            if (isStarKOFlight)
            {
                // Star-K.O. estilo Smash Bros: sale volando hacia el fondo del cielo haciendose pequeñito hasta "*PING!*"
                koFlyVelocity = new Vector3(sx * 4.5f, 11.5f, 18.0f);
                koSpinEulerPerSec = new Vector3(720f, 960f, 840f);
            }
            else
            {
                koFlyVelocity = new Vector3(finalDir.x * 26.5f, finalDir.y * 23.0f, Random.Range(-3.2f, 3.2f));
                koSpinEulerPerSec = new Vector3(
                    Random.Range(540f, 820f) * (sx >= 0f ? -1f : 1f),
                    Random.Range(260f, 440f),
                    Random.Range(620f, 920f) * (sx >= 0f ? -1f : 1f)
                );
            }

            TriggerHitFlash(new Color(2.5f, 0.45f, 0.45f, 1f), 0.16f);
        }

        private void UpdateSmashKOFlyOut(float dt)
        {
            if (dt <= 0f) return;
            koFlyElapsed += dt;

            // Vuelo parabolico acelerado hacia el Blast Zone (o Star-KO hacia el cielo) con giro caricaturesco
            transform.position += koFlyVelocity * dt;
            koFlyVelocity.y -= (isStarKOFlight ? 4.5f : 9.5f) * dt;
            transform.Rotate(koSpinEulerPerSec * dt, Space.World);

            float koDuration = isStarKOFlight ? 0.85f : 0.62f;
            if (isStarKOFlight)
            {
                float shrink = Mathf.Lerp(1.0f, 0.06f, Mathf.Clamp01(koFlyElapsed / koDuration));
                transform.localScale = preKOScale * shrink;
            }

            // Estela densa de humo Voronoi mientras sale disparado
            koSmokeEmitTimer -= dt;
            if (koSmokeEmitTimer <= 0f)
            {
                koSmokeEmitTimer = 0.032f;
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null)
                {
                    dir.SpawnKnockbackSmokePuff(transform.position + Vector3.up * 0.35f, -koFlyVelocity.normalized * 2.5f, isStarKOFlight ? 0.38f : 0.62f);
                }
            }

            // Al salir de la arena, detonar explosion de Blast Zone + "¡K.O.!" (o "*PING!*" Star-KO) y ocultar el cuerpo
            if (koFlyElapsed >= koDuration)
            {
                isKOFlyingOut = false;
                koVisualsHidden = true;

                if (!isStarKOFlight)
                {
                    var dir = SmashVisualFeelDirector.EnsureInstance();
                    if (dir != null)
                    {
                        dir.TriggerBlastZoneKOExplosion(transform.position, CurrentSlotColor);
                    }
                }
                DogCartoonPopVfx.SpawnKOBurstCallout(transform.position, CurrentSlotColor, isStarKOFlight);

                SetBodyRenderersEnabled(false);
            }
        }

        public void ForceRestoreAfterRespawn()
        {
            RestoreAfterKOFlyOut();
        }

        private void RestoreAfterKOFlyOut()
        {
            isKOFlyingOut = false;
            isStarKOFlight = false;
            koVisualsHidden = false;
            transform.localScale = preKOScale.sqrMagnitude > 0.01f ? preKOScale : Vector3.one;
            SetBodyRenderersEnabled(true);
            if (cachedController == null) cachedController = GetComponent<CharacterController>();
            if (cachedController != null && (movement == null || !movement.IsRemoteNetworkProxy))
                cachedController.enabled = true;
            if (movement != null)
            {
                movement.IsMovementLocked = false;
                movement.SnapVisualFacingImmediate();
            }
            if (badgeRoot != null) badgeRoot.gameObject.SetActive(true);
        }

        private void SetBodyRenderersEnabled(bool visible)
        {
            for (int i = 0; i < bodyRenderers.Count; i++)
            {
                if (bodyRenderers[i] != null) bodyRenderers[i].enabled = visible;
            }
        }

        private void ApplyMaterialPropertyBlock(float flashAmount, Color flashCol)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            Color accent = CurrentSlotColor;

            for (int i = 0; i < bodyRenderers.Count; i++)
            {
                Renderer r = bodyRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(PropHitFlashAmount, flashAmount);
                mpb.SetColor(PropHitFlashColor, flashCol);
                mpb.SetColor(PropPlayerAccent, accent);
                r.SetPropertyBlock(mpb);
            }
        }

        private void BuildBlobShadow()
        {
            Transform existing = transform.Find("Smash_BlobShadow");
            if (existing != null)
            {
                blobShadowTransform = existing;
                blobShadowRenderer = existing.GetComponent<MeshRenderer>();
                return;
            }

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Smash_BlobShadow";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            blobShadowTransform = quad.transform;
            blobShadowRenderer = quad.GetComponent<MeshRenderer>();
            blobShadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            blobShadowRenderer.receiveShadows = false;

            Material mat = Resources.Load<Material>("SmashVFX/Mat_SmashBlobShadow");
            if (mat == null)
            {
                Shader sh = Shader.Find("Perretes/SmashBlobShadow");
                if (sh != null) mat = new Material(sh);
            }
            if (mat != null) blobShadowRenderer.sharedMaterial = mat;
        }

        private void UpdateBlobShadow()
        {
            if (blobShadowTransform == null || blobShadowRenderer == null) return;
            bool isInvisible = health != null && health.IsInvisible;

            Vector3 rayOrigin = transform.position + Vector3.up * 0.45f;
            float maxDist = 12f;
            bool foundFloor = false;
            float floorY = transform.position.y;

            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == transform || ht.IsChildOf(transform)) continue;
                if (ht.GetComponentInParent<DogHealthAndStatus>() != null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    floorY = hits[i].point.y;
                    foundFloor = true;
                }
            }

            if (!foundFloor)
            {
                blobShadowRenderer.enabled = false;
                return;
            }

            blobShadowRenderer.enabled = true;
            float heightAboveFloor = Mathf.Max(0f, transform.position.y - floorY);
            float shrink = Mathf.Lerp(1.0f, 0.42f, Mathf.Clamp01(heightAboveFloor / 5.5f));
            float alpha = Mathf.Lerp(1.0f, 0.25f, Mathf.Clamp01(heightAboveFloor / 5.5f));

            float stealthScale = isInvisible ? 0.78f : 1.0f;
            blobShadowTransform.position = new Vector3(transform.position.x, floorY + 0.018f, transform.position.z);
            blobShadowTransform.rotation = Quaternion.Euler(90f, 0f, 0f);
            blobShadowTransform.localScale = new Vector3(BlobShadowBaseWidth * shrink * stealthScale, BlobShadowBaseDepth * shrink * stealthScale, 1f);

            if (blobMpb == null) blobMpb = new MaterialPropertyBlock();
            blobShadowRenderer.GetPropertyBlock(blobMpb);
            if (isInvisible)
            {
                // Pista sutil para contrajuego: oscurece suavemente el suelo bajo sus patas (sin aro de color P1/P2)
                blobMpb.SetColor(PropRingColor, new Color(0f, 0f, 0f, 0f));
                blobMpb.SetColor(PropShadowColor, new Color(0.03f, 0.02f, 0.06f, 0.24f * alpha));

                // Y si corre/camina en el suelo invisible, suelta ligeras pisadas de polvo para poder intuir por donde va!
                if (movement != null && movement.IsGroundedForAnimation && Mathf.Abs(movement.Velocity.x) > 0.45f)
                {
                    stealthFootstepTimer -= Time.deltaTime;
                    if (stealthFootstepTimer <= 0f)
                    {
                        stealthFootstepTimer = Mathf.Abs(movement.Velocity.x) > 4.5f ? 0.14f : 0.22f;
                        var dir = SmashVisualFeelDirector.EnsureInstance();
                        if (dir != null)
                        {
                            Vector3 stepPos = new Vector3(transform.position.x, floorY + 0.04f, transform.position.z);
                            dir.SpawnImpactSmokeBurst(stepPos, new Vector2(-Mathf.Sign(movement.Velocity.x) * 0.4f, 0.9f), 2, 0.32f);
                        }
                    }
                }
            }
            else
            {
                Color slotCol = CurrentSlotColor;
                slotCol.a = 0.42f * alpha;
                blobMpb.SetColor(PropRingColor, slotCol);
                blobMpb.SetColor(PropShadowColor, new Color(0.05f, 0.04f, 0.10f, 0.56f * alpha));
            }
            blobShadowRenderer.SetPropertyBlock(blobMpb);
        }

        private void BuildOverheadBadge()
        {
            Transform existing = transform.Find("Smash_OverheadBadge");
            if (existing != null)
            {
                badgeRoot = existing;
                return;
            }

            var rootGo = new GameObject("Smash_OverheadBadge");
            rootGo.transform.SetParent(transform, false);
            badgeRoot = rootGo.transform;

            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");

            var labelGo = new GameObject("BadgeLabel", typeof(TextMeshPro));
            labelGo.transform.SetParent(badgeRoot, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            badgeLabelTmp = labelGo.GetComponent<TextMeshPro>();
            if (font != null) badgeLabelTmp.font = font;
            badgeLabelTmp.fontSize = 2.65f;
            badgeLabelTmp.alignment = TextAlignmentOptions.Center;
            badgeLabelTmp.outlineWidth = 0.28f;
            badgeLabelTmp.outlineColor = new Color32(14, 12, 24, 255);
            badgeLabelTmp.rectTransform.sizeDelta = new Vector2(1.8f, 0.45f);
            badgeLabelTmp.sortingOrder = 25;

            var arrowGo = new GameObject("BadgeArrow", typeof(TextMeshPro));
            arrowGo.transform.SetParent(badgeRoot, false);
            arrowGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            badgeArrowTmp = arrowGo.GetComponent<TextMeshPro>();
            if (font != null) badgeArrowTmp.font = font;
            badgeArrowTmp.text = "v";
            badgeArrowTmp.fontSize = 2.3f;
            badgeArrowTmp.alignment = TextAlignmentOptions.Center;
            badgeArrowTmp.outlineWidth = 0.30f;
            badgeArrowTmp.outlineColor = new Color32(14, 12, 24, 255);
            badgeArrowTmp.rectTransform.sizeDelta = new Vector2(0.8f, 0.4f);
            badgeArrowTmp.sortingOrder = 25;
        }

        private void UpdateOverheadBadge()
        {
            if (badgeRoot == null || health == null) return;

            bool isInv = health.IsInvisible;
            bool isLocalOwner = IsLocalOwnerForStealth();

            // Si esta invisible: los rivales NO ven ningun indicador encima suyo!
            // Su propio jugador en Online (o en Entrenamiento) ve un distintivo cian "INVISIBLE 4.2s" para saber que sigue camuflado!
            if (isInv)
            {
                bool showOwnerStealthTag = isLocalOwner && !IsSharedScreenLocalVs();
                if (badgeRoot.gameObject.activeSelf != showOwnerStealthTag)
                    badgeRoot.gameObject.SetActive(showOwnerStealthTag);
                if (!showOwnerStealthTag) return;

                float bobStealth = Mathf.Sin(Time.time * 5.2f) * 0.035f;
                badgeRoot.position = transform.position + new Vector3(0f, OverheadBadgeHeight + bobStealth, -0.15f);
                badgeRoot.rotation = Quaternion.identity;

                Color stealthCyan = new Color(0.18f, 0.96f, 1.0f, 1f);
                if (badgeLabelTmp != null)
                {
                    badgeLabelTmp.text = $"INVISIBLE {health.InvisibilityRemainingTime:F1}s";
                    badgeLabelTmp.color = stealthCyan;
                }
                if (badgeArrowTmp != null) badgeArrowTmp.color = stealthCyan;
                lastRenderedSlot = -99; // forzar restauracion al terminar los 5s
                return;
            }

            if (!badgeRoot.gameObject.activeSelf && !isKOFlyingOut && !koVisualsHidden)
                badgeRoot.gameObject.SetActive(true);

            float bob = Mathf.Sin(Time.time * 4.2f + health.PlayerSlotIndex) * 0.035f;
            float specialLift = (GetComponent<SuneoInsulinSpecialAbility>()?.OverheadBadgeLift ?? 0f)
                + (combat != null ? combat.ChalkboardBadgeLift : 0f);
            badgeRoot.position = transform.position + new Vector3(0f, OverheadBadgeHeight + specialLift + bob, -0.15f);
            badgeRoot.rotation = Quaternion.identity;

            int slot = Mathf.Clamp(health.PlayerSlotIndex, 1, 4);
            bool dummy = health.IsTrainingDummy;
            if (slot != lastRenderedSlot || dummy != lastRenderedDummy)
            {
                lastRenderedSlot = slot;
                lastRenderedDummy = dummy;
                Color col = CurrentSlotColor;
                if (badgeLabelTmp != null)
                {
                    badgeLabelTmp.text = dummy ? "CPU" : $"P{slot}";
                    badgeLabelTmp.color = col;
                }
                if (badgeArrowTmp != null)
                {
                    badgeArrowTmp.color = col;
                }
            }
        }

        private void BuildSleepBubble()
        {
            sleepBubbleRoot = new GameObject("Smash_SleepBubble");
            sleepBubbleRoot.transform.SetParent(transform, false);
            sleepBubbleRoot.transform.localPosition = new Vector3(0.18f, 0.88f, -0.15f);

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BubbleVisual";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(sleepBubbleRoot.transform, false);
            sphere.transform.localScale = Vector3.one * 0.22f;

            var rend = sphere.GetComponent<MeshRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Material bubbleMat = Resources.Load<Material>("SmashVFX/Mat_SmashSleepBubble");
            if (bubbleMat != null) rend.sharedMaterial = bubbleMat;

            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            var zzzGo = new GameObject("ZzzLabel", typeof(TextMeshPro));
            zzzGo.transform.SetParent(sleepBubbleRoot.transform, false);
            zzzGo.transform.localPosition = new Vector3(0.18f, 0.16f, -0.08f);
            var tmp = zzzGo.GetComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.text = "Zzz...";
            tmp.fontSize = 2.2f;
            tmp.color = new Color(0.84f, 0.62f, 1f, 1f);
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(22, 10, 38, 255);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(1.4f, 0.45f);

            sleepBubbleRoot.SetActive(false);
        }

        private void UpdateSleepBubbleVfx(float dt)
        {
            if (sleepBubbleRoot == null || !sleepBubbleRoot.activeSelf) return;

            Transform head = rigBinder != null && rigBinder.Head != null ? rigBinder.Head : transform;
            Vector3 basePos = head != transform ? head.position + new Vector3(0.14f, 0.26f, -0.18f) : transform.position + new Vector3(0.18f, 0.88f, -0.18f);
            sleepBubbleRoot.transform.position = basePos;
            sleepBubbleRoot.transform.rotation = Quaternion.identity;

            float pulse = 1f + Mathf.Sin(Time.time * 3.6f) * 0.22f;
            Transform bubbleVis = sleepBubbleRoot.transform.GetChild(0);
            if (bubbleVis != null) bubbleVis.localScale = Vector3.one * (0.22f * pulse);

            sleepZzzEmitTimer -= dt;
            if (sleepZzzEmitTimer <= 0f)
            {
                sleepZzzEmitTimer = 0.55f;
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null) dir.SpawnSleepSparkle(basePos + Vector3.up * 0.15f);
            }
        }

        private void EnsureStunOrbitVfx()
        {
            if (stunStarsRoot != null) return;
            stunStarsRoot = new GameObject("VFX_StunStarsCrown");
            stunStarsRoot.transform.SetParent(transform, false);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            var goldMat = new Material(unlit);
            if (goldMat.HasProperty("_BaseColor")) goldMat.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.14f, 1f));
            var magMat = new Material(unlit);
            if (magMat.HasProperty("_BaseColor")) magMat.SetColor("_BaseColor", new Color(1.0f, 0.14f, 0.90f, 1f));

            stunStarTransforms = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var col = star.GetComponent<Collider>();
                if (col != null) Destroy(col);
                star.transform.SetParent(stunStarsRoot.transform, false);
                star.transform.localScale = new Vector3(0.11f, 0.11f, 0.11f);
                star.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                var r = star.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = (i % 2 == 0) ? goldMat : magMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                stunStarTransforms[i] = star.transform;
            }

            var lblGo = new GameObject("StunComicLabel", typeof(TextMeshPro));
            lblGo.transform.SetParent(stunStarsRoot.transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            stunLabelTmp = lblGo.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) stunLabelTmp.font = font;
            stunLabelTmp.text = "¡ATURDIDO!";
            stunLabelTmp.fontSize = 2.6f;
            stunLabelTmp.alignment = TextAlignmentOptions.Center;
            stunLabelTmp.color = new Color(1.0f, 0.88f, 0.16f, 1f);
            stunLabelTmp.outlineWidth = 0.28f;
            stunLabelTmp.outlineColor = new Color32(12, 8, 20, 255);
            stunLabelTmp.rectTransform.sizeDelta = new Vector2(2.8f, 0.6f);
            stunLabelTmp.sortingOrder = 30;

            stunStarsRoot.SetActive(false);
        }

        private void UpdateStunOrbitVfx(float dt)
        {
            if (health == null || isShowroomScene) return;
            bool isStunned = !health.IsKO && health.ActiveStatus == DogStatusType.Stun;

            if (!isStunned)
            {
                if (stunStarsRoot != null && stunStarsRoot.activeSelf) stunStarsRoot.SetActive(false);
                return;
            }

            EnsureStunOrbitVfx();
            if (!stunStarsRoot.activeSelf) stunStarsRoot.SetActive(true);

            Transform head = rigBinder != null && rigBinder.Head != null ? rigBinder.Head : transform;
            Vector3 crownPos = head != transform ? head.position + Vector3.up * 0.34f : transform.position + Vector3.up * 1.08f;
            stunStarsRoot.transform.position = crownPos;
            stunStarsRoot.transform.rotation = Quaternion.identity;

            float t = Time.time * 5.2f;
            if (stunStarTransforms != null)
            {
                for (int i = 0; i < stunStarTransforms.Length; i++)
                {
                    if (stunStarTransforms[i] == null) continue;
                    float a = t + (i / (float)stunStarTransforms.Length) * Mathf.PI * 2f;
                    stunStarTransforms[i].localPosition = new Vector3(Mathf.Cos(a) * 0.32f, Mathf.Sin(a * 2f) * 0.04f, Mathf.Sin(a) * 0.32f);
                    stunStarTransforms[i].Rotate(new Vector3(180f, 360f, 120f) * dt, Space.Self);
                }
            }

            if (stunLabelTmp != null)
            {
                Camera cam = Camera.main;
                if (cam != null) stunLabelTmp.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
            }
        }

        private void UpdateRageAndSuddenDeathAura(float dt)
        {
            if (health == null || health.IsKO || health.IsInvisible || health.IsTrainingDummy) return;
            var mm = Perretes.Networking.PerretesMatchManager.Instance;
            bool suddenDeath = mm != null && mm.IsSuddenDeathActive;
            bool lowHpRage = health.HealthNormalized <= 0.30f;
            if (!suddenDeath && !lowHpRage) return;

            rageAuraTimer -= dt;
            if (rageAuraTimer <= 0f)
            {
                rageAuraTimer = suddenDeath ? 0.14f : 0.22f;
                Vector3 pos = transform.position + new Vector3(Random.Range(-0.32f, 0.32f), Random.Range(0.15f, 0.55f), Random.Range(-0.18f, 0.18f));
                Color flameCol = suddenDeath ? new Color(1.0f, 0.12f, 0.24f, 1f) : new Color(1.0f, 0.56f, 0.10f, 1f);
                DogCartoonPopVfx.SpawnRageFlamePuff(pos, flameCol);
            }
        }

        // =====================================================================
        // INVISIBILIDAD DE NORDIN (5s): CASI INVISIBLE PARA RIVALES, VISIBLE + DISTINTIVO PARA EL
        // =====================================================================
        private bool IsLocalOwnerForStealth()
        {
            var netObj = GetComponent<Unity.Netcode.NetworkObject>();
            if (netObj != null && netObj.IsSpawned)
                return netObj.IsOwner;
            return movement != null && movement.IsPlayerControlled;
        }

        private static bool IsSharedScreenLocalVs()
        {
            var mm = Perretes.Networking.PerretesMatchManager.Instance;
            return mm != null && mm.CurrentMode == Perretes.Networking.PerretesGameMode.LocalTwoPlayer;
        }

        private void EnsureStealthGhostMaterialsBuilt()
        {
            if (originalBodyMaterials.Count == bodyRenderers.Count && stealthGhostMaterials.Count == bodyRenderers.Count)
                return;

            originalBodyMaterials.Clear();
            stealthGhostMaterials.Clear();

            // Cargar primero el material plantilla desde Resources/SmashVFX para que Unity SIEMPRE incluya
            // el shader Perretes/SmashStealthGhost en cualquier Build .exe!
            Material templateMat = Resources.Load<Material>("SmashVFX/Mat_SmashStealthGhost");
            Shader ghostShader = templateMat != null ? templateMat.shader : Shader.Find("Perretes/SmashStealthGhost");
            bool usingFallbackUnlit = false;
            if (ghostShader == null)
            {
                ghostShader = Shader.Find("Universal Render Pipeline/Unlit");
                usingFallbackUnlit = true;
            }

            for (int i = 0; i < bodyRenderers.Count; i++)
            {
                Renderer r = bodyRenderers[i];
                Material[] orig = r != null ? r.sharedMaterials : System.Array.Empty<Material>();
                originalBodyMaterials.Add(orig);

                Material[] ghosts = new Material[orig.Length];
                for (int m = 0; m < orig.Length; m++)
                {
                    Material src = orig[m];
                    Material gm = templateMat != null ? new Material(templateMat) : new Material(ghostShader);
                    if (usingFallbackUnlit)
                    {
                        // Configurar URP/Unlit como Transparente real por si alguna vez faltara el shader custom
                        gm.SetFloat("_Surface", 1f);
                        gm.SetFloat("_Blend", 0f);
                        gm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        gm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        gm.SetInt("_ZWrite", 0);
                        gm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        gm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    }
                    if (src != null)
                    {
                        string texProp = src.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        if (src.HasProperty(texProp))
                        {
                            Texture t = src.GetTexture(texProp);
                            if (t != null && gm.HasProperty("_BaseMap"))
                            {
                                gm.SetTexture("_BaseMap", t);
                                gm.SetTextureScale("_BaseMap", src.GetTextureScale(texProp));
                                gm.SetTextureOffset("_BaseMap", src.GetTextureOffset(texProp));
                            }
                        }
                        if (src.HasProperty("_BaseColor") && gm.HasProperty("_BaseColor"))
                            gm.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                    }
                    ghosts[m] = gm;
                }
                stealthGhostMaterials.Add(ghosts);
            }
        }

        private void UpdateStealthInvisibilityVisuals()
        {
            if (isShowroomScene || health == null) return;
            bool wantStealth = health.IsInvisible;

            if (wantStealth && !stealthVisualActive)
            {
                EnsureStealthGhostMaterialsBuilt();
                stealthVisualActive = true;

                bool isOwner = IsLocalOwnerForStealth();
                bool sharedLocal = IsSharedScreenLocalVs();
                // Rivales Online: 100% COMPLETAMENTE INVISIBLE (solo pistas sutiles de pisadas de polvo + leve sombra en el suelo!)
                // Owner Online / Entrenamiento: claramente visible (0.50) con borde cian brillante + etiqueta "INVISIBLE".
                // Local 2P pantalla compartida: muy translucido (0.08) + pistas de pisadas/sombra.
                bool completelyHiddenForRival = !isOwner && !sharedLocal;
                float targetAlpha = isOwner && !sharedLocal ? 0.50f : 0.08f;
                float rimInt = isOwner && !sharedLocal ? 2.15f : 0.45f;

                for (int i = 0; i < bodyRenderers.Count; i++)
                {
                    Renderer r = bodyRenderers[i];
                    if (r == null || i >= stealthGhostMaterials.Count) continue;

                    if (completelyHiddenForRival)
                    {
                        r.enabled = false;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        continue;
                    }

                    r.enabled = true;
                    Material[] ghosts = stealthGhostMaterials[i];
                    for (int m = 0; m < ghosts.Length; m++)
                    {
                        if (ghosts[m] == null) continue;
                        if (ghosts[m].HasProperty("_StealthAlpha"))
                        {
                            ghosts[m].SetFloat("_StealthAlpha", targetAlpha);
                        }
                        else if (ghosts[m].HasProperty("_BaseColor"))
                        {
                            Color c = ghosts[m].GetColor("_BaseColor");
                            c.a = targetAlpha;
                            ghosts[m].SetColor("_BaseColor", c);
                        }
                        if (ghosts[m].HasProperty("_GhostRimIntensity")) ghosts[m].SetFloat("_GhostRimIntensity", rimInt);
                    }
                    r.sharedMaterials = ghosts;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else if (!wantStealth && stealthVisualActive)
            {
                stealthVisualActive = false;
                for (int i = 0; i < bodyRenderers.Count; i++)
                {
                    Renderer r = bodyRenderers[i];
                    if (r == null || i >= originalBodyMaterials.Count) continue;
                    r.enabled = true;
                    r.sharedMaterials = originalBodyMaterials[i];
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                DogSignatureAbilityVfx.SpawnNordinStealthPoof(transform.position + Vector3.up * 0.45f, entering: false);
                var dir = SmashVisualFeelDirector.EnsureInstance();
                if (dir != null)
                {
                    dir.SpawnImpactSmokeBurst(transform.position + Vector3.up * 0.45f, Vector2.up, 5, 0.85f);
                }
            }
        }
    }
}
