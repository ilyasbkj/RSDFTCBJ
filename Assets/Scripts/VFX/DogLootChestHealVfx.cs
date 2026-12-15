using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// Cofre 3D estilizado (Cofre_Nordin.fbx en Resources/VFX/) con tapa curva abovedada y bisagra real
    /// (Chest_LidPivot) que aparece delante de Nordin, se abre justo al levantar su pata y suelta luz,
    /// monedas/gemas y cartel segun la rareza del combo en los ultimos 10 segundos:
    ///   - Tier 0 (0-1 golpes): COFRE COMUN (+12 HP)
    ///   - Tier 1 (2-3 golpes): COFRE RARO (+22 HP)
    ///   - Tier 2 (4-5 golpes): COFRE EPICO (+34 HP)
    ///   - Tier 3 (6+ golpes):  ¡COFRE LEGENDARIO! (+50 HP)
    /// </summary>
    public class DogLootChestHealVfx : MonoBehaviour
    {
        private static readonly string[] TierNames =
        {
            "COFRE COMÚN",
            "COFRE RARO",
            "COFRE ÉPICO",
            "¡COFRE LEGENDARIO!"
        };

        private static readonly Color[] TierGlowColors =
        {
            new Color(0.92f, 0.88f, 0.76f, 1f), // Comun
            new Color(0.18f, 0.78f, 1.00f, 1f), // Raro (Azul)
            new Color(0.82f, 0.24f, 1.00f, 1f), // Epico (Morado)
            new Color(1.00f, 0.86f, 0.14f, 1f)  // Legendario (Dorado)
        };

        private static readonly Color[] TierTrimColors =
        {
            new Color(0.58f, 0.60f, 0.66f, 1f), // Hierro
            new Color(0.20f, 0.72f, 1.00f, 1f), // Zafiro
            new Color(0.78f, 0.28f, 1.00f, 1f), // Amatista
            new Color(1.00f, 0.80f, 0.14f, 1f)  // Oro puro
        };

        private int tier;
        private float healAmount;
        private float elapsed;
        private float openTime = 0.28f;
        private float lifetime = 1.75f;
        private bool openedBurstFired;

        private Transform chestRoot;
        private Transform lidPivot;
        private Quaternion lidClosedLocalRot = Quaternion.identity;
        private Transform lightBeam;
        private Material beamMat;
        private TextMeshPro tierLabel;

        private Transform[] lootSparks;
        private Vector3[] sparkDirs;
        private Vector3[] sparkRots;
        private readonly List<Material> ownedMaterials = new List<Material>();

        private bool useEmbeddedChest;

        public static void SpawnOnEmbeddedOrWorld(Transform fighterRoot, Vector3 fallbackWorldPos, int facingSign, int comboTier, float healAmt)
        {
            Transform embedded = fighterRoot != null ? fighterRoot.Find("Cofre_Nordin") : null;
            if (embedded != null)
            {
                var go = new GameObject($"VFX_NordinLootChestFX_T{comboTier}");
                go.transform.position = embedded.position;
                go.transform.rotation = Quaternion.identity;
                var fx = go.AddComponent<DogLootChestHealVfx>();
                fx.tier = Mathf.Clamp(comboTier, 0, 3);
                fx.healAmount = healAmt;
                fx.useEmbeddedChest = true;
                fx.TintChestMaterials(embedded.gameObject, TierTrimColors[fx.tier], TierGlowColors[fx.tier]);
                fx.BuildChestParticlesAndBeamOnly();
                return;
            }
            SpawnInFrontOf(fallbackWorldPos, facingSign, comboTier, healAmt);
        }

        public static void SpawnInFrontOf(Vector3 worldPos, int facingSign, int comboTier, float healAmt)
        {
            // Colocar sobre el suelo real mediante raycast para que nunca flote ni se hunda
            Vector3 spawnPos = worldPos;
            RaycastHit[] hits = Physics.RaycastAll(worldPos + Vector3.up * 1.4f, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.GetComponentInParent<Perretes.Combat.DogHealthAndStatus>() != null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    spawnPos.y = hits[i].point.y;
                }
            }

            var go = new GameObject($"VFX_NordinLootChest_T{comboTier}");
            go.transform.position = spawnPos;
            // Orientar 3/4 hacia la camara (-Z) para ver la cerradura, la tapa abriendose y el tesoro interior!
            go.transform.rotation = Quaternion.Euler(0f, facingSign >= 0 ? -28f : 28f, 0f);

            var fx = go.AddComponent<DogLootChestHealVfx>();
            fx.tier = Mathf.Clamp(comboTier, 0, 3);
            fx.healAmount = healAmt;
            fx.BuildChest();
        }

        private void BuildChestParticlesAndBeamOnly()
        {
            Color glowCol = TierGlowColors[tier];
            beamMat = CreateUnlitMat(new Color(glowCol.r, glowCol.g, glowCol.b, 0.0f), transparent: true);
            chestRoot = new GameObject("ChestFxRoot").transform;
            chestRoot.SetParent(transform, false);

            var beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyCol(beamGo);
            beamGo.transform.SetParent(chestRoot, false);
            beamGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            beamGo.transform.localScale = new Vector3(0.36f + tier * 0.11f, 0.85f + tier * 0.35f, 0.36f + tier * 0.11f);
            SetupRend(beamGo, beamMat);
            lightBeam = beamGo.transform;
            lightBeam.gameObject.SetActive(false);

            int sparkCount = 8 + tier * 5;
            lootSparks = new Transform[sparkCount];
            sparkDirs = new Vector3[sparkCount];
            sparkRots = new Vector3[sparkCount];
            Material sparkMatA = CreateUnlitMat(glowCol, transparent: false);
            Material sparkMatB = CreateUnlitMat(new Color(0.24f, 1.0f, 0.58f, 1f), transparent: false);

            for (int i = 0; i < sparkCount; i++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyCol(sp);
                sp.transform.SetParent(chestRoot, false);
                sp.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                float s = Random.Range(0.065f, 0.11f + tier * 0.015f);
                sp.transform.localScale = new Vector3(s, s * 0.25f, s);
                SetupRend(sp, (i % 3 == 0) ? sparkMatB : sparkMatA);
                sp.SetActive(false);

                float a = (i / (float)sparkCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                sparkDirs[i] = new Vector3(Mathf.Cos(a) * Random.Range(0.65f, 1.45f), Random.Range(1.6f, 3.0f + tier * 0.5f), Mathf.Sin(a) * 0.55f);
                sparkRots[i] = new Vector3(Random.Range(-540f, 540f), Random.Range(-540f, 540f), Random.Range(-540f, 540f));
                lootSparks[i] = sp.transform;
            }

            var lblGo = new GameObject("ChestTierLabel", typeof(TextMeshPro));
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.08f, -0.30f);
            tierLabel = lblGo.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) tierLabel.font = font;
            tierLabel.text = $"{TierNames[tier]}\n+{Mathf.RoundToInt(healAmount)} HP";
            tierLabel.fontSize = 3.4f + tier * 0.45f;
            tierLabel.alignment = TextAlignmentOptions.Center;
            tierLabel.color = glowCol;
            tierLabel.outlineWidth = 0.30f;
            tierLabel.outlineColor = new Color32(10, 8, 18, 255);
            tierLabel.rectTransform.sizeDelta = new Vector2(5.4f, 1.45f);
            tierLabel.sortingOrder = 39;
            tierLabel.gameObject.SetActive(false);
        }

        private void BuildChest()
        {
            Color trimCol = TierTrimColors[tier];
            Color glowCol = TierGlowColors[tier];
            beamMat = CreateUnlitMat(new Color(glowCol.r, glowCol.g, glowCol.b, 0.0f), transparent: true);

            chestRoot = new GameObject("ChestRoot").transform;
            chestRoot.SetParent(transform, false);
            chestRoot.localScale = Vector3.one * 0.01f;

            // Cargar el modelo 3D estilizado de Blender (Resources/VFX/Cofre_Nordin.fbx)
            GameObject fbxPrefab = Resources.Load<GameObject>("VFX/Cofre_Nordin");
            if (fbxPrefab != null)
            {
                GameObject model = Instantiate(fbxPrefab, chestRoot);
                model.name = "Cofre_Nordin_Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one * 1.08f;

                // Encontrar la bisagra real de la tapa (Chest_LidPivot)
                lidPivot = FindDeepChild(model.transform, "Chest_LidPivot");
                if (lidPivot != null)
                {
                    lidClosedLocalRot = lidPivot.localRotation;
                }

                // Teñir herrajes (Mat_ChestTrim) y gemas interiores (Mat_ChestGlow) segun la rareza del combo!
                TintChestMaterials(model, trimCol, glowCol);
            }
            else
            {
                BuildFallbackBoxChest(trimCol, glowCol);
            }

            // Haz de luz vertical que brota del interior al abrir la tapa
            var beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyCol(beamGo);
            beamGo.transform.SetParent(chestRoot, false);
            beamGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            beamGo.transform.localScale = new Vector3(0.36f + tier * 0.11f, 0.85f + tier * 0.35f, 0.36f + tier * 0.11f);
            SetupRend(beamGo, beamMat);
            lightBeam = beamGo.transform;
            lightBeam.gameObject.SetActive(false);

            // Monedas y estrellas de botin que salen disparadas al abrirse
            int sparkCount = 8 + tier * 5;
            lootSparks = new Transform[sparkCount];
            sparkDirs = new Vector3[sparkCount];
            sparkRots = new Vector3[sparkCount];
            Material sparkMatA = CreateUnlitMat(glowCol, transparent: false);
            Material sparkMatB = CreateUnlitMat(new Color(0.24f, 1.0f, 0.58f, 1f), transparent: false);

            for (int i = 0; i < sparkCount; i++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyCol(sp);
                sp.transform.SetParent(chestRoot, false);
                sp.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                float s = Random.Range(0.065f, 0.11f + tier * 0.015f);
                sp.transform.localScale = new Vector3(s, s * 0.25f, s);
                SetupRend(sp, (i % 3 == 0) ? sparkMatB : sparkMatA);
                sp.SetActive(false);

                float a = (i / (float)sparkCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                sparkDirs[i] = new Vector3(Mathf.Cos(a) * Random.Range(0.65f, 1.45f), Random.Range(1.6f, 3.0f + tier * 0.5f), Mathf.Sin(a) * 0.55f);
                sparkRots[i] = new Vector3(Random.Range(-540f, 540f), Random.Range(-540f, 540f), Random.Range(-540f, 540f));
                lootSparks[i] = sp.transform;
            }

            // Cartel comico flotante de rareza + HP curados
            var lblGo = new GameObject("ChestTierLabel", typeof(TextMeshPro));
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.08f, -0.30f);
            tierLabel = lblGo.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) tierLabel.font = font;
            tierLabel.text = $"{TierNames[tier]}\n+{Mathf.RoundToInt(healAmount)} HP";
            tierLabel.fontSize = 3.4f + tier * 0.45f;
            tierLabel.alignment = TextAlignmentOptions.Center;
            tierLabel.color = glowCol;
            tierLabel.outlineWidth = 0.30f;
            tierLabel.outlineColor = new Color32(10, 8, 18, 255);
            tierLabel.rectTransform.sizeDelta = new Vector2(5.4f, 1.45f);
            tierLabel.sortingOrder = 39;
            tierLabel.gameObject.SetActive(false);
        }

        private void TintChestMaterials(GameObject model, Color trimCol, Color glowCol)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                Material[] cloned = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    string mName = src != null ? src.name : "";
                    Material inst;

                    if (mName.Contains("Glow"))
                    {
                        inst = CreateUnlitMat(glowCol, transparent: false);
                    }
                    else if (mName.Contains("Trim"))
                    {
                        inst = lit != null ? new Material(lit) : CreateUnlitMat(trimCol, false);
                        if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", trimCol);
                        if (inst.HasProperty("_Metallic")) inst.SetFloat("_Metallic", 0.78f);
                        if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", 0.72f);
                        ownedMaterials.Add(inst);
                    }
                    else if (mName.Contains("Coins"))
                    {
                        Color coinC = new Color(1.0f, 0.85f, 0.18f, 1f);
                        inst = lit != null ? new Material(lit) : CreateUnlitMat(coinC, false);
                        if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", coinC);
                        if (inst.HasProperty("_Metallic")) inst.SetFloat("_Metallic", 0.88f);
                        if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", 0.82f);
                        ownedMaterials.Add(inst);
                    }
                    else
                    {
                        Color woodC = mName.Contains("Dark")
                            ? new Color(0.22f, 0.11f, 0.05f, 1f)
                            : (tier == 3 ? new Color(0.50f, 0.24f, 0.09f, 1f) : new Color(0.40f, 0.20f, 0.09f, 1f));
                        inst = lit != null ? new Material(lit) : CreateUnlitMat(woodC, false);
                        if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", woodC);
                        if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", 0.30f);
                        ownedMaterials.Add(inst);
                    }
                    cloned[m] = inst;
                }
                r.sharedMaterials = cloned;
            }
        }

        private void BuildFallbackBoxChest(Color trimCol, Color glowCol)
        {
            Material woodMat = CreateUnlitMat(new Color(0.38f, 0.21f, 0.10f, 1f), false);
            Material trimMat = CreateUnlitMat(trimCol, false);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCol(b);
            b.transform.SetParent(chestRoot, false);
            b.transform.localPosition = new Vector3(0f, 0.17f, 0f);
            b.transform.localScale = new Vector3(0.64f, 0.34f, 0.44f);
            SetupRend(b, woodMat);

            lidPivot = new GameObject("LidPivot").transform;
            lidPivot.SetParent(chestRoot, false);
            lidPivot.localPosition = new Vector3(0f, 0.34f, 0.22f);
            lidClosedLocalRot = Quaternion.identity;

            var l = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCol(l);
            l.transform.SetParent(lidPivot, false);
            l.transform.localPosition = new Vector3(0f, 0.09f, -0.22f);
            l.transform.localScale = new Vector3(0.66f, 0.18f, 0.46f);
            SetupRend(l, trimMat);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / lifetime);

            // 1. Pop-in elastico del cofre (solo cuando no es el cofre embebido animado por .anim)
            if (!useEmbeddedChest && chestRoot != null)
            {
                float sc;
                if (elapsed < 0.20f)
                {
                    sc = Mathf.Lerp(0.01f, 1.18f, elapsed / 0.20f);
                }
                else if (elapsed < 0.28f)
                {
                    sc = Mathf.Lerp(1.18f, 1.0f, (elapsed - 0.20f) / 0.08f);
                }
                else if (u > 0.84f)
                {
                    sc = Mathf.Lerp(1.0f, 0.01f, (u - 0.84f) / 0.16f);
                }
                else
                {
                    // Ligero bote al abrir la tapa
                    float openBounce = elapsed < openTime + 0.18f ? 1f + Mathf.Sin(Mathf.Clamp01((elapsed - openTime) / 0.18f) * Mathf.PI) * 0.12f : 1f;
                    sc = openBounce;
                }
                chestRoot.localScale = Vector3.one * Mathf.Max(0.001f, sc);
            }

            // 2. Apertura fisica de la tapa curva abovedada (0.28s -> 0.56s con rebote elastico!)
            if (elapsed >= openTime)
            {
                if (!openedBurstFired)
                {
                    openedBurstFired = true;
                    if (lightBeam != null) lightBeam.gameObject.SetActive(true);
                    if (tierLabel != null) tierLabel.gameObject.SetActive(true);
                    if (lootSparks != null)
                    {
                        for (int i = 0; i < lootSparks.Length; i++)
                            if (lootSparks[i] != null) lootSparks[i].gameObject.SetActive(true);
                    }
                    var feelDir = SmashVisualFeelDirector.EnsureInstance();
                    if (feelDir != null)
                    {
                        feelDir.SpawnHitStarburst(transform.position + Vector3.up * 0.45f, TierGlowColors[tier], 0.95f + tier * 0.30f);
                    }
                }

                float openT = Mathf.Clamp01((elapsed - openTime) / 0.26f);
                // Curva con ligero sobre-rebote al abrir (0 -> -116 -> -106 grados)
                float openEase = 1f - Mathf.Pow(1f - openT, 3f);
                float overshoot = Mathf.Sin(openT * Mathf.PI) * 12f;
                float openAngleDeg = -(openEase * 106f + overshoot);
                if (lidPivot != null)
                {
                    lidPivot.localRotation = lidClosedLocalRot * Quaternion.Euler(openAngleDeg, 0f, 0f);
                }

                float postT = Mathf.Clamp01((elapsed - openTime) / Mathf.Max(0.2f, lifetime - openTime));
                if (beamMat != null && beamMat.HasProperty("_BaseColor"))
                {
                    Color g = TierGlowColors[tier];
                    g.a = Mathf.Sin(postT * Mathf.PI) * (0.30f + tier * 0.12f);
                    beamMat.SetColor("_BaseColor", g);
                }

                if (lootSparks != null)
                {
                    for (int i = 0; i < lootSparks.Length; i++)
                    {
                        if (lootSparks[i] == null) continue;
                        lootSparks[i].localPosition += sparkDirs[i] * dt;
                        sparkDirs[i].y -= 4.5f * dt;
                        lootSparks[i].Rotate(sparkRots[i] * dt, Space.Self);
                    }
                }

                if (tierLabel != null)
                {
                    tierLabel.transform.localPosition += Vector3.up * (0.58f * dt);
                    Camera cam = Camera.main;
                    if (cam != null) tierLabel.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                    Color c = TierGlowColors[tier];
                    c.a = postT < 0.72f ? 1f : Mathf.Clamp01(1f - (postT - 0.72f) / 0.28f);
                    tierLabel.color = c;
                }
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

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName) return c;
                Transform found = FindDeepChild(c, targetName);
                if (found != null) return found;
            }
            return null;
        }

        private Material CreateUnlitMat(Color color, bool transparent)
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
