using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>
    /// Proyectil 2.5D estilo Platform Fighter (Smash Bros / MultiVersus) con:
    ///   - Lanzamiento en el plano 2.5D hacia donde mira el lanzador (+ inclinacion manual arriba/abajo).
    ///   - Soft-Homing limitado por velocidad angular maxima (TurnRate) y duracion finita.
    ///   - Trail finito estilo cartoon/comic (estela blanca-verde estilizada colocada detras del modelo
    ///     para no tapar nunca la Escuadra, Cartabon o Regla) + pop elastico al salir + chispas cartoon al impactar.
    /// </summary>
    public class DogProjectile25D : MonoBehaviour
    {
        private static Texture2D cachedCartoonTrailTex;
        private static Texture2D cachedCartoonSparkTex;

        private GameObject ownerObj;
        private DogHealthAndStatus ownerHealth;
        private DogHealthAndStatus homingTarget;

        private Vector2 velocity2D;
        private float gravity;
        private float homingTurnRateDeg;
        private float homingRemainingTime;
        private float lifeRemaining;
        private float hitRadius;
        private float damage;
        private Vector2 knockbackBase;
        private DogStatusType statusType;
        private float statusDuration;
        private AudioClip hitSound;
        private GameObject impactVfx;
        private bool spinInFlight;
        private float spinSpeedDeg;
        private float fightPlaneZ;
        private float currentSpinAngle;
        private Color activeTrailColor = new Color(0.14f, 0.90f, 0.44f, 1f);
        private Vector3 baseLocalScale = Vector3.one;
        private float spawnPopElapsed;
        private bool launched;

        public void Launch(
            GameObject owner,
            DogHealthAndStatus ownerHp,
            DogHealthAndStatus targetForSoftHoming,
            Vector2 initialVelocity2D,
            float gravityValue,
            float turnRateDeg,
            float homingDuration,
            float lifetime,
            float radius,
            float dmg,
            Vector2 knockback,
            DogStatusType status,
            float statusDur,
            AudioClip impactSfx,
            GameObject vfxPrefab,
            bool spin,
            float spinSpeed,
            Color trailColor,
            float planeZ)
        {
            ownerObj = owner;
            ownerHealth = ownerHp;
            homingTarget = targetForSoftHoming;
            velocity2D = initialVelocity2D;
            gravity = Mathf.Max(0f, gravityValue);
            homingTurnRateDeg = Mathf.Max(0f, turnRateDeg);
            homingRemainingTime = Mathf.Max(0f, homingDuration);
            lifeRemaining = Mathf.Max(0.25f, lifetime);
            hitRadius = Mathf.Max(0.12f, radius);
            damage = Mathf.Max(0f, dmg);
            knockbackBase = knockback;
            statusType = status;
            statusDuration = statusDur;
            hitSound = impactSfx;
            impactVfx = vfxPrefab;
            spinInFlight = spin;
            spinSpeedDeg = spinSpeed;
            activeTrailColor = trailColor;
            fightPlaneZ = planeZ;
            baseLocalScale = transform.localScale;
            spawnPopElapsed = 0f;
            launched = true;

            SetupCartoonTrail(trailColor);
            UpdateVisualOrientation(0f);
        }

        private void SetupCartoonTrail(Color trailColor)
        {
            // Quitar cualquier TrailRenderer viejo del root para colocarlo en un hijo detras del modelo (+Z)
            var rootTrail = GetComponent<TrailRenderer>();
            if (rootTrail != null) Destroy(rootTrail);

            Transform anchor = transform.Find("CartoonTrailAnchor");
            if (anchor == null)
            {
                var anchorGo = new GameObject("CartoonTrailAnchor");
                anchorGo.transform.SetParent(transform, false);
                anchor = anchorGo.transform;
            }
            // Ligeramente detras del objeto (+0.045 en Z) para que el trail NUNCA tape la regla/escuadra/cartabon
            anchor.localPosition = new Vector3(0f, 0f, 0.045f);
            anchor.localRotation = Quaternion.identity;

            var trail = anchor.GetComponent<TrailRenderer>();
            if (trail == null) trail = anchor.gameObject.AddComponent<TrailRenderer>();

            // Estela fina, agil y puntiaguda tipo linea de velocidad comic/anime
            trail.time = 0.125f;
            trail.minVertexDistance = 0.03f;
            trail.numCornerVertices = 3;
            trail.numCapVertices = 2;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.textureMode = LineTextureMode.Stretch;

            var widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.036f),
                new Keyframe(0.18f, 0.028f),
                new Keyframe(0.65f, 0.011f),
                new Keyframe(1.00f, 0.001f)
            );
            trail.widthCurve = widthCurve;
            trail.widthMultiplier = 1f;

            // Gradiente comic: destello blanco-lima nitido al nacer -> verde Faber-Castell vivo -> desaparece seco
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(Color.white, trailColor, 0.30f), 0.00f),
                    new GradientColorKey(trailColor, 0.28f),
                    new GradientColorKey(trailColor * 0.75f, 0.80f),
                    new GradientColorKey(trailColor * 0.50f, 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(0.88f, 0.35f),
                    new GradientAlphaKey(0.35f, 0.78f),
                    new GradientAlphaKey(0.00f, 1.00f)
                }
            );
            trail.colorGradient = grad;

            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null)
            {
                var mat = new Material(s);
                mat.mainTexture = GetOrCreateCartoonTrailTexture();
                trail.material = mat;
            }
        }

        private static Texture2D GetOrCreateCartoonTrailTexture()
        {
            if (cachedCartoonTrailTex != null) return cachedCartoonTrailTex;

            const int w = 128;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < h; y++)
            {
                float v = (y / (float)(h - 1)) * 2f - 1f; // -1..+1 transversal
                float absV = Mathf.Abs(v);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1); // 0 = cola, 1 = punta junto a la regla

                    // Nucleo blanco comic + bordes oscuros finos tipo trazo de tinta cel-shaded + corte de velocidad
                    float edgeMask = absV < 0.78f ? 1f : Mathf.Clamp01((1f - absV) / 0.22f);
                    bool isInkRim = absV >= 0.62f && absV <= 0.84f;
                    bool isBrightCore = absV <= 0.30f;

                    // Pequenas muescas estilo trazo de velocidad en la cola
                    float tailCut = u < 0.22f ? Mathf.Clamp01(u / 0.22f) : 1f;
                    float dashBreak = (u < 0.45f && absV > 0.38f && ((x / 10) % 2 == 0)) ? 0.25f : 1f;

                    Color c;
                    if (isInkRim)
                    {
                        c = new Color(0.04f, 0.20f, 0.09f, 0.92f * edgeMask * tailCut * dashBreak);
                    }
                    else if (isBrightCore)
                    {
                        c = new Color(1f, 1f, 1f, 0.98f * tailCut);
                    }
                    else
                    {
                        c = new Color(0.75f, 1f, 0.82f, 0.90f * edgeMask * tailCut * dashBreak);
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            cachedCartoonTrailTex = tex;
            return tex;
        }

        private static Texture2D GetOrCreateCartoonSparkTexture()
        {
            if (cachedCartoonSparkTex != null) return cachedCartoonSparkTex;

            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    // Estrella comic de 4 puntas (forma astroid |x|^0.55 + |y|^0.55 < 1)
                    float star = Mathf.Pow(Mathf.Abs(dx), 0.58f) + Mathf.Pow(Mathf.Abs(dy), 0.58f);
                    float a = star < 0.95f ? 1f : Mathf.Clamp01((1.05f - star) * 10f);
                    bool rim = star > 0.78f && star < 0.98f;
                    Color col = rim ? new Color(0.04f, 0.16f, 0.07f, a) : new Color(1f, 1f, 1f, a);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            cachedCartoonSparkTex = tex;
            return tex;
        }

        private void Update()
        {
            if (!launched) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Pop elastico cartoon al salir disparado (0.09s)
            if (spawnPopElapsed < 0.11f)
            {
                spawnPopElapsed += dt;
                float u = Mathf.Clamp01(spawnPopElapsed / 0.11f);
                float pop = u < 0.5f
                    ? Mathf.Lerp(0.55f, 1.18f, u * 2f)
                    : Mathf.Lerp(1.18f, 1.00f, (u - 0.5f) * 2f);
                transform.localScale = baseLocalScale * pop;
            }
            else if (transform.localScale != baseLocalScale)
            {
                transform.localScale = baseLocalScale;
            }

            lifeRemaining -= dt;
            if (lifeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            // 1. Soft-Homing limitado (curva suavemente hacia el rival SOLO dentro de su cono frontal y durante HomingDuration)
            if (homingRemainingTime > 0f && homingTurnRateDeg > 0.1f && homingTarget != null && !homingTarget.IsKO)
            {
                homingRemainingTime -= dt;
                Vector3 targetCenter = homingTarget.transform.position + Vector3.up * 0.42f;
                Vector2 toTarget = new Vector2(targetCenter.x - transform.position.x, targetCenter.y - transform.position.y);

                float speed = velocity2D.magnitude;
                if (toTarget.sqrMagnitude > 0.04f && speed > 0.1f)
                {
                    Vector2 curDir = velocity2D / speed;
                    Vector2 desiredDir = toTarget.normalized;
                    float signedAngle = Vector2.SignedAngle(curDir, desiredDir);

                    if (Mathf.Abs(signedAngle) <= 42f)
                    {
                        float maxStep = homingTurnRateDeg * dt;
                        float step = Mathf.Clamp(signedAngle, -maxStep, maxStep);
                        float rad = step * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        Vector2 rotatedDir = new Vector2(curDir.x * cos - curDir.y * sin, curDir.x * sin + curDir.y * cos);
                        velocity2D = rotatedDir * speed;
                    }
                    else
                    {
                        homingRemainingTime = 0f;
                    }
                }
            }

            // 2. Gravedad ligera (Cartabon hace parabola, Regla va casi recta)
            if (gravity > 0.001f)
            {
                velocity2D.y -= gravity * dt;
            }

            // 3. Avanzar en el plano 2.5D y comprobar impacto contra escenario o rivales
            Vector3 prevPos = transform.position;
            Vector3 nextPos = new Vector3(
                prevPos.x + velocity2D.x * dt,
                prevPos.y + velocity2D.y * dt,
                fightPlaneZ
            );

            Vector3 moveDelta = nextPos - prevPos;
            float moveDist = moveDelta.magnitude;
            if (moveDist > 0.0001f)
            {
                if (Physics.Raycast(prevPos, moveDelta / moveDist, out RaycastHit hit, moveDist + hitRadius * 0.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && !IsPartOfOwner(hit.collider.transform) && hit.collider.GetComponentInParent<DogHealthAndStatus>() == null)
                    {
                        SpawnImpactAndDestroy(hit.point);
                        return;
                    }
                }
            }

            transform.position = nextPos;
            UpdateVisualOrientation(dt);

            if (CheckFighterHit())
            {
                return;
            }

            if (nextPos.y < -6f)
            {
                Destroy(gameObject);
            }
        }

        private void UpdateVisualOrientation(float dt)
        {
            float flightAngleDeg = Mathf.Atan2(velocity2D.y, velocity2D.x) * Mathf.Rad2Deg;
            if (spinInFlight)
            {
                float dirSign = velocity2D.x >= 0f ? -1f : 1f;
                currentSpinAngle += spinSpeedDeg * dirSign * dt;
                transform.rotation = Quaternion.Euler(0f, 0f, currentSpinAngle);
            }
            else
            {
                transform.rotation = Quaternion.Euler(0f, 0f, flightAngleDeg);
            }
        }

        private bool CheckFighterHit()
        {
            var allFighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < allFighters.Length; i++)
            {
                DogHealthAndStatus target = allFighters[i];
                if (target == null || target == ownerHealth || target.IsKO) continue;

                Vector3 targetCenter = target.transform.position + Vector3.up * 0.42f;
                float dx = transform.position.x - targetCenter.x;
                float dy = transform.position.y - targetCenter.y;
                float combinedR = hitRadius + 0.34f;

                if (dx * dx + dy * dy <= combinedR * combinedR)
                {
                    // En Online, el cliente solo destruye el proyectil visualmente; SOLO el Servidor aplica dano y KO reales!
                    var nm = Unity.Netcode.NetworkManager.Singleton;
                    bool isOnlineClient = nm != null && nm.IsListening && !nm.IsServer;
                    if (isOnlineClient)
                    {
                        SpawnImpactAndDestroy(transform.position);
                        return true;
                    }

                    float dirX = velocity2D.x >= 0f ? 1f : -1f;
                    Vector2 kb = new Vector2(dirX * knockbackBase.x, knockbackBase.y);

                    var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
                    if (feelDir != null)
                    {
                        feelDir.NotifyCombatImpact(
                            ownerObj,
                            target,
                            transform.position,
                            damage,
                            kb,
                            isProjectile: true,
                            statusType,
                            activeTrailColor
                        );
                    }

                    target.TakeDamage(damage, kb, ownerObj);

                    var targetNet = target.GetComponent<Perretes.Networking.DogNetworkFighter>();
                    if (targetNet != null && targetNet.IsServer && targetNet.IsSpawned)
                    {
                        targetNet.ServerSendKnockbackToOwner(kb);
                        targetNet.ServerBroadcastCombatImpact(
                            ownerObj,
                            transform.position,
                            damage,
                            kb,
                            isProjectile: true,
                            statusType,
                            activeTrailColor,
                            showComicCallout: true);
                    }

                    if (statusType != DogStatusType.None && statusDuration > 0f)
                    {
                        target.ApplyStatus(statusType, statusDuration);
                    }

                    if (hitSound != null)
                    {
                        AudioSource.PlayClipAtPoint(hitSound, targetCenter, 0.85f);
                    }
                    else
                    {
                        Perretes.Audio.PerretesAudioManager.Instance?.PlayProjectileHit();
                    }

                    SpawnImpactAndDestroy(transform.position);
                    return true;
                }
            }
            return false;
        }

        private void SpawnImpactAndDestroy(Vector3 pos)
        {
            if (impactVfx != null)
            {
                GameObject vfx = Instantiate(impactVfx, pos, Quaternion.identity);
                Destroy(vfx, 2.2f);
            }
            else
            {
                SpawnCartoonImpactBurst(pos, activeTrailColor);
            }
            Destroy(gameObject);
        }

        private static void SpawnCartoonImpactBurst(Vector3 pos, Color baseColor)
        {
            var go = new GameObject("CartoonImpactSparks");
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(Color.white, baseColor, 0.35f), new Color(1f, 0.94f, 0.22f, 1f));
            main.gravityModifier = 0.45f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.06f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.15f, 1f, 0f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("Sprites/Default");
            if (s != null)
            {
                var mat = new Material(s);
                mat.mainTexture = GetOrCreateCartoonSparkTexture();
                rend.material = mat;
            }

            ps.Play();
            Destroy(go, 0.7f);
        }

        private bool IsPartOfOwner(Transform t)
        {
            if (ownerObj == null || t == null) return false;
            return t == ownerObj.transform || t.IsChildOf(ownerObj.transform);
        }
    }
}
