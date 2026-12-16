using System.Collections.Generic;
using Perretes.Combat;
using TMPro;
using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// Generador de VFX Cartoon/Cómic estilo Super Smash Bros. Ultimate x Spider-Verse x Looney Tunes:
    ///   - Onomatopeyas pop-art flotantes ("¡ZAS!", "¡GUAU!", "¡BOOP!", "¡TOMA!", "¡CRUNCH!") con lineas de velocidad radiales.
    ///   - Carteles explosivos de "¡K.O.!" con confeti de estrellas y variante "Star-K.O." con destello "*PING!*".
    ///   - Pop-ups de curacion "+HP" verde menta y llamas cartoon ascendentes para "¡FURIA CANINA!" / Muerte Subita.
    /// 100% autocontenido (funciona igual en Editor y Builds .exe sin prefabs externos).
    /// </summary>
    public class DogCartoonPopVfx : MonoBehaviour
    {
        private static readonly string[] LightWords = { "¡ZAS!", "¡BOOP!", "¡PAF!", "¡TÁC!" };
        private static readonly string[] HeavyWords = { "¡GUAU!", "¡TOMA!", "¡BUM!", "¡PLAS!" };
        private static readonly string[] StunWords = { "¡CRUNCH!", "¡ZAP!", "¡ERROR!", "¡BZZT!" };

        private float elapsed;
        private float lifetime = 0.65f;
        private float riseSpeed = 1.45f;
        private float baseScale = 1f;
        private float tiltDeg;
        private bool isStarTwinkle;

        private TextMeshPro labelTmp;
        private Transform[] pieces;
        private Vector3[] pieceDirs;
        private Vector3[] pieceRotSpeeds;
        private float pieceSpread = 1.6f;
        private Transform twinkleCrossA;
        private Transform twinkleCrossB;
        private LineRenderer bombShockwave;
        private float bombRadius;

        private readonly List<Material> ownedMaterials = new List<Material>();

        public static void SpawnComicHitCallout(Vector3 worldPos, float damage, DogStatusType status, Color accent)
        {
            if (damage < 0.5f && status == DogStatusType.None) return;

            var go = new GameObject("VFX_ComicHitCallout");
            go.transform.position = worldPos + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0.25f, 0.55f), -0.35f);
            var fx = go.AddComponent<DogCartoonPopVfx>();

            bool isStunOrSleep = status == DogStatusType.Stun || status == DogStatusType.Sleep;
            bool isHeavy = damage >= 14f;

            string word;
            Color col;
            float fontSize;
            int sparks;

            if (isStunOrSleep)
            {
                word = StunWords[Random.Range(0, StunWords.Length)];
                col = status == DogStatusType.Stun ? new Color(1.0f, 0.14f, 0.90f, 1f) : new Color(0.75f, 0.45f, 1.0f, 1f);
                fontSize = 4.6f;
                sparks = 8;
                fx.lifetime = 0.78f;
            }
            else if (isHeavy)
            {
                word = HeavyWords[Random.Range(0, HeavyWords.Length)];
                col = new Color(1.0f, 0.58f, 0.12f, 1f);
                fontSize = 4.8f;
                sparks = 7;
                fx.lifetime = 0.72f;
            }
            else
            {
                word = LightWords[Random.Range(0, LightWords.Length)];
                col = new Color(1.0f, 0.90f, 0.22f, 1f);
                fontSize = 3.5f;
                sparks = 4;
                fx.lifetime = 0.52f;
            }

            fx.tiltDeg = Random.Range(-14f, 14f);
            fx.riseSpeed = isHeavy ? 1.85f : 1.35f;
            fx.pieceSpread = isHeavy ? 1.85f : 1.15f;
            fx.BuildLabel(word, fontSize, col);
            fx.BuildRadialSpeedSparks(sparks, col, accent, isHeavy || isStunOrSleep);
        }

        public static void SpawnBombBurst(Vector3 position, float radius)
        {
            var go = new GameObject("VFX_Samuelete_BombBurst");
            go.transform.position = position + Vector3.back * 0.28f;
            var fx = go.AddComponent<DogCartoonPopVfx>();
            fx.lifetime = 0.72f;
            fx.riseSpeed = 0f;
            fx.tiltDeg = -7f;
            fx.pieceSpread = radius * 1.65f;
            fx.bombRadius = radius;
            var amber = new Color(1f, 0.53f, 0.10f);
            fx.BuildLabel("¡BOOM!", 5.2f, new Color(1f, 0.86f, 0.37f));
            fx.labelTmp.transform.localPosition = Vector3.up * 0.32f + Vector3.back * 0.08f;
            fx.BuildRadialSpeedSparks(13, amber, new Color(1f, 0.87f, 0.40f), isSpeedLine: true);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var ring = new GameObject("Shockwave", typeof(LineRenderer)).GetComponent<LineRenderer>();
            ring.transform.SetParent(go.transform, false);
            ring.useWorldSpace = false;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.loop = true;
            ring.positionCount = 40;
            ring.widthMultiplier = 0.07f;
            ring.sharedMaterial = new Material(shader);
            fx.ownedMaterials.Add(ring.sharedMaterial);
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / ring.positionCount;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
            }
            ring.transform.localScale = Vector3.one * 0.12f;
            ring.startColor = ring.endColor = amber;
            fx.bombShockwave = ring;
        }

        public static void SpawnHealCallout(Vector3 worldPos, float amount)
        {
            var go = new GameObject("VFX_ComicHealCallout");
            go.transform.position = worldPos + new Vector3(0f, 0.35f, -0.3f);
            var fx = go.AddComponent<DogCartoonPopVfx>();
            fx.lifetime = 0.85f;
            fx.riseSpeed = 1.65f;
            fx.tiltDeg = Random.Range(-6f, 6f);
            fx.pieceSpread = 1.1f;

            Color mint = new Color(0.24f, 1.0f, 0.58f, 1f);
            fx.BuildLabel($"+{Mathf.RoundToInt(amount)} HP", 3.9f, mint);
            fx.BuildRadialSpeedSparks(5, mint, Color.white, isSpeedLine: false);
        }

        public static void SpawnCustomCallout(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            var go = new GameObject("VFX_ComicCustomCallout");
            go.transform.position = worldPos + new Vector3(0f, 0.25f, -0.32f);
            var fx = go.AddComponent<DogCartoonPopVfx>();
            fx.lifetime = 0.85f;
            fx.riseSpeed = 1.55f;
            fx.tiltDeg = Random.Range(-8f, 8f);
            fx.pieceSpread = 1.35f;

            fx.BuildLabel(text, 4.3f * Mathf.Clamp(scale, 0.6f, 1.8f), color);
            fx.BuildRadialSpeedSparks(6, color, Color.white, isSpeedLine: false);
        }

        public static void SpawnKOBurstCallout(Vector3 worldPos, Color playerColor, bool isStarKO)
        {
            var go = new GameObject(isStarKO ? "VFX_StarKOTwinkle" : "VFX_BlastZoneKO");
            go.transform.position = worldPos + new Vector3(0f, 0.2f, -0.4f);
            var fx = go.AddComponent<DogCartoonPopVfx>();
            fx.isStarTwinkle = isStarKO;
            fx.lifetime = isStarKO ? 0.95f : 1.15f;
            fx.riseSpeed = isStarKO ? 0.5f : 1.2f;
            fx.tiltDeg = isStarKO ? 0f : Random.Range(-8f, 8f);
            fx.pieceSpread = isStarKO ? 2.4f : 4.2f;

            if (isStarKO)
            {
                fx.BuildLabel("*PING!*", 5.5f, new Color(1.0f, 0.96f, 0.45f, 1f));
                fx.BuildStarTwinkleCross(new Color(1.0f, 0.98f, 0.65f, 1f));
                fx.BuildRadialSpeedSparks(10, new Color(1.0f, 0.95f, 0.4f, 1f), playerColor, isSpeedLine: false);
            }
            else
            {
                fx.BuildLabel("¡K.O.!", 7.2f, new Color(1.0f, 0.86f, 0.18f, 1f));
                fx.BuildRadialSpeedSparks(14, playerColor, new Color(1.0f, 0.88f, 0.2f, 1f), isSpeedLine: true);
            }
        }

        public static void SpawnRageFlamePuff(Vector3 worldPos, Color flameColor)
        {
            var go = new GameObject("VFX_RageFlame");
            go.transform.position = worldPos;
            var fx = go.AddComponent<DogCartoonPopVfx>();
            fx.lifetime = 0.42f;
            fx.riseSpeed = 2.15f;
            fx.pieceSpread = 0.28f;
            fx.BuildRadialSpeedSparks(2, flameColor, new Color(1.0f, 0.92f, 0.35f, 1f), isSpeedLine: false);
        }

        private void BuildLabel(string text, float fontSize, Color color)
        {
            var labelGo = new GameObject("ComicText", typeof(TextMeshPro));
            labelGo.transform.SetParent(transform, false);
            labelTmp = labelGo.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) labelTmp.font = font;
            labelTmp.text = text;
            labelTmp.fontSize = fontSize;
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.color = color;
            labelTmp.outlineWidth = 0.32f;
            labelTmp.outlineColor = new Color32(10, 8, 18, 255);
            labelTmp.rectTransform.sizeDelta = new Vector2(5.5f, 1.8f);
            labelTmp.sortingOrder = 40;
        }

        private void BuildStarTwinkleCross(Color col)
        {
            Material mat = CreateUnlitMat(col);
            var barA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCollider(barA);
            barA.transform.SetParent(transform, false);
            barA.transform.localScale = new Vector3(2.8f, 0.14f, 0.14f);
            SetupRenderer(barA, mat);
            twinkleCrossA = barA.transform;

            var barB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyCollider(barB);
            barB.transform.SetParent(transform, false);
            barB.transform.localScale = new Vector3(0.14f, 2.8f, 0.14f);
            SetupRenderer(barB, mat);
            twinkleCrossB = barB.transform;
        }

        private void BuildRadialSpeedSparks(int count, Color primary, Color secondary, bool isSpeedLine)
        {
            Material matA = CreateUnlitMat(primary);
            Material matB = CreateUnlitMat(secondary);

            pieces = new Transform[count];
            pieceDirs = new Vector3[count];
            pieceRotSpeeds = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCollider(obj);
                obj.transform.SetParent(transform, false);

                float angle = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), Random.Range(-0.2f, 0.2f)).normalized;
                pieceDirs[i] = dir;
                pieceRotSpeeds[i] = new Vector3(Random.Range(-420f, 420f), Random.Range(-420f, 420f), Random.Range(-420f, 420f));

                if (isSpeedLine)
                {
                    obj.transform.localScale = new Vector3(0.055f, 0.42f, 0.055f);
                    obj.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                }
                else
                {
                    float s = Random.Range(0.10f, 0.20f);
                    obj.transform.localScale = new Vector3(s, s, s);
                    obj.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                }

                SetupRenderer(obj, (i % 2 == 0) ? matA : matB);
                pieces[i] = obj.transform;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / lifetime);

            transform.position += Vector3.up * (riseSpeed * (1f - u * 0.65f) * dt);

            if (bombShockwave != null)
            {
                float wave = Mathf.Clamp01(elapsed / 0.35f);
                bombShockwave.transform.localScale = Vector3.one * Mathf.Lerp(0.12f, bombRadius * 1.25f, 1f - (1f - wave) * (1f - wave));
                bombShockwave.widthMultiplier = Mathf.Lerp(0.085f, 0.016f, wave);
                bombShockwave.startColor = bombShockwave.endColor = new Color(1f, 0.68f, 0.22f, 1f - wave);
                if (wave >= 1f) bombShockwave.enabled = false;
            }

            if (labelTmp != null)
            {
                // Pop elastico estilo comic
                float pop = u < 0.16f
                    ? Mathf.Lerp(0.20f, 1.28f, u / 0.16f)
                    : (u < 0.30f ? Mathf.Lerp(1.28f, 1.0f, (u - 0.16f) / 0.14f) : 1.0f);
                labelTmp.transform.localScale = Vector3.one * (pop * baseScale);

                Camera cam = Camera.main;
                if (cam != null)
                {
                    labelTmp.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up) * Quaternion.Euler(0f, 0f, tiltDeg);
                }

                Color c = labelTmp.color;
                c.a = u < 0.65f ? 1f : Mathf.Clamp01(1f - (u - 0.65f) / 0.35f);
                labelTmp.color = c;
            }

            if (isStarTwinkle && twinkleCrossA != null && twinkleCrossB != null)
            {
                float pulse = Mathf.Sin(u * Mathf.PI);
                float len = Mathf.Max(0.01f, 3.6f * pulse);
                float thick = Mathf.Max(0.01f, 0.22f * pulse);
                twinkleCrossA.localScale = new Vector3(len, thick, thick);
                twinkleCrossB.localScale = new Vector3(thick, len, thick);
                twinkleCrossA.Rotate(0f, 0f, 180f * dt);
                twinkleCrossB.Rotate(0f, 0f, 180f * dt);
            }

            if (pieces != null)
            {
                float burst = 1f - Mathf.Pow(1f - u, 2.5f);
                float fade = u < 0.55f ? 1f : Mathf.Max(0.001f, 1f - (u - 0.55f) / 0.45f);
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (pieces[i] == null) continue;
                    pieces[i].localPosition = pieceDirs[i] * (burst * pieceSpread);
                    if (!isStarTwinkle) pieces[i].Rotate(pieceRotSpeeds[i] * dt, Space.Self);
                    Vector3 sc = pieces[i].localScale;
                    if (u > 0.55f) pieces[i].localScale = sc * Mathf.Lerp(1f, 0.85f, dt * 12f);
                    else if (fade < 0.02f) pieces[i].gameObject.SetActive(false);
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

        private Material CreateUnlitMat(Color color)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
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
