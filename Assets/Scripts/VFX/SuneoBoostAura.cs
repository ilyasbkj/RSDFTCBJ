using UnityEngine;
using UnityEngine.Rendering;

namespace Perretes.VFX
{
    [DisallowMultipleComponent]
    public sealed class SuneoBoostAura : MonoBehaviour
    {
        public static readonly Color Yellow = new Color(1f, 0.84f, 0.16f);
        private const int Samples = 24;
        private readonly LineRenderer[] arcs = new LineRenderer[2];
        private readonly LineRenderer[] sparks = new LineRenderer[9];
        private Material material;
        private float elapsed;

        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            material = new Material(shader);
            for (int i = 0; i < arcs.Length; i++)
                arcs[i] = CreateLine("Boost ribbon", Samples, 0.045f);
            for (int i = 0; i < sparks.Length; i++)
                sparks[i] = CreateLine("Boost spark", 2, 0.028f);
        }

        private LineRenderer CreateLine(string label, int count, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = count;
            line.widthCurve = count == 2 ? AnimationCurve.Linear(0f, 0.25f, 1f, 1f) : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f),
                new Keyframe(0.74f, 0.78f), new Keyframe(1f, 0f));
            line.widthMultiplier = width;
            line.startColor = new Color(1f, 0.52f, 0.05f);
            line.endColor = Yellow;
            return line;
        }

        private void OnEnable() => elapsed = 0f;

        private void Update()
        {
            if (material == null) return;
            elapsed += Time.deltaTime;
            float burst = Mathf.Clamp01(1f - elapsed / 0.42f);
            for (int i = 0; i < arcs.Length; i++)
            {
                LineRenderer line = arcs[i];
                line.enabled = true;
                line.widthMultiplier = 0.032f + 0.04f * burst;
                for (int j = 0; j < Samples; j++)
                {
                    float u = j / (Samples - 1f);
                    float angle = elapsed * 3.1f + i * Mathf.PI + u * 2.45f;
                    line.SetPosition(j, Orbit(angle, 0.22f + i * 0.34f + u * 0.24f + 0.18f * burst, 1f + burst * 0.3f));
                }
            }

            for (int i = 0; i < sparks.Length; i++)
            {
                float phase = Mathf.Repeat(elapsed * (0.82f + 0.07f * (i % 3)) + i * 0.618f, 1f);
                float angle = 2.4f * i + elapsed * 1.2f;
                LineRenderer line = sparks[i];
                line.enabled = true;
                line.widthMultiplier = (0.022f + burst * 0.022f) * Mathf.Sin(Mathf.PI * phase);
                line.SetPosition(0, Orbit(angle, 0.10f + phase * 1.2f, 1.17f));
                line.SetPosition(1, Orbit(angle + 0.065f, 0.19f + phase * 1.2f, 1.17f));
            }
        }

        private static Vector3 Orbit(float angle, float height, float scale)
        {
            return new Vector3(Mathf.Cos(angle) * 0.43f * scale, height,
                Mathf.Sin(angle) * 0.83f * scale);
        }

        private void OnDisable()
        {
            foreach (LineRenderer line in arcs) if (line != null) line.enabled = false;
            foreach (LineRenderer line in sparks) if (line != null) line.enabled = false;
        }

        private void OnDestroy()
        {
            foreach (LineRenderer line in arcs) if (line != null) Destroy(line.gameObject);
            foreach (LineRenderer line in sparks) if (line != null) Destroy(line.gameObject);
            if (material != null) Destroy(material);
        }
    }
}
