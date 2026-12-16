using System;
using System.Collections.Generic;
using Perretes.Combat;
using Perretes.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perretes.UI
{
    /// <summary>
    /// HUD de Combate Hibrido "Super Smash Bros. Ultimate x Street Fighter 6 x Tekken 8" Canino (v2).
    /// 100% basado en Canvas editable (uGUI + TextMeshPro SDF) con:
    ///   - Medallon de Collar de Perro tachonado + mancha de pintura graffiti SF6 + chapa dorada en forma de Hueso.
    ///   - Retrato 2D reactivo de Lola y Dafne (cambia automaticamente a expresion de FURIA / IMPACTO).
    ///   - Barra de vida en paralelogramo inclinado (-12 grados) con muescas 25% y rastro de dano retardado Tekken/SF6.
    ///   - Contador gigante de HP estilo Smash Bros que salta y vibra en cada golpe.
    ///   - Modo "¡FURIA CANINA!" (<= 30% HP) con aura roja pulsante Tekken 8 + humo cartoon Smash Ultimate.
    ///   - 3 Chips tipo sticker urbano ([J] Mordisco, [K] Libro/Escuadras, [L] Curar) con iconos tematicos, barrido de recarga y pop al estar listos.
    ///   - Reloj arcade superior con chapa de hueso + Contador lateral de Combos en graffiti ("X GOLPES! · PERRO CALLEJERO!").
    ///   - Lupa fuera de pantalla enmarcada en un collar de perro con retrato y flecha de huella canina.
    /// </summary>
    public class SmashFighterHUD : MonoBehaviour
    {
        public static SmashFighterHUD Instance { get; private set; }

        private const int MaxSupportedPlayers = 4;
        private const string HudVersionMarkerName = "TopArcadeHeader";

        private static readonly Color[] DefaultSlotColors =
        {
            new Color(0.93f, 0.22f, 0.26f, 1f), // P1 Rojo Callejero
            new Color(0.18f, 0.54f, 0.98f, 1f), // P2 Azul Electrico
            new Color(0.97f, 0.70f, 0.12f, 1f), // P3 Oro Urbano
            new Color(0.14f, 0.82f, 0.46f, 1f)  // P4 Verde Esmeralda
        };

        private static readonly Color ColInk = new Color(0.05f, 0.04f, 0.09f, 1f);
        private static readonly Color ColBrassGold = new Color(0.98f, 0.80f, 0.30f, 1f);
        private static readonly Color ColCardDark = new Color(0.08f, 0.09f, 0.16f, 0.94f);
        private static readonly Color ColRageRed = new Color(1.00f, 0.16f, 0.20f, 1f);

        [Header("Configuracion del HUD Hibrido Smash x SF6 x Tekken (Hasta 4 Jugadores)")]
        public bool AutoDiscoverFighters = true;
        public float RefreshInterval = 0.5f;
        public float DamageTrailSpeed = 0.62f;
        public bool ShowTopControlsHint = true;

        private class FighterCardUI
        {
            public DogHealthAndStatus Target;
            public DogCombatController Combat;
            public RectTransform RootRect;
            public Color SlotAccent;
            public int BoundSlotIndex;

            public UnityEngine.UI.Image SplatterImg;
            public UnityEngine.UI.Image RageAuraImg;
            public UnityEngine.UI.Image PortraitImg;
            public UnityEngine.UI.Image CollarRingImg;
            public UnityEngine.UI.Image PortBadgeImg;
            public TextMeshProUGUI PortBadgeTmp;
            public TextMeshProUGUI BoneNameTmp;
            public UnityEngine.UI.Image[] PawStockImgs = new UnityEngine.UI.Image[3];

            public UnityEngine.UI.Image HealthFill;
            public UnityEngine.UI.Image DamageTrailFill;
            public TextMeshProUGUI BigHpTmp;

            public GameObject HazardStampObj;
            public UnityEngine.UI.Image HazardStampBg;
            public TextMeshProUGUI HazardStampTmp;

            public UnityEngine.UI.Image[] SkillChipBgs = new UnityEngine.UI.Image[3];
            public UnityEngine.UI.Image[] SkillIcons = new UnityEngine.UI.Image[3];
            public UnityEngine.UI.Image[] CooldownFills = new UnityEngine.UI.Image[3];
            public TextMeshProUGUI[] CooldownTimerTmps = new TextMeshProUGUI[3];
            public TextMeshProUGUI[] SkillTitleTmps = new TextMeshProUGUI[3];
            public TextMeshProUGUI[] SkillKeyTmps = new TextMeshProUGUI[3];
            public RectTransform[] SkillChipRects = new RectTransform[3];
            public bool[] WasOnCooldown = new bool[3];
            public float[] ReadyPopTimers = new float[3];

            public float TrailNormalized = 1f;
            public float HitFaceTimer;
            public float HpPopTimer;
            public float ShakeTimer;
            public float ShakeMagnitude = 1f;

            public RectTransform[] DangerSmokePuffs;
            public UnityEngine.UI.Image[] DangerSmokeImages;

            public Action<DogHealthAndStatus, float> DamagedHandler;
            public Action<DogHealthAndStatus, float> HealedHandler;
        }

        private class OffscreenLupaUI
        {
            public GameObject RootObj;
            public RectTransform RootRect;
            public UnityEngine.UI.Image CollarRingImg;
            public UnityEngine.UI.Image PortraitImg;
            public TextMeshProUGUI BadgeTmp;
            public TextMeshProUGUI BoneHpTmp;
            public RectTransform PawArrowRect;
            public UnityEngine.UI.Image PawArrowImg;
        }

        private readonly List<FighterCardUI> cards = new List<FighterCardUI>();
        private readonly OffscreenLupaUI[] lupas = new OffscreenLupaUI[MaxSupportedPlayers];

        private RectTransform cardsRowRect;
        private GameObject controlsHintObj;
        private TextMeshProUGUI matchTimerTmp;
        private float matchElapsedSeconds;

        // Contador lateral de Combos estilo Street Fighter 6 / Tekken 8
        private GameObject comboBannerObj;
        private RectTransform comboBannerRt;
        private UnityEngine.UI.Image comboSplatterImg;
        private UnityEngine.UI.Image comboRibbonImg;
        private TextMeshProUGUI comboHitsTmp;
        private TextMeshProUGUI comboSubDmgTmp;
        private GameObject lastComboAttacker;
        private int currentComboHits;
        private float currentComboDamage;
        private float comboVisibleTimer;
        private float comboPopTimer;

        private float refreshTimer;
        private Camera cachedMainCam;

        private void Awake()
        {
            Instance = this;
            EnsureOrBindCanvasShell();
        }

        [ContextMenu("Construir/Reconstruir Canvas Editable")]
        public void BuildCanvasInEditor()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            BuildCanvasShell();
            BuildEditableCardSlotsInEditor();
        }

        private void BuildEditableCardSlotsInEditor()
        {
            if (cardsRowRect == null) return;
            string[] previewNames = { "LOLA", "DAFNE", "CHOCO", "CHISPA" };
            for (int i = 0; i < MaxSupportedPlayers; i++)
            {
                GameObject slotObj = CreateCardVisualShell($"Card_Slot{i + 1}", i + 1, previewNames[i], DefaultSlotColors[i], isDummy: false);
                slotObj.SetActive(i < 2);
            }
        }

        private void EnsureOrBindCanvasShell()
        {
            Transform existingRow = transform.Find("SmashCardsRow");
            Transform v2Marker = transform.Find(HudVersionMarkerName);

            // Si la escena aun tenia el layout v1 antiguo, actualizarlo automaticamente al nuevo HUD v2!
            if (existingRow != null && v2Marker != null)
            {
                Transform existingCard1 = existingRow.Find("Card_Slot1");
                if (existingCard1 != null && existingCard1.Find("CollarMedallion") != null)
                {
                    cardsRowRect = existingRow.GetComponent<RectTransform>();
                    Transform hintTr = transform.Find("ControlsHint");
                    controlsHintObj = hintTr != null ? hintTr.gameObject : null;
                    if (controlsHintObj == null) CreateControlsHintBanner();

                    matchTimerTmp = FindChildComponent<TextMeshProUGUI>(v2Marker, "TimerText");
                    BindExistingComboBanner();
                    return;
                }
            }

            // Reconstruir en caliente al nuevo diseno v2
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            BuildCanvasShell();
            BuildEditableCardSlotsInEditor();
        }

        private void Start()
        {
            PerretesControlBindings.OnBindingsChanged += RefreshControlsHintText;
            ApplySavedInterfacePrefs();
            RefreshControlsHintText();
            RefreshFighters();
            Canvas.ForceUpdateCanvases();
        }

        private void OnDestroy()
        {
            PerretesControlBindings.OnBindingsChanged -= RefreshControlsHintText;
            UnsubscribeAll();
            if (Instance == this) Instance = null;
        }

        public void ApplySavedInterfacePrefs()
        {
            ShowTopControlsHint = PlayerPrefs.GetInt("Perretes_ShowControls", 1) == 1;
            if (controlsHintObj != null) controlsHintObj.SetActive(ShowTopControlsHint);

            float hudScale = Mathf.Clamp(PlayerPrefs.GetFloat("Perretes_HudScale", 1.0f), 0.75f, 1.25f);
            if (cardsRowRect != null) cardsRowRect.localScale = Vector3.one * hudScale;
        }

        public void RefreshControlsHintText()
        {
            if (controlsHintObj == null) return;
            var tmp = controlsHintObj.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = PerretesControlBindings.GetControlsHintSummary();
            }
        }

        /// <summary>
        /// Notifica un golpe conectado para disparar el contador de combos en graffiti estilo Street Fighter 6 / Tekken 8.
        /// </summary>
        public static void NotifyGlobalCombatHit(GameObject attackerObj, DogHealthAndStatus defender, float damage)
        {
            if (Instance == null || attackerObj == null || damage <= 0.1f) return;
            Instance.RegisterComboHit(attackerObj, damage);
        }

        private void RegisterComboHit(GameObject attackerObj, float damage)
        {
            if (comboVisibleTimer > 0f && lastComboAttacker == attackerObj)
            {
                currentComboHits++;
                currentComboDamage += damage;
            }
            else
            {
                lastComboAttacker = attackerObj;
                currentComboHits = 1;
                currentComboDamage = damage;
            }

            comboVisibleTimer = 2.35f;
            comboPopTimer = 0.22f;

            // Mostrar el cartel a partir de 2 golpes seguidos o si es un golpe fuerte (>= 14 HP)
            if (comboBannerObj != null && (currentComboHits >= 2 || damage >= 14f))
            {
                comboBannerObj.SetActive(true);
                var atkHp = attackerObj.GetComponent<DogHealthAndStatus>();
                int slot = atkHp != null ? Mathf.Clamp(atkHp.PlayerSlotIndex - 1, 0, DefaultSlotColors.Length - 1) : 0;
                Color slotCol = DefaultSlotColors[slot];

                // Colocar a la izquierda para P1/P3 y a la derecha para P2/P4
                bool placeLeft = (slot % 2) == 0;
                if (comboBannerRt != null)
                {
                    comboBannerRt.anchorMin = new Vector2(placeLeft ? 0f : 1f, 0.5f);
                    comboBannerRt.anchorMax = new Vector2(placeLeft ? 0f : 1f, 0.5f);
                    comboBannerRt.pivot = new Vector2(placeLeft ? 0f : 1f, 0.5f);
                    comboBannerRt.anchoredPosition = new Vector2(placeLeft ? 34f : -34f, 118f);
                    comboBannerRt.localRotation = Quaternion.Euler(0f, 0f, placeLeft ? 3.2f : -3.2f);
                }

                if (comboSplatterImg != null)
                    comboSplatterImg.color = new Color(slotCol.r, slotCol.g, slotCol.b, 0.90f);

                string callout = currentComboHits >= 5
                    ? "¡ALFA DE RACHIDIA!"
                    : (currentComboHits >= 3 ? "¡PERRO CALLEJERO!" : "¡BUEN MORDISCO!");

                if (comboHitsTmp != null)
                {
                    comboHitsTmp.text = currentComboHits >= 2
                        ? $"{currentComboHits} GOLPES! · {callout}"
                        : $"¡IMPACTO FUERTE! · {callout}";
                }
                if (comboSubDmgTmp != null)
                {
                    comboSubDmgTmp.text = $"+{Mathf.RoundToInt(currentComboDamage)} DAÑO";
                }
            }
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (udt <= 0f) return;

            // Reloj de combate superior
            matchElapsedSeconds += Time.deltaTime;
            if (matchTimerTmp != null)
            {
                int totalSec = Mathf.Max(0, Mathf.FloorToInt(matchElapsedSeconds));
                int mins = totalSec / 60;
                int secs = totalSec % 60;
                matchTimerTmp.text = $"{mins:00}:{secs:00}";
            }

            if (AutoDiscoverFighters)
            {
                refreshTimer -= udt;
                if (refreshTimer <= 0f)
                {
                    refreshTimer = RefreshInterval;
                    SyncIfFighterCountChanged();
                }
            }

            UpdateCardsVisuals(udt);
            UpdateComboBanner(udt);
            UpdateOffscreenLupas();

            if (controlsHintObj != null && controlsHintObj.activeSelf != ShowTopControlsHint)
            {
                controlsHintObj.SetActive(ShowTopControlsHint);
            }
        }

        // =====================================================================
        // CONSTRUCCION DEL CANVAS EDITABLE (SMASH x SF6 x TEKKEN STREET-DOG)
        // =====================================================================
        private void BuildCanvasShell()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Marcador Superior Central con Chapa de Hueso Dorado (Reloj Arcade)
            BuildTopArcadeBoneHeader();

            // 2. Guia discreta de controles arriba a la izquierda
            CreateControlsHintBanner();

            // 3. Banner lateral de Combos Graffiti (SF6 / Tekken)
            BuildStreetComboBanner();

            // 4. Muelle inferior simetrico para 2 a 4 jugadores (estilo Super Smash Bros.)
            GameObject rowObj = new GameObject("SmashCardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowObj.transform.SetParent(transform, false);

            cardsRowRect = rowObj.GetComponent<RectTransform>();
            cardsRowRect.anchorMin = new Vector2(0.03f, 0f);
            cardsRowRect.anchorMax = new Vector2(0.97f, 0f);
            cardsRowRect.pivot = new Vector2(0.5f, 0f);
            cardsRowRect.anchoredPosition = new Vector2(0f, 18f);
            cardsRowRect.sizeDelta = new Vector2(0f, 184f);

            var layout = rowObj.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.spacing = 20f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        private void BuildTopArcadeBoneHeader()
        {
            GameObject header = new GameObject(HudVersionMarkerName, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            header.transform.SetParent(transform, false);
            var rt = header.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -12f);
            rt.sizeDelta = new Vector2(214f, 64f);

            var boneBg = header.GetComponent<UnityEngine.UI.Image>();
            boneBg.sprite = PerretesSmashHudArt.GetBoneTagSprite();
            boneBg.color = ColBrassGold;
            boneBg.raycastTarget = false;

            GameObject innerPlate = new GameObject("InnerDarkPlate", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            innerPlate.transform.SetParent(header.transform, false);
            var innerRt = innerPlate.GetComponent<RectTransform>();
            innerRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerRt.sizeDelta = new Vector2(126f, 38f);
            var innerImg = innerPlate.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(innerImg, ColCardDark, useSkewedPill: true);
            innerImg.raycastTarget = false;

            matchTimerTmp = CreateHudTMP(header.transform, "TimerText", "00:00", 29f, TextAlignmentOptions.Center, Color.white, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.24f);
            StretchRect(matchTimerTmp.rectTransform, 16f, 4f, 16f, 4f);
        }

        private void CreateControlsHintBanner()
        {
            controlsHintObj = new GameObject("ControlsHint", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            controlsHintObj.transform.SetParent(transform, false);
            var rt = controlsHintObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(20f, -16f);
            rt.sizeDelta = new Vector2(780f, 38f);

            var bg = controlsHintObj.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(bg, new Color(0.07f, 0.08f, 0.14f, 0.88f), useSkewedPill: true);
            bg.raycastTarget = false;

            var tmp = CreateHudTMP(
                controlsHintObj.transform,
                "HintText",
                "MOVER: A/D · DASH: Shift · SALTO x2: Espacio · ATACAR: J · ESPECIAL: K · CURAR: L",
                15f,
                TextAlignmentOptions.MidlineLeft,
                new Color(0.90f, 0.94f, 1.0f, 0.96f),
                PerretesCartoonUIArt.HeaderFont,
                outlineWidth: 0.16f
            );
            StretchRect(tmp.rectTransform, 18f, 2f, 16f, 2f);
        }

        private void BuildStreetComboBanner()
        {
            comboBannerObj = new GameObject("StreetComboBanner", typeof(RectTransform));
            comboBannerObj.transform.SetParent(transform, false);
            comboBannerRt = comboBannerObj.GetComponent<RectTransform>();
            comboBannerRt.anchorMin = new Vector2(0f, 0.5f);
            comboBannerRt.anchorMax = new Vector2(0f, 0.5f);
            comboBannerRt.pivot = new Vector2(0f, 0.5f);
            comboBannerRt.anchoredPosition = new Vector2(34f, 118f);
            comboBannerRt.sizeDelta = new Vector2(390f, 88f);
            comboBannerRt.localRotation = Quaternion.Euler(0f, 0f, 3.2f);

            GameObject splat = new GameObject("ComboSplatter", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            splat.transform.SetParent(comboBannerObj.transform, false);
            var spRt = splat.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 0.5f);
            spRt.anchorMax = new Vector2(0f, 0.5f);
            spRt.anchoredPosition = new Vector2(72f, 4f);
            spRt.sizeDelta = new Vector2(165f, 118f);
            comboSplatterImg = splat.GetComponent<UnityEngine.UI.Image>();
            comboSplatterImg.sprite = PerretesSmashHudArt.GetPaintSplatterSprite();
            comboSplatterImg.color = new Color(0.95f, 0.16f, 0.52f, 0.90f);
            comboSplatterImg.raycastTarget = false;

            GameObject ribbon = new GameObject("MainRibbon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ribbon.transform.SetParent(comboBannerObj.transform, false);
            var rbRt = ribbon.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0f, 1f);
            rbRt.anchorMax = new Vector2(1f, 1f);
            rbRt.pivot = new Vector2(0.5f, 1f);
            rbRt.anchoredPosition = new Vector2(0f, -6f);
            rbRt.sizeDelta = new Vector2(0f, 46f);
            comboRibbonImg = ribbon.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(comboRibbonImg, new Color(0.68f, 0.98f, 0.18f, 0.97f), useSkewedPill: true);
            comboRibbonImg.raycastTarget = false;

            comboHitsTmp = CreateHudTMP(ribbon.transform, "HitsText", "3 GOLPES! · ¡PERRO CALLEJERO!", 23f, TextAlignmentOptions.Center, ColInk, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.0f);
            StretchRect(comboHitsTmp.rectTransform, 14f, 2f, 14f, 2f);

            GameObject subPill = new GameObject("DmgSubPill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            subPill.transform.SetParent(comboBannerObj.transform, false);
            var subRt = subPill.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(0f, 0f);
            subRt.pivot = new Vector2(0f, 0f);
            subRt.anchoredPosition = new Vector2(18f, 4f);
            subRt.sizeDelta = new Vector2(154f, 30f);
            var subImg = subPill.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(subImg, ColCardDark, useSkewedPill: true);
            subImg.raycastTarget = false;

            comboSubDmgTmp = CreateHudTMP(subPill.transform, "DmgText", "+36 DAÑO", 17f, TextAlignmentOptions.Center, ColBrassGold, PerretesCartoonUIArt.HeaderFont, outlineWidth: 0.18f);
            StretchRect(comboSubDmgTmp.rectTransform, 8f, 0f, 8f, 0f);

            comboBannerObj.SetActive(false);
        }

        private void BindExistingComboBanner()
        {
            Transform cb = transform.Find("StreetComboBanner");
            if (cb == null)
            {
                BuildStreetComboBanner();
                return;
            }
            comboBannerObj = cb.gameObject;
            comboBannerRt = cb.GetComponent<RectTransform>();
            comboSplatterImg = FindChildComponent<UnityEngine.UI.Image>(cb, "ComboSplatter");
            Transform rb = cb.Find("MainRibbon");
            comboRibbonImg = rb != null ? rb.GetComponent<UnityEngine.UI.Image>() : null;
            comboHitsTmp = FindChildComponent<TextMeshProUGUI>(rb, "HitsText");
            Transform sub = cb.Find("DmgSubPill");
            comboSubDmgTmp = FindChildComponent<TextMeshProUGUI>(sub, "DmgText");
            comboBannerObj.SetActive(false);
        }

        // =====================================================================
        // TARJETA CANINA INDIVIDUAL: COLLAR + HUESO + BARRA SF6/TEKKEN + SMASH HP
        // =====================================================================
        private GameObject CreateCardVisualShell(string objName, int slotNumber, string displayName, Color accent, bool isDummy)
        {
            GameObject cardObj = new GameObject(objName, typeof(RectTransform), typeof(LayoutElement));
            cardObj.transform.SetParent(cardsRowRect, false);
            var cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(416f, 176f);
            var le = cardObj.GetComponent<LayoutElement>();
            le.preferredWidth = 416f;
            le.preferredHeight = 176f;
            le.minWidth = 360f;
            le.flexibleWidth = 0f;

            // 1. Mancha de pintura Graffiti SF6 detras del medallon
            GameObject splatObj = new GameObject("GraffitiSplatter", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            splatObj.transform.SetParent(cardObj.transform, false);
            var splatRt = splatObj.GetComponent<RectTransform>();
            splatRt.anchorMin = new Vector2(0f, 0.5f);
            splatRt.anchorMax = new Vector2(0f, 0.5f);
            splatRt.anchoredPosition = new Vector2(76f, 10f);
            splatRt.sizeDelta = new Vector2(174f, 146f);
            var splatImg = splatObj.GetComponent<UnityEngine.UI.Image>();
            splatImg.sprite = PerretesSmashHudArt.GetPaintSplatterSprite();
            splatImg.color = new Color(accent.r, accent.g, accent.b, 0.88f);
            splatImg.raycastTarget = false;

            // 2. Aura Roja Ardiente (Modo FURIA CANINA Tekken 8 cuando HP <= 30%)
            GameObject rageObj = new GameObject("RageFireAura", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rageObj.transform.SetParent(cardObj.transform, false);
            var rageRt = rageObj.GetComponent<RectTransform>();
            rageRt.anchorMin = new Vector2(0f, 0.5f);
            rageRt.anchorMax = new Vector2(1f, 0.5f);
            rageRt.anchoredPosition = new Vector2(6f, 18f);
            rageRt.sizeDelta = new Vector2(-12f, 92f);
            var rageImg = rageObj.GetComponent<UnityEngine.UI.Image>();
            rageImg.sprite = PerretesSmashHudArt.GetSkewedBarFillSprite();
            rageImg.color = new Color(1f, 0.14f, 0.16f, 0f);
            rageImg.raycastTarget = false;

            // 3. Barra de Vida en Paralelogramo Inclinado (-12 grados estilo SF6 / Tekken 8)
            GameObject barFrameObj = new GameObject("SkewedHealthBar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            barFrameObj.transform.SetParent(cardObj.transform, false);
            var barRt = barFrameObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 1f);
            barRt.anchoredPosition = new Vector2(118f, -40f);
            barRt.sizeDelta = new Vector2(292f, 44f);
            var barFrameImg = barFrameObj.GetComponent<UnityEngine.UI.Image>();
            barFrameImg.sprite = PerretesSmashHudArt.GetSkewedBarFrameSprite();
            barFrameImg.color = Color.white;
            barFrameImg.raycastTarget = false;

            GameObject innerFillArea = new GameObject("FillArea", typeof(RectTransform));
            innerFillArea.transform.SetParent(barFrameObj.transform, false);
            StretchRect(innerFillArea.GetComponent<RectTransform>(), 7f, 6f, 7f, 6f);

            CreateSkewedFill(innerFillArea.transform, "DamageTrail", new Color(1.00f, 0.80f, 0.24f, 0.96f));
            CreateSkewedFill(innerFillArea.transform, "HealthFill", new Color(0.18f, 0.88f, 0.46f, 1.00f));

            // 4. Contador HP Gigante Estilo Super Smash Bros (solapado arriba a la derecha de la barra)
            var bigHp = CreateHudTMP(cardObj.transform, "BigSmashHp", "100<size=58%>HP</size>", 44f, TextAlignmentOptions.BottomRight, Color.white, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.28f);
            var hpRt = bigHp.rectTransform;
            hpRt.anchorMin = new Vector2(1f, 1f);
            hpRt.anchorMax = new Vector2(1f, 1f);
            hpRt.pivot = new Vector2(1f, 1f);
            hpRt.anchoredPosition = new Vector2(-10f, -2f);
            hpRt.sizeDelta = new Vector2(175f, 52f);
            hpRt.localRotation = Quaternion.Euler(0f, 0f, -4.2f);

            // 5. Cinta Rayada de Alerta / Estado (¡FURIA CANINA! / DORMIDO Zzz / K.O.!)
            GameObject stampObj = new GameObject("HazardStatusStamp", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            stampObj.transform.SetParent(cardObj.transform, false);
            var stampRt = stampObj.GetComponent<RectTransform>();
            stampRt.anchorMin = new Vector2(0f, 1f);
            stampRt.anchorMax = new Vector2(0f, 1f);
            stampRt.pivot = new Vector2(0f, 1f);
            stampRt.anchoredPosition = new Vector2(130f, -8f);
            stampRt.sizeDelta = new Vector2(178f, 30f);
            stampRt.localRotation = Quaternion.Euler(0f, 0f, 2.2f);
            var stampBg = stampObj.GetComponent<UnityEngine.UI.Image>();
            stampBg.sprite = PerretesSmashHudArt.GetHazardRibbonSprite();
            stampBg.color = ColRageRed;
            stampBg.raycastTarget = false;

            var stampTmp = CreateHudTMP(stampObj.transform, "StampText", "¡FURIA CANINA!", 16.5f, TextAlignmentOptions.Center, Color.white, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.24f);
            StretchRect(stampTmp.rectTransform, 10f, 2f, 10f, 2f);
            stampObj.SetActive(false);

            // 6. 3 Chips Cuadrados de Habilidad tipo Sticker Callejero ([J] MORDISCO | [K] LIBRO/ESCUADRAS | [L] CURAR)
            string[] keys =
            {
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(slotNumber == 2 ? 2 : 1, DogControlAction.BasicAttack)),
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(slotNumber == 2 ? 2 : 1, DogControlAction.Special)),
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(slotNumber == 2 ? 2 : 1, DogControlAction.Heal))
            };
            bool isDafneCard = displayName.ToLowerInvariant().Contains("dafne") || displayName.ToLowerInvariant().Contains("chispa");
            string[] defaultSkillTitles = { "MORDISCO", isDafneCard ? "ESCUADRAS" : "LIBRO ZZZ", "CURAR +HP" };
            int[] iconIndices = { 0, isDafneCard ? 2 : 1, 3 };
            Color[] chipAccents =
            {
                new Color(1.00f, 0.72f, 0.18f, 1f),
                isDafneCard ? new Color(0.16f, 0.92f, 0.48f, 1f) : new Color(0.76f, 0.46f, 1.00f, 1f),
                new Color(0.18f, 0.90f, 0.52f, 1f)
            };

            for (int s = 0; s < 3; s++)
            {
                GameObject chipObj = new GameObject($"SkillPill_{s}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                chipObj.transform.SetParent(cardObj.transform, false);
                var cRt = chipObj.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0f, 0f);
                cRt.anchorMax = new Vector2(0f, 0f);
                cRt.pivot = new Vector2(0f, 0f);
                cRt.anchoredPosition = new Vector2(132f + s * 94f, 10f);
                cRt.sizeDelta = new Vector2(86f, 74f);
                cRt.localRotation = Quaternion.Euler(0f, 0f, -2.5f);

                var chipBg = chipObj.GetComponent<UnityEngine.UI.Image>();
                PerretesCartoonUIArt.ApplyComicImage(chipBg, new Color(0.11f, 0.13f, 0.22f, 0.96f));
                chipBg.raycastTarget = false;

                // Icono vectorial central de la habilidad
                GameObject iconGo = new GameObject("SkillIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                iconGo.transform.SetParent(chipObj.transform, false);
                var icRt = iconGo.GetComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0.5f, 0.5f);
                icRt.anchorMax = new Vector2(0.5f, 0.5f);
                icRt.anchoredPosition = new Vector2(2f, 6f);
                icRt.sizeDelta = new Vector2(36f, 36f);
                var icImg = iconGo.GetComponent<UnityEngine.UI.Image>();
                icImg.sprite = PerretesSmashHudArt.GetSkillIconSprite(iconIndices[s]);
                icImg.color = chipAccents[s];
                icImg.raycastTarget = false;

                // Nombre corto debajo del icono
                var titleTmp = CreateHudTMP(chipObj.transform, "SkillTitle", defaultSkillTitles[s], 12.5f, TextAlignmentOptions.Bottom, Color.white, PerretesCartoonUIArt.HeaderFont, outlineWidth: 0.20f);
                var tRt = titleTmp.rectTransform;
                tRt.anchorMin = new Vector2(0f, 0f);
                tRt.anchorMax = new Vector2(1f, 0f);
                tRt.pivot = new Vector2(0.5f, 0f);
                tRt.anchoredPosition = new Vector2(0f, 5f);
                tRt.sizeDelta = new Vector2(-6f, 18f);

                // Cortina oscura de enfriamiento (crece verticalmente de abajo arriba)
                GameObject cdObj = new GameObject("CooldownFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                cdObj.transform.SetParent(chipObj.transform, false);
                var cdRt = cdObj.GetComponent<RectTransform>();
                cdRt.anchorMin = Vector2.zero;
                cdRt.anchorMax = new Vector2(1f, 0f);
                cdRt.offsetMin = new Vector2(3f, 3f);
                cdRt.offsetMax = new Vector2(-3f, -3f);
                var cdImg = cdObj.GetComponent<UnityEngine.UI.Image>();
                cdImg.color = new Color(0.03f, 0.04f, 0.08f, 0.82f);
                cdImg.raycastTarget = false;

                // Segundos restantes en el centro cuando esta recargando ("1.8s")
                var timerTmp = CreateHudTMP(chipObj.transform, "CooldownTimer", "", 19f, TextAlignmentOptions.Center, ColBrassGold, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.24f);
                StretchRect(timerTmp.rectTransform, 4f, 14f, 4f, 4f);

                // Tecla arriba a la izquierda ([J], [K], [L])
                GameObject keyCap = new GameObject("KeyBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                keyCap.transform.SetParent(chipObj.transform, false);
                var kRt = keyCap.GetComponent<RectTransform>();
                kRt.anchorMin = new Vector2(0f, 1f);
                kRt.anchorMax = new Vector2(0f, 1f);
                kRt.pivot = new Vector2(0f, 1f);
                kRt.anchoredPosition = new Vector2(-3f, 3f);
                kRt.sizeDelta = new Vector2(28f, 22f);
                var kBg = keyCap.GetComponent<UnityEngine.UI.Image>();
                PerretesCartoonUIArt.ApplyComicImage(kBg, chipAccents[s]);
                kBg.raycastTarget = false;

                var kTmp = CreateHudTMP(keyCap.transform, "KeyTxt", keys[s], 13f, TextAlignmentOptions.Center, ColInk, PerretesCartoonUIArt.HeaderFont, outlineWidth: 0f);
                StretchRect(kTmp.rectTransform, 2f, 0f, 2f, 0f);
            }

            // 7. MEDALLON DE COLLAR CANINO + RETRATO REACTIVO + CHAPA DE HUESO (delante a la izquierda para solapar con estilo!)
            GameObject collarRoot = new GameObject("CollarMedallion", typeof(RectTransform));
            collarRoot.transform.SetParent(cardObj.transform, false);
            var colRt = collarRoot.GetComponent<RectTransform>();
            colRt.anchorMin = new Vector2(0f, 1f);
            colRt.anchorMax = new Vector2(0f, 1f);
            colRt.pivot = new Vector2(0.5f, 0.5f);
            colRt.anchoredPosition = new Vector2(68f, -72f);
            colRt.sizeDelta = new Vector2(124f, 124f);

            GameObject darkDisc = new GameObject("PortraitBackDisc", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            darkDisc.transform.SetParent(collarRoot.transform, false);
            var ddRt = darkDisc.GetComponent<RectTransform>();
            ddRt.anchorMin = new Vector2(0.5f, 0.5f);
            ddRt.anchorMax = new Vector2(0.5f, 0.5f);
            ddRt.sizeDelta = new Vector2(102f, 102f);
            var ddImg = darkDisc.GetComponent<UnityEngine.UI.Image>();
            ddImg.sprite = PerretesSmashHudArt.GetCircleFillSprite();
            ddImg.color = new Color(0.08f, 0.09f, 0.15f, 1f);
            ddImg.raycastTarget = false;

            GameObject portObj = new GameObject("DogPortrait", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            portObj.transform.SetParent(collarRoot.transform, false);
            var pObjRt = portObj.GetComponent<RectTransform>();
            pObjRt.anchorMin = new Vector2(0.5f, 0.5f);
            pObjRt.anchorMax = new Vector2(0.5f, 0.5f);
            pObjRt.sizeDelta = new Vector2(98f, 98f);
            var portImg = portObj.GetComponent<UnityEngine.UI.Image>();
            portImg.sprite = PerretesSmashHudArt.GetPortraitSprite(displayName, rageOrHit: false);
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            GameObject ringObj = new GameObject("StuddedCollarRing", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ringObj.transform.SetParent(collarRoot.transform, false);
            StretchRect(ringObj.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var ringImg = ringObj.GetComponent<UnityEngine.UI.Image>();
            ringImg.sprite = PerretesSmashHudArt.GetCollarMedallionSprite();
            ringImg.color = accent;
            ringImg.raycastTarget = false;

            // Sticker P1 / P2 / CPU arriba a la izquierda del collar
            GameObject pBadge = new GameObject("PortSticker", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            pBadge.transform.SetParent(collarRoot.transform, false);
            var pbRt = pBadge.GetComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(0f, 1f);
            pbRt.anchorMax = new Vector2(0f, 1f);
            pbRt.pivot = new Vector2(0f, 1f);
            pbRt.anchoredPosition = new Vector2(-6f, 6f);
            pbRt.sizeDelta = new Vector2(isDummy ? 62f : 48f, 28f);
            pbRt.localRotation = Quaternion.Euler(0f, 0f, 8f);
            var pbImg = pBadge.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(pbImg, accent, useSkewedPill: true);
            pbImg.raycastTarget = false;

            var pbTmp = CreateHudTMP(pBadge.transform, "PortTxt", isDummy ? "CPU" : $"P{slotNumber}", 18f, TextAlignmentOptions.Center, Color.white, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.24f);
            StretchRect(pbTmp.rectTransform, 3f, 0f, 3f, 0f);

            // Chapa metalica dorada en forma de Hueso colgando debajo del collar con el nombre del perro!
            GameObject boneObj = new GameObject("BrassBoneTag", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            boneObj.transform.SetParent(collarRoot.transform, false);
            var bnRt = boneObj.GetComponent<RectTransform>();
            bnRt.anchorMin = new Vector2(0.5f, 0f);
            bnRt.anchorMax = new Vector2(0.5f, 0f);
            bnRt.pivot = new Vector2(0.5f, 0.5f);
            bnRt.anchoredPosition = new Vector2(0f, -6f);
            bnRt.sizeDelta = new Vector2(112f, 38f);
            bnRt.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            var bnImg = boneObj.GetComponent<UnityEngine.UI.Image>();
            bnImg.sprite = PerretesSmashHudArt.GetBoneTagSprite();
            bnImg.color = ColBrassGold;
            bnImg.raycastTarget = false;

            var bnTmp = CreateHudTMP(boneObj.transform, "BoneNameTxt", displayName.ToUpperInvariant(), 18.5f, TextAlignmentOptions.Center, ColInk, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0f);
            StretchRect(bnTmp.rectTransform, 14f, 3f, 14f, 3f);

            // 8. 3 Huellas Doradas de Stock debajo de la chapa de hueso
            GameObject pawsRow = new GameObject("PawStocksRow", typeof(RectTransform));
            pawsRow.transform.SetParent(cardObj.transform, false);
            var pwRowRt = pawsRow.GetComponent<RectTransform>();
            pwRowRt.anchorMin = new Vector2(0f, 0f);
            pwRowRt.anchorMax = new Vector2(0f, 0f);
            pwRowRt.pivot = new Vector2(0.5f, 0f);
            pwRowRt.anchoredPosition = new Vector2(68f, 6f);
            pwRowRt.sizeDelta = new Vector2(96f, 24f);

            for (int p = 0; p < 3; p++)
            {
                GameObject pawGo = new GameObject($"Paw_{p}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                pawGo.transform.SetParent(pawsRow.transform, false);
                var pwRt = pawGo.GetComponent<RectTransform>();
                pwRt.anchorMin = new Vector2(0.5f, 0.5f);
                pwRt.anchorMax = new Vector2(0.5f, 0.5f);
                pwRt.anchoredPosition = new Vector2((p - 1) * 28f, 0f);
                pwRt.sizeDelta = new Vector2(23f, 23f);
                var pwImg = pawGo.GetComponent<UnityEngine.UI.Image>();
                pwImg.sprite = PerretesSmashHudArt.GetPawPrintSprite();
                pwImg.color = ColBrassGold;
                pwImg.raycastTarget = false;
            }

            return cardObj;
        }

        private FighterCardUI BindExistingFighterCard(GameObject cardObj, DogHealthAndStatus target, int visualIndex)
        {
            Color accent = DefaultSlotColors[Mathf.Clamp(target.PlayerSlotIndex - 1, 0, DefaultSlotColors.Length - 1)];

            var card = new FighterCardUI
            {
                Target = target,
                Combat = target.GetComponent<DogCombatController>(),
                RootRect = cardObj.GetComponent<RectTransform>(),
                SlotAccent = accent,
                BoundSlotIndex = target.PlayerSlotIndex,
                TrailNormalized = target.HealthNormalized
            };

            card.SplatterImg = FindChildComponent<UnityEngine.UI.Image>(cardObj.transform, "GraffitiSplatter");
            if (card.SplatterImg != null) card.SplatterImg.color = new Color(accent.r, accent.g, accent.b, 0.88f);

            card.RageAuraImg = FindChildComponent<UnityEngine.UI.Image>(cardObj.transform, "RageFireAura");

            Transform collarTr = cardObj.transform.Find("CollarMedallion");
            if (collarTr != null)
            {
                card.PortraitImg = FindChildComponent<UnityEngine.UI.Image>(collarTr, "DogPortrait");
                card.CollarRingImg = FindChildComponent<UnityEngine.UI.Image>(collarTr, "StuddedCollarRing");
                if (card.CollarRingImg != null) card.CollarRingImg.color = accent;

                Transform portSticker = collarTr.Find("PortSticker");
                if (portSticker != null)
                {
                    card.PortBadgeImg = portSticker.GetComponent<UnityEngine.UI.Image>();
                    if (card.PortBadgeImg != null) card.PortBadgeImg.color = accent;
                    card.PortBadgeTmp = FindChildComponent<TextMeshProUGUI>(portSticker, "PortTxt");
                    if (card.PortBadgeTmp != null)
                        card.PortBadgeTmp.text = target.IsTrainingDummy ? "CPU" : $"P{target.PlayerSlotIndex}";
                }

                Transform boneTr = collarTr.Find("BrassBoneTag");
                if (boneTr != null)
                {
                    card.BoneNameTmp = FindChildComponent<TextMeshProUGUI>(boneTr, "BoneNameTxt");
                    if (card.BoneNameTmp != null)
                        card.BoneNameTmp.text = target.DisplayName.ToUpperInvariant();
                }
            }

            if (card.PortraitImg != null)
            {
                card.PortraitImg.sprite = PerretesSmashHudArt.GetPortraitSprite(target.DisplayName, rageOrHit: false);
            }

            Transform pawsTr = cardObj.transform.Find("PawStocksRow");
            if (pawsTr != null)
            {
                for (int p = 0; p < 3; p++)
                    card.PawStockImgs[p] = FindChildComponent<UnityEngine.UI.Image>(pawsTr, $"Paw_{p}");
            }

            Transform barTr = cardObj.transform.Find("SkewedHealthBar/FillArea");
            if (barTr != null)
            {
                card.DamageTrailFill = FindChildComponent<UnityEngine.UI.Image>(barTr, "DamageTrail");
                card.HealthFill = FindChildComponent<UnityEngine.UI.Image>(barTr, "HealthFill");
            }

            card.BigHpTmp = FindChildComponent<TextMeshProUGUI>(cardObj.transform, "BigSmashHp");

            Transform stampTr = cardObj.transform.Find("HazardStatusStamp");
            if (stampTr != null)
            {
                card.HazardStampObj = stampTr.gameObject;
                card.HazardStampBg = stampTr.GetComponent<UnityEngine.UI.Image>();
                card.HazardStampTmp = FindChildComponent<TextMeshProUGUI>(stampTr, "StampText");
                card.HazardStampObj.SetActive(false);
            }

            // Enlazar los 3 chips de habilidad con el perfil real del perro
            int bindPlayer = target.PlayerSlotIndex == 2 ? 2 : 1;
            string[] keys =
            {
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(bindPlayer, DogControlAction.BasicAttack)),
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(bindPlayer, DogControlAction.Special)),
                PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(bindPlayer, DogControlAction.Heal))
            };
            bool isDafne = target.DisplayName.ToLowerInvariant().Contains("dafne") || target.gameObject.name.ToLowerInvariant().Contains("dafne");
            string[] fallbackNames = { "MORDISCO", isDafne ? "ESCUADRAS" : "LIBRO ZZZ", "CURAR" };

            for (int s = 0; s < 3; s++)
            {
                Transform chipTr = cardObj.transform.Find($"SkillPill_{s}");
                if (chipTr == null) continue;

                card.SkillChipRects[s] = chipTr.GetComponent<RectTransform>();
                card.SkillChipBgs[s] = chipTr.GetComponent<UnityEngine.UI.Image>();
                card.SkillIcons[s] = FindChildComponent<UnityEngine.UI.Image>(chipTr, "SkillIcon");
                card.CooldownFills[s] = FindChildComponent<UnityEngine.UI.Image>(chipTr, "CooldownFill");
                card.CooldownTimerTmps[s] = FindChildComponent<TextMeshProUGUI>(chipTr, "CooldownTimer");
                card.SkillTitleTmps[s] = FindChildComponent<TextMeshProUGUI>(chipTr, "SkillTitle");
                card.SkillKeyTmps[s] = FindChildComponent<TextMeshProUGUI>(chipTr, "KeyBadge/KeyTxt");

                if (card.SkillKeyTmps[s] != null)
                    card.SkillKeyTmps[s].text = target.IsTrainingDummy ? "-" : keys[s];

                DogAbilitySO ab = card.Combat != null ? card.Combat.GetAbility((DogAbilitySlot)s) : null;
                if (card.SkillTitleTmps[s] != null)
                {
                    string shortTitle = ab != null && !string.IsNullOrEmpty(ab.AbilityName)
                        ? ShortenSkillTitle(ab.AbilityName)
                        : fallbackNames[s];
                    card.SkillTitleTmps[s].text = shortTitle;
                }

                if (card.SkillIcons[s] != null)
                {
                    int iconIdx = s == 0 ? 0 : (s == 2 ? 3 : (isDafne || (ab != null && ab.EffectType == DogAbilityEffectType.Projectile) ? 2 : 1));
                    card.SkillIcons[s].sprite = PerretesSmashHudArt.GetSkillIconSprite(iconIdx);
                    card.SkillIcons[s].color = s == 0
                        ? new Color(1f, 0.74f, 0.20f, 1f)
                        : (s == 2 ? new Color(0.18f, 0.92f, 0.54f, 1f) : (iconIdx == 2 ? new Color(0.16f, 0.94f, 0.48f, 1f) : new Color(0.82f, 0.54f, 1f, 1f)));
                }
            }

            card.DamagedHandler = (who, dmg) =>
            {
                card.HitFaceTimer = 0.52f;
                card.HpPopTimer = 0.24f;
                card.ShakeMagnitude = Mathf.Clamp(0.85f + dmg * 0.085f, 0.95f, 2.5f);
                card.ShakeTimer = Mathf.Clamp(0.20f + dmg * 0.008f, 0.22f, 0.40f);
            };
            card.HealedHandler = (who, heal) =>
            {
                card.HpPopTimer = 0.22f;
            };
            target.OnDamaged += card.DamagedHandler;
            target.OnHealed += card.HealedHandler;

            EnsureCardDangerSmokeWidgets(card);
            return card;
        }

        private static string ShortenSkillTitle(string raw)
        {
            string up = raw.Trim().ToUpperInvariant();
            if (up.Length <= 10) return up;
            int space = up.IndexOf(' ');
            if (space > 2 && space <= 10) return up.Substring(0, space);
            return up.Substring(0, 9) + ".";
        }

        private void SyncIfFighterCountChanged()
        {
            var found = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            int targetCount = Mathf.Min(found.Length, MaxSupportedPlayers);

            bool needsRebuild = targetCount != cards.Count;
            if (!needsRebuild)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i].Target == null || cards[i].Target.PlayerSlotIndex != cards[i].BoundSlotIndex)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }
            if (needsRebuild) RefreshFighters();
        }

        public void RefreshFighters()
        {
            UnsubscribeAll();
            cards.Clear();

            var found = new List<DogHealthAndStatus>(FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None));
            found.Sort((a, b) => a.PlayerSlotIndex.CompareTo(b.PlayerSlotIndex));
            int count = Mathf.Min(found.Count, MaxSupportedPlayers);

            bool hasEditableSlots = cardsRowRect != null && cardsRowRect.Find("Card_Slot1") != null;
            if (hasEditableSlots)
            {
                for (int i = 0; i < MaxSupportedPlayers; i++)
                {
                    Transform slotTr = cardsRowRect.Find($"Card_Slot{i + 1}");
                    if (slotTr == null) continue;

                    if (i < count)
                    {
                        slotTr.gameObject.SetActive(true);
                        FighterCardUI bound = BindExistingFighterCard(slotTr.gameObject, found[i], i);
                        if (bound != null) cards.Add(bound);
                    }
                    else
                    {
                        slotTr.gameObject.SetActive(false);
                    }
                }
                ForceRebuildCardsLayout();
                return;
            }

            if (cardsRowRect != null)
            {
                for (int i = cardsRowRect.childCount - 1; i >= 0; i--)
                    Destroy(cardsRowRect.GetChild(i).gameObject);
            }

            for (int i = 0; i < count; i++)
            {
                Color acc = DefaultSlotColors[Mathf.Clamp(found[i].PlayerSlotIndex - 1, 0, DefaultSlotColors.Length - 1)];
                GameObject cardObj = CreateCardVisualShell($"Card_Slot{i + 1}", found[i].PlayerSlotIndex, found[i].DisplayName, acc, found[i].IsTrainingDummy);
                FighterCardUI card = BindExistingFighterCard(cardObj, found[i], i);
                if (card != null) cards.Add(card);
            }
            ForceRebuildCardsLayout();
        }

        private void ForceRebuildCardsLayout()
        {
            if (cardsRowRect == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardsRowRect);
            Canvas.ForceUpdateCanvases();
        }

        // =====================================================================
        // ACTUALIZACION EN VIVO DE BARRAS, FURIA TEKKEN, RETRATOS Y COOLDOWNS
        // =====================================================================
        private void UpdateCardsVisuals(float udt)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                FighterCardUI c = cards[i];
                if (c.Target == null) continue;

                float hpNorm = c.Target.HealthNormalized;
                bool isRageCritical = hpNorm <= 0.30f && !c.Target.IsKO;

                // 1. Retrato reactivo (cambia a cara FURIOSA cuando esta en peligro critico o recibe un golpe!)
                if (c.HitFaceTimer > 0f) c.HitFaceTimer = Mathf.Max(0f, c.HitFaceTimer - udt);
                if (c.PortraitImg != null)
                {
                    bool showRageFace = isRageCritical || c.HitFaceTimer > 0f || c.Target.IsKO;
                    Sprite desiredPortrait = PerretesSmashHudArt.GetPortraitSprite(c.Target.DisplayName, showRageFace);
                    if (desiredPortrait != null && c.PortraitImg.sprite != desiredPortrait)
                        c.PortraitImg.sprite = desiredPortrait;
                    c.PortraitImg.color = c.Target.IsKO ? new Color(0.45f, 0.45f, 0.52f, 1f) : Color.white;
                }

                // 2. Barra de vida inclinada + rastro de dano retardado (SF6 / Tekken 8)
                if (c.HealthFill != null)
                {
                    c.HealthFill.rectTransform.anchorMax = new Vector2(hpNorm, 1f);
                    var insulin = c.Target.GetComponent<SuneoInsulinSpecialAbility>();
                    if (insulin != null && insulin.IsBoosted)
                        c.HealthFill.color = Perretes.VFX.SuneoBoostAura.Yellow;
                    else if (hpNorm > 0.5f)
                        c.HealthFill.color = Color.Lerp(new Color(0.98f, 0.78f, 0.16f), new Color(0.16f, 0.90f, 0.46f), (hpNorm - 0.5f) * 2f);
                    else
                        c.HealthFill.color = Color.Lerp(ColRageRed, new Color(0.98f, 0.78f, 0.16f), hpNorm * 2f);
                }

                if (c.TrailNormalized > hpNorm)
                    c.TrailNormalized = Mathf.MoveTowards(c.TrailNormalized, hpNorm, udt * DamageTrailSpeed);
                else
                    c.TrailNormalized = hpNorm;

                if (c.DamageTrailFill != null)
                    c.DamageTrailFill.rectTransform.anchorMax = new Vector2(c.TrailNormalized, 1f);

                // 3. Aura Roja Ardiente Tekken 8 en Modo Furia Canina
                if (c.RageAuraImg != null)
                {
                    if (isRageCritical)
                    {
                        float ragePulse = 0.42f + 0.35f * Mathf.Sin(Time.unscaledTime * 11f);
                        c.RageAuraImg.color = new Color(1.0f, 0.15f, 0.18f, ragePulse);
                    }
                    else
                    {
                        c.RageAuraImg.color = new Color(1f, 0.15f, 0.18f, 0f);
                    }
                }

                // 4. Contador HP Gigante estilo Super Smash Bros con Pop de impacto
                if (c.HpPopTimer > 0f) c.HpPopTimer = Mathf.Max(0f, c.HpPopTimer - udt);
                if (c.BigHpTmp != null)
                {
                    int hpInt = Mathf.CeilToInt(c.Target.CurrentHealth);
                    c.BigHpTmp.text = $"{hpInt}<size=55%>HP</size>";

                    float popScale = 1f + (c.HpPopTimer / 0.24f) * 0.32f;
                    c.BigHpTmp.rectTransform.localScale = Vector3.one * popScale;

                    if (isRageCritical)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
                        c.BigHpTmp.color = Color.Lerp(new Color(1f, 0.20f, 0.22f, 1f), new Color(1f, 0.80f, 0.24f, 1f), p);
                    }
                    else if (hpNorm <= 0.60f)
                    {
                        c.BigHpTmp.color = new Color(1f, 0.88f, 0.32f, 1f);
                    }
                    else
                    {
                        c.BigHpTmp.color = Color.white;
                    }
                }

                // 5. Huellas Doradas (se iluminan segun tercios de vida / KO)
                for (int p = 0; p < 3; p++)
                {
                    if (c.PawStockImgs[p] == null) continue;
                    bool lit = !c.Target.IsKO && hpNorm > (p * 0.33f);
                    c.PawStockImgs[p].color = lit ? ColBrassGold : new Color(0.24f, 0.26f, 0.36f, 0.65f);
                }

                // 6. Sello Rayado de Estado (K.O. / DORMIDO Zzz / ATURDIDO / ¡FURIA CANINA!)
                if (c.HazardStampObj != null && c.HazardStampBg != null && c.HazardStampTmp != null)
                {
                    if (c.Target.IsKO)
                    {
                        c.HazardStampObj.SetActive(true);
                        c.HazardStampBg.color = new Color(0.88f, 0.12f, 0.18f, 0.98f);
                        c.HazardStampTmp.text = c.Target.IsTrainingDummy ? "K.O. · REINICIANDO" : "¡K.O. CANINO!";
                    }
                    else if (c.Target.ActiveStatus != DogStatusType.None)
                    {
                        c.HazardStampObj.SetActive(true);
                        bool sleep = c.Target.ActiveStatus == DogStatusType.Sleep;
                        c.HazardStampBg.color = sleep
                            ? new Color(0.52f, 0.22f, 0.95f, 0.97f)
                            : new Color(0.95f, 0.58f, 0.10f, 0.97f);
                        string stLabel = sleep ? "DORMIDO Zzz" : "ATURDIDO";
                        c.HazardStampTmp.text = $"{stLabel} {c.Target.StatusRemainingTime:F1}s";
                    }
                    else if (c.Target.IsInvisible)
                    {
                        c.HazardStampObj.SetActive(true);
                        c.HazardStampBg.color = new Color(0.08f, 0.78f, 0.96f, 0.96f);
                        c.HazardStampTmp.text = $"INVISIBLE {c.Target.InvisibilityRemainingTime:F1}s";
                    }
                    else if (isRageCritical)
                    {
                        c.HazardStampObj.SetActive(true);
                        c.HazardStampBg.color = new Color(0.96f, 0.18f, 0.16f, 0.96f);
                        c.HazardStampTmp.text = "¡FURIA CANINA!";
                    }
                    else
                    {
                        c.HazardStampObj.SetActive(false);
                    }
                }

                // 7. Chips de Habilidad con cuenta atras en segundos y Pop al terminar de cargar!
                if (c.Combat != null)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        var slot = (DogAbilitySlot)s;
                        var ability = c.Combat.GetAbility(slot);
                        bool hasAbility = ability != null;
                        var chip = c.SkillChipRects[s];
                        if (chip != null && chip.gameObject.activeSelf != hasAbility)
                            chip.gameObject.SetActive(hasAbility);
                        if (!hasAbility) continue;

                        float cdNorm = c.Combat.GetCooldownNormalized((DogAbilitySlot)s);
                        float cdRem = c.Combat.GetCooldownRemaining((DogAbilitySlot)s);
                        bool onCd = cdRem > 0.04f;
                        if (ability.MaxCharges > 0)
                        {
                            int count = c.Combat.GetAvailableCharges(slot);
                            cdRem = c.Combat.GetNextChargeRemaining(slot);
                            onCd = count == 0 && cdRem > 0f;
                            cdNorm = onCd ? Mathf.Clamp01(cdRem / ability.ChargeRechargeSeconds) : 0f;
                            if (c.SkillTitleTmps[s] != null)
                                c.SkillTitleTmps[s].text = $"{ShortenSkillTitle(ability.AbilityName)} {count}/{ability.MaxCharges}";
                        }

                        float lockRemaining = c.Target.AbilityLockRemaining;
                        if (lockRemaining > 0f)
                        {
                            onCd = true;
                            cdNorm = 1f;
                        }

                        if (c.WasOnCooldown[s] && !onCd)
                        {
                            c.ReadyPopTimers[s] = 0.22f;
                        }
                        c.WasOnCooldown[s] = onCd;

                        if (c.CooldownFills[s] != null)
                            c.CooldownFills[s].rectTransform.anchorMax = new Vector2(1f, cdNorm);

                        if (c.CooldownTimerTmps[s] != null)
                            c.CooldownTimerTmps[s].text = lockRemaining > 0f ? $"BLOQ. {Mathf.CeilToInt(lockRemaining)}" :
                                (cdRem > 0.04f ? $"{cdRem:F1}s" : "");

                        if (c.SkillIcons[s] != null)
                        {
                            Color ic = c.SkillIcons[s].color;
                            bool showRechargeTimer = ability.MaxCharges > 0 && cdRem > 0.04f;
                            ic.a = showRechargeTimer ? 0f : (onCd ? 0.32f : 1f);
                            c.SkillIcons[s].color = ic;
                        }

                        if (c.ReadyPopTimers[s] > 0f)
                        {
                            c.ReadyPopTimers[s] = Mathf.Max(0f, c.ReadyPopTimers[s] - udt);
                            float pop = 1f + (c.ReadyPopTimers[s] / 0.22f) * 0.22f;
                            if (c.SkillChipRects[s] != null) c.SkillChipRects[s].localScale = Vector3.one * pop;
                        }
                        else if (c.SkillChipRects[s] != null)
                        {
                            c.SkillChipRects[s].localScale = Vector3.one;
                        }
                    }
                }

                // 8. Humo Cartoon de peligro critico (< 30% HP) saliendo del modulo
                UpdateCardDangerSmoke(c, isRageCritical);

                // 9. Sacudida visual sin pelear con HorizontalLayoutGroup (nunca sobrescribir RootRect.anchoredPosition!)
                if (c.RootRect != null)
                {
                    if (c.ShakeTimer > 0f)
                    {
                        c.ShakeTimer = Mathf.Max(0f, c.ShakeTimer - udt);
                        float mag = c.ShakeTimer * 60f * c.ShakeMagnitude;
                        float rotZ = Mathf.Sin(Time.unscaledTime * 96f) * mag * 0.30f;
                        float punchScale = 1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 110f)) * Mathf.Clamp(mag * 0.0045f, 0f, 0.08f);
                        c.RootRect.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                        c.RootRect.localScale = Vector3.one * punchScale;
                    }
                    else
                    {
                        c.RootRect.localRotation = Quaternion.identity;
                        c.RootRect.localScale = Vector3.one;
                    }
                }
            }
        }

        private void UpdateComboBanner(float udt)
        {
            if (comboBannerObj == null || !comboBannerObj.activeSelf) return;

            comboVisibleTimer -= udt;
            if (comboVisibleTimer <= 0f)
            {
                comboBannerObj.SetActive(false);
                currentComboHits = 0;
                currentComboDamage = 0f;
                return;
            }

            if (comboPopTimer > 0f)
            {
                comboPopTimer = Mathf.Max(0f, comboPopTimer - udt);
                float pop = 1f + (comboPopTimer / 0.22f) * 0.25f;
                comboBannerRt.localScale = Vector3.one * pop;
            }
            else
            {
                comboBannerRt.localScale = Vector3.one;
            }
        }

        private void EnsureCardDangerSmokeWidgets(FighterCardUI card)
        {
            if (card == null || card.RootRect == null || card.DangerSmokePuffs != null) return;

            const int puffCount = 4;
            card.DangerSmokePuffs = new RectTransform[puffCount];
            card.DangerSmokeImages = new UnityEngine.UI.Image[puffCount];
            Sprite puffSprite = PerretesSmashHudArt.GetCircleFillSprite();

            for (int p = 0; p < puffCount; p++)
            {
                Transform existing = card.RootRect.Find($"SmashDangerSmoke_{p}");
                GameObject puffGo = existing != null
                    ? existing.gameObject
                    : new GameObject($"SmashDangerSmoke_{p}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                if (existing == null) puffGo.transform.SetParent(card.RootRect, false);

                var rt = puffGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.35f, 1f);
                rt.anchorMax = new Vector2(0.35f, 1f);
                rt.sizeDelta = new Vector2(26f, 26f);

                var img = puffGo.GetComponent<UnityEngine.UI.Image>();
                img.sprite = puffSprite;
                img.raycastTarget = false;
                img.color = new Color(1f, 0.95f, 0.90f, 0f);

                card.DangerSmokePuffs[p] = rt;
                card.DangerSmokeImages[p] = img;
                puffGo.SetActive(false);
            }
        }

        private static void UpdateCardDangerSmoke(FighterCardUI c, bool active)
        {
            if (c.DangerSmokePuffs == null) return;
            for (int p = 0; p < c.DangerSmokePuffs.Length; p++)
            {
                RectTransform prt = c.DangerSmokePuffs[p];
                UnityEngine.UI.Image pimg = c.DangerSmokeImages[p];
                if (prt == null || pimg == null) continue;

                if (!active)
                {
                    if (prt.gameObject.activeSelf) prt.gameObject.SetActive(false);
                    continue;
                }

                if (!prt.gameObject.activeSelf) prt.gameObject.SetActive(true);
                float cycle = Mathf.Repeat(Time.unscaledTime * 1.4f + p * 0.25f, 1f);
                float xOff = Mathf.Sin(p * 2.1f + Time.unscaledTime * 2.6f) * 34f + (p - 1.5f) * 26f;
                float yOff = -14f + cycle * 48f;
                float sz = Mathf.Lerp(16f, 36f, cycle) * (1f - cycle * 0.42f);
                float alpha = cycle < 0.2f ? (cycle / 0.2f) * 0.65f : (1f - (cycle - 0.2f) / 0.8f) * 0.65f;

                prt.anchoredPosition = new Vector2(xOff, yOff);
                prt.sizeDelta = new Vector2(sz, sz);
                pimg.color = new Color(0.97f, 0.92f, 0.88f, alpha);
            }
        }

        // =====================================================================
        // LUPA FUERA DE PANTALLA CON FORMA DE COLLAR CANINO + FLECHA DE HUELLA
        // =====================================================================
        private void UpdateOffscreenLupas()
        {
            if (cachedMainCam == null || !cachedMainCam.isActiveAndEnabled)
                cachedMainCam = Camera.main;
            if (cachedMainCam == null) return;

            var canvasRt = GetComponent<RectTransform>();
            if (canvasRt == null) return;
            Vector2 canvasSize = canvasRt.rect.size;
            if (canvasSize.x < 10f || canvasSize.y < 10f) return;

            for (int i = 0; i < MaxSupportedPlayers; i++)
            {
                FighterCardUI card = i < cards.Count ? cards[i] : null;
                DogHealthAndStatus fighter = card != null ? card.Target : null;

                if (fighter == null || fighter.IsKO || fighter.IsInvisible)
                {
                    if (lupas[i] != null && lupas[i].RootObj != null && lupas[i].RootObj.activeSelf)
                        lupas[i].RootObj.SetActive(false);
                    continue;
                }

                Vector3 worldCenter = fighter.transform.position + Vector3.up * 0.5f;
                Vector3 vp = cachedMainCam.WorldToViewportPoint(worldCenter);
                bool offscreen = vp.z < 0f || vp.x < 0.035f || vp.x > 0.965f || vp.y < 0.06f || vp.y > 0.945f;

                if (!offscreen)
                {
                    if (lupas[i] != null && lupas[i].RootObj != null && lupas[i].RootObj.activeSelf)
                        lupas[i].RootObj.SetActive(false);
                    continue;
                }

                OffscreenLupaUI lupa = EnsureLupaSlot(i);
                if (!lupa.RootObj.activeSelf) lupa.RootObj.SetActive(true);

                if (vp.z < 0f)
                {
                    vp.x = 1f - vp.x;
                    vp.y = 1f - vp.y;
                }

                float clampedX = Mathf.Clamp(vp.x, 0.07f, 0.93f);
                float clampedY = Mathf.Clamp(vp.y, 0.18f, 0.89f);
                lupa.RootRect.anchoredPosition = new Vector2((clampedX - 0.5f) * canvasSize.x, (clampedY - 0.5f) * canvasSize.y);

                int slotIdx = Mathf.Clamp(fighter.PlayerSlotIndex - 1, 0, DefaultSlotColors.Length - 1);
                Color portCol = DefaultSlotColors[slotIdx];

                float overDist = Mathf.Max(Mathf.Max(0f - vp.x, vp.x - 1f), Mathf.Max(0f - vp.y, vp.y - 1f));
                Color ringCol = overDist > 0.14f
                    ? Color.Lerp(portCol, new Color(1f, 0.92f, 0.18f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f))
                    : portCol;

                lupa.CollarRingImg.color = ringCol;
                lupa.PortraitImg.sprite = PerretesSmashHudArt.GetPortraitSprite(fighter.DisplayName, rageOrHit: true);
                lupa.BadgeTmp.text = fighter.IsTrainingDummy ? "CPU" : $"P{fighter.PlayerSlotIndex}";
                lupa.BadgeTmp.color = ringCol;
                lupa.BoneHpTmp.text = $"{Mathf.CeilToInt(fighter.CurrentHealth)} HP";

                Vector2 dirToOffscreen = new Vector2(vp.x - clampedX, vp.y - clampedY);
                if (dirToOffscreen.sqrMagnitude < 0.0001f)
                    dirToOffscreen = (new Vector2(vp.x - 0.5f, vp.y - 0.5f)).normalized;
                else
                    dirToOffscreen.Normalize();

                float angDeg = Mathf.Atan2(dirToOffscreen.y, dirToOffscreen.x) * Mathf.Rad2Deg;
                lupa.PawArrowRect.anchoredPosition = dirToOffscreen * 58f;
                lupa.PawArrowRect.localRotation = Quaternion.Euler(0f, 0f, angDeg - 90f);
                lupa.PawArrowImg.color = ringCol;
            }
        }

        private OffscreenLupaUI EnsureLupaSlot(int index)
        {
            if (lupas[index] != null && lupas[index].RootObj != null)
                return lupas[index];

            GameObject root = new GameObject($"Smash_OffscreenLupa_{index + 1}", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(98f, 98f);

            GameObject disc = new GameObject("DarkDisc", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            disc.transform.SetParent(root.transform, false);
            StretchRect(disc.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
            var discImg = disc.GetComponent<UnityEngine.UI.Image>();
            discImg.sprite = PerretesSmashHudArt.GetCircleFillSprite();
            discImg.color = ColCardDark;
            discImg.raycastTarget = false;

            GameObject port = new GameObject("DogPortrait", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            port.transform.SetParent(root.transform, false);
            StretchRect(port.GetComponent<RectTransform>(), 10f, 10f, 10f, 10f);
            var portImg = port.GetComponent<UnityEngine.UI.Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            GameObject ring = new GameObject("CollarRing", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ring.transform.SetParent(root.transform, false);
            StretchRect(ring.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var ringImg = ring.GetComponent<UnityEngine.UI.Image>();
            ringImg.sprite = PerretesSmashHudArt.GetCollarMedallionSprite();
            ringImg.raycastTarget = false;

            var badgeTmp = CreateHudTMP(root.transform, "PortBadge", "P1", 17f, TextAlignmentOptions.Top, Color.white, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0.24f);
            badgeTmp.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            badgeTmp.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            badgeTmp.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            badgeTmp.rectTransform.sizeDelta = new Vector2(64f, 24f);

            GameObject boneTag = new GameObject("MiniBoneHp", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            boneTag.transform.SetParent(root.transform, false);
            var bnRt = boneTag.GetComponent<RectTransform>();
            bnRt.anchorMin = new Vector2(0.5f, 0f);
            bnRt.anchorMax = new Vector2(0.5f, 0f);
            bnRt.anchoredPosition = new Vector2(0f, -6f);
            bnRt.sizeDelta = new Vector2(82f, 28f);
            var bnImg = boneTag.GetComponent<UnityEngine.UI.Image>();
            bnImg.sprite = PerretesSmashHudArt.GetBoneTagSprite();
            bnImg.color = ColBrassGold;
            bnImg.raycastTarget = false;

            var boneHpTmp = CreateHudTMP(boneTag.transform, "HpTxt", "100 HP", 13.5f, TextAlignmentOptions.Center, ColInk, PerretesCartoonUIArt.DisplayFont, outlineWidth: 0f);
            StretchRect(boneHpTmp.rectTransform, 8f, 2f, 8f, 2f);

            GameObject pawArrow = new GameObject("PawPointerArrow", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            pawArrow.transform.SetParent(root.transform, false);
            var paRt = pawArrow.GetComponent<RectTransform>();
            paRt.anchorMin = new Vector2(0.5f, 0.5f);
            paRt.anchorMax = new Vector2(0.5f, 0.5f);
            paRt.sizeDelta = new Vector2(28f, 28f);
            var paImg = pawArrow.GetComponent<UnityEngine.UI.Image>();
            paImg.sprite = PerretesSmashHudArt.GetPawPrintSprite();
            paImg.raycastTarget = false;

            var ui = new OffscreenLupaUI
            {
                RootObj = root,
                RootRect = rootRt,
                CollarRingImg = ringImg,
                PortraitImg = portImg,
                BadgeTmp = badgeTmp,
                BoneHpTmp = boneHpTmp,
                PawArrowRect = paRt,
                PawArrowImg = paImg
            };
            lupas[index] = ui;
            return ui;
        }

        private void UnsubscribeAll()
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Target != null)
                {
                    if (cards[i].DamagedHandler != null) cards[i].Target.OnDamaged -= cards[i].DamagedHandler;
                    if (cards[i].HealedHandler != null) cards[i].Target.OnHealed -= cards[i].HealedHandler;
                }
            }
            cards.Clear();
        }

        private static UnityEngine.UI.Image CreateSkewedFill(Transform parent, string name, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = obj.GetComponent<UnityEngine.UI.Image>();
            img.sprite = PerretesSmashHudArt.GetSkewedBarFillSprite();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateHudTMP(
            Transform parent,
            string name,
            string text,
            float fontSize,
            TextAlignmentOptions align,
            Color color,
            TMP_FontAsset font,
            float outlineWidth)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            if (outlineWidth > 0.001f)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = new Color32(12, 10, 22, 255);
            }
            return tmp;
        }

        private static T FindChildComponent<T>(Transform root, string path) where T : Component
        {
            if (root == null) return null;
            Transform found = root.Find(path);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static void StretchRect(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
