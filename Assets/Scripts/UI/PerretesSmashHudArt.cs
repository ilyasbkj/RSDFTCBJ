using UnityEngine;

namespace Perretes.UI
{
    /// <summary>
    /// Generador y cargador de Sprites vectoriales SDF estilo Super Smash Bros. Ultimate x Street Fighter 6 x Tekken 8
    /// adaptados a la tematica callejera canina de Perretes:
    ///   - Medallon de Collar de Perro tachonado con remaches metalicos.
    ///   - Chapa en forma de Hueso (Bone Tag) con borde grueso de tinta comic.
    ///   - Mancha de pintura / spray callejero (SF6 Graffiti Splatter).
    ///   - Huella canina (Paw Print) de 4 dedos + almohadilla para vidas/stocks y lupa.
    ///   - Barra de vida en paralelogramo inclinado (-12 grados) con muescas del 25% (SF6 / Tekken 8).
    ///   - Cinta de alerta rayada para ¡FURIA CANINA! / DORMIDO Zzz / K.O.
    ///   - Iconos tematicos para los chips de habilidad (Colmillos, Libro, Escuadra, Hueso Curativo).
    ///   - Retratos reactivos de Lola y Dafne (Normal vs Furia/Impacto).
    /// </summary>
    public static class PerretesSmashHudArt
    {
        private static Sprite sCollarRing;
        private static Sprite sCircleFill;
        private static Sprite sPaintSplatter;
        private static Sprite sBoneTag;
        private static Sprite sPawPrint;
        private static Sprite sSkewBarFrame;
        private static Sprite sSkewBarFill;
        private static Sprite sHazardRibbon;
        private static readonly Sprite[] sSkillIcons = new Sprite[4];

        private static Sprite sLolaNormal;
        private static Sprite sLolaRage;
        private static Sprite sDafneNormal;
        private static Sprite sDafneRage;
        private static Sprite sGenericDogPortrait;

        private static readonly Color ColInk = new Color(0.05f, 0.04f, 0.09f, 1f);

        public static void ClearSpriteCache()
        {
            sCollarRing = null;
            sCircleFill = null;
            sPaintSplatter = null;
            sBoneTag = null;
            sPawPrint = null;
            sSkewBarFrame = null;
            sSkewBarFill = null;
            sHazardRibbon = null;
            for (int i = 0; i < sSkillIcons.Length; i++) sSkillIcons[i] = null;
            sLolaNormal = null;
            sLolaRage = null;
            sDafneNormal = null;
            sDafneRage = null;
            sGenericDogPortrait = null;
        }

        public static Sprite GetPortraitSprite(string fighterName, bool rageOrHit)
        {
            string lower = string.IsNullOrEmpty(fighterName) ? "" : fighterName.ToLowerInvariant();
            bool isDafne = lower.Contains("dafne") || lower.Contains("chihuahua") || lower.Contains("dogo");
            bool isLola = lower.Contains("lola") || lower.Contains("labrador");

            if (isDafne)
            {
                if (rageOrHit)
                {
                    if (sDafneRage == null) sDafneRage = LoadSingleSprite("UI/HUD/Portrait_Dafne_Rage");
                    if (sDafneRage != null) return sDafneRage;
                }
                if (sDafneNormal == null) sDafneNormal = LoadSingleSprite("UI/HUD/Portrait_Dafne_Normal");
                if (sDafneNormal != null) return sDafneNormal;
            }
            else if (isLola)
            {
                if (rageOrHit)
                {
                    if (sLolaRage == null) sLolaRage = LoadSingleSprite("UI/HUD/Portrait_Lola_Rage");
                    if (sLolaRage != null) return sLolaRage;
                }
                if (sLolaNormal == null) sLolaNormal = LoadSingleSprite("UI/HUD/Portrait_Lola_Normal");
                if (sLolaNormal != null) return sLolaNormal;
            }

            if (sGenericDogPortrait == null)
            {
                sGenericDogPortrait = MakeSprite(BuildPawPrintTexture(96), "UI_GenericDogPortrait");
            }
            return sGenericDogPortrait;
        }

        private static Sprite LoadSingleSprite(string resourcePath)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        public static Sprite GetCollarMedallionSprite()
        {
            if (sCollarRing != null) return sCollarRing;
            sCollarRing = LoadSingleSprite("UI/HUD/UI_HudCollarRing");
            if (sCollarRing == null) sCollarRing = MakeSprite(BuildCollarMedallionTexture(), "UI_HudCollarRing");
            return sCollarRing;
        }

        public static Sprite GetCircleFillSprite()
        {
            if (sCircleFill != null) return sCircleFill;
            sCircleFill = LoadSingleSprite("UI/HUD/UI_HudCircleFill");
            if (sCircleFill == null) sCircleFill = MakeSprite(BuildCircleFillTexture(), "UI_HudCircleFill");
            return sCircleFill;
        }

        public static Sprite GetPaintSplatterSprite()
        {
            if (sPaintSplatter != null) return sPaintSplatter;
            sPaintSplatter = LoadSingleSprite("UI/HUD/UI_HudGraffitiSplash");
            if (sPaintSplatter == null) sPaintSplatter = MakeSprite(BuildPaintSplatterTexture(), "UI_HudGraffitiSplash");
            return sPaintSplatter;
        }

        public static Sprite GetBoneTagSprite()
        {
            if (sBoneTag != null) return sBoneTag;
            sBoneTag = LoadSingleSprite("UI/HUD/UI_HudBoneTag");
            if (sBoneTag == null) sBoneTag = MakeSprite(BuildBoneTagTexture(), "UI_HudBoneTag");
            return sBoneTag;
        }

        public static Sprite GetPawPrintSprite()
        {
            if (sPawPrint != null) return sPawPrint;
            sPawPrint = LoadSingleSprite("UI/HUD/UI_HudPawPrint");
            if (sPawPrint == null) sPawPrint = MakeSprite(BuildPawPrintTexture(64), "UI_HudPawPrint");
            return sPawPrint;
        }

        public static Sprite GetSkewedBarFrameSprite()
        {
            if (sSkewBarFrame != null) return sSkewBarFrame;
            sSkewBarFrame = LoadSingleSprite("UI/HUD/UI_HudSkewBarFrame");
            if (sSkewBarFrame == null) sSkewBarFrame = MakeSprite(BuildSkewedBarFrameTexture(), "UI_HudSkewBarFrame");
            return sSkewBarFrame;
        }

        public static Sprite GetSkewedBarFillSprite()
        {
            if (sSkewBarFill != null) return sSkewBarFill;
            sSkewBarFill = LoadSingleSprite("UI/HUD/UI_HudSkewBarFill");
            if (sSkewBarFill == null) sSkewBarFill = MakeSprite(BuildSkewedBarFillTexture(), "UI_HudSkewBarFill");
            return sSkewBarFill;
        }

        public static Sprite GetHazardRibbonSprite()
        {
            if (sHazardRibbon != null) return sHazardRibbon;
            sHazardRibbon = LoadSingleSprite("UI/HUD/UI_HudHazardRibbon");
            if (sHazardRibbon == null) sHazardRibbon = MakeSprite(BuildHazardRibbonTexture(), "UI_HudHazardRibbon");
            return sHazardRibbon;
        }

        /// <summary>0=Colmillos Mordisco, 1=Libro Lola, 2=Escuadra Dafne, 3=Hueso+Curar</summary>
        public static Sprite GetSkillIconSprite(int iconIndex)
        {
            int idx = Mathf.Clamp(iconIndex, 0, 3);
            if (sSkillIcons[idx] != null) return sSkillIcons[idx];
            string resName = $"UI/HUD/UI_HudSkillIcon_{idx}";
            sSkillIcons[idx] = LoadSingleSprite(resName);
            if (sSkillIcons[idx] == null)
                sSkillIcons[idx] = MakeSprite(BuildSkillIconTexture(idx), $"UI_HudSkillIcon_{idx}");
            return sSkillIcons[idx];
        }

        private static Sprite MakeSprite(Texture2D tex, string name)
        {
            tex.name = name;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }

        // =====================================================================
        // TEXTURAS PROCEDURALES SDF (USADAS EN RUNTIME Y GUARDABLES EN EDITOR)
        // =====================================================================
        public static Texture2D BuildCircleFillTexture()
        {
            const int sz = 128;
            var tex = NewTex(sz, sz);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = 1f - Mathf.SmoothStep(0.95f, 1.0f, r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildCollarMedallionTexture()
        {
            const int sz = 160;
            var tex = NewTex(sz, sz);
            float half = (sz - 1) * 0.5f;

            // 8 remaches metalicos alrededor del collar (radio normalizado 0.82)
            Vector2[] studs = new Vector2[8];
            for (int s = 0; s < 8; s++)
            {
                float ang = (s * 45f + 22.5f) * Mathf.Deg2Rad;
                studs[s] = new Vector2(Mathf.Cos(ang) * 0.815f, Mathf.Sin(ang) * 0.815f);
            }

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    Vector2 p = new Vector2((x - half) / half, (y - half) / half);
                    float r = p.magnitude;

                    if (r > 0.99f || r < 0.65f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Comprobar remaches plateados
                    float minStud = 99f;
                    for (int s = 0; s < 8; s++)
                        minStud = Mathf.Min(minStud, Vector2.Distance(p, studs[s]));

                    float outerA = 1f - Mathf.SmoothStep(0.96f, 0.99f, r);
                    float innerA = Mathf.SmoothStep(0.65f, 0.68f, r);
                    float alpha = outerA * innerA;

                    Color col;
                    if (minStud < 0.068f)
                    {
                        // Remache metalico blanco/plata (ignora tinte un poco siendo brillante)
                        col = minStud > 0.048f ? ColInk : new Color(1f, 1f, 1f, 1f);
                    }
                    else if (r > 0.91f || r < 0.72f)
                    {
                        // Trazo grueso de tinta comic exterior e interior
                        col = ColInk;
                    }
                    else
                    {
                        // Banda de cuero coloreable por Image.color (con brillo superior)
                        float hi = p.y > 0.15f ? 1.0f : 0.76f;
                        col = new Color(hi, hi, hi, 1f);
                    }
                    col.a *= alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildPaintSplatterTexture()
        {
            const int w = 192;
            const int h = 144;
            var tex = NewTex(w, h);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float ny = (y / (float)(h - 1)) * 2f - 1f;
                    float ang = Mathf.Atan2(ny, nx);
                    float r = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 1.15f);

                    float rays = 0.70f
                                 + 0.16f * Mathf.Sin(ang * 7f + 0.5f)
                                 + 0.10f * Mathf.Cos(ang * 13f - 1.2f)
                                 + 0.07f * Mathf.Sin(ang * 21f + 2.4f);

                    // Dos gotas de spray cayendo abajo a la izquierda
                    float drip1 = (Mathf.Abs(nx + 0.42f) < 0.045f && ny < -0.35f && ny > -0.92f) ? 1f : 0f;
                    float drip2 = (Mathf.Abs(nx + 0.18f) < 0.035f && ny < -0.45f && ny > -0.84f) ? 1f : 0f;

                    float mask = Mathf.Max(1f - Mathf.SmoothStep(rays - 0.06f, rays + 0.03f, r), Mathf.Max(drip1, drip2));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, mask * 0.88f));
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildBoneTagTexture()
        {
            const int w = 168;
            const int h = 64;
            var tex = NewTex(w, h);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = (x / (float)(w - 1)) * 2f - 1f; // -1..1
                    float py = (y / (float)(h - 1)) * 2f - 1f; // -1..1

                    // Barra central + 4 pomos circulares de hueso en las esquinas
                    float boxDist = Mathf.Max(Mathf.Abs(px) - 0.58f, Mathf.Abs(py) - 0.36f);
                    float k1 = Vector2.Distance(new Vector2(Mathf.Abs(px), Mathf.Abs(py)), new Vector2(0.68f, 0.34f)) - 0.34f;
                    float sdf = Mathf.Min(boxDist, k1);

                    if (sdf > 0.03f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = 1f - Mathf.SmoothStep(-0.01f, 0.03f, sdf);
                    Color c;
                    if (sdf > -0.10f)
                        c = ColInk;
                    else
                    {
                        float shine = py > 0.05f ? 1.0f : 0.86f;
                        c = new Color(shine, shine * 0.96f, shine * 0.85f, 1f);
                    }
                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildPawPrintTexture(int sz)
        {
            var tex = NewTex(sz, sz);
            Vector2[] toes =
            {
                new Vector2(-0.52f, 0.20f),
                new Vector2(-0.20f, 0.54f),
                new Vector2( 0.20f, 0.54f),
                new Vector2( 0.52f, 0.20f)
            };

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float px = (x / (float)(sz - 1)) * 2f - 1f;
                    float py = (y / (float)(sz - 1)) * 2f - 1f;

                    // Almohadilla central lobulada
                    float pad1 = Vector2.Distance(new Vector2(px * 0.82f, py + 0.28f), Vector2.zero) - 0.38f;
                    float pad2 = Vector2.Distance(new Vector2(Mathf.Abs(px) - 0.18f, py + 0.36f), Vector2.zero) - 0.26f;
                    float sdf = Mathf.Min(pad1, pad2);

                    // 4 dedos ovalados
                    for (int t = 0; t < 4; t++)
                    {
                        Vector2 d = new Vector2((px - toes[t].x) * 1.15f, (py - toes[t].y) * 0.88f);
                        sdf = Mathf.Min(sdf, d.magnitude - 0.21f);
                    }

                    if (sdf > 0.04f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = 1f - Mathf.SmoothStep(-0.01f, 0.04f, sdf);
                    Color c = sdf > -0.09f ? ColInk : Color.white;
                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildSkewedBarFrameTexture()
        {
            const int w = 256;
            const int h = 52;
            const float skewPx = 18f;
            var tex = NewTex(w, h);

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float left = skewPx * (1f - t) + 2f;
                float right = (w - 3f) - skewPx * t;

                for (int x = 0; x < w; x++)
                {
                    float dL = x - left;
                    float dR = right - x;
                    float dB = y - 1f;
                    float dT = (h - 2f) - y;
                    float inside = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dT));

                    if (inside < -1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float a = Mathf.Clamp01(inside + 1f);
                    Color c;
                    if (inside < 4.2f)
                    {
                        c = ColInk;
                    }
                    else if (inside < 6.4f)
                    {
                        // Bisel metalico estilo Tekken 8
                        float bev = t > 0.5f ? 0.78f : 0.44f;
                        c = new Color(bev, bev + 0.03f, bev + 0.08f, 1f);
                    }
                    else
                    {
                        // Fondo interior oscuro + muescas sutiles del 25%, 50%, 75%
                        float innerNorm = Mathf.Clamp01((x - left) / Mathf.Max(1f, right - left));
                        bool tick = (t > 0.58f) && (Mathf.Abs(innerNorm - 0.25f) < 0.008f || Mathf.Abs(innerNorm - 0.50f) < 0.008f || Mathf.Abs(innerNorm - 0.75f) < 0.008f);
                        c = tick ? new Color(0.32f, 0.36f, 0.48f, 0.95f) : new Color(0.08f, 0.10f, 0.16f, 0.96f);
                    }
                    c.a *= a;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildSkewedBarFillTexture()
        {
            const int w = 256;
            const int h = 44;
            const float skewPx = 15f;
            var tex = NewTex(w, h);

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float left = skewPx * (1f - t) + 1f;
                float right = (w - 2f) - skewPx * t;

                for (int x = 0; x < w; x++)
                {
                    float inside = Mathf.Min(Mathf.Min(x - left, right - x), Mathf.Min(y, (h - 1) - y));
                    if (inside < -0.5f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float a = Mathf.Clamp01(inside + 0.5f);
                    // Brillo horizontal superior tipo barra arcade cel-shaded
                    float gloss = t > 0.68f ? 1.0f : (t < 0.22f ? 0.76f : 0.92f);
                    tex.SetPixel(x, y, new Color(gloss, gloss, gloss, a));
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildHazardRibbonTexture()
        {
            const int w = 192;
            const int h = 40;
            const float skewPx = 12f;
            var tex = NewTex(w, h);

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float left = skewPx * (1f - t) + 1f;
                float right = (w - 2f) - skewPx * t;
                for (int x = 0; x < w; x++)
                {
                    float inside = Mathf.Min(Mathf.Min(x - left, right - x), Mathf.Min(y, (h - 1) - y));
                    if (inside < -0.5f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float a = Mathf.Clamp01(inside + 0.5f);
                    if (inside < 3f)
                    {
                        tex.SetPixel(x, y, new Color(ColInk.r, ColInk.g, ColInk.b, a));
                    }
                    else
                    {
                        bool stripe = (((x + y) / 14) % 2) == 0;
                        float v = stripe ? 1.0f : 0.80f;
                        tex.SetPixel(x, y, new Color(v, v, v, a));
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D BuildSkillIconTexture(int iconType)
        {
            const int sz = 64;
            var tex = NewTex(sz, sz);

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float px = (x / (float)(sz - 1)) * 2f - 1f;
                    float py = (y / (float)(sz - 1)) * 2f - 1f;
                    bool on = false;

                    if (iconType == 0) // Colmillos de Mordisco
                    {
                        bool topFangL = px > -0.62f && px < -0.16f && py < 0.65f && py > -0.15f + Mathf.Abs(px + 0.39f) * 2.2f;
                        bool topFangR = px > 0.16f && px < 0.62f && py < 0.65f && py > -0.15f + Mathf.Abs(px - 0.39f) * 2.2f;
                        bool gumTop = Mathf.Abs(px) < 0.72f && py >= 0.45f && py <= 0.72f;
                        bool botFangL = px > -0.46f && px < -0.12f && py > -0.68f && py < -0.18f - Mathf.Abs(px + 0.29f) * 1.9f;
                        bool botFangR = px > 0.12f && px < 0.46f && py > -0.68f && py < -0.18f - Mathf.Abs(px - 0.29f) * 1.9f;
                        on = topFangL || topFangR || gumTop || botFangL || botFangR;
                    }
                    else if (iconType == 1) // Libro Abierto de Lola
                    {
                        float arch = Mathf.Abs(px) * 0.18f;
                        bool leftPage = px >= -0.74f && px <= -0.04f && Mathf.Abs(py - arch) <= 0.50f;
                        bool rightPage = px >= 0.04f && px <= 0.74f && Mathf.Abs(py - arch) <= 0.50f;
                        on = leftPage || rightPage;
                    }
                    else if (iconType == 2) // Escuadra de Dibujo Tecnico de Dafne (triangulo con hueco interior)
                    {
                        bool outerTri = px >= -0.65f && py >= -0.62f && (px + py) <= 0.52f;
                        bool innerHole = px >= -0.36f && py >= -0.34f && (px + py) <= -0.08f;
                        on = outerTri && !innerHole;
                    }
                    else // 3: Hueso + Cruz Curativa
                    {
                        bool crossH = Mathf.Abs(px) <= 0.56f && Mathf.Abs(py) <= 0.20f;
                        bool crossV = Mathf.Abs(px) <= 0.20f && Mathf.Abs(py) <= 0.56f;
                        on = crossH || crossV;
                    }

                    tex.SetPixel(x, y, on ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }
    }
}
