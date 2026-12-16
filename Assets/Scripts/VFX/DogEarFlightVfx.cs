using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// VFX sutil y cartoon de humo/nubes de aire para el vuelo con orejas de Ilyas:
    ///   - Volutas esponjosas de humo/vapor blanco-celeste suave descendiendo y abriéndose debajo del perro
    ///     (usando ParticleSystem con textura circular difusa, cero anillos rígidos ni geometría dura).
    ///   - Pequeño puff de polvo cartoon si la corriente de aire golpea el suelo debajo.
    /// </summary>
    public class DogEarFlightVfx : MonoBehaviour
    {
        private static Texture2D cachedSoftPuffTex;
        private static Material cachedSmokeMat;

        private static Texture2D GetOrCreateSoftPuffTexture()
        {
            if (cachedSoftPuffTex != null) return cachedSoftPuffTex;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_SoftCartoonAirPuff",
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Nube suave con centro mullido y borde difuminado estilo anime/cartoon
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 1.0f, r));
                    alpha = Mathf.Pow(alpha, 1.45f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            cachedSoftPuffTex = tex;
            return cachedSoftPuffTex;
        }

        private static Material GetOrCreateSmokeMaterial()
        {
            if (cachedSmokeMat != null) return cachedSmokeMat;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Mat_EarFlightAirSmoke" };
            Texture2D tex = GetOrCreateSoftPuffTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3050;
            cachedSmokeMat = mat;
            return cachedSmokeMat;
        }

        public static void SpawnTakeoffBurst(Vector3 worldPos)
        {
            SpawnShockwavePulse(worldPos, 2.2f, isTakeoff: true);
            DogCartoonPopVfx.SpawnCustomCallout(worldPos + Vector3.up * 0.95f, "¡ALETEO!", new Color(0.42f, 0.90f, 1.0f, 1f), 1.05f);
        }

        public static void SpawnShockwavePulse(Vector3 worldOrigin, float radius, bool isTakeoff = false)
        {
            var go = new GameObject("VFX_EarFlapAirSmoke");
            go.transform.position = worldOrigin;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(isTakeoff ? 0.55f : 0.42f, isTakeoff ? 0.85f : 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(isTakeoff ? 0.34f : 0.26f, isTakeoff ? 0.62f : 0.48f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.99f, 1.0f, isTakeoff ? 0.42f : 0.30f),
                new Color(0.74f, 0.93f, 1.0f, isTakeoff ? 0.34f : 0.24f)
            );
            main.gravityModifier = 0f;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = false;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1f, 1.65f)
            );
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.98f, 1f, 1f), 0f),
                    new GradientColorKey(new Color(0.84f, 0.96f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.14f),
                    new GradientAlphaKey(0.65f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.22f;
            limitVel.limit = 1.6f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = GetOrCreateSmokeMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Emitir un aro suave y organico de nubecitas de humo abriendose hacia afuera y abajo
            int puffCount = isTakeoff ? 16 : 11;
            float spreadSpeed = Mathf.Clamp(radius * 1.15f, 1.8f, 3.4f);
            for (int i = 0; i < puffCount; i++)
            {
                float angle = (i / (float)puffCount) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                Vector3 dirOut = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) * 0.45f);

                var ep = new ParticleSystem.EmitParams
                {
                    position = worldOrigin + dirOut * Random.Range(0.08f, 0.30f) + Vector3.down * Random.Range(0.04f, 0.16f),
                    velocity = dirOut * (spreadSpeed * Random.Range(0.65f, 1.15f)) + Vector3.down * Random.Range(1.6f, 2.9f)
                };
                ps.Emit(ep, 1);
            }

            // Si el suelo esta cerca debajo, levantar un suave puff de polvo
            if (Physics.Raycast(worldOrigin + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 3.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                for (int i = 0; i < (isTakeoff ? 6 : 4); i++)
                {
                    float side = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.4f, 1.0f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = hit.point + new Vector3(side * 0.25f, 0.08f, Random.Range(-0.12f, 0.12f)),
                        velocity = new Vector3(side * Random.Range(1.4f, 2.6f), Random.Range(0.25f, 0.65f), 0f),
                        startSize = Random.Range(0.28f, 0.46f)
                    };
                    ps.Emit(ep, 1);
                }
            }

            Destroy(go, 1.25f);
        }
    }
}
