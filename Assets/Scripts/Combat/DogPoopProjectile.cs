using Perretes.Audio;
using Perretes.Networking;
using Perretes.VFX;
using Unity.Netcode;
using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>
    /// Proyectil cartoon disparado hacia atras (desde el culete) por la habilidad de curacion de Ilias:
    ///   - Vuela hacia atras (-facingSign) girando con estela verde de olor cartoon.
    ///   - Quita muy poco dano (~3 HP) pero empuja BASTANTE al rival (knockback alto).
    /// </summary>
    public class DogPoopProjectile : MonoBehaviour
    {
        private static readonly Color PoopBrown = new Color(0.42f, 0.23f, 0.09f, 1f);
        private static readonly Color PoopDark = new Color(0.28f, 0.14f, 0.05f, 1f);
        private static readonly Color StinkGreen = new Color(0.58f, 0.88f, 0.22f, 1f);

        private GameObject ownerObj;
        private DogHealthAndStatus ownerHealth;
        private Vector2 velocity;
        private float gravity = 5.2f;
        private float damage = 3f;
        private Vector2 knockback = new Vector2(13.8f, 5.4f);
        private float hitRadius = 0.42f;
        private float lifetime = 2.4f;
        private float elapsed;
        private float fightPlaneZ;
        private bool impacted;
        private Transform visualRoot;
        private Material poopMat;
        private Material stinkMat;

        public static DogPoopProjectile Launch(
            GameObject owner,
            Vector3 spawnPos,
            int shootDirX,
            float speed = 11.5f,
            float damage = 3f,
            Vector2? knockback = null)
        {
            var go = new GameObject("Projectile_IliasPoop");
            go.transform.position = spawnPos;
            var proj = go.AddComponent<DogPoopProjectile>();
            proj.Initialize(
                owner,
                shootDirX >= 0 ? 1 : -1,
                speed,
                damage,
                knockback ?? new Vector2(13.8f, 5.4f),
                spawnPos.z);
            return proj;
        }

        private void Initialize(GameObject owner, int dirX, float speed, float dmg, Vector2 kb, float planeZ)
        {
            ownerObj = owner;
            ownerHealth = owner != null ? owner.GetComponent<DogHealthAndStatus>() : null;
            velocity = new Vector2(dirX * speed, 2.2f);
            damage = dmg;
            knockback = kb;
            fightPlaneZ = planeZ;

            BuildCartoonPoopVisual();
            SpawnLaunchStinkPuff(transform.position, dirX);
        }

        private void BuildCartoonPoopVisual()
        {
            visualRoot = new GameObject("PoopVisual").transform;
            visualRoot.SetParent(transform, false);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            poopMat = new Material(litShader);
            poopMat.SetColor("_BaseColor", PoopBrown);
            poopMat.SetColor("_Color", PoopBrown);
            poopMat.SetFloat("_Smoothness", 0.55f);

            // Clasico espiral cartoon de 3 pisos + puntita
            CreateSwirlLayer("BaseSwirl", new Vector3(0f, -0.07f, 0f), new Vector3(0.28f, 0.13f, 0.28f));
            CreateSwirlLayer("MidSwirl", new Vector3(0f, 0.02f, 0f), new Vector3(0.21f, 0.11f, 0.21f));
            CreateSwirlLayer("TopSwirl", new Vector3(0f, 0.10f, 0f), new Vector3(0.13f, 0.09f, 0.13f));
            CreateSwirlLayer("TipSwirl", new Vector3(0.02f, 0.16f, 0f), new Vector3(0.06f, 0.07f, 0.06f));

            // Estela de nubecitas verdes de olor cartoon
            var psGo = new GameObject("StinkTrail");
            psGo.transform.SetParent(transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.62f, 0.90f, 0.24f, 0.55f),
                new Color(0.45f, 0.34f, 0.14f, 0.40f));

            var em = ps.emission;
            em.rateOverTime = 26f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.5f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(StinkGreen, 0f), new GradientColorKey(PoopBrown, 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            stinkMat = new Material(partShader);
            stinkMat.SetColor("_BaseColor", Color.white);
            stinkMat.SetColor("_Color", Color.white);
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = stinkMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        private void CreateSwirlLayer(string name, Vector3 localPos, Vector3 scale)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            s.transform.SetParent(visualRoot, false);
            s.transform.localPosition = localPos;
            s.transform.localScale = scale;
            Destroy(s.GetComponent<Collider>());
            var mr = s.GetComponent<MeshRenderer>();
            mr.sharedMaterial = poopMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void SpawnLaunchStinkPuff(Vector3 pos, int dirX)
        {
            var feelDir = SmashVisualFeelDirector.EnsureInstance();
            if (feelDir != null)
            {
                feelDir.SpawnImpactSmokeBurst(pos, new Vector2(dirX, 0.25f), 5, 0.72f);
            }
        }

        private void Update()
        {
            if (impacted) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            elapsed += dt;
            if (elapsed >= lifetime)
            {
                PopAndDestroy(transform.position, hitFighter: false);
                return;
            }

            velocity.y -= gravity * dt;
            Vector3 nextPos = transform.position + new Vector3(velocity.x * dt, velocity.y * dt, 0f);
            nextPos.z = fightPlaneZ;

            // Giro comico en el aire
            if (visualRoot != null)
            {
                visualRoot.Rotate(0f, 380f * dt, -velocity.x * 48f * dt, Space.Self);
            }

            // 1. Comprobar impacto contra perros rivales
            if (TryHitFighters(nextPos))
            {
                return;
            }

            // 2. Comprobar colision con suelo/paredes tras 0.08s
            if (elapsed > 0.08f)
            {
                Vector3 delta = nextPos - transform.position;
                float dist = delta.magnitude;
                if (dist > 0.001f && Physics.SphereCast(transform.position, 0.14f, delta / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && (ownerObj == null || !hit.collider.transform.IsChildOf(ownerObj.transform)))
                    {
                        if (hit.collider.GetComponentInParent<DogHealthAndStatus>() == null)
                        {
                            PopAndDestroy(hit.point, hitFighter: false);
                            return;
                        }
                    }
                }
            }

            transform.position = nextPos;
        }

        private bool TryHitFighters(Vector3 checkPos)
        {
            var all = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var target = all[i];
                if (target == null || target == ownerHealth || target.IsKO) continue;

                Vector3 targetCenter = target.transform.position + Vector3.up * 0.42f;
                float dist = Vector2.Distance(new Vector2(checkPos.x, checkPos.y), new Vector2(targetCenter.x, targetCenter.y));
                if (dist > hitRadius + 0.45f) continue;

                // En Online, solo el Servidor aplica dano y empuje reales
                var nm = NetworkManager.Singleton;
                bool isOnlineClient = nm != null && nm.IsListening && !nm.IsServer;
                if (isOnlineClient)
                {
                    PopAndDestroy(checkPos, hitFighter: true);
                    return true;
                }

                float dirX = velocity.x >= 0f ? 1f : -1f;
                Vector2 kb = new Vector2(dirX * knockback.x, knockback.y);

                var feelDir = SmashVisualFeelDirector.EnsureInstance();
                if (feelDir != null)
                {
                    feelDir.NotifyCombatImpact(
                        ownerObj,
                        target,
                        checkPos,
                        damage,
                        kb,
                        isProjectile: true,
                        DogStatusType.None,
                        StinkGreen,
                        showComicCallout: false);
                }

                target.TakeDamage(damage, kb, ownerObj, isBasicBite: false);

                var targetNet = target.GetComponent<DogNetworkFighter>();
                if (targetNet != null && targetNet.IsServer && targetNet.IsSpawned)
                {
                    targetNet.ServerSendKnockbackToOwner(kb);
                    targetNet.ServerBroadcastCombatImpact(
                        ownerObj,
                        checkPos,
                        damage,
                        kb,
                        isProjectile: true,
                        DogStatusType.None,
                        StinkGreen,
                        showComicCallout: false);
                }

                PerretesAudioManager.Instance?.PlayHitImpact(14f);
                PopAndDestroy(checkPos, hitFighter: true);
                return true;
            }
            return false;
        }

        private void PopAndDestroy(Vector3 pos, bool hitFighter)
        {
            if (impacted) return;
            impacted = true;

            var feelDir = SmashVisualFeelDirector.EnsureInstance();
            if (feelDir != null)
            {
                feelDir.SpawnImpactSmokeBurst(pos, Vector2.up, hitFighter ? 7 : 4, hitFighter ? 1.0f : 0.65f);
            }
            if (hitFighter)
            {
                DogCartoonPopVfx.SpawnCustomCallout(pos + Vector3.up * 0.45f, "¡PUAJ!", StinkGreen, 1.12f);
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (poopMat != null) Destroy(poopMat);
            if (stinkMat != null) Destroy(stinkMat);
        }
    }
}
