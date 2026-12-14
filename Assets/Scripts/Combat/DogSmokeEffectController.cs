using System.Collections;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>
    /// Controla el humo cartoon al fumar el porro/cigarro:
    ///   1) Humo fino continuo saliendo de la punta encendida del Blunt mientras esta activo.
    ///   2) Bocanada comica de humo blanco-gris exhalada desde la boca (Socket_Mouth) tras dar la calada.
    /// </summary>
    public class DogSmokeEffectController : MonoBehaviour
    {
        [Header("Ajustes de la Calada (Exhalacion por Boca)")]
        [Tooltip("Retraso en segundos desde que se activa la curacion hasta que suelta la bocanada de humo por la boca.")]
        public float ExhaleDelaySeconds = 0.28f;
        [Tooltip("Cantidad de nubes cartoon en cada bocanada.")]
        [Range(4, 30)] public int PuffCloudCount = 18;
        public float PuffSpeed = 1.65f;
        public float PuffSize = 0.26f;
        public Color SmokeColor = new Color(0.92f, 0.94f, 0.97f, 0.80f);

        private DogRigBinder rigBinder;
        private ParticleSystem mouthExhalePS;
        private Coroutine exhaleRoutine;
        private static Material cachedSmokeMaterial;

        public static void ClearMaterialCache()
        {
            cachedSmokeMaterial = null;
        }

        private void Awake()
        {
            rigBinder = GetComponentInChildren<DogRigBinder>();
        }

        /// <summary>Dispara la bocanada de humo por la boca tras el retraso configurado.</summary>
        public void TriggerSmokeExhale(float customDelay = -1f)
        {
            if (exhaleRoutine != null) StopCoroutine(exhaleRoutine);
            float wait = customDelay >= 0f ? customDelay : ExhaleDelaySeconds;
            exhaleRoutine = StartCoroutine(ExhaleAfterDelayRoutine(wait));
        }

        private IEnumerator ExhaleAfterDelayRoutine(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            EmitMouthPuffNow();
            exhaleRoutine = null;
        }

        public void EmitMouthPuffNow()
        {
            EnsureMouthParticleSystem();
            if (mouthExhalePS == null) return;

            // Orientar la bocanada hacia adelante desde el hocico del perro y ligeramente hacia arriba
            Vector3 fwd = transform.forward;
            mouthExhalePS.transform.rotation = Quaternion.LookRotation((fwd + Vector3.up * 0.25f).normalized, Vector3.up);
            mouthExhalePS.Emit(PuffCloudCount);
        }

        private void EnsureMouthParticleSystem()
        {
            if (mouthExhalePS != null) return;

            Transform mount = null;
            if (rigBinder == null) rigBinder = GetComponentInChildren<DogRigBinder>();
            if (rigBinder != null)
            {
                rigBinder.AutoBind();
                mount = rigBinder.SocketMouth != null ? rigBinder.SocketMouth : rigBinder.Head;
            }
            if (mount == null) mount = transform;

            Transform existing = mount.Find("VFX_MouthSmokeExhale");
            if (existing != null)
            {
                mouthExhalePS = existing.GetComponent<ParticleSystem>();
                if (mouthExhalePS != null) return;
            }

            var go = new GameObject("VFX_MouthSmokeExhale");
            go.transform.SetParent(mount, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            go.transform.localRotation = Quaternion.identity;

            mouthExhalePS = ConfigureSmokeParticleSystem(
                go,
                continuousRate: 0f,
                startSpeedMin: PuffSpeed * 0.65f,
                startSpeedMax: PuffSpeed * 1.25f,
                startSizeMin: PuffSize * 0.55f,
                startSizeMax: PuffSize * 1.15f,
                lifetimeMin: 0.95f,
                lifetimeMax: 1.55f,
                coneAngle: 24f,
                coneRadius: 0.03f,
                gravityMod: -0.14f, // El humo flota y sube suavemente!
                smokeColor: SmokeColor
            );
        }

        public static ParticleSystem ConfigureSmokeParticleSystem(
            GameObject go,
            float continuousRate,
            float startSpeedMin,
            float startSpeedMax,
            float startSizeMin,
            float startSizeMax,
            float lifetimeMin,
            float lifetimeMax,
            float coneAngle,
            float coneRadius,
            float gravityMod,
            Color smokeColor)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = continuousRate > 0f;
            main.playOnAwake = continuousRate > 0f;
            main.duration = 1.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(startSpeedMin, startSpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                smokeColor,
                new Color(smokeColor.r * 0.85f, smokeColor.g * 0.87f, smokeColor.b * 0.92f, smokeColor.a * 0.85f)
            );
            main.gravityModifier = gravityMod;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 100;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = continuousRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = coneRadius;

            // Flotacion suave hacia arriba en espacio mundo (siempre sube aunque el porro gire!)
            var velOverLife = ps.velocityOverLifetime;
            velOverLife.enabled = true;
            velOverLife.space = ParticleSystemSimulationSpace.World;
            velOverLife.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            velOverLife.y = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            velOverLife.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            // Frenado suave para que la bocanada salga con impulso y luego flote como nube cartoon
            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = continuousRate <= 0f;
            limitVel.limit = 0.75f;
            limitVel.dampen = 0.09f;

            // La nube se hincha y expande suavemente al flotar (efecto humo cartoon esponjoso)
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.35f),
                new Keyframe(0.25f, 1.00f),
                new Keyframe(0.75f, 1.55f),
                new Keyframe(1.0f, 1.95f)
            ));

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.84f, 0.86f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.14f), new GradientAlphaKey(0.55f, 0.58f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.8f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sharedMaterial = GetOrCreateSmokeMaterial();
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            return ps;
        }

        public static Material GetOrCreateSmokeMaterial()
        {
            if (cachedSmokeMaterial != null) return cachedSmokeMaterial;

            // Intentar cargar material persistente de Resources/VFX primero
            cachedSmokeMaterial = Resources.Load<Material>("VFX/Mat_CartoonSmokePuff");
            if (cachedSmokeMaterial != null) return cachedSmokeMaterial;

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            var mat = new Material(s);

            Texture2D tex = Resources.Load<Texture2D>("VFX/VFX_CartoonSmokePuff");
            if (tex == null) tex = BuildRuntimeSmokePuffTexture();

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);

            cachedSmokeMaterial = mat;
            return cachedSmokeMaterial;
        }

        public static Texture2D BuildRuntimeSmokePuffTexture()
        {
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            // Nube cartoon formada por 5 circulos esponjosos solapados con borde suave y centro claro
            Vector3[] blobs =
            {
                new Vector3(0.50f, 0.50f, 0.30f),
                new Vector3(0.36f, 0.48f, 0.22f),
                new Vector3(0.64f, 0.49f, 0.22f),
                new Vector3(0.47f, 0.62f, 0.22f),
                new Vector3(0.54f, 0.38f, 0.20f)
            };

            for (int y = 0; y < sz; y++)
            {
                float v = y / (float)(sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    float u = x / (float)(sz - 1);
                    float maxDensity = 0f;
                    for (int b = 0; b < blobs.Length; b++)
                    {
                        float dx = u - blobs[b].x;
                        float dy = v - blobs[b].y;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy) / blobs[b].z;
                        float d = Mathf.Clamp01(1f - dist * dist);
                        if (d > maxDensity) maxDensity = d;
                    }
                    // Borde cartoon limpio pero esponjoso + ligero sombreado en la base de la nube
                    float alpha = Mathf.SmoothStep(0.05f, 0.42f, maxDensity);
                    float shade = Mathf.Lerp(0.84f, 1.0f, Mathf.Clamp01(v * 0.7f + 0.3f));
                    tex.SetPixel(x, y, new Color(shade, shade, shade * 1.01f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
