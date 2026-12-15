using Perretes.CameraSystem;
using Perretes.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.VFX
{
    /// <summary>
    /// Director central estilo Super Smash Bros. Ultimate (0 GC en combate via ParticleSystem.Emit compartido).
    /// Coordina:
    ///   - Hitlag matematico real a 60 fps + vibracion asimetrica solo en el defensor.
    ///   - Special Zoom / Finish Zoom cinematico en golpes letales (TimeScale unscaled + Camara Macro + RenderGraph Pass).
    ///   - VFX de locomocion (Dash Burst, Pivot Skid, Salto en V, Anillo Concentrico de Doble Salto, Fast-Fall Spark, Corona de Aterrizaje).
    ///   - VFX de combate (HitMark Estrella HDR, Arco Crescent de Mordisco, Rayos Rojos/Negros de KO, Estela de Humo Voronoi, Ondas Zzz del Libro, Chispas Faber-Castell y Canon de Explosion de Blast Zone).
    /// </summary>
    [DisallowMultipleComponent]
    public class SmashVisualFeelDirector : MonoBehaviour
    {
        public static SmashVisualFeelDirector Instance { get; private set; }

        [Header("Ajustes de Game Feel estilo Super Smash Bros. Ultimate")]
        public bool EnableHitlag = true;
        public bool EnableFinishZoom = true;
        [Range(0.4f, 1.6f)]
        public float HitlagScaleMultiplier = 0.82f;
        public float FinishZoomDurationUnscaled = 0.42f;

        private ParticleSystem psVoronoiSmoke;
        private ParticleSystem psAirRings;
        private ParticleSystem psHitStars;
        private ParticleSystem psBiteSlashArcs;
        private ParticleSystem psRedLightning;
        private ParticleSystem psBlastConfetti;

        private FightingCamera25D fightingCamera;
        private float fighterScanTimer;

        // Estado de Hitlag y Finish Zoom (gobernados con Time.unscaledDeltaTime para nunca quedarse bloqueados)
        private float hitlagRemainingUnscaled;
        private float finishZoomRemainingUnscaled;
        private float finishZoomTotalUnscaled = 0.42f;
        private bool timeScaleModifiedByUs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnSceneLoad()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name.Contains("MainMenu"))
            {
                SmashFinishZoomState.Intensity = 0f;
                return;
            }
            EnsureInstance();
        }

        public static SmashVisualFeelDirector EnsureInstance()
        {
            if (Instance != null) return Instance;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name.Contains("MainMenu"))
                return null;

            var existing = FindFirstObjectByType<SmashVisualFeelDirector>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("SmashVisualFeelDirector");
            Instance = go.AddComponent<SmashVisualFeelDirector>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SmashFinishZoomState.Intensity = 0f;

            SceneManager.sceneLoaded += OnSceneLoaded;
            BuildSharedZeroGcEmitters();
            AttachVisualAgentsToAllFighters();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreTimeScaleImmediate();
            SmashFinishZoomState.Intensity = 0f;
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RestoreTimeScaleImmediate();
            SmashFinishZoomState.Intensity = 0f;
            if (scene.name.Contains("MainMenu"))
            {
                Destroy(gameObject);
                return;
            }
            fightingCamera = FindFirstObjectByType<FightingCamera25D>();
            AttachVisualAgentsToAllFighters();
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;

            // 1. Escanear luchadores nuevos spawneados por Netcode / Local / Entrenamiento cada 0.4s
            fighterScanTimer -= udt;
            if (fighterScanTimer <= 0f)
            {
                fighterScanTimer = 0.4f;
                AttachVisualAgentsToAllFighters();
                if (fightingCamera == null)
                    fightingCamera = FindFirstObjectByType<FightingCamera25D>();
            }

            // 2. Actualizar Finish Zoom / Hitlag en tiempo real (unscaled)
            if (finishZoomRemainingUnscaled > 0f)
            {
                finishZoomRemainingUnscaled -= udt;
                float norm = Mathf.Clamp01(finishZoomRemainingUnscaled / Mathf.Max(0.05f, finishZoomTotalUnscaled));
                // Curva punchy: sube instantaneo a 1 y cae suave en el ultimo 35%
                SmashFinishZoomState.Intensity = norm > 0.35f ? 1f : (norm / 0.35f);

                if (finishZoomRemainingUnscaled <= 0f)
                {
                    SmashFinishZoomState.Intensity = 0f;
                    RestoreTimeScaleImmediate();
                }
            }
            else if (hitlagRemainingUnscaled > 0f)
            {
                hitlagRemainingUnscaled -= udt;
                if (hitlagRemainingUnscaled <= 0f)
                {
                    RestoreTimeScaleImmediate();
                }
            }
        }

        private void RestoreTimeScaleImmediate()
        {
            hitlagRemainingUnscaled = 0f;
            finishZoomRemainingUnscaled = 0f;
            if (timeScaleModifiedByUs)
            {
                Time.timeScale = 1f;
                timeScaleModifiedByUs = false;
            }
        }

        private void AttachVisualAgentsToAllFighters()
        {
            var fighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < fighters.Length; i++)
            {
                DogHealthAndStatus f = fighters[i];
                if (f != null && f.GetComponent<DogSmashVisualAgent>() == null)
                {
                    f.gameObject.AddComponent<DogSmashVisualAgent>();
                }
            }
        }

        // =====================================================================
        // PUNTO DE ENTRADA CENTRAL DE IMPACTO DE COMBATE (MELEE Y PROYECTILES)
        // =====================================================================
        public void NotifyCombatImpact(
            GameObject attackerObj,
            DogHealthAndStatus defender,
            Vector3 impactWorldPos,
            float damage,
            Vector2 knockbackWorld,
            bool isProjectile,
            DogStatusType appliedStatus,
            Color attackAccentColor, bool showComicCallout = true)
        {
            if (defender == null) return;

            // Notificar al HUD hibrido Smash x SF6 x Tekken para alimentar el contador de combos en graffiti
            Perretes.UI.SmashFighterHUD.NotifyGlobalCombatHit(attackerObj, defender, damage);

            bool willKO = !defender.IsKO && (defender.CurrentHealth - damage <= 0.05f) && damage > 0.5f;
            bool heavyLaunch = knockbackWorld.magnitude >= 12.5f || damage >= 15f;
            bool hasElectricOrStun = appliedStatus == DogStatusType.Stun || appliedStatus == DogStatusType.Sleep;

            // 1. HitMark Estrella HDR + Chispas direccionales + Onomatopeya Comic Pop-Art ("¡ZAS!", "¡GUAU!", "¡CRUNCH!")
            SpawnHitStarburst(impactWorldPos, attackAccentColor, willKO ? 1.55f : (heavyLaunch ? 1.20f : 0.92f));
            if (showComicCallout) DogCartoonPopVfx.SpawnComicHitCallout(impactWorldPos, damage, appliedStatus, attackAccentColor);

            // 2. Arco Crescent de Mordisco (en ataques cuerpo a cuerpo) o Chispas Geometricas (en reglas de Dafne / Libro de Lola)
            Vector2 hitDir = knockbackWorld.sqrMagnitude > 0.01f ? knockbackWorld.normalized : Vector2.right;
            if (!isProjectile && damage > 0.1f)
            {
                int facingSign = hitDir.x >= 0f ? 1 : -1;
                SpawnBiteSlashArc(impactWorldPos, facingSign, attackAccentColor, willKO ? 1.35f : 1.0f);
            }
            else if (isProjectile)
            {
                SpawnProjectileGeometricBurst(impactWorldPos, attackAccentColor, hitDir);
                DogSignatureAbilityVfx.SpawnDafneDraftingBurst(impactWorldPos, new Color(0.08f, 0.82f, 0.36f, 1f), isImpact: true);
            }

            if (appliedStatus == DogStatusType.Sleep)
            {
                SpawnBookSleepSonicBurst(impactWorldPos);
            }

            // 3. Puff de humo celular Voronoi direccional detras del impacto
            SpawnImpactSmokeBurst(impactWorldPos, hitDir, willKO ? 7 : 4, willKO ? 1.35f : 0.95f);

            // 4. Rayos Rojos y Negros de Smash Ultimate si es golpe letal (o muy pesado con poca vida)
            bool showRedLightning = willKO || (heavyLaunch && defender.HealthNormalized <= 0.28f);
            if (showRedLightning)
            {
                SpawnLethalRedLightning(impactWorldPos, willKO ? 7 : 4);
            }

            // 5. Vibracion asimetrica SOLO en el defensor (el atacante queda clavado vendiendo fuerza!)
            var defAgent = defender.GetComponent<DogSmashVisualAgent>();
            float elementMult = hasElectricOrStun ? 1.45f : 1.0f;
            int hitlagFrames = Mathf.Clamp(Mathf.FloorToInt(((damage / 2.6f) + 5f) * elementMult * HitlagScaleMultiplier), 4, 24);
            float hitlagSeconds = Mathf.Clamp(hitlagFrames / 60f, 0.055f, 0.22f);

            if (defAgent != null)
            {
                defAgent.StartHitlagVibration(
                    willKO && EnableFinishZoom ? FinishZoomDurationUnscaled : hitlagSeconds,
                    willKO ? 0.11f : (hasElectricOrStun ? 0.075f : 0.052f),
                    hitDir
                );
            }

            // 6. Finish Zoom (golpe de KO) o Hitlag + Micro-Shake de Camara
            if (fightingCamera == null)
                fightingCamera = FindFirstObjectByType<FightingCamera25D>();

            if (willKO && EnableFinishZoom)
            {
                TriggerFinishZoomSequence(impactWorldPos, lethalRed: true, hitDir);
            }
            else
            {
                if (EnableHitlag && damage >= 2f && finishZoomRemainingUnscaled <= 0f)
                {
                    hitlagRemainingUnscaled = Mathf.Max(hitlagRemainingUnscaled, hitlagSeconds);
                    Time.timeScale = 0.05f;
                    timeScaleModifiedByUs = true;
                }

                if (fightingCamera != null)
                {
                    float shakeMag = Mathf.Clamp(0.08f + damage * 0.012f, 0.09f, 0.34f);
                    fightingCamera.TriggerImpactShake(hitDir, shakeMag, 0.16f);
                }
            }
        }

        public void TriggerFinishZoomSequence(Vector3 worldFocusPos, bool lethalRed, Vector2 hitDir)
        {
            finishZoomTotalUnscaled = FinishZoomDurationUnscaled;
            finishZoomRemainingUnscaled = FinishZoomDurationUnscaled;
            hitlagRemainingUnscaled = 0f;

            Time.timeScale = 0.06f;
            timeScaleModifiedByUs = true;

            Camera mainCam = fightingCamera != null ? fightingCamera.GetComponent<Camera>() : Camera.main;
            Vector2 vp = new Vector2(0.5f, 0.5f);
            if (mainCam != null)
            {
                Vector3 screenVp = mainCam.WorldToViewportPoint(worldFocusPos);
                vp = new Vector2(Mathf.Clamp(screenVp.x, 0.15f, 0.85f), Mathf.Clamp(screenVp.y, 0.18f, 0.82f));
            }

            SmashFinishZoomState.FocusViewport = vp;
            SmashFinishZoomState.IsLethalRedZoom = lethalRed;
            SmashFinishZoomState.Intensity = 1f;

            if (fightingCamera != null)
            {
                float dutch = hitDir.x >= 0f ? -3.4f : 3.4f;
                fightingCamera.TriggerSpecialFinishZoom(worldFocusPos, FinishZoomDurationUnscaled, dutch);
                fightingCamera.TriggerImpactShake(hitDir, 0.36f, 0.28f);
            }
        }

        // =====================================================================
        // CATALOGO DE VFX DE MOVIMIENTO Y SALTO (CERO-GC VIA ParticleSystem.Emit)
        // =====================================================================
        public void SpawnDashDust(Vector3 footPos, int facingSign)
        {
            if (psVoronoiSmoke == null) return;
            float backDir = -Mathf.Sign(facingSign == 0 ? 1 : facingSign);

            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = footPos + new Vector3(backDir * (0.12f + t * 0.18f), 0.08f + t * 0.07f, Random.Range(-0.08f, 0.08f)),
                    velocity = new Vector3(backDir * Random.Range(1.8f, 3.8f), Random.Range(0.45f, 1.35f), 0f),
                    startSize = Mathf.Lerp(0.30f, 0.52f, t),
                    startLifetime = Random.Range(0.22f, 0.34f),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(1f, 0.97f, 0.92f, 1f)
                };
                psVoronoiSmoke.Emit(ep, 1);
            }
        }

        public void SpawnPivotSkidDust(Vector3 footPos, int slideDirSign)
        {
            if (psVoronoiSmoke == null) return;
            float dir = Mathf.Sign(slideDirSign == 0 ? 1 : slideDirSign);
            for (int i = 0; i < 4; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = footPos + new Vector3(dir * (0.20f + i * 0.08f), 0.06f, Random.Range(-0.06f, 0.06f)),
                    velocity = new Vector3(dir * Random.Range(1.0f, 2.2f), Random.Range(0.35f, 0.95f), 0f),
                    startSize = Random.Range(0.24f, 0.38f),
                    startLifetime = Random.Range(0.18f, 0.28f),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(0.96f, 0.94f, 0.90f, 1f)
                };
                psVoronoiSmoke.Emit(ep, 1);
            }
        }

        public void SpawnGroundJumpDust(Vector3 footPos, float horizVelX)
        {
            if (psVoronoiSmoke == null) return;
            // Doble voluta en "V" estilo Super Smash Bros (asimetrica si salta en carrera)
            float biasX = Mathf.Clamp(-horizVelX * 0.18f, -1.4f, 1.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = footPos + new Vector3(side * 0.14f, 0.08f, Random.Range(-0.06f, 0.06f)),
                        velocity = new Vector3(side * Random.Range(1.2f, 2.3f) + biasX, Random.Range(0.75f, 1.65f), 0f),
                        startSize = Random.Range(0.28f, 0.44f),
                        startLifetime = Random.Range(0.24f, 0.34f),
                        rotation = Random.Range(0f, 360f),
                        startColor = new Color(1f, 0.98f, 0.94f, 1f)
                    };
                    psVoronoiSmoke.Emit(ep, 1);
                }
            }
        }

        public void SpawnDoubleJumpAirRing(Vector3 pawCenterPos, Color slotAccentColor)
        {
            if (psAirRings != null)
            {
                Color ringTint = Color.Lerp(new Color(0.32f, 0.92f, 1.0f, 1f), slotAccentColor, 0.30f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pawCenterPos,
                    velocity = Vector3.down * 0.45f,
                    startSize = 1.45f,
                    startLifetime = 0.24f,
                    startColor = ringTint
                };
                psAirRings.Emit(ep, 1);
            }

            // 4 chispitas radiales de aire limpio acompasando el anillo concentrico
            if (psHitStars != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    float ang = i * Mathf.PI * 0.5f + 0.4f;
                    var sp = new ParticleSystem.EmitParams
                    {
                        position = pawCenterPos + new Vector3(Mathf.Cos(ang) * 0.35f, 0.02f, Mathf.Sin(ang) * 0.15f),
                        velocity = new Vector3(Mathf.Cos(ang) * 2.2f, -0.4f, 0f),
                        startSize = 0.22f,
                        startLifetime = 0.16f,
                        startColor = new Color(0.55f, 0.96f, 1f, 1f)
                    };
                    psHitStars.Emit(sp, 1);
                }
            }
        }

        public void SpawnFastFallSpark(Vector3 shoulderWorldPos)
        {
            if (psHitStars == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = shoulderWorldPos,
                velocity = Vector3.zero,
                startSize = 0.62f,
                startLifetime = 0.15f,
                rotation = 0f,
                startColor = new Color(1.0f, 0.88f, 0.32f, 1f)
            };
            psHitStars.Emit(ep, 1);
        }

        public void SpawnLandingDustRing(Vector3 footPos, float impactVerticalSpeed)
        {
            if (psVoronoiSmoke == null) return;

            float intensity = Mathf.Clamp01((impactVerticalSpeed - 4f) / 11f);
            int puffCount = Mathf.RoundToInt(Mathf.Lerp(6f, 11f, intensity));
            float baseSize = Mathf.Lerp(0.24f, 0.46f, intensity);
            float outSpeed = Mathf.Lerp(1.6f, 3.6f, intensity);

            // Corona toroidal (donut) expandiendose a ras del suelo
            for (int i = 0; i < puffCount; i++)
            {
                float ang = (i / (float)puffCount) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0.12f, Mathf.Sin(ang) * 0.45f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = footPos + new Vector3(dir.x * 0.16f, 0.07f, dir.z * 0.16f),
                    velocity = new Vector3(dir.x * outSpeed, Random.Range(0.25f, 0.65f), dir.z * outSpeed * 0.5f),
                    startSize = baseSize * Random.Range(0.85f, 1.18f),
                    startLifetime = Mathf.Lerp(0.22f, 0.38f, intensity),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(0.98f, 0.95f, 0.90f, 1f)
                };
                psVoronoiSmoke.Emit(ep, 1);
            }

            // Si aterriza desde un Fast-Fall potente, anadir micro-shake de peso!
            if (intensity > 0.72f)
            {
                if (fightingCamera == null) fightingCamera = FindFirstObjectByType<FightingCamera25D>();
                if (fightingCamera != null)
                    fightingCamera.TriggerImpactShake(Vector2.down, 0.065f, 0.09f);
            }
        }

        public void SpawnKnockbackSmokePuff(Vector3 worldPos, Vector2 trailBackDir, float power01)
        {
            if (psVoronoiSmoke == null) return;
            int count = power01 > 0.55f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + (Vector3)Random.insideUnitCircle * 0.10f,
                    velocity = new Vector3(trailBackDir.x, trailBackDir.y, 0f) * Random.Range(0.6f, 1.5f) + Vector3.up * 0.35f,
                    startSize = Mathf.Lerp(0.42f, 0.78f, power01) * Random.Range(0.9f, 1.15f),
                    startLifetime = Mathf.Lerp(0.32f, 0.52f, power01),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(1f, 0.98f, 0.95f, 1f)
                };
                psVoronoiSmoke.Emit(ep, 1);
            }
        }

        // =====================================================================
        // CATALOGO DE VFX DE COMBATE Y EXPLOSION BLAST ZONE KO
        // =====================================================================
        public void SpawnHitStarburst(Vector3 pos, Color accentColor, float scaleMult)
        {
            if (psHitStars == null) return;

            Vector3 frontPos = pos + Vector3.back * 0.32f;
            var mainStar = new ParticleSystem.EmitParams
            {
                position = frontPos,
                velocity = Vector3.zero,
                startSize = 0.95f * scaleMult,
                startLifetime = 0.13f,
                rotation = Random.Range(-22f, 22f),
                startColor = accentColor
            };
            psHitStars.Emit(mainStar, 1);

            for (int i = 0; i < 5; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float spd = Random.Range(3.2f, 6.8f) * scaleMult;
                var spark = new ParticleSystem.EmitParams
                {
                    position = frontPos,
                    velocity = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, -0.5f),
                    startSize = Random.Range(0.18f, 0.32f) * scaleMult,
                    startLifetime = Random.Range(0.12f, 0.22f),
                    rotation = Random.Range(0f, 90f),
                    startColor = accentColor
                };
                psHitStars.Emit(spark, 1);
            }
        }

        public void SpawnBiteSlashArc(Vector3 pos, int facingSign, Color accentColor, float scaleMult)
        {
            if (psBiteSlashArcs == null) return;
            Vector3 frontPos = pos + new Vector3(facingSign * 0.14f, 0.04f, -0.36f);
            float baseRot = facingSign >= 0 ? Random.Range(-14f, 14f) : (180f + Random.Range(-14f, 14f));

            var ep = new ParticleSystem.EmitParams
            {
                position = frontPos,
                velocity = new Vector3(facingSign * 1.4f, 0f, 0f),
                startSize = 1.38f * scaleMult,
                startLifetime = 0.15f,
                rotation = baseRot,
                startColor = accentColor
            };
            psBiteSlashArcs.Emit(ep, 1);
        }

        public void SpawnImpactSmokeBurst(Vector3 pos, Vector2 hitDir, int count, float scaleMult)
        {
            if (psVoronoiSmoke == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = (hitDir + Random.insideUnitCircle * 0.65f).normalized;
                float spd = Random.Range(2.0f, 4.8f) * scaleMult;
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(spread.x * 0.12f, spread.y * 0.12f, -0.10f),
                    velocity = new Vector3(spread.x * spd, spread.y * spd + 0.5f, 0f),
                    startSize = Random.Range(0.36f, 0.62f) * scaleMult,
                    startLifetime = Random.Range(0.24f, 0.38f),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(1f, 0.97f, 0.92f, 1f)
                };
                psVoronoiSmoke.Emit(ep, 1);
            }
        }

        public void SpawnLethalRedLightning(Vector3 pos, int boltCount)
        {
            if (psRedLightning == null) return;
            Vector3 frontPos = pos + Vector3.back * 0.40f;

            for (int i = 0; i < boltCount; i++)
            {
                float angDeg = (i / (float)boltCount) * 360f + Random.Range(-22f, 22f);
                float angRad = angDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angRad), Mathf.Sin(angRad), 0f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = frontPos + dir * 0.35f,
                    velocity = dir * Random.Range(2.5f, 5.5f),
                    startSize3D = new Vector3(Random.Range(1.45f, 2.35f), Random.Range(0.38f, 0.62f), 1f),
                    startLifetime = Random.Range(0.18f, 0.28f),
                    rotation = -angDeg,
                    startColor = new Color(1f, Random.value, 0.25f, 1f) // G aleatorio sirve de semilla del rayo en el shader!
                };
                psRedLightning.Emit(ep, 1);
            }
        }

        public void SpawnProjectileGeometricBurst(Vector3 pos, Color greenAccent, Vector2 dir)
        {
            if (psHitStars == null) return;
            for (int i = 0; i < 7; i++)
            {
                Vector2 v = (-dir + Random.insideUnitCircle * 1.1f).normalized * Random.Range(2.4f, 5.6f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.back * 0.25f,
                    velocity = new Vector3(v.x, v.y, 0f),
                    startSize = Random.Range(0.16f, 0.30f),
                    startLifetime = Random.Range(0.16f, 0.28f),
                    rotation = i * 45f,
                    startColor = greenAccent
                };
                psHitStars.Emit(ep, 1);
            }
        }

        public void SpawnBookSleepSonicBurst(Vector3 pos)
        {
            // Anillos sonicos dorados de ladrido + estrellas violetas de sueno
            if (psAirRings != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    var ring = new ParticleSystem.EmitParams
                    {
                        position = pos + Vector3.up * (i * 0.12f),
                        velocity = Vector3.up * 0.6f,
                        startSize = 1.65f + i * 0.45f,
                        startLifetime = 0.32f,
                        startColor = new Color(1.0f, 0.82f, 0.25f, 1f)
                    };
                    psAirRings.Emit(ring, 1);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                SpawnSleepSparkle(pos + (Vector3)Random.insideUnitCircle * 0.45f);
            }
        }

        public void SpawnSleepSparkle(Vector3 pos)
        {
            if (psHitStars == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.7f, 1.4f), 0f),
                startSize = Random.Range(0.18f, 0.28f),
                startLifetime = Random.Range(0.35f, 0.55f),
                startColor = new Color(0.76f, 0.42f, 1.0f, 1f)
            };
            psHitStars.Emit(ep, 1);
        }

        public void SpawnHealSparkles(Vector3 pos)
        {
            if (psHitStars == null) return;
            for (int i = 0; i < 6; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.2f, 0.35f), -0.2f),
                    velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.2f, 2.3f), 0f),
                    startSize = Random.Range(0.18f, 0.30f),
                    startLifetime = Random.Range(0.32f, 0.48f),
                    startColor = new Color(0.22f, 1.0f, 0.56f, 1f)
                };
                psHitStars.Emit(ep, 1);
            }
        }

        /// <summary>
        /// Canon gigante de luz, anillos de choque y confeti con el color del puerto del jugador derrotado
        /// disparandose hacia el centro de la arena estilo Blast Zone KO de Super Smash Bros. Ultimate.
        /// </summary>
        public void TriggerBlastZoneKOExplosion(Vector3 koWorldPos, Color playerSlotColor)
        {
            // Determinar direccion hacia el centro del ring para que el haz atraviese la pantalla teatralmente
            Vector3 toCenter = (new Vector3(0f, 2.2f, koWorldPos.z) - koWorldPos);
            if (toCenter.sqrMagnitude < 0.25f) toCenter = Vector3.up;
            Vector3 inwardDir = toCenter.normalized;

            // 1. Anillos gigantes de onda expansiva
            if (psAirRings != null)
            {
                for (int r = 0; r < 3; r++)
                {
                    var ringEp = new ParticleSystem.EmitParams
                    {
                        position = koWorldPos + inwardDir * (r * 0.65f),
                        velocity = inwardDir * (3.5f + r * 2.2f),
                        startSize = 2.6f + r * 0.75f,
                        startLifetime = 0.42f,
                        startColor = Color.Lerp(playerSlotColor, Color.white, 0.35f)
                    };
                    psAirRings.Emit(ringEp, 1);
                }
            }

            // 2. Pilar / Haz de confeti luminoso y estrellas HDR disparado hacia el escenario
            if (psBlastConfetti != null)
            {
                for (int i = 0; i < 38; i++)
                {
                    Vector3 coneDir = (inwardDir + new Vector3(Random.Range(-0.28f, 0.28f), Random.Range(-0.24f, 0.28f), 0f)).normalized;
                    float speed = Random.Range(8.5f, 22.0f);
                    Color c = (i % 3 == 0) ? Color.white : ((i % 4 == 0) ? new Color(1f, 0.88f, 0.32f, 1f) : playerSlotColor);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = koWorldPos + Vector3.back * 0.3f,
                        velocity = coneDir * speed,
                        startSize = Random.Range(0.22f, 0.52f),
                        startLifetime = Random.Range(0.38f, 0.72f),
                        startColor = c
                    };
                    psBlastConfetti.Emit(ep, 1);
                }
            }

            // 3. Columna de humo celular Voronoi en la base del KO
            SpawnImpactSmokeBurst(koWorldPos, new Vector2(inwardDir.x, inwardDir.y), 12, 1.65f);

            if (fightingCamera == null) fightingCamera = FindFirstObjectByType<FightingCamera25D>();
            if (fightingCamera != null)
                fightingCamera.TriggerImpactShake(new Vector2(inwardDir.x, inwardDir.y), 0.42f, 0.34f);
        }

        // =====================================================================
        // CONSTRUCCION DE EMISORES COMPARTIDOS CERO-GC
        // =====================================================================
        private void BuildSharedZeroGcEmitters()
        {
            psVoronoiSmoke = CreateEmitter(
                "Pool_SmashVoronoiSmoke",
                LoadOrCreateMat("SmashVFX/Mat_SmashCartoonSmoke", "Perretes/CartoonSmokeVoronoi", -1),
                ParticleSystemRenderMode.Billboard,
                scaleUpPunchy: true
            );

            psAirRings = CreateEmitter(
                "Pool_SmashAirRings",
                LoadOrCreateMat("SmashVFX/Mat_SmashAirRing", "Perretes/SmashImpactFX", 0),
                ParticleSystemRenderMode.HorizontalBillboard,
                scaleUpPunchy: true
            );

            psHitStars = CreateEmitter(
                "Pool_SmashHitStars",
                LoadOrCreateMat("SmashVFX/Mat_SmashHitStar", "Perretes/SmashImpactFX", 1),
                ParticleSystemRenderMode.Billboard,
                scaleUpPunchy: false
            );

            psBiteSlashArcs = CreateEmitter(
                "Pool_SmashBiteSlashArcs",
                LoadOrCreateMat("SmashVFX/Mat_SmashBiteSlash", "Perretes/SmashImpactFX", 2),
                ParticleSystemRenderMode.Billboard,
                scaleUpPunchy: false
            );

            psRedLightning = CreateEmitter(
                "Pool_SmashRedLightning",
                LoadOrCreateMat("SmashVFX/Mat_SmashRedLightning", "Perretes/SmashImpactFX", 3),
                ParticleSystemRenderMode.Billboard,
                scaleUpPunchy: false,
                enable3DSize: true
            );

            psBlastConfetti = CreateEmitter(
                "Pool_SmashBlastConfetti",
                LoadOrCreateMat("SmashVFX/Mat_SmashHitStar", "Perretes/SmashImpactFX", 1),
                ParticleSystemRenderMode.Stretch,
                scaleUpPunchy: false
            );
        }

        private static Material LoadOrCreateMat(string resourcePath, string shaderName, int shapeMode)
        {
            Material loaded = Resources.Load<Material>(resourcePath);
            if (loaded != null) return loaded;

            Shader sh = Shader.Find(shaderName);
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) return null;

            var mat = new Material(sh);
            if (shapeMode >= 0 && mat.HasProperty("_ShapeMode"))
            {
                mat.SetFloat("_ShapeMode", shapeMode);
                if (shapeMode == 0)
                {
                    mat.SetColor("_CoreColor", new Color(2.0f, 2.2f, 2.4f, 1f));
                    mat.SetColor("_OuterColor", new Color(0.18f, 0.88f, 1.0f, 1f));
                }
                else if (shapeMode == 3)
                {
                    mat.SetColor("_OuterColor", new Color(1.0f, 0.06f, 0.18f, 1f));
                    mat.SetColor("_InkColor", new Color(0.03f, 0.01f, 0.04f, 1f));
                    mat.SetFloat("_HdrBoost", 2.2f);
                }
            }
            return mat;
        }

        private ParticleSystem CreateEmitter(
            string childName,
            Material mat,
            ParticleSystemRenderMode renderMode,
            bool scaleUpPunchy,
            bool enable3DSize = false)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 256;
            main.startSize3D = enable3DSize;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = false;

            // Color over lifetime: Alpha baja de 1 -> 0 para conducir la erosion Voronoi y el fade de los arcos!
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0.00f),
                    new GradientAlphaKey(0.92f, 0.25f),
                    new GradientAlphaKey(0.45f, 0.72f),
                    new GradientAlphaKey(0.0f, 1.00f)
                }
            );
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            // Size over lifetime: pop inicial tipo Ease.OutBack (0.45 -> 1.12 -> 1.0) o encogimiento limpio!
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = scaleUpPunchy
                ? new AnimationCurve(
                    new Keyframe(0.00f, 0.38f),
                    new Keyframe(0.22f, 1.12f),
                    new Keyframe(0.65f, 1.04f),
                    new Keyframe(1.00f, 0.92f))
                : new AnimationCurve(
                    new Keyframe(0.00f, 0.65f),
                    new Keyframe(0.18f, 1.18f),
                    new Keyframe(0.75f, 0.85f),
                    new Keyframe(1.00f, 0.15f));

            if (enable3DSize)
            {
                sizeLife.separateAxes = true;
                sizeLife.x = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
                sizeLife.y = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
                sizeLife.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            }
            else
            {
                sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
            }

            // Frenado aerodinamico para que los puffs de humo exploten rapido y se claven en el aire estilo anime
            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = 1.2f;
            limitVel.dampen = 0.22f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = renderMode;
            if (renderMode == ParticleSystemRenderMode.Stretch)
            {
                rend.velocityScale = 0.08f;
                rend.lengthScale = 2.4f;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sortingOrder = 15;
            if (mat != null) rend.sharedMaterial = mat;

            return ps;
        }
    }
}
