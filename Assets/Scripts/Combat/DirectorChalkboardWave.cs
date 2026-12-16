using System.Collections.Generic;
using Perretes.Audio;
using Perretes.Networking;
using TMPro;
using UnityEngine;

namespace Perretes.Combat
{
    internal sealed class DirectorChalkboardWave : MonoBehaviour
    {
        private const float FlightTime = 0.52f;
        private const float SweepTime = 0.68f;
        private const float FadeTime = 0.55f;
        private static readonly Color Chalk = new Color(0.94f, 1f, 0.88f);
        private static readonly Color Mint = new Color(0.50f, 0.94f, 0.75f);
        private readonly List<Material> materials = new List<Material>();
        private readonly List<DogHealthAndStatus> waiting = new List<DogHealthAndStatus>();
        private readonly LineRenderer[] fronts = new LineRenderer[2];
        private readonly LineRenderer[] wake = new LineRenderer[6];
        private readonly LineRenderer[] fragments = new LineRenderer[14];
        private GameObject panel;
        private Material stroke;
        private DogCombatController source;
        private Vector3 origin, blast;
        private float time, facing, reach, duration;
        private bool thrown, burst, authoritative, boostStarted;

        internal static DirectorChalkboardWave Create()
        {
            var wave = new GameObject("Director_Pizarra").AddComponent<DirectorChalkboardWave>();
            wave.BuildBoard();
            return wave;
        }

        internal static Quaternion CameraFacing()
        {
            Camera camera = Camera.main;
            return camera != null ? Quaternion.LookRotation(camera.transform.forward, Vector3.up) : Quaternion.identity;
        }

        internal void Throw(DogCombatController owner, int direction, float effectDuration, bool canApply)
        {
            source = owner;
            origin = transform.position;
            facing = direction;
            duration = effectDuration;
            authoritative = canApply;
            thrown = true;
            transform.rotation = CameraFacing();
            PerretesAudioManager.Instance?.PlayThrowProjectile();
        }

        private void Update()
        {
            if (!thrown) return;
            time += Time.deltaTime;
            if (!burst)
            {
                float t = Mathf.Clamp01(time / FlightTime);
                transform.SetPositionAndRotation(origin + new Vector3(facing * 0.51f * t, 0.45f * t + 0.86f * Mathf.Sin(Mathf.PI * t * 0.8f)),
                    CameraFacing() * Quaternion.Euler(0f, 0f, Mathf.Sin(Mathf.PI * t) * 12f * facing));
                if (time < FlightTime) return;
                Explode();
            }

            float tWave = Mathf.Clamp01(time / SweepTime);
            float radius = Mathf.Lerp(0.30f, reach, tWave);
            float opacity = 1f - Mathf.InverseLerp(SweepTime * 0.55f, SweepTime + FadeTime, time);
            RenderWave(radius, opacity);
            if (authoritative) ApplyWave(radius, tWave >= 1f);
            if (time >= SweepTime + FadeTime) Destroy(gameObject);
        }

        private void Explode()
        {
            burst = true;
            time = 0f;
            blast = transform.position;
            panel.SetActive(false);
            var bounds = source != null && source.Movement != null ? source.Movement.StageBounds : null;
            reach = bounds != null ? Mathf.Max(Mathf.Abs(blast.x - bounds.LeftWallX),
                Mathf.Abs(blast.x - bounds.RightWallX)) + 0.45f : 20f;
            PerretesAudioManager.Instance?.PlayHitImpact(22f);
            Perretes.VFX.SmashVisualFeelDirector.EnsureInstance()?.SpawnImpactSmokeBurst(blast, Vector2.up, 16, 1.65f);

            for (int i = 0; i < fronts.Length; i++)
                fronts[i] = MakeLine(transform, "Frente de tiza", true, 12, 0.11f);
            for (int i = 0; i < wake.Length; i++)
                wake[i] = MakeLine(transform, "Estela de tiza", true, 20, 0.065f);
            for (int i = 0; i < fragments.Length; i++)
                fragments[i] = MakeLine(transform, "Fragmento de pizarra", true, 2, 0.075f);

            if (!authoritative) return;
            var caster = source != null ? source.HealthAndStatus : null;
            foreach (var target in FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None))
                if (target != caster && !target.IsKO) waiting.Add(target);
        }

        private void ApplyWave(float radius, bool reachedEnd)
        {
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var target = waiting[i];
                if (target != null && !target.IsKO && !reachedEnd && Mathf.Abs(target.transform.position.x - blast.x) > radius)
                    continue;

                waiting.RemoveAt(i);
                if (target == null || target.IsKO) continue;
                target.ApplyAbilityLock(duration);
                target.ApplyStatus(DogStatusType.Stun, 1f);
                target.GetComponent<DogNetworkFighter>()?.ServerSyncDirectorEffect(duration, runBoost: false);
                if (!boostStarted && source != null && source.HealthAndStatus != null)
                {
                    boostStarted = true;
                    source.HealthAndStatus.ApplyDirectorRunBoost(duration);
                    source.GetComponent<DogNetworkFighter>()?.ServerSyncDirectorEffect(duration, runBoost: true);
                }
            }
        }

        private void RenderWave(float radius, float opacity)
        {
            for (int i = 0; i < fronts.Length; i++)
            {
                float sign = i == 0 ? -1f : 1f;
                var line = fronts[i];
                ColorWave(line, Chalk, opacity * 0.92f, opacity * 0.06f);
                for (int p = 0; p < line.positionCount; p++)
                {
                    float h = p / (float)(line.positionCount - 1);
                    line.SetPosition(p, blast + new Vector3(sign * (radius - 0.52f * Mathf.Pow(2f * h - 1f, 2f)),
                        (h - 0.44f) * 4.4f, -0.13f));
                }
            }

            for (int i = 0; i < wake.Length; i++)
            {
                var line = wake[i];
                float sign = i % 2 == 0 ? -1f : 1f;
                ColorWave(line, i < 2 ? Chalk : Mint, 0f, opacity * 0.78f);
                for (int p = 0; p < line.positionCount; p++)
                {
                    float u = p / (float)(line.positionCount - 1);
                    float x = Mathf.Max(0f, radius - Mathf.Min(radius, 5f) * (1f - u));
                    float y = (i / 2 - 1) * 1.22f + Mathf.Sin(x * 1.22f - time * 10f + i) * 0.32f;
                    line.SetPosition(p, blast + new Vector3(sign * x, y, -0.18f - i * 0.014f));
                }
            }

            float firstFlash = Mathf.Clamp01(1f - time / 0.45f);
            for (int i = 0; i < fragments.Length; i++)
            {
                float angle = i * (2f * Mathf.PI / fragments.Length) + 0.14f;
                Vector3 ray = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), -0.04f);
                float offset = 0.26f + time * (4.4f + i % 3);
                ColorWave(fragments[i], i % 3 == 0 ? Mint : Chalk, firstFlash * 0.25f, firstFlash);
                fragments[i].SetPosition(0, blast + ray * offset);
                fragments[i].SetPosition(1, blast + ray * (offset + 0.38f + (i % 3) * 0.12f));
            }
        }

        private void BuildBoard()
        {
            panel = new GameObject("Marco y pizarra");
            panel.transform.SetParent(transform, false);
            Block("Marco", Vector3.zero, new Vector3(1.05f, 0.60f, 0.085f), new Color(0.56f, 0.31f, 0.13f));
            Block("Pizarra verde", new Vector3(0f, 0f, -0.046f), new Vector3(0.97f, 0.52f, 0.016f), new Color(0.08f, 0.22f, 0.18f));
            Block("Repisa", new Vector3(0f, -0.27f, -0.063f), new Vector3(1.04f, 0.048f, 0.055f), new Color(0.74f, 0.45f, 0.23f));
            stroke = new Material(Shader.Find("Sprites/Default"));
            materials.Add(stroke);

            var formula = new GameObject("Integral de x al cuadrado", typeof(RectTransform), typeof(TextMeshPro));
            formula.transform.SetParent(panel.transform, false);
            formula.transform.localPosition = new Vector3(0.060f, 0.066f, -0.062f);
            var text = formula.GetComponent<TextMeshPro>();
            text.font = Perretes.UI.PerretesCartoonUIArt.BodyFont;
            text.text = "x<sup>2</sup> dx = x<sup>3</sup>/3 + C";
            text.fontSize = 1.18f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = Chalk;
            text.rectTransform.sizeDelta = new Vector2(0.76f, 0.20f);

            var integral = MakeLine(panel.transform, "Signo de integral", false, 21, 0.018f);
            ColorWave(integral, Chalk, 1f, 1f);
            for (int i = 0; i < integral.positionCount; i++)
            {
                float t = i / (float)(integral.positionCount - 1);
                integral.SetPosition(i, new Vector3(-0.385f + 0.042f * Mathf.Sin((t - 0.5f) * Mathf.PI),
                    -0.022f + 0.21f * t, -0.065f));
            }

            var graph = MakeLine(panel.transform, "Curva de x cuadrado", false, 19, 0.011f);
            ColorWave(graph, Mint, 0.83f, 0.83f);
            for (int i = 0; i < graph.positionCount; i++)
            {
                float x = 2f * i / (graph.positionCount - 1) - 1f;
                graph.SetPosition(i, new Vector3(0.10f * x, -0.20f + 0.12f * x * x, -0.065f));
            }
        }

        private void Block(string label, Vector3 position, Vector3 size, Color color)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = label;
            var collider = block.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            block.transform.SetParent(panel.transform, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = color };
            materials.Add(material);
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        private LineRenderer MakeLine(Transform parent, string label, bool world, int points, float width)
        {
            var node = new GameObject(label);
            node.transform.SetParent(parent, false);
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = stroke;
            line.useWorldSpace = world;
            line.positionCount = points;
            line.startWidth = width;
            line.endWidth = width * 0.6f;
            line.numCapVertices = 2;
            return line;
        }

        private static void ColorWave(LineRenderer line, Color color, float startAlpha, float endAlpha)
        {
            color.a = startAlpha;
            line.startColor = color;
            color.a = endAlpha;
            line.endColor = color;
        }

        private void OnDestroy()
        {
            foreach (var material in materials) Destroy(material);
        }
    }
}
