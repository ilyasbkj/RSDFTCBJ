using System.Collections.Generic;
using Perretes.Audio;
using Perretes.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perretes.Combat
{
    internal sealed class DogHealingFlag : MonoBehaviour
    {
        internal static readonly HashSet<DogHealingFlag> Active = new HashSet<DogHealingFlag>();
        private const float FlightDuration = 0.48f;
        private const float PoleHeight = 1.16f;
        private static readonly Color Green = new Color(0.35f, 1f, 0.48f, 0.86f);

        private DogCombatController creator;
        private DogHealthAndStatus owner;
        private bool authoritative;
        private Vector3 origin, landing;
        private float radius, healPerSecond, flightTime, plantedTime, healCredit;
        private Transform dome;
        private readonly LineRenderer[] durabilityPips = new LineRenderer[3];
        private Mesh domeMesh;
        private Material visualMaterial;

        internal int BitesRemaining { get; private set; } = 3;
        internal bool IsPlanted => dome != null;
        internal float Radius => radius;

        internal static DogHealingFlag Spawn(DogCombatController creator, GameObject prefab, Vector3 start, Vector3 end,
            float radius, float healPerSecond, bool authoritative)
        {
            var flag = new GameObject("Samuelete_Bandera").AddComponent<DogHealingFlag>();
            flag.creator = creator;
            flag.owner = creator.HealthAndStatus;
            flag.origin = start;
            flag.landing = end;
            flag.radius = radius;
            flag.healPerSecond = healPerSecond;
            flag.authoritative = authoritative;
            flag.transform.position = start;
            Instantiate(prefab, flag.transform);
            return flag;
        }

        internal static bool TryFindLanding(Vector3 fighter, float targetX, out Vector3 landing)
        {
            var probe = new Vector3(targetX, fighter.y + 0.82f, fighter.z);
            float best = float.PositiveInfinity;
            landing = default;
            foreach (var hit in Physics.RaycastAll(probe, Vector3.down, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.normal.y < 0.6f
                    || hit.collider.GetComponentInParent<DogHealthAndStatus>() != null) continue;
                best = hit.distance;
                landing = hit.point + Vector3.up * 0.012f;
            }
            return !float.IsPositiveInfinity(best);
        }

        private void Update()
        {
            if (owner == null || owner.IsKO)
            {
                Retire();
                return;
            }

            float dt = Time.deltaTime;
            if (!IsPlanted)
            {
                flightTime += dt;
                float t = Mathf.Clamp01(flightTime / FlightDuration);
                float direction = Mathf.Sign(landing.x - origin.x);
                transform.SetPositionAndRotation(
                    Vector3.Lerp(origin, landing, t) + Vector3.up * (0.78f * Mathf.Sin(Mathf.PI * t)),
                    Quaternion.Euler(0f, 0f, direction * Mathf.Lerp(-58f, 0f, t)));
                if (t >= 1f) Plant();
                return;
            }

            plantedTime += dt;
            float grow = Mathf.SmoothStep(0.2f, 1f, plantedTime / 0.18f);
            dome.localScale = Vector3.one * grow;

            if (!authoritative) return;
            Vector3 body = owner.transform.position + Vector3.up * 0.28f;
            Vector3 offset = body - landing;
            if (offset.y < 0f || offset.sqrMagnitude > radius * radius || owner.CurrentHealth >= owner.MaxHealth)
            {
                healCredit = 0f;
                return;
            }

            healCredit += dt;
            while (healCredit >= 1f)
            {
                healCredit -= 1f;
                owner.Heal(healPerSecond);
            }
        }

        internal bool IntersectsBite(DogHealthAndStatus attacker, Vector3 center, float biteRadius)
        {
            if (!isActiveAndEnabled || !IsPlanted || !authoritative || attacker == owner || BitesRemaining <= 0) return false;
            Vector3 nearest = landing;
            nearest.y = Mathf.Clamp(center.y, landing.y + 0.08f, landing.y + PoleHeight);
            float reach = biteRadius + 0.20f;
            return (center - nearest).sqrMagnitude <= reach * reach;
        }

        internal void Bite()
        {
            int remaining = BitesRemaining - 1;
            creator.SetHealingFlagBites(remaining);
        }

        internal void SetBitesRemaining(int hits)
        {
            if (hits == BitesRemaining) return;
            BitesRemaining = hits;
            PerretesAudioManager.Instance?.PlayProjectileHit();
            if (hits <= 0)
            {
                SmashVisualFeelDirector.EnsureInstance()?.SpawnImpactSmokeBurst(
                    landing + Vector3.up * 0.5f, Vector2.up, 8, 1.1f);
                Retire();
                return;
            }
            RefreshPips();
        }

        internal void Retire()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Plant()
        {
            transform.SetPositionAndRotation(landing, Quaternion.identity);
            dome = new GameObject("Cupula_Curativa").transform;
            dome.SetParent(transform, false);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                visualMaterial = new Material(shader);
                BuildDomeSurface();
                BuildDomeOutlines();
                BuildPips();
            }
            Active.Add(this);
        }

        private void BuildDomeSurface()
        {
            const int around = 48, levels = 14;
            var vertices = new List<Vector3>((around + 1) * (levels + 1));
            var colors = new List<Color>(vertices.Capacity);
            var indices = new List<int>(around * levels * 6);
            for (int j = 0; j <= levels; j++)
            {
                float elevation = (Mathf.PI * 0.5f) * j / levels;
                float h = Mathf.Sin(elevation);
                float ring = Mathf.Cos(elevation);
                for (int i = 0; i <= around; i++)
                {
                    float azimuth = Mathf.PI * 2f * i / around;
                    vertices.Add(radius * new Vector3(ring * Mathf.Cos(azimuth), h, ring * Mathf.Sin(azimuth)));
                    colors.Add(new Color(0.17f, 0.84f, 0.31f, Mathf.Lerp(0.11f, 0.037f, h)));
                    if (i == around || j == levels) continue;
                    int a = j * (around + 1) + i;
                    int b = a + around + 1;
                    indices.Add(a); indices.Add(b); indices.Add(a + 1);
                    indices.Add(a + 1); indices.Add(b); indices.Add(b + 1);
                }
            }

            domeMesh = new Mesh { name = "Hemisferio curativo" };
            domeMesh.SetVertices(vertices);
            domeMesh.SetColors(colors);
            domeMesh.SetTriangles(indices, 0);
            dome.gameObject.AddComponent<MeshFilter>().sharedMesh = domeMesh;
            var renderer = dome.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = visualMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private LineRenderer CreateLine(Transform parent, string name, int count, float width, Color color, bool loop = false)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = visualMaterial;
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = count;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.shadowCastingMode = ShadowCastingMode.Off;
            return line;
        }

        private void BuildDomeOutlines()
        {
            var arc = CreateLine(dome, "Cupula perfil", 49, 0.039f, Green);
            for (int i = 0; i < arc.positionCount; i++)
            {
                float angle = Mathf.PI * i / (arc.positionCount - 1);
                arc.SetPosition(i, new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), -0.035f));
            }

            var ring = CreateLine(dome, "Limite en el suelo", 64, 0.036f, new Color(0.24f, 1f, 0.42f, 0.94f), true);
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = Mathf.PI * 2f * i / ring.positionCount;
                ring.SetPosition(i, new Vector3(radius * Mathf.Cos(angle), 0.025f, radius * Mathf.Sin(angle)));
            }
        }

        private void BuildPips()
        {
            for (int i = 0; i < durabilityPips.Length; i++)
            {
                var pip = CreateLine(transform, "Resistencia " + (i + 1), 4, 0.024f, Green, true);
                pip.transform.localPosition = new Vector3((i - 1) * 0.14f, 1.36f, -0.10f);
                pip.SetPositions(new[] { Vector3.up * 0.05f, Vector3.right * 0.047f, Vector3.down * 0.05f, Vector3.left * 0.047f });
                durabilityPips[i] = pip;
            }
            RefreshPips();
        }

        private void RefreshPips()
        {
            for (int i = 0; i < durabilityPips.Length; i++)
                if (durabilityPips[i] != null)
                    durabilityPips[i].startColor = durabilityPips[i].endColor =
                        i < BitesRemaining ? Green : new Color(0.20f, 0.30f, 0.24f, 0.70f);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            if (visualMaterial != null) Destroy(visualMaterial);
            if (domeMesh != null) Destroy(domeMesh);
        }
    }
}
