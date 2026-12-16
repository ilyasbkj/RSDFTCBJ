using Perretes.Audio;
using Perretes.Networking;
using Perretes.VFX;
using Unity.Netcode;
using UnityEngine;

namespace Perretes.Combat
{
    internal sealed class DogLobbedBomb : MonoBehaviour
    {
        private const float ContactRadius = 0.14f;
        private const float Gravity = 12f;
        private const float FlightSpeedMultiplier = 1.25f;
        private const float NominalFlight = 0.90f;
        private const float MinimumAssistedFlight = 0.30f;
        private const float MaximumAssistedFlight = 0.82f;
        private const float ExtraLiftLimit = 0.55f;
        private static readonly Color ExplosionColor = new Color(1f, 0.53f, 0.10f);

        private readonly RaycastHit[] sweepHits = new RaycastHit[24];
        private readonly Collider[] overlapHits = new Collider[24];
        private GameObject owner;
        private DogHealthAndStatus ownerHealth;
        private Vector3 origin;
        private Vector2 knockback;
        private Transform visual;
        private float velocityX, velocityY, range, damage, blastRadius, elapsed;
        private bool detonated;

        internal static void Launch(GameObject owner, DogHealthAndStatus ownerHealth, GameObject prefab,
            Vector3 origin, int facing, float range, float damage, float blastRadius, Vector2 knockback,
            Vector3? aimPoint)
        {
            var bomb = new GameObject("Samuelete_Bomba").AddComponent<DogLobbedBomb>();
            bomb.transform.position = origin;
            bomb.origin = origin;
            bomb.owner = owner;
            bomb.ownerHealth = ownerHealth;
            bomb.range = range;
            bomb.damage = damage;
            bomb.blastRadius = blastRadius;
            bomb.knockback = knockback;
            bomb.velocityX = (facing < 0 ? -1f : 1f) * range / NominalFlight;
            float floorOffset = origin.y - owner.transform.position.y;
            bomb.velocityY = 0.5f * Gravity * NominalFlight - (floorOffset - ContactRadius) / NominalFlight;
            if (aimPoint.HasValue)
            {
                // Sample the target at release so a rival can dodge the resulting arc.
                Vector3 displacement = aimPoint.Value - origin;
                float flight = Mathf.Lerp(MinimumAssistedFlight, MaximumAssistedFlight,
                    Mathf.Abs(displacement.x) / range);
                bomb.velocityX = displacement.x / flight;
                bomb.velocityY = Mathf.Min(displacement.y / flight + 0.5f * Gravity * flight,
                    bomb.velocityY + ExtraLiftLimit);
            }
            if (prefab != null)
                bomb.visual = Instantiate(prefab, bomb.transform).transform;

            // A point-blank throw can start inside a fighter or wall. Casts alone miss starting overlaps.
            bomb.CheckOverlap(origin);
        }

        private void FixedUpdate()
        {
            if (detonated) return;
            elapsed += Time.fixedDeltaTime;
            // Advance the same parabola faster without increasing its horizontal reach.
            float dt = Time.fixedDeltaTime * FlightSpeedMultiplier;
            Vector3 from = transform.position;
            float x = Mathf.Clamp(from.x + velocityX * dt, origin.x - range, origin.x + range);
            Vector3 to = new Vector3(x, from.y + velocityY * dt - 0.5f * Gravity * dt * dt, origin.z);
            velocityY -= Gravity * dt;

            Vector3 delta = to - from;
            if (delta.sqrMagnitude > 0.000001f)
            {
                float distance = delta.magnitude;
                Vector3 direction = delta / distance;
                var hits = sweepHits;
                int count = Physics.SphereCastNonAlloc(from, ContactRadius, direction, hits, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == hits.Length)
                {
                    hits = Physics.SphereCastAll(from, ContactRadius, direction, distance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    count = hits.Length;
                }

                float nearest = float.PositiveInfinity;
                Collider contact = null;
                for (int i = 0; i < count; i++)
                {
                    if (hits[i].distance >= nearest || !CanHit(hits[i].collider)) continue;
                    nearest = hits[i].distance;
                    contact = hits[i].collider;
                }

                if (contact != null)
                {
                    Detonate(from + direction * nearest, contact.GetComponentInParent<DogHealthAndStatus>());
                    return;
                }
            }

            transform.position = to;
            if (visual != null) visual.Rotate(0f, 0f, -Mathf.Sign(velocityX) * 465f * dt);
            if (CheckOverlap(to)) return;
            if (elapsed >= 4f || to.y < -12f) Destroy(gameObject);
        }

        private bool CheckOverlap(Vector3 pos)
        {
            var hits = overlapHits;
            int count = Physics.OverlapSphereNonAlloc(pos, ContactRadius, hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.OverlapSphere(pos, ContactRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                if (!CanHit(hits[i])) continue;
                Detonate(pos, hits[i].GetComponentInParent<DogHealthAndStatus>());
                return true;
            }
            return false;
        }

        private bool CanHit(Collider collider)
        {
            if (collider == null || (owner != null && collider.transform.IsChildOf(owner.transform))) return false;
            var fighter = collider.GetComponentInParent<DogHealthAndStatus>();
            return fighter == null || (fighter != ownerHealth && !fighter.IsKO);
        }

        private void Detonate(Vector3 position, DogHealthAndStatus directHit)
        {
            if (detonated) return;
            detonated = true;
            DogCartoonPopVfx.SpawnBombBurst(position, blastRadius);
            PerretesAudioManager.Instance?.PlayHitImpact(18f);

            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || network.IsServer)
            {
                foreach (var target in FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None))
                {
                    if (target == ownerHealth || target.IsKO) continue;
                    if (target != directHit && DistanceToFighter(position, target) > blastRadius) continue;

                    float side = Mathf.Abs(target.transform.position.x - position.x) < 0.06f
                        ? Mathf.Sign(velocityX)
                        : Mathf.Sign(target.transform.position.x - position.x);
                    var impulse = new Vector2(side * knockback.x, knockback.y);
                    SmashVisualFeelDirector.EnsureInstance()?.NotifyCombatImpact(
                        owner, target, position, damage, impulse, true, DogStatusType.None, ExplosionColor, showComicCallout: false);
                    target.TakeDamage(damage, impulse, owner);
                    target.ApplyBurn(seconds: 5, damagePerSecond: 2f, attacker: owner);

                    var targetNet = target.GetComponent<DogNetworkFighter>();
                    if (targetNet != null && targetNet.IsSpawned && targetNet.IsServer)
                    {
                        targetNet.ServerSendKnockbackToOwner(impulse);
                        targetNet.ServerBroadcastCombatImpact(
                            owner,
                            position,
                            damage,
                            impulse,
                            isProjectile: true,
                            DogStatusType.None,
                            ExplosionColor,
                            showComicCallout: false);
                    }
                }
            }
            Destroy(gameObject);
        }

        private static float DistanceToFighter(Vector3 position, DogHealthAndStatus target)
        {
            var controller = target.GetComponent<CharacterController>();
            if (controller == null)
                return Vector3.Distance(position, target.transform.position + Vector3.up * 0.36f);

            Vector3 center = controller.transform.TransformPoint(controller.center);
            Vector3 scale = controller.transform.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float axis = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * 0.5f - radius);
            center.y = Mathf.Clamp(position.y, center.y - axis, center.y + axis);
            return Mathf.Max(0f, Vector3.Distance(position, center) - radius);
        }
    }
}
