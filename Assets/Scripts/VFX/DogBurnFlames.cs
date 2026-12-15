using Perretes.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perretes.VFX
{
    internal sealed class DogBurnFlames : MonoBehaviour
    {
        private DogHealthAndStatus fighter;
        private ParticleSystem flames;
        private Material material;
        private Texture2D flameTexture;

        internal static DogBurnFlames Create(DogHealthAndStatus fighter)
        {
            var root = new GameObject("VFX_Quemadura");
            root.transform.SetParent(fighter.transform, false);
            var effect = root.AddComponent<DogBurnFlames>();
            effect.fighter = fighter;
            effect.Build();
            return effect;
        }

        private void Build()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;

            var capsule = fighter.GetComponent<CharacterController>();
            float height = capsule != null ? Mathf.Clamp(capsule.height, 0.62f, 1.12f) : 0.8f;
            float radius = capsule != null ? Mathf.Clamp(capsule.radius, 0.25f, 0.48f) : 0.33f;
            transform.localPosition = new Vector3(0f, height * 0.37f, 0f);

            flames = gameObject.AddComponent<ParticleSystem>();
            flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flames.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.60f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.37f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.09f, 0.25f);
            main.gravityModifier = -0.22f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;

            var emission = flames.emission;
            emission.rateOverTime = 31f;
            flameTexture = CreateFlameTexture();
            material = new Material(shader) { mainTexture = flameTexture };

            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 1.7f, height * 0.53f, radius * 2.45f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.randomDirectionAmount = 0.85f;

            var colors = flames.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.43f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(1f, 0.13f), new GradientAlphaKey(0f, 1f) });
            colors.color = gradient;

            var renderer = flames.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = -1f;
            UpdateVisibility();
        }

        private void LateUpdate() => UpdateVisibility();

        private void UpdateVisibility()
        {
            if (flames == null || fighter == null) return;
            bool visible = fighter.IsBurning && !fighter.IsInvisible;
            if (visible && !flames.isPlaying) flames.Play();
            else if (!visible && flames.isPlaying)
                flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private static Texture2D CreateFlameTexture()
        {
            const int width = 32, height = 48;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Cartoon flame",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float bend = 0.17f * Mathf.Sin(v * 6.7f) * v;
                float halfWidth = Mathf.Sin(v * Mathf.PI) * Mathf.Lerp(0.67f, 0.29f, v);
                for (int x = 0; x < width; x++)
                {
                    float distance = Mathf.Abs((x + 0.5f) / width * 2f - 1f - bend);
                    float alpha = Mathf.Clamp01((halfWidth - distance) * 21f);
                    float core = Mathf.Clamp01(1f - distance / Mathf.Max(0.01f, halfWidth)) * (1f - v);
                    Color color = Color.Lerp(new Color(1f, 0.19f, 0.025f), new Color(1f, 1f, 0.55f), core);
                    color.a = alpha;
                    pixels[x + y * width] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (flameTexture != null) Destroy(flameTexture);
        }
    }
}
