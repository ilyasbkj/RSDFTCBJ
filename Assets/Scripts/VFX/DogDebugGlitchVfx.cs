using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// Efecto visual Easter-Egg estilizado (arte conceptual Smash x Spider-Verse) para la habilidad especial
    /// de Modelo_PruebaRig ("Error 404: T-Pose Glitch"):
    ///   - Cupula holografica wireframe cian/magenta con anillos geodeticos girando.
    ///   - Gizmo 3D de Unity (ejes X rojo, Y verde, Z azul con puntas + anillos de rotacion + cubo central).
    ///   - Fragmentos con textura ajedrezada magenta/negro ("Missing Texture") + cubos glitch verde neon.
    ///   - Onda expansiva doble en el suelo + cartel comico flotante "ERROR 404! NULL REFERENCE!".
    /// 100% procedural y autocontenido para funcionar igual en Editor y en Builds .exe.
    /// </summary>
    public class DogDebugGlitchVfx : MonoBehaviour
    {
        private static readonly string[] DebugErrors =
        {
            "ERROR 404!\nNULL REFERENCE!",
            "COMPILING SCRIPTS...",
            "MISSING SHADER!\nRIG.EXE",
            "T-POSE OVERLOAD!"
        };

        private static readonly Color MagentaError = new Color(1.0f, 0.08f, 0.88f, 1f);
        private static readonly Color CyanHolo = new Color(0.14f, 0.96f, 1.0f, 1f);
        private static readonly Color NeonDebugGreen = new Color(0.10f, 1.0f, 0.56f, 1f);

        private float elapsed;
        private float lifetime = 1.15f;
        private float maxRadius = 2.65f;

        private Transform gizmoRoot;
        private Transform domeRoot;
        private Transform ringOuter;
        private Transform ringInner;
        private LineRenderer[] glitchBolts;
        private Vector3[] boltDirs;
        private Transform[] shards;
        private Vector3[] shardDirs;
        private Vector3[] shardRotSpeeds;
        private float[] shardBaseScales;
        private TextMeshPro errorLabel;

        private readonly List<Material> ownedMaterials = new List<Material>();
        private Texture2D checkerTexture;
        private Material domeMat;
        private Material ringOuterMat;
        private Material ringInnerMat;

        public static DogDebugGlitchVfx SpawnAt(Vector3 worldCenter, float radius = 2.65f)
        {
            var go = new GameObject("VFX_DebugGlitchBurst");
            go.transform.position = worldCenter;
            var fx = go.AddComponent<DogDebugGlitchVfx>();
            fx.maxRadius = Mathf.Max(1.5f, radius);
            fx.BuildVisuals();
            return fx;
        }

        private void BuildVisuals()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");

            checkerTexture = CreateMissingCheckerTexture();
            Material checkerMat = CreateUnlitMat(unlit, Color.white, transparent: false, checkerTexture);
            Material greenMat = CreateUnlitMat(unlit, NeonDebugGreen, transparent: false);
            Material cyanWireMat = CreateUnlitMat(unlit, new Color(0.18f, 0.96f, 1.0f, 0.82f), transparent: true);
            Material magentaWireMat = CreateUnlitMat(unlit, new Color(1.0f, 0.12f, 0.90f, 0.78f), transparent: true);

            domeMat = CreateUnlitMat(unlit, new Color(0.20f, 0.92f, 1.0f, 0.20f), transparent: true);
            ringOuterMat = CreateUnlitMat(unlit, new Color(1.0f, 0.10f, 0.90f, 0.85f), transparent: true);
            ringInnerMat = CreateUnlitMat(unlit, new Color(0.18f, 0.98f, 1.0f, 0.92f), transparent: true);

            // 1. Cupula holografica geodetica (esfera translucida + 4 anillos wireframe ortogonales)
            domeRoot = new GameObject("HoloWireframeDome").transform;
            domeRoot.SetParent(transform, false);

            var sphereGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyCollider(sphereGo);
            sphereGo.transform.SetParent(domeRoot, false);
            sphereGo.transform.localScale = Vector3.one * 1.15f;
            SetupRenderer(sphereGo, domeMat);

            CreateWireHoop(domeRoot, cyanWireMat, 0.58f, 0.025f, Vector3.zero);
            CreateWireHoop(domeRoot, magentaWireMat, 0.58f, 0.025f, new Vector3(90f, 0f, 0f));
            CreateWireHoop(domeRoot, cyanWireMat, 0.58f, 0.025f, new Vector3(45f, 45f, 0f));
            CreateWireHoop(domeRoot, magentaWireMat, 0.58f, 0.025f, new Vector3(-45f, 45f, 0f));

            // 2. Gizmo 3D de Unity (Cubo central cian + 3 flechas X/Y/Z con punta + 3 aros RGB)
            gizmoRoot = new GameObject("UnityTransformGizmo").transform;
            gizmoRoot.SetParent(transform, false);

            var centerCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCollider(centerCube);
            centerCube.transform.SetParent(gizmoRoot, false);
            centerCube.transform.localScale = Vector3.one * 0.16f;
            SetupRenderer(centerCube, CreateUnlitMat(unlit, CyanHolo, transparent: false));

            CreateGizmoArrow(gizmoRoot, unlit, Vector3.right, new Color(1.0f, 0.18f, 0.22f, 1f));
            CreateGizmoArrow(gizmoRoot, unlit, Vector3.up, new Color(0.16f, 1.0f, 0.36f, 1f));
            CreateGizmoArrow(gizmoRoot, unlit, Vector3.forward, new Color(0.18f, 0.56f, 1.0f, 1f));

            CreateWireHoop(gizmoRoot, CreateUnlitMat(unlit, new Color(1f, 0.2f, 0.24f, 0.9f), true), 0.42f, 0.02f, new Vector3(0f, 90f, 0f));
            CreateWireHoop(gizmoRoot, CreateUnlitMat(unlit, new Color(0.2f, 1f, 0.38f, 0.9f), true), 0.42f, 0.02f, new Vector3(90f, 0f, 0f));
            CreateWireHoop(gizmoRoot, CreateUnlitMat(unlit, new Color(0.2f, 0.58f, 1f, 0.9f), true), 0.42f, 0.02f, Vector3.zero);

            // 3. Doble onda expansiva en el suelo (anillo exterior magenta + nucleo cian) + 4 rayos glitch
            ringOuter = CreateGroundRing("GroundRing_Outer", ringOuterMat, -0.32f, 0.5f, 0.045f);
            ringInner = CreateGroundRing("GroundRing_Inner", ringInnerMat, -0.30f, 0.3f, 0.032f);
            BuildGlitchLightningBolts(cyanWireMat, magentaWireMat);

            // 4. Fragmentos "Missing Texture" ajedrezados magenta/negro + cubos glitch verde neon
            int count = 20;
            shards = new Transform[count];
            shardDirs = new Vector3[count];
            shardRotSpeeds = new Vector3[count];
            shardBaseScales = new float[count];

            for (int i = 0; i < count; i++)
            {
                bool isCheckerShard = (i % 3 != 0);
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name = isCheckerShard ? $"MissingTexShard_{i}" : $"GlitchCube_{i}";
                DestroyCollider(obj);
                obj.transform.SetParent(transform, false);

                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                float elev = Random.Range(-0.14f, 0.78f);
                shardDirs[i] = new Vector3(Mathf.Cos(angle), elev, Mathf.Sin(angle) * 0.45f).normalized;
                shardRotSpeeds[i] = new Vector3(Random.Range(-480f, 480f), Random.Range(-480f, 480f), Random.Range(-480f, 480f));

                float s = isCheckerShard ? Random.Range(0.18f, 0.32f) : Random.Range(0.11f, 0.21f);
                shardBaseScales[i] = s;
                obj.transform.localScale = isCheckerShard
                    ? new Vector3(s * 1.35f, s * 0.75f, 0.04f)
                    : new Vector3(s, s, s);

                SetupRenderer(obj, isCheckerShard ? checkerMat : greenMat);
                shards[i] = obj.transform;
            }

            // 5. Cartel comico estilo Spider-Verse / Smash: "ERROR 404! NULL REFERENCE!"
            var labelGo = new GameObject("DebugErrorPopup", typeof(TextMeshPro));
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0.45f, 1.05f, -0.35f);
            errorLabel = labelGo.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) errorLabel.font = font;
            errorLabel.text = DebugErrors[Random.Range(0, DebugErrors.Length)];
            errorLabel.fontSize = 4.2f;
            errorLabel.alignment = TextAlignmentOptions.Center;
            errorLabel.color = MagentaError;
            errorLabel.outlineWidth = 0.30f;
            errorLabel.outlineColor = new Color32(10, 8, 18, 255);
            errorLabel.rectTransform.sizeDelta = new Vector2(5.4f, 1.5f);
            errorLabel.sortingOrder = 35;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / lifetime);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);

            // Cupula holografica que expande rapido y se disuelve
            if (domeRoot != null)
            {
                float dScale = Mathf.Lerp(0.35f, maxRadius * 1.45f, easeOut);
                domeRoot.localScale = Vector3.one * dScale;
                domeRoot.Rotate(new Vector3(45f, 130f, -35f) * dt, Space.Self);
                if (domeMat != null && domeMat.HasProperty("_BaseColor"))
                {
                    Color c = Color.Lerp(CyanHolo, MagentaError, Mathf.PingPong(elapsed * 7f, 1f));
                    c.a = (1f - u) * 0.22f;
                    domeMat.SetColor("_BaseColor", c);
                }
            }

            // Gizmo 3D girando con pop elastico
            if (gizmoRoot != null)
            {
                gizmoRoot.Rotate(new Vector3(140f, 320f, 95f) * dt, Space.Self);
                float gScale = u < 0.20f
                    ? Mathf.Lerp(0.1f, 1.38f, u / 0.20f)
                    : (u < 0.72f ? 1.38f + Mathf.Sin(elapsed * 22f) * 0.06f : Mathf.Lerp(1.38f, 0.01f, (u - 0.72f) / 0.28f));
                gizmoRoot.localScale = Vector3.one * Mathf.Max(0.001f, gScale);
            }

            // Doble onda en suelo
            if (ringOuter != null)
            {
                float dia = Mathf.Lerp(0.45f, maxRadius * 2.15f, easeOut);
                ringOuter.localScale = new Vector3(dia, 1f, dia);
                if (ringOuterMat != null && ringOuterMat.HasProperty("_BaseColor"))
                {
                    Color c = Color.Lerp(MagentaError, CyanHolo, Mathf.PingPong(elapsed * 10f, 1f));
                    c.a = (1f - u) * 0.80f;
                    ringOuterMat.SetColor("_BaseColor", c);
                }
            }
            if (ringInner != null)
            {
                float dia = Mathf.Lerp(0.25f, maxRadius * 1.55f, easeOut);
                ringInner.localScale = new Vector3(dia, 1f, dia);
                if (ringInnerMat != null && ringInnerMat.HasProperty("_BaseColor"))
                {
                    Color c = Color.Lerp(CyanHolo, NeonDebugGreen, u);
                    c.a = (1f - u) * 0.90f;
                    ringInnerMat.SetColor("_BaseColor", c);
                }
            }

            // Rayos glitch crepitando hacia los lados
            if (glitchBolts != null)
            {
                float boltLen = Mathf.Lerp(0.4f, maxRadius * 1.05f, easeOut);
                float boltW = 0.065f * (1f - u * 0.85f);
                for (int b = 0; b < glitchBolts.Length; b++)
                {
                    var lr = glitchBolts[b];
                    if (lr == null) continue;
                    lr.startWidth = boltW;
                    lr.endWidth = boltW * 0.3f;
                    Vector3 d = boltDirs[b];
                    Vector3 perp = Vector3.Cross(d, Vector3.forward).normalized;
                    for (int k = 0; k < 6; k++)
                    {
                        float f = k / 5f;
                        float zig = (k == 0 || k == 5) ? 0f : Mathf.Sin(elapsed * 70f + b * 2.1f + k * 2.7f) * 0.24f * (1f - u * 0.5f);
                        lr.SetPosition(k, d * (boltLen * f) + perp * zig);
                    }
                }
            }

            // Fragmentos ajedrezados y cubos glitch
            if (shards != null)
            {
                float burst = 1f - Mathf.Pow(1f - u, 2.3f);
                for (int i = 0; i < shards.Length; i++)
                {
                    if (shards[i] == null) continue;
                    shards[i].localPosition = shardDirs[i] * (burst * maxRadius * 1.08f);
                    shards[i].Rotate(shardRotSpeeds[i] * dt, Space.Self);
                    if (u > 0.65f)
                    {
                        float fade = Mathf.Max(0.001f, 1f - (u - 0.65f) / 0.35f);
                        bool isCheckerShard = (i % 3 != 0);
                        float s = shardBaseScales[i] * fade;
                        shards[i].localScale = isCheckerShard
                            ? new Vector3(s * 1.35f, s * 0.75f, 0.04f)
                            : new Vector3(s, s, s);
                    }
                }
            }

            // Cartel comico flotante con vibracion glitch
            if (errorLabel != null)
            {
                float pop = u < 0.14f ? Mathf.Lerp(0.25f, 1.15f, u / 0.14f) : 1.0f;
                float jitterX = Mathf.Sin(elapsed * 64f) * 0.055f * (1f - u);
                errorLabel.transform.localPosition = new Vector3(0.45f + jitterX, 1.05f + u * 0.75f, -0.35f);
                errorLabel.transform.localScale = Vector3.one * pop;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    errorLabel.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                }
                Color c = (Mathf.FloorToInt(elapsed * 14f) % 2 == 0) ? MagentaError : NeonDebugGreen;
                c.a = u < 0.72f ? 1f : Mathf.Clamp01(1f - (u - 0.72f) / 0.28f);
                errorLabel.color = c;
            }

            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
            if (checkerTexture != null) Destroy(checkerTexture);
        }

        private void BuildGlitchLightningBolts(Material cyanMat, Material magentaMat)
        {
            glitchBolts = new LineRenderer[4];
            boltDirs = new Vector3[]
            {
                new Vector3(1f, 0.18f, 0f).normalized,
                new Vector3(-1f, 0.18f, 0f).normalized,
                new Vector3(0.75f, 0.65f, 0f).normalized,
                new Vector3(-0.75f, 0.65f, 0f).normalized
            };
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"GlitchBolt_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 6;
                lr.startWidth = 0.065f;
                lr.endWidth = 0.02f;
                lr.sharedMaterial = (i % 2 == 0) ? magentaMat : cyanMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                glitchBolts[i] = lr;
            }
        }

        private Transform CreateGroundRing(string ringName, Material mat, float localY, float startRadius, float thickness)
        {
            var go = new GameObject(ringName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 36;
            lr.startWidth = thickness;
            lr.endWidth = thickness;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 36; i++)
            {
                float a = (i / 36f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * startRadius, 0f, Mathf.Sin(a) * startRadius));
            }
            return go.transform;
        }

        private void CreateWireHoop(Transform parent, Material mat, float radius, float width, Vector3 euler)
        {
            var go = new GameObject("WireHoop");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 32; i++)
            {
                float a = (i / 32f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
        }

        private void CreateGizmoArrow(Transform parent, Shader shader, Vector3 axisDir, Color color)
        {
            Material mat = CreateUnlitMat(shader, color, transparent: false);
            var holder = new GameObject("GizmoAxis");
            holder.transform.SetParent(parent, false);
            holder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axisDir);

            // Vastago
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyCollider(shaft);
            shaft.transform.SetParent(holder.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            shaft.transform.localScale = new Vector3(0.055f, 0.36f, 0.055f);
            SetupRenderer(shaft, mat);

            // Punta de flecha (octaedro/cubo rotado estilizado)
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCollider(tip);
            tip.transform.SetParent(holder.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0.76f, 0f);
            tip.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            tip.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f);
            SetupRenderer(tip, mat);
        }

        private Texture2D CreateMissingCheckerTexture()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            Color black = new Color(0.05f, 0.03f, 0.08f, 1f);
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    bool mag = ((x / 2) + (y / 2)) % 2 == 0;
                    tex.SetPixel(x, y, mag ? MagentaError : black);
                }
            }
            tex.Apply();
            return tex;
        }

        private Material CreateUnlitMat(Shader shader, Color color, bool transparent, Texture tex = null)
        {
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                else if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            ownedMaterials.Add(mat);
            return mat;
        }

        private static void SetupRenderer(GameObject go, Material mat)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }
    }
}
