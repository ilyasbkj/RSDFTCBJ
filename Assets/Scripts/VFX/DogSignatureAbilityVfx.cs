using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// VFX caracteristicos estilo Cartoon/Smash para cada perro original (sin tocar a Suneo ni a Samuelete):
    ///   - LOLA: Ondas hipnoticas violeta/dorado + paginas de libro volando + anillos de humo cartoon al fumar.
    ///   - DAFNE: Flash de compas/plano Faber-Castell verde esmeralda + angulos ("90°", "45°", "¡SUSPENSO!") al lanzar/impactar.
    ///   - NORDIN: Bomba de humo ninja cian + anillo holografico de camuflaje optico al entrar/salir de invisibilidad.
    /// 100% autocontenido para Editor, Online y Builds .exe.
    /// </summary>
    public class DogSignatureAbilityVfx : MonoBehaviour
    {
        private static readonly string[] DafneCastTags = { "90°", "45°", "30°", "60°" };
        private static readonly string[] DafneHitTags = { "¡SUSPENSO!", "¡90° EXACTO!", "¡A DIBUJO!", "¡SIN REGLA!" };
        private static readonly string[] LolaSleepTags = { "¡A DORMIR!", "Zzz...", "¡LECTURA!" };
        private static readonly string[] NordinEnterTags = { "¡NINJA!", "¡NO ME VES!", "¡ESCONDITE!" };

        private enum FxStyle { LolaBookWave, LolaSmokeRings, DafneDrafting, NordinStealth }

        private FxStyle style;
        private float elapsed;
        private float lifetime = 0.95f;
        private float maxRadius = 2.4f;
        private int facingSign = 1;
        private bool enteringStealth = true;

        private readonly List<Transform> rings = new List<Transform>();
        private readonly List<Material> ringMats = new List<Material>();
        private readonly List<Color> ringBaseColors = new List<Color>();
        private readonly List<Transform> flyers = new List<Transform>();
        private readonly List<Vector3> flyerDirs = new List<Vector3>();
        private readonly List<Vector3> flyerRots = new List<Vector3>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private TextMeshPro popLabel;

        // 1. LOLA: Leer Libro -> Ondas hipnoticas + paginas volando + "¡A DORMIR!"
        public static void SpawnLolaBookWave(Vector3 worldPos, float radius = 2.35f)
        {
            var go = new GameObject("VFX_LolaBookSleepWave");
            go.transform.position = worldPos;
            var fx = go.AddComponent<DogSignatureAbilityVfx>();
            fx.style = FxStyle.LolaBookWave;
            fx.lifetime = 1.05f;
            fx.maxRadius = Mathf.Max(1.6f, radius);
            fx.BuildLolaBookWave();
        }

        // 2. LOLA: Fumar Porro -> 3 anillos de humo cartoon flotando hacia delante
        public static void SpawnLolaSmokeRings(Vector3 mouthWorldPos, int facing)
        {
            var go = new GameObject("VFX_LolaSmokeRings");
            go.transform.position = mouthWorldPos;
            var fx = go.AddComponent<DogSignatureAbilityVfx>();
            fx.style = FxStyle.LolaSmokeRings;
            fx.lifetime = 1.10f;
            fx.facingSign = facing >= 0 ? 1 : -1;
            fx.BuildLolaSmokeRings();
        }

        // 3. DAFNE: Dibujo Tecnico -> Destello geometrico Faber-Castell verde esmeralda + angulos/frases
        public static void SpawnDafneDraftingBurst(Vector3 worldPos, Color faberGreen, bool isImpact)
        {
            var go = new GameObject(isImpact ? "VFX_DafneDraftingHit" : "VFX_DafneDraftingCast");
            go.transform.position = worldPos;
            var fx = go.AddComponent<DogSignatureAbilityVfx>();
            fx.style = FxStyle.DafneDrafting;
            fx.lifetime = isImpact ? 0.78f : 0.52f;
            fx.maxRadius = isImpact ? 1.55f : 0.85f;
            fx.BuildDafneDrafting(faberGreen, isImpact);
        }

        // 4. NORDIN: Camuflaje Ninja -> Bomba de humo cian + escaner holografico vertical
        public static void SpawnNordinStealthPoof(Vector3 worldPos, bool entering)
        {
            var go = new GameObject(entering ? "VFX_NordinStealthEnter" : "VFX_NordinStealthExit");
            go.transform.position = worldPos;
            var fx = go.AddComponent<DogSignatureAbilityVfx>();
            fx.style = FxStyle.NordinStealth;
            fx.lifetime = 0.85f;
            fx.maxRadius = 1.65f;
            fx.enteringStealth = entering;
            fx.BuildNordinStealth(entering);
        }

        private void BuildLolaBookWave()
        {
            Color violet = new Color(0.68f, 0.28f, 1.0f, 0.90f);
            Color gold = new Color(1.0f, 0.84f, 0.22f, 0.88f);
            Color paper = new Color(0.98f, 0.95f, 0.86f, 1f);

            AddRing("SonicRing_1", violet, 0.35f, 0.055f, new Vector3(0f, -0.15f, 0f), Vector3.zero);
            AddRing("SonicRing_2", gold, 0.24f, 0.045f, new Vector3(0f, 0.05f, 0f), new Vector3(12f, 0f, 0f));
            AddRing("SonicRing_3", violet, 0.16f, 0.038f, new Vector3(0f, 0.22f, 0f), new Vector3(-10f, 0f, 0f));

            Material pageMat = CreateMat(paper, transparent: false);
            for (int i = 0; i < 8; i++)
            {
                var page = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCol(page);
                page.transform.SetParent(transform, false);
                page.transform.localScale = new Vector3(0.24f, 0.30f, 0.02f);
                SetupRend(page, pageMat);

                float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                flyers.Add(page.transform);
                flyerDirs.Add(new Vector3(Mathf.Cos(a) * 1.1f, Random.Range(0.55f, 1.25f), Mathf.Sin(a) * 0.45f));
                flyerRots.Add(new Vector3(Random.Range(-280f, 280f), Random.Range(-340f, 340f), Random.Range(-280f, 280f)));
            }

            CreatePopLabel(LolaSleepTags[Random.Range(0, LolaSleepTags.Length)], 4.0f, new Color(0.84f, 0.56f, 1.0f, 1f), new Vector3(0f, 0.95f, -0.35f));
        }

        private void BuildLolaSmokeRings()
        {
            Color smokeWhite = new Color(0.90f, 0.96f, 0.92f, 0.72f);
            Color mintGlow = new Color(0.35f, 1.0f, 0.65f, 0.68f);

            for (int i = 0; i < 3; i++)
            {
                Color c = (i == 1) ? mintGlow : smokeWhite;
                AddRing($"SmokeO_{i}", c, 0.12f + i * 0.04f, 0.045f,
                    new Vector3(facingSign * (0.12f + i * 0.14f), 0.06f * i, -0.05f),
                    new Vector3(0f, 90f, 0f));
            }
        }

        private void BuildDafneDrafting(Color faberGreen, bool isImpact)
        {
            Color brightMint = new Color(0.24f, 1.0f, 0.64f, 0.92f);
            Color blueprintWhite = new Color(0.92f, 1.0f, 0.96f, 0.90f);

            AddRing("DraftProtractor_Outer", faberGreen, 0.22f, 0.048f, Vector3.zero, new Vector3(90f, 0f, 0f));
            if (isImpact)
            {
                AddRing("DraftProtractor_Inner", blueprintWhite, 0.14f, 0.032f, Vector3.zero, new Vector3(90f, 0f, 45f));
            }

            Material shardMatA = CreateMat(faberGreen, transparent: false);
            Material shardMatB = CreateMat(brightMint, transparent: false);
            int count = isImpact ? 9 : 4;
            for (int i = 0; i < count; i++)
            {
                var tri = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCol(tri);
                tri.transform.SetParent(transform, false);
                tri.transform.localScale = new Vector3(0.26f, 0.06f, 0.04f);
                SetupRend(tri, (i % 2 == 0) ? shardMatA : shardMatB);

                float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                flyers.Add(tri.transform);
                flyerDirs.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), Random.Range(-0.2f, 0.2f)).normalized);
                flyerRots.Add(new Vector3(0f, 0f, Random.Range(-520f, 520f)));
            }

            string tag = isImpact
                ? DafneHitTags[Random.Range(0, DafneHitTags.Length)]
                : DafneCastTags[Random.Range(0, DafneCastTags.Length)];
            CreatePopLabel(tag, isImpact ? 3.8f : 3.0f, brightMint, new Vector3(0f, isImpact ? 0.65f : 0.45f, -0.35f));
        }

        private void BuildNordinStealth(bool entering)
        {
            Color cyan = new Color(0.14f, 0.94f, 1.0f, 0.92f);
            Color deepTeal = new Color(0.08f, 0.52f, 0.78f, 0.82f);

            // Anillo escaner holografico que sube/baja por el cuerpo de Nordin
            AddRing("HoloScanRing", cyan, 0.52f, 0.055f, new Vector3(0f, entering ? -0.35f : 0.55f, 0f), Vector3.zero);
            AddRing("StealthGroundWave", deepTeal, 0.25f, 0.042f, new Vector3(0f, -0.35f, 0f), Vector3.zero);

            Material puffMatA = CreateMat(cyan, transparent: true);
            Material puffMatB = CreateMat(new Color(0.86f, 0.98f, 1.0f, 0.85f), transparent: true);
            for (int i = 0; i < 10; i++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyCol(puff);
                puff.transform.SetParent(transform, false);
                float s = Random.Range(0.18f, 0.34f);
                puff.transform.localScale = Vector3.one * s;
                SetupRend(puff, (i % 2 == 0) ? puffMatA : puffMatB);

                float a = (i / 10f) * Mathf.PI * 2f;
                flyers.Add(puff.transform);
                flyerDirs.Add(new Vector3(Mathf.Cos(a) * 0.95f, Random.Range(0.1f, 0.85f), Mathf.Sin(a) * 0.45f));
                flyerRots.Add(Vector3.zero);
            }

            string tag = entering ? NordinEnterTags[Random.Range(0, NordinEnterTags.Length)] : "¡SORPRESA!";
            CreatePopLabel(tag, 3.7f, cyan, new Vector3(0f, 0.88f, -0.35f));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / lifetime);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);

            if (style == FxStyle.LolaSmokeRings)
            {
                for (int i = 0; i < rings.Count; i++)
                {
                    if (rings[i] == null) continue;
                    float delay = i * 0.12f;
                    float lu = Mathf.Clamp01((elapsed - delay) / Mathf.Max(0.2f, lifetime - delay));
                    rings[i].localPosition += new Vector3(facingSign * 1.15f * dt, 0.65f * dt, 0f);
                    float sc = Mathf.Lerp(0.8f, 3.2f, lu);
                    rings[i].localScale = Vector3.one * sc;
                    SetMatAlpha(ringMats[i], ringBaseColors[i], (1f - lu) * ringBaseColors[i].a);
                }
            }
            else
            {
                for (int i = 0; i < rings.Count; i++)
                {
                    if (rings[i] == null) continue;
                    if (style == FxStyle.NordinStealth && i == 0)
                    {
                        float y = enteringStealth ? Mathf.Lerp(-0.35f, 0.85f, easeOut) : Mathf.Lerp(0.85f, -0.35f, easeOut);
                        rings[i].localPosition = new Vector3(0f, y, 0f);
                        rings[i].localScale = Vector3.one * Mathf.Lerp(1.0f, 1.35f, easeOut);
                    }
                    else
                    {
                        float sc = Mathf.Lerp(0.5f, maxRadius * (1.8f + i * 0.35f), easeOut);
                        rings[i].localScale = new Vector3(sc, sc, sc);
                    }
                    SetMatAlpha(ringMats[i], ringBaseColors[i], (1f - u) * ringBaseColors[i].a);
                }

                for (int i = 0; i < flyers.Count; i++)
                {
                    if (flyers[i] == null) continue;
                    flyers[i].localPosition = flyerDirs[i] * (easeOut * maxRadius * 0.92f);
                    if (flyerRots[i].sqrMagnitude > 0.1f) flyers[i].Rotate(flyerRots[i] * dt, Space.Self);
                    if (u > 0.62f)
                    {
                        float f = Mathf.Max(0.01f, 1f - (u - 0.62f) / 0.38f);
                        flyers[i].localScale *= Mathf.Lerp(1f, f, dt * 10f);
                    }
                }
            }

            if (popLabel != null)
            {
                float pop = u < 0.16f ? Mathf.Lerp(0.25f, 1.22f, u / 0.16f) : 1.0f;
                popLabel.transform.localScale = Vector3.one * pop;
                popLabel.transform.localPosition += Vector3.up * (0.85f * dt);
                Camera cam = Camera.main;
                if (cam != null) popLabel.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                Color c = popLabel.color;
                c.a = u < 0.65f ? 1f : Mathf.Clamp01(1f - (u - 0.65f) / 0.35f);
                popLabel.color = c;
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
        }

        private void AddRing(string ringName, Color col, float radius, float width, Vector3 localPos, Vector3 localEuler)
        {
            var go = new GameObject(ringName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.startWidth = width;
            lr.endWidth = width;
            Material m = CreateMat(col, transparent: true);
            lr.sharedMaterial = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 32; i++)
            {
                float a = (i / 32f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            rings.Add(go.transform);
            ringMats.Add(m);
            ringBaseColors.Add(col);
        }

        private void CreatePopLabel(string text, float fontSize, Color col, Vector3 localPos)
        {
            var go = new GameObject("SignatureComicPop", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            popLabel = go.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) popLabel.font = font;
            popLabel.text = text;
            popLabel.fontSize = fontSize;
            popLabel.alignment = TextAlignmentOptions.Center;
            popLabel.color = col;
            popLabel.outlineWidth = 0.30f;
            popLabel.outlineColor = new Color32(10, 8, 18, 255);
            popLabel.rectTransform.sizeDelta = new Vector2(4.8f, 1.2f);
            popLabel.sortingOrder = 36;
        }

        private Material CreateMat(Color color, bool transparent)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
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

        private static void SetMatAlpha(Material m, Color baseCol, float a)
        {
            if (m == null) return;
            baseCol.a = Mathf.Clamp01(a);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
        }

        private static void SetupRend(GameObject go, Material mat)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void DestroyCol(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
    }
}
