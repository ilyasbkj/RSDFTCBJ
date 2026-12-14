using System;
using System.Collections.Generic;
using System.Reflection;
using Perretes.VFX;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Perretes.Core
{
    /// <summary>
    /// Gestor central de Ajustes Graficos y Rendimiento GPU para Unity 6 + URP 17.
    /// Aplica en tiempo real (y al iniciar cualquier escena o build .exe) tanto los Preajustes de Calidad
    /// (Baja, Media, Alta, Ultra, Personalizada) como los 8 Ajustes Avanzados individuales + Contador FPS.
    /// Clona el UniversalRenderPipelineAsset en memoria para no ensuciar el asset en disco en el Editor.
    /// </summary>
    [DisallowMultipleComponent]
    public class PerretesGraphicsManager : MonoBehaviour
    {
        public static PerretesGraphicsManager Instance { get; private set; }

        // Claves PlayerPrefs persistentes
        public const string KeyPreset        = "Perretes_Gfx_Preset";        // 0=Baja, 1=Media, 2=Alta, 3=Ultra, 4=Personalizada
        public const string KeyScreenMode    = "Perretes_Gfx_ScreenMode";    // 0=Ventana, 1=Completa Sin Bordes, 2=Exclusiva
        public const string KeyResWidth      = "Perretes_Gfx_ResW";
        public const string KeyResHeight     = "Perretes_Gfx_ResH";
        public const string KeyVSync         = "Perretes_VSync";             // 0=Off, 1=On
        public const string KeyTargetFps     = "Perretes_TargetFps";         // 30, 60, 120, 144, -1 (Ilimitados)
        public const string KeyShowFps       = "Perretes_Gfx_ShowFps";       // 0=No, 1=Si

        // 8 Ajustes Avanzados GPU
        public const string KeyRenderScale   = "Perretes_Gfx_RenderScale";   // 0=50%, 1=75%(FSR), 2=85%(FSR), 3=100%, 4=125%(SSAA)
        public const string KeyAntiAliasing  = "Perretes_Gfx_AA";            // 0=Off, 1=FXAA, 2=SMAA, 3=MSAA 2x, 4=MSAA 4x, 5=MSAA 8x
        public const string KeyShadows       = "Perretes_Gfx_Shadows";       // 0=Off, 1=Bajas, 2=Medias, 3=Altas, 4=Ultra
        public const string KeyTextures      = "Perretes_Gfx_Textures";      // 0=Baja(1/4), 1=Media(1/2), 2=Alta, 3=Ultra(Aniso)
        public const string KeyPostFx        = "Perretes_Gfx_PostFx";        // 0=Off, 1=Bajo(Color), 2=Alto(Bloom), 3=Ultra(HDR+)
        public const string KeySsao          = "Perretes_Gfx_SSAO";          // 0=Off, 1=On
        public const string KeyOutlines      = "Perretes_Gfx_Outlines";      // 0=Sin Reborde, 1=Fino, 2=Normal, 3=Grueso
        public const string KeyVfxDensity    = "Perretes_Gfx_VfxDensity";    // 0=Reducidos, 1=Normales, 2=Maximos

        public static readonly float[] RenderScaleValues = { 0.50f, 0.75f, 0.85f, 1.00f, 1.25f };
        public static readonly string[] RenderScaleLabels = { "50% (RÁPIDO)", "75% (FSR)", "85% (FSR)", "100% (NATIVO)", "125% (ULTRA)" };

        public static readonly string[] AntiAliasingLabels = { "DESACTIVADO", "FXAA (RÁPIDO)", "SMAA (MEDIO)", "MSAA 2X", "MSAA 4X", "MSAA 8X" };
        public static readonly string[] ShadowLabels = { "DESACTIVADAS", "BAJAS (DURAS)", "MEDIAS (SUAVES)", "ALTAS (2 CASC.)", "ULTRA (4 CASC.)" };
        public static readonly string[] TextureLabels = { "BAJA (1/4)", "MEDIA (1/2)", "ALTA (100%)", "ULTRA (ANISO)" };
        public static readonly string[] PostFxLabels = { "DESACTIVADO", "BAJO (SIN BLOOM)", "ALTO (BLOOM)", "ULTRA (COMPLETO)" };
        public static readonly string[] SsaoLabels = { "DESACTIVADA", "ACTIVADA" };
        public static readonly float[] OutlineWidthValues = { 0.0f, 0.92f, 1.38f, 2.15f };
        public static readonly string[] OutlineLabels = { "SIN REBORDE", "FINO (0.9 PX)", "NORMAL (1.4 PX)", "GRUESO (2.2 PX)" };
        public static readonly string[] VfxDensityLabels = { "REDUCIDOS", "NORMALES", "MÁXIMOS" };
        public static readonly int[] FpsLimitValues = { 30, 60, 120, 144, -1 };
        public static readonly string[] FpsLimitLabels = { "30 FPS", "60 FPS", "120 FPS", "144 FPS", "SIN LÍMITE" };

        private UniversalRenderPipelineAsset baseUrpAsset;
        private UniversalRenderPipelineAsset runtimeUrpClone;
        private ScriptableRendererFeature cachedSsaoFeature;
        private bool initialSsaoState = true;
        private bool ssaoCaptured;

        private readonly List<Vector2Int> cachedResolutions = new List<Vector2Int>();

        // Contador FPS ligero en vivo
        private float fpsAccumTime;
        private int fpsFrameCount;
        private float currentDisplayFps = 60f;
        private float currentDisplayMs = 16.6f;
        private GUIStyle fpsBoxStyle;
        private Texture2D fpsBgTex;

        public float CurrentFps => currentDisplayFps;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnLoad()
        {
            EnsureInstance();
        }

        public static PerretesGraphicsManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<PerretesGraphicsManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("PerretesGraphicsManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PerretesGraphicsManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            MigrateLegacyPrefsIfNeeded();
            BuildResolutionList();
            CaptureUrpPipelineClone();

            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyAllSavedGraphics(applyDisplayResolution: true);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreEditorAssetsClean();
            if (Instance == this) Instance = null;
        }

        private void OnApplicationQuit()
        {
            RestoreEditorAssetsClean();
        }

        private void RestoreEditorAssetsClean()
        {
            if (ssaoCaptured && cachedSsaoFeature != null)
            {
                cachedSsaoFeature.SetActive(initialSsaoState);
            }
            if (baseUrpAsset != null && QualitySettings.renderPipeline == runtimeUrpClone)
            {
                QualitySettings.renderPipeline = baseUrpAsset;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyAllSavedGraphics(applyDisplayResolution: false);
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (udt > 0.0001f && udt < 1f)
            {
                fpsAccumTime += udt;
                fpsFrameCount++;
                if (fpsAccumTime >= 0.35f)
                {
                    currentDisplayFps = fpsFrameCount / fpsAccumTime;
                    currentDisplayMs = (fpsAccumTime / fpsFrameCount) * 1000f;
                    fpsAccumTime = 0f;
                    fpsFrameCount = 0;
                }
            }
        }

        private void OnGUI()
        {
            if (PlayerPrefs.GetInt(KeyShowFps, 0) != 1) return;

            if (fpsBoxStyle == null)
            {
                fpsBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                fpsBgTex.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.12f, 0.86f));
                fpsBgTex.Apply();

                fpsBoxStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height * 0.017f)),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                fpsBoxStyle.normal.background = fpsBgTex;
            }

            fpsBoxStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height * 0.017f));
            Color c = currentDisplayFps >= 55f
                ? new Color(0.20f, 0.96f, 0.56f, 1f)
                : (currentDisplayFps >= 30f ? new Color(1.0f, 0.82f, 0.22f, 1f) : new Color(1.0f, 0.30f, 0.34f, 1f));
            fpsBoxStyle.normal.textColor = c;

            float w = Mathf.Max(175f, Screen.width * 0.115f);
            float h = Mathf.Max(32f, Screen.height * 0.036f);
            Rect r = new Rect(Screen.width - w - 14f, 12f, w, h);
            GUI.Box(r, $"{Mathf.RoundToInt(currentDisplayFps)} FPS  ·  {currentDisplayMs:F1} ms", fpsBoxStyle);
        }

        private static void MigrateLegacyPrefsIfNeeded()
        {
            if (!PlayerPrefs.HasKey(KeyPreset))
            {
                PlayerPrefs.SetInt(KeyPreset, 2); // Alta por defecto
                ApplyPresetValuesToPrefs(2);
            }
            if (!PlayerPrefs.HasKey(KeyScreenMode))
            {
                bool legacyFull = PlayerPrefs.GetInt("Perretes_Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
                PlayerPrefs.SetInt(KeyScreenMode, legacyFull ? 1 : 0);
            }
        }

        private void CaptureUrpPipelineClone()
        {
            // Asegurar que partimos siempre del PC_RPAsset (el que tiene el Renderer completo con SmashFinishZoomRendererFeature)
            int qCount = QualitySettings.names.Length;
            if (qCount > 1 && QualitySettings.GetQualityLevel() != qCount - 1)
            {
                QualitySettings.SetQualityLevel(qCount - 1, false);
            }

            baseUrpAsset = UniversalRenderPipeline.asset;
            if (baseUrpAsset == null)
                baseUrpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (baseUrpAsset != null && runtimeUrpClone == null)
            {
                runtimeUrpClone = Instantiate(baseUrpAsset);
                runtimeUrpClone.name = baseUrpAsset.name + "_LiveGraphicsProfile";
                QualitySettings.renderPipeline = runtimeUrpClone;
                DiscoverSsaoRendererFeature(baseUrpAsset);
            }
        }

        private void DiscoverSsaoRendererFeature(UniversalRenderPipelineAsset asset)
        {
            if (asset == null || cachedSsaoFeature != null) return;

            FieldInfo listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            if (listField == null) return;

            var rendererList = listField.GetValue(asset) as ScriptableRendererData[];
            if (rendererList == null) return;

            for (int i = 0; i < rendererList.Length; i++)
            {
                ScriptableRendererData rd = rendererList[i];
                if (rd == null || rd.rendererFeatures == null) continue;
                for (int f = 0; f < rd.rendererFeatures.Count; f++)
                {
                    ScriptableRendererFeature feat = rd.rendererFeatures[f];
                    if (feat != null && feat.GetType().Name.Contains("AmbientOcclusion"))
                    {
                        cachedSsaoFeature = feat;
                        if (!ssaoCaptured)
                        {
                            initialSsaoState = feat.isActive;
                            ssaoCaptured = true;
                        }
                        return;
                    }
                }
            }
        }

        // =====================================================================
        // RESOLUCIONES DISPONIBLES DEL MONITOR
        // =====================================================================
        public List<Vector2Int> GetAvailableResolutions()
        {
            if (cachedResolutions.Count == 0)
                BuildResolutionList();
            return cachedResolutions;
        }

        private void BuildResolutionList()
        {
            cachedResolutions.Clear();
            var seen = new HashSet<long>();

            Resolution[] sys = Screen.resolutions;
            if (sys != null)
            {
                for (int i = 0; i < sys.Length; i++)
                {
                    int w = sys[i].width;
                    int h = sys[i].height;
                    if (w < 1024 || h < 576) continue;
                    long key = ((long)w << 32) | (uint)h;
                    if (seen.Add(key))
                        cachedResolutions.Add(new Vector2Int(w, h));
                }
            }

            Vector2Int[] standardFallbacks =
            {
                new Vector2Int(1280, 720),
                new Vector2Int(1366, 768),
                new Vector2Int(1600, 900),
                new Vector2Int(1920, 1080),
                new Vector2Int(2560, 1440)
            };

            for (int i = 0; i < standardFallbacks.Length; i++)
            {
                Vector2Int r = standardFallbacks[i];
                // En standalone solo anadir fallbacks <= resolucion nativa maxima; en Editor anadir todos para probar
                if (!Application.isEditor && sys != null && sys.Length > 0)
                {
                    int maxW = sys[sys.Length - 1].width;
                    int maxH = sys[sys.Length - 1].height;
                    if (r.x > maxW || r.y > maxH) continue;
                }
                long key = ((long)r.x << 32) | (uint)r.y;
                if (seen.Add(key))
                    cachedResolutions.Add(r);
            }

            cachedResolutions.Sort((a, b) =>
            {
                int cmp = (a.x * a.y).CompareTo(b.x * b.y);
                return cmp != 0 ? cmp : a.x.CompareTo(b.x);
            });
        }

        public int GetCurrentResolutionIndex()
        {
            var list = GetAvailableResolutions();
            int savedW = PlayerPrefs.GetInt(KeyResWidth, Screen.width);
            int savedH = PlayerPrefs.GetInt(KeyResHeight, Screen.height);

            int bestIdx = list.Count - 1;
            int bestDiff = int.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                int diff = Mathf.Abs(list[i].x - savedW) + Mathf.Abs(list[i].y - savedH);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIdx = i;
                }
            }
            return Mathf.Clamp(bestIdx, 0, Mathf.Max(0, list.Count - 1));
        }

        // =====================================================================
        // PREAJUSTES DE CALIDAD (0=BAJA, 1=MEDIA, 2=ALTA, 3=ULTRA)
        // =====================================================================
        public void SetQualityPreset(int preset0To3)
        {
            int clamped = Mathf.Clamp(preset0To3, 0, 3);
            PlayerPrefs.SetInt(KeyPreset, clamped);
            ApplyPresetValuesToPrefs(clamped);
            PlayerPrefs.Save();
            ApplyAllSavedGraphics(applyDisplayResolution: false);
        }

        private static void ApplyPresetValuesToPrefs(int preset)
        {
            switch (preset)
            {
                case 0: // BAJA — Maximos FPS para portatiles / integradas
                    PlayerPrefs.SetInt(KeyRenderScale, 1);   // 75% FSR
                    PlayerPrefs.SetInt(KeyAntiAliasing, 0);  // Off
                    PlayerPrefs.SetInt(KeyShadows, 0);       // Sin sombras
                    PlayerPrefs.SetInt(KeyTextures, 1);      // Media (1/2)
                    PlayerPrefs.SetInt(KeyPostFx, 0);        // Off
                    PlayerPrefs.SetInt(KeySsao, 0);          // Off
                    PlayerPrefs.SetInt(KeyOutlines, 0);      // Sin reborde (ahorra 2a pasada de vertices)
                    PlayerPrefs.SetInt(KeyVfxDensity, 0);    // Reducidos
                    break;

                case 1: // MEDIA — Equilibrada y nitida
                    PlayerPrefs.SetInt(KeyRenderScale, 2);   // 85% FSR
                    PlayerPrefs.SetInt(KeyAntiAliasing, 1);  // FXAA
                    PlayerPrefs.SetInt(KeyShadows, 1);       // Bajas (Duras 1024)
                    PlayerPrefs.SetInt(KeyTextures, 2);      // Alta (100%)
                    PlayerPrefs.SetInt(KeyPostFx, 1);        // Bajo (Color, sin Bloom)
                    PlayerPrefs.SetInt(KeySsao, 0);          // Off
                    PlayerPrefs.SetInt(KeyOutlines, 1);      // Reborde Fino
                    PlayerPrefs.SetInt(KeyVfxDensity, 1);    // Normales
                    break;

                case 2: // ALTA — Estilo Super Smash Bros recomendado
                    PlayerPrefs.SetInt(KeyRenderScale, 3);   // 100% Nativo
                    PlayerPrefs.SetInt(KeyAntiAliasing, 3);  // MSAA 2x
                    PlayerPrefs.SetInt(KeyShadows, 3);       // Altas (Suaves 2048, 2 cascadas)
                    PlayerPrefs.SetInt(KeyTextures, 2);      // Alta (100%)
                    PlayerPrefs.SetInt(KeyPostFx, 2);        // Alto (Bloom HDR + Color)
                    PlayerPrefs.SetInt(KeySsao, 1);          // SSAO On
                    PlayerPrefs.SetInt(KeyOutlines, 2);      // Reborde Normal (1.38px)
                    PlayerPrefs.SetInt(KeyVfxDensity, 2);    // Maximos
                    break;

                default: // 3: ULTRA — Maxima calidad visual
                    PlayerPrefs.SetInt(KeyRenderScale, 3);   // 100% Nativo (subible a 125% en Avanzados)
                    PlayerPrefs.SetInt(KeyAntiAliasing, 4);  // MSAA 4x + SMAA
                    PlayerPrefs.SetInt(KeyShadows, 4);       // Ultra (Suaves 4096, 4 cascadas + sombras extra)
                    PlayerPrefs.SetInt(KeyTextures, 3);      // Ultra (100% + Anisotropico Forzado)
                    PlayerPrefs.SetInt(KeyPostFx, 3);        // Ultra (Bloom intenso + HDR completo)
                    PlayerPrefs.SetInt(KeySsao, 1);          // SSAO On
                    PlayerPrefs.SetInt(KeyOutlines, 2);      // Reborde Normal (1.38px)
                    PlayerPrefs.SetInt(KeyVfxDensity, 2);    // Maximos
                    break;
            }
        }

        public void SetAdvancedOption(string prefKey, int newValue, int maxExclusive)
        {
            int wrapped = ((newValue % maxExclusive) + maxExclusive) % maxExclusive;
            PlayerPrefs.SetInt(prefKey, wrapped);
            // Al tocar cualquier parametro avanzado individual pasa automaticamente a modo "PERSONALIZADA" (4)
            PlayerPrefs.SetInt(KeyPreset, 4);
            PlayerPrefs.Save();
            ApplyAllSavedGraphics(applyDisplayResolution: false);
        }

        public void SetDisplayResolutionByIndex(int index)
        {
            var list = GetAvailableResolutions();
            if (list.Count == 0) return;
            int idx = ((index % list.Count) + list.Count) % list.Count;
            Vector2Int res = list[idx];
            PlayerPrefs.SetInt(KeyResWidth, res.x);
            PlayerPrefs.SetInt(KeyResHeight, res.y);
            PlayerPrefs.Save();
            ApplyDisplayAndFrameTiming(applyResolution: true);
        }

        public void SetScreenMode(int mode0To2)
        {
            int clamped = Mathf.Clamp(mode0To2, 0, 2);
            PlayerPrefs.SetInt(KeyScreenMode, clamped);
            PlayerPrefs.SetInt("Perretes_Fullscreen", clamped > 0 ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplayAndFrameTiming(applyResolution: true);
        }

        public void SetVSync(bool enabled)
        {
            PlayerPrefs.SetInt(KeyVSync, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplayAndFrameTiming(applyResolution: false);
        }

        public void SetTargetFps(int fps)
        {
            PlayerPrefs.SetInt(KeyTargetFps, fps);
            // Si el jugador elige manualmente un limite fijo (30/60/120/144), desactivar VSync si quiere que mande el limite
            if (fps > 0 && fps < 120 && PlayerPrefs.GetInt(KeyVSync, 1) == 1)
            {
                // Mantener VSync como elija el usuario, pero aplicar targetFrameRate siempre
            }
            PlayerPrefs.Save();
            ApplyDisplayAndFrameTiming(applyResolution: false);
        }

        public void SetShowFpsCounter(bool show)
        {
            PlayerPrefs.SetInt(KeyShowFps, show ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void ResetToRecommendedDefaults()
        {
            PlayerPrefs.SetInt(KeyVSync, 1);
            PlayerPrefs.SetInt(KeyTargetFps, -1);
            SetQualityPreset(2); // Alta recomendada
        }

        // =====================================================================
        // APLICACION REAL AL MOTOR UNITY 6 + URP 17 + ESCENA ACTIVA
        // =====================================================================
        public void ApplyAllSavedGraphics(bool applyDisplayResolution)
        {
            CaptureUrpPipelineClone();
            ApplyDisplayAndFrameTiming(applyDisplayResolution);
            ApplyTextureSettings();
            ApplyUrpPipelineSettings();
            ApplySceneCamerasAndVolumes();
            ApplySceneLightsAndShadows();
            ApplyCartoonOutlinesAndVfxDensity();
        }

        private void ApplyDisplayAndFrameTiming(bool applyResolution)
        {
            int modeIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyScreenMode, 1), 0, 2);
            FullScreenMode fsMode = modeIdx == 0
                ? FullScreenMode.Windowed
                : (modeIdx == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen);

            if (applyResolution && !Application.isEditor)
            {
                var list = GetAvailableResolutions();
                int idx = GetCurrentResolutionIndex();
                Vector2Int targetRes = list.Count > 0 ? list[idx] : new Vector2Int(Screen.width, Screen.height);
                Screen.SetResolution(targetRes.x, targetRes.y, fsMode);
            }
            else if (!Application.isEditor)
            {
                Screen.fullScreenMode = fsMode;
            }

            bool vsync = PlayerPrefs.GetInt(KeyVSync, 1) == 1;
            int targetFps = PlayerPrefs.GetInt(KeyTargetFps, -1);
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = targetFps;
        }

        private static void ApplyTextureSettings()
        {
            int texTier = Mathf.Clamp(PlayerPrefs.GetInt(KeyTextures, 2), 0, 3);
            // globalTextureMipmapLimit: 0 = Full Res, 1 = Half Res, 2 = Quarter Res
            switch (texTier)
            {
                case 0:
                    QualitySettings.globalTextureMipmapLimit = 2;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    break;
                case 1:
                    QualitySettings.globalTextureMipmapLimit = 1;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    break;
                case 2:
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    break;
                default:
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    break;
            }
        }

        private void ApplyUrpPipelineSettings()
        {
            if (runtimeUrpClone == null) return;

            // 1. Escala de Renderizado + AMD FSR Upscaling cuando < 100%
            int rsIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyRenderScale, 3), 0, RenderScaleValues.Length - 1);
            float scale = RenderScaleValues[rsIdx];
            runtimeUrpClone.renderScale = scale;
            runtimeUrpClone.upscalingFilter = scale < 0.99f
                ? UpscalingFilterSelection.FSR
                : UpscalingFilterSelection.Auto;

            // 2. Anti-Aliasing MSAA en el Pipeline
            int aaIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyAntiAliasing, 3), 0, 5);
            runtimeUrpClone.msaaSampleCount = aaIdx == 3 ? 2 : (aaIdx == 4 ? 4 : (aaIdx == 5 ? 8 : 1));

            // 3. HDR + PostFX
            int postIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyPostFx, 2), 0, 3);
            runtimeUrpClone.supportsHDR = postIdx >= 2;

            // 4. Sombras URP (Distancia, Cascadas, Resolucion y Suavizado)
            int shIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyShadows, 3), 0, 4);
            switch (shIdx)
            {
                case 0: // Off
                    SetUrpInternalProperty(runtimeUrpClone, "supportsMainLightShadows", false);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsAdditionalLightShadows", false);
                    runtimeUrpClone.shadowDistance = 0f;
                    runtimeUrpClone.shadowCascadeCount = 1;
                    break;
                case 1: // Bajas
                    SetUrpInternalProperty(runtimeUrpClone, "supportsMainLightShadows", true);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsAdditionalLightShadows", false);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsSoftShadows", false);
                    runtimeUrpClone.mainLightShadowmapResolution = 1024;
                    runtimeUrpClone.shadowDistance = 22f;
                    runtimeUrpClone.shadowCascadeCount = 1;
                    break;
                case 2: // Medias
                    SetUrpInternalProperty(runtimeUrpClone, "supportsMainLightShadows", true);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsAdditionalLightShadows", false);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsSoftShadows", true);
                    runtimeUrpClone.mainLightShadowmapResolution = 1024;
                    runtimeUrpClone.shadowDistance = 35f;
                    runtimeUrpClone.shadowCascadeCount = 2;
                    break;
                case 3: // Altas
                    SetUrpInternalProperty(runtimeUrpClone, "supportsMainLightShadows", true);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsAdditionalLightShadows", false);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsSoftShadows", true);
                    runtimeUrpClone.mainLightShadowmapResolution = 2048;
                    runtimeUrpClone.shadowDistance = 52f;
                    runtimeUrpClone.shadowCascadeCount = 2;
                    break;
                default: // 4: Ultra
                    SetUrpInternalProperty(runtimeUrpClone, "supportsMainLightShadows", true);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsAdditionalLightShadows", true);
                    SetUrpInternalProperty(runtimeUrpClone, "supportsSoftShadows", true);
                    runtimeUrpClone.mainLightShadowmapResolution = 4096;
                    runtimeUrpClone.shadowDistance = 75f;
                    runtimeUrpClone.shadowCascadeCount = 4;
                    break;
            }

            // 5. Luces Puntuales Extra (Neones / Faroles) segun Densidad VFX
            int vfxIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyVfxDensity, 2), 0, 2);
            SetUrpInternalProperty(
                runtimeUrpClone,
                "additionalLightsRenderingMode",
                vfxIdx == 0 ? LightRenderingMode.PerVertex : LightRenderingMode.PerPixel
            );
            runtimeUrpClone.maxAdditionalLightsCount = vfxIdx == 0 ? 2 : (vfxIdx == 1 ? 4 : 8);

            // 6. SSAO (Oclusion Ambiental)
            bool ssaoOn = PlayerPrefs.GetInt(KeySsao, 1) == 1;
            if (cachedSsaoFeature != null)
            {
                cachedSsaoFeature.SetActive(ssaoOn);
            }

            if (QualitySettings.renderPipeline != runtimeUrpClone)
            {
                QualitySettings.renderPipeline = runtimeUrpClone;
            }
        }

        private static void SetUrpInternalProperty(UniversalRenderPipelineAsset asset, string propertyName, object value)
        {
            if (asset == null) return;
            PropertyInfo prop = typeof(UniversalRenderPipelineAsset).GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            );
            MethodInfo setter = prop != null ? prop.GetSetMethod(true) : null;
            if (setter != null)
            {
                setter.Invoke(asset, new[] { value });
            }
        }

        private static void ApplySceneCamerasAndVolumes()
        {
            int aaIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyAntiAliasing, 3), 0, 5);
            int postIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyPostFx, 2), 0, 3);

            AntialiasingMode camAa = AntialiasingMode.None;
            if (aaIdx == 1) camAa = AntialiasingMode.FastApproximateAntialiasing;
            else if (aaIdx == 2 || aaIdx >= 4) camAa = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                var camData = cameras[i].GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) continue;
                camData.renderPostProcessing = postIdx > 0;
                camData.antialiasing = camAa;
                camData.antialiasingQuality = aaIdx >= 4 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            }

            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                Volume vol = volumes[i];
                if (vol == null) continue;
                vol.enabled = postIdx > 0;
                if (postIdx == 0) continue;

                // Usar vol.profile (clona en memoria sin ensuciar el .asset en disco!)
                VolumeProfile runtimeProf = vol.profile;
                if (runtimeProf == null) continue;

                if (runtimeProf.TryGet<Bloom>(out var bloom))
                {
                    bloom.active = postIdx >= 2;
                    if (bloom.intensity.overrideState)
                    {
                        bool isNeon = SceneManager.GetActiveScene().name.Contains("Coliseo");
                        float baseInt = isNeon ? 0.90f : 0.60f;
                        bloom.intensity.value = postIdx == 3 ? baseInt * 1.25f : baseInt;
                    }
                }

                if (runtimeProf.TryGet<Vignette>(out var vig))
                {
                    vig.active = postIdx >= 2;
                }
            }
        }

        private static void ApplySceneLightsAndShadows()
        {
            int shIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyShadows, 3), 0, 4);
            LightShadows targetMode = shIdx == 0
                ? LightShadows.None
                : (shIdx == 1 ? LightShadows.Hard : LightShadows.Soft);

            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null) continue;
                if (l.type == LightType.Directional)
                {
                    l.shadows = targetMode;
                }
                else if (shIdx < 4)
                {
                    l.shadows = LightShadows.None;
                }
            }
        }

        private static void ApplyCartoonOutlinesAndVfxDensity()
        {
            int outIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyOutlines, 2), 0, OutlineWidthValues.Length - 1);
            float outlineW = OutlineWidthValues[outIdx];

            // Actualizar grosor de reborde cartoon en todos los SkinnedMeshRenderers de perros activos (respetando submallas faciales sin reborde!)
            var smrs = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null || smr.sharedMaterial == null) continue;
                if (smr.sharedMaterial.shader == null || smr.sharedMaterial.shader.name != "Perretes/SmashFighter")
                    continue;

                bool isTinyDetail = smr.sharedMesh != null && smr.sharedMesh.bounds.size.magnitude < 0.28f;
                if (isTinyDetail) continue;

                // Usar instancia de material en runtime para no ensuciar Mat_Lola_SmashFighter.mat en disco en el Editor
                Material runtimeMat = Application.isPlaying ? smr.material : smr.sharedMaterial;
                if (runtimeMat.HasProperty("_OutlineWidth"))
                    runtimeMat.SetFloat("_OutlineWidth", outlineW);
            }

            // Densidad VFX, Niebla y Finish Zoom
            int vfxIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyVfxDensity, 2), 0, 2);
            if (vfxIdx == 0)
            {
                RenderSettings.fog = false;
            }
            else
            {
                string sc = SceneManager.GetActiveScene().name;
                if (sc.Contains("MainMenu") || sc.Contains("Coliseo"))
                    RenderSettings.fog = true;
            }

            if (SmashVisualFeelDirector.Instance != null)
            {
                SmashVisualFeelDirector.Instance.EnableFinishZoom = vfxIdx >= 1;
                var emitters = SmashVisualFeelDirector.Instance.GetComponentsInChildren<ParticleSystem>(true);
                int maxP = vfxIdx == 0 ? 72 : (vfxIdx == 1 ? 160 : 280);
                for (int i = 0; i < emitters.Length; i++)
                {
                    var main = emitters[i].main;
                    main.maxParticles = maxP;
                }
            }
        }
    }
}
