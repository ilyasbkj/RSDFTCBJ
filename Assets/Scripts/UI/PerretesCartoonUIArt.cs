using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perretes.UI
{
    /// <summary>
    /// Libreria de arte procedural estilo Comic / Street-Brawler (Hi-Fi Rush / Street Fighter 6 / MultiVersus):
    ///   - Sprites 9-slice con esquinas biseladas (chamfered) y contorno grueso de tinta oscura.
    ///   - Sprites de cintas diagonales (skewed arcade ribbons) y marcos con muescas.
    ///   - Textura halftone (puntos tipo comic/manga) para fondos con personalidad.
    ///   - Carga automatica de fuentes TextMeshPro (Bangers SDF, Anton SDF, Oswald Bold SDF, Roboto-Bold SDF).
    /// </summary>
    public static class PerretesCartoonUIArt
    {
        private static Sprite chamferedCardSprite;
        private static Sprite chamferedFrameOnlySprite;
        private static Sprite skewedPillSprite;
        private static Sprite halftoneOverlaySprite;

        private static TMP_FontAsset fontBangers;
        private static TMP_FontAsset fontAnton;
        private static TMP_FontAsset fontOswald;
        private static TMP_FontAsset fontRoboto;

        public static TMP_FontAsset DisplayFont => LoadCachedFont(ref fontBangers, "Fonts/Bangers_ES_SDF", "Fonts & Materials/Bangers SDF");
        public static TMP_FontAsset ImpactFont => LoadCachedFont(ref fontAnton, "Fonts/Anton_ES_SDF", "Fonts & Materials/Anton SDF");
        public static TMP_FontAsset HeaderFont => LoadCachedFont(ref fontOswald, "Fonts/Oswald_ES_SDF", "Fonts & Materials/Oswald Bold SDF");
        public static TMP_FontAsset BodyFont => LoadCachedFont(ref fontRoboto, "Fonts/Roboto_ES_SDF", "Fonts & Materials/Roboto-Bold SDF");

        private static TMP_FontAsset LoadCachedFont(ref TMP_FontAsset cache, string primaryPath, string fallbackPath)
        {
            if (cache != null) return cache;
            cache = Resources.Load<TMP_FontAsset>(primaryPath);
            if (cache == null) cache = Resources.Load<TMP_FontAsset>(fallbackPath);
            if (cache == null) cache = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (cache == null) cache = TMP_Settings.defaultFontAsset;
            return cache;
        }

        public static void ClearSpriteCache()
        {
            chamferedCardSprite = null;
            chamferedFrameOnlySprite = null;
            skewedPillSprite = null;
            halftoneOverlaySprite = null;
        }

        /// <summary>Tarjeta blanca 9-slice con esquinas en chaflan y contorno de tinta oscura (se carga de Resources/UI para persistir en escena editable).</summary>
        public static Sprite GetChamferedCardSprite()
        {
            if (chamferedCardSprite != null) return chamferedCardSprite;
            chamferedCardSprite = Resources.Load<Sprite>("UI/UI_ComicCard");
            if (chamferedCardSprite != null) return chamferedCardSprite;

            var tex = BuildChamferedCardTexture();
            chamferedCardSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
            return chamferedCardSprite;
        }

        public static Texture2D BuildChamferedCardTexture()
        {
            const int sz = 96;
            const int chamfer = 14;
            const int border = 4;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color ink = new Color(0.05f, 0.05f, 0.09f, 1f);
            Color fill = Color.white;
            Color topHi = new Color(1f, 1f, 1f, 1f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int dxR = (sz - 1) - x;
                    int dyT = (sz - 1) - y;

                    int cornerTR = dxR + dyT;
                    int cornerBL = x + y;
                    int cornerTL = x + dyT;
                    int cornerBR = dxR + y;

                    float distEdge = Mathf.Min(
                        Mathf.Min(x, dxR),
                        Mathf.Min(y, dyT)
                    );
                    float dTR = (cornerTR - chamfer) * 0.7071f;
                    float dBL = (cornerBL - chamfer) * 0.7071f;
                    float dTL = (cornerTL - 5) * 0.7071f;
                    float dBR = (cornerBR - 5) * 0.7071f;

                    float signedInside = Mathf.Min(distEdge, Mathf.Min(Mathf.Min(dTR, dBL), Mathf.Min(dTL, dBR)));

                    if (signedInside < -0.5f)
                        tex.SetPixel(x, y, clear);
                    else if (signedInside < 0.7f)
                        tex.SetPixel(x, y, new Color(ink.r, ink.g, ink.b, Mathf.Clamp01((signedInside + 0.5f) / 1.2f)));
                    else if (signedInside < border)
                        tex.SetPixel(x, y, ink);
                    else if (signedInside < border + 2f && dyT < border + 4)
                        tex.SetPixel(x, y, topHi);
                    else
                        tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>Marco hueco 9-slice para bordes de seleccion 1P / 2P brillantes.</summary>
        public static Sprite GetChamferedFrameSprite()
        {
            if (chamferedFrameOnlySprite != null) return chamferedFrameOnlySprite;
            chamferedFrameOnlySprite = Resources.Load<Sprite>("UI/UI_ComicFrame");
            if (chamferedFrameOnlySprite != null) return chamferedFrameOnlySprite;

            var tex = BuildChamferedFrameTexture();
            chamferedFrameOnlySprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
            return chamferedFrameOnlySprite;
        }

        public static Texture2D BuildChamferedFrameTexture()
        {
            const int sz = 96;
            const int chamfer = 14;
            const int thick = 7;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int dxR = (sz - 1) - x;
                    int dyT = (sz - 1) - y;
                    float distEdge = Mathf.Min(Mathf.Min(x, dxR), Mathf.Min(y, dyT));
                    float dTR = ((dxR + dyT) - chamfer) * 0.7071f;
                    float dBL = ((x + y) - chamfer) * 0.7071f;
                    float signedInside = Mathf.Min(distEdge, Mathf.Min(dTR, dBL));

                    if (signedInside >= 0f && signedInside <= thick)
                    {
                        float alpha = signedInside < 1f ? signedInside : (signedInside > thick - 1f ? thick - signedInside : 1f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>Pastilla / etiqueta inclinada estilo graffiti/arcade.</summary>
        public static Sprite GetSkewedPillSprite()
        {
            if (skewedPillSprite != null) return skewedPillSprite;
            skewedPillSprite = Resources.Load<Sprite>("UI/UI_SkewedPill");
            if (skewedPillSprite != null) return skewedPillSprite;

            var tex = BuildSkewedPillTexture();
            skewedPillSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 8, 20, 8));
            return skewedPillSprite;
        }

        public static Texture2D BuildSkewedPillTexture()
        {
            const int w = 128;
            const int h = 48;
            const int skew = 12;
            const int border = 3;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color ink = new Color(0.05f, 0.05f, 0.09f, 1f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float leftBound = skew * t;
                float rightBound = (w - 1) - skew * (1f - t);

                for (int x = 0; x < w; x++)
                {
                    float dL = x - leftBound;
                    float dR = rightBound - x;
                    float dB = y;
                    float dT = (h - 1) - y;
                    float inside = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dT));

                    if (inside < -0.5f) tex.SetPixel(x, y, clear);
                    else if (inside < 0.6f) tex.SetPixel(x, y, new Color(ink.r, ink.g, ink.b, Mathf.Clamp01(inside + 0.5f)));
                    else if (inside < border) tex.SetPixel(x, y, ink);
                    else tex.SetPixel(x, y, Color.white);
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>Trama de puntos comic/halftone para darle textura viva a los paneles y botones.</summary>
        public static Sprite GetHalftoneOverlaySprite()
        {
            if (halftoneOverlaySprite != null) return halftoneOverlaySprite;
            halftoneOverlaySprite = Resources.Load<Sprite>("UI/UI_Halftone");
            if (halftoneOverlaySprite != null) return halftoneOverlaySprite;

            var tex = BuildHalftoneTexture();
            halftoneOverlaySprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            return halftoneOverlaySprite;
        }

        public static Texture2D BuildHalftoneTexture()
        {
            const int w = 128;
            const int h = 64;
            const int cell = 8;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < h; y++)
            {
                float vy = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float ux = x / (float)(w - 1);
                    float grad = Mathf.Clamp01((1f - ux) * 0.65f + (1f - vy) * 0.45f);
                    float gx = ((x % cell) + 0.5f) / cell - 0.5f;
                    float gy = ((y % cell) + 0.5f) / cell - 0.5f;
                    float dist = Mathf.Sqrt(gx * gx + gy * gy);
                    float dotR = grad * 0.34f;
                    float a = dist < dotR ? 0.14f * grad : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        public static void ApplyComicImage(Image img, Color tint, bool useSkewedPill = false)
        {
            if (img == null) return;
            img.sprite = useSkewedPill ? GetSkewedPillSprite() : GetChamferedCardSprite();
            img.type = Image.Type.Sliced;
            img.color = tint;
        }

        public static TextMeshProUGUI CreateTMP(
            Transform parent,
            string name,
            string content,
            float fontSize,
            TextAlignmentOptions align,
            Color color,
            TMP_FontAsset font,
            bool addComicOutline = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font != null ? font : DisplayFont;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            if (addComicOutline)
            {
                tmp.outlineWidth = 0.22f;
                tmp.outlineColor = new Color32(12, 10, 18, 255);
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.04f, 0.03f, 0.08f, 0.85f);
                shadow.effectDistance = new Vector2(2.5f, -2.5f);
            }

            return tmp;
        }
    }
}
