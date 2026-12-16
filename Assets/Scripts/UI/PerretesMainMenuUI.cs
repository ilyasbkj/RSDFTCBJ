using System.Collections.Generic;
using Perretes.AnimationSystem;
using Perretes.Audio;
using Perretes.Combat;
using Perretes.Core;
using Perretes.Movement;
using Perretes.Networking;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Perretes.UI
{
    /// <summary>
    /// Menu Principal + Selector de Personajes 3D estilo MultiVersus / Hi-Fi Rush / Street Fighter 6
    /// para "Rachidia Street Dog Fights Torre Curis Battle Jumpers".
    ///   - Home: 5 tarjetas flotantes estilo sticker comic sobre el Diorama 3D del Saloon con el titulo integrado en el fondo.
    ///   - Selector (CSS): Podios 3D reales en la calle frente al Saloon, dossiers con personalidad,
    ///     filtros de clase, parrilla roster 1P/2P y selector de Arena multi-escena.
    ///   - Ajustes: Volumen, Pantalla completa/Ventana, Calidad grafica y Guia de controles en HUD.
    /// </summary>
    public class PerretesMainMenuUI : MonoBehaviour
    {
        public enum MenuScreenState
        {
            Home = 0,
            CharacterSelect = 1,
            Settings = 2
        }

        public enum LobbyFlowType
        {
            Online = 0,
            Local2P = 1,
            Training = 2
        }

        [Header("Referencias del Diorama 3D")]
        public PerretesMatchManager MatchManager;
        public MainMenuDioramaController DioramaController;
        public Transform PodiumSpotHome;
        public Transform PodiumSpotP1;
        public Transform PodiumSpotP2;
        public GameObject PodiumBaseHome;
        public GameObject PodiumBaseP1;
        public GameObject PodiumBaseP2;

        // Paleta callejera calida + neones pop (Desert Sunset x Comic Brawler)
        private static readonly Color ColInk = new Color(0.06f, 0.05f, 0.10f, 1.00f);
        private static readonly Color ColInkShadow = new Color(0.04f, 0.03f, 0.07f, 0.78f);
        private static readonly Color ColCardDark = new Color(0.09f, 0.09f, 0.16f, 0.94f);
        private static readonly Color ColCardWarm = new Color(0.14f, 0.12f, 0.21f, 0.94f);
        private static readonly Color ColCardSoft = new Color(0.19f, 0.17f, 0.28f, 0.94f);
        private static readonly Color ColCream = new Color(0.99f, 0.96f, 0.88f, 1.00f);
        private static readonly Color ColMuted = new Color(0.75f, 0.78f, 0.86f, 1.00f);

        private static readonly Color ColP1Cyan = new Color(0.00f, 0.84f, 1.00f, 1.00f);
        private static readonly Color ColP2Coral = new Color(1.00f, 0.22f, 0.44f, 1.00f);
        private static readonly Color ColSunsetGold = new Color(1.00f, 0.74f, 0.08f, 1.00f);
        private static readonly Color ColArcadeOrange = new Color(1.00f, 0.46f, 0.10f, 1.00f);
        private static readonly Color ColFaberGreen = new Color(0.08f, 0.84f, 0.44f, 1.00f);
        private static readonly Color ColOnlineBlue = new Color(0.08f, 0.58f, 1.00f, 1.00f);
        private static readonly Color ColComicViolet = new Color(0.50f, 0.34f, 1.00f, 1.00f);
        private static readonly Color ColQuitRed = new Color(0.90f, 0.18f, 0.30f, 1.00f);

        private MenuScreenState currentScreen = MenuScreenState.Home;
        private LobbyFlowType currentFlow = LobbyFlowType.Local2P;
        private DogFighterClass activeClassFilter = DogFighterClass.All;

        private DogCharacterId p1Choice = DogCharacterId.Lola;
        private DogCharacterId p2Choice = DogCharacterId.Dafne;
        private DogCharacterId homeShowcaseDog = DogCharacterId.Lola;
        private int activeMouseCursorSlot = 1;
        private bool p1LockedReady;
        private bool p2LockedReady;
        private int selectedArenaIndex;

        private GameObject previewDogHome;
        private GameObject previewDogP1;
        private GameObject previewDogP2;
        private float podiumBounceTimerP1;
        private float podiumBounceTimerP2;

        private GameObject screenHomeRoot;
        private GameObject screenCssRoot;
        private GameObject screenSettingsRoot;
        private TextMeshProUGUI statusFooterText;

        // Cabecera CSS
        private TextMeshProUGUI cssModeTitleText;
        private Image cssModeBadgeBg;
        private TextMeshProUGUI arenaNameText;
        private TextMeshProUGUI arenaSubText;
        private Image arenaAccentBar;

        // Dossier 1P
        private TextMeshProUGUI p1HeaderTagText;
        private TextMeshProUGUI p1FighterNameText;
        private TextMeshProUGUI p1ClassPillText;
        private Image p1ClassPillBg;
        private TextMeshProUGUI p1MasteryText;
        private TextMeshProUGUI p1BioText;
        private TextMeshProUGUI p1MovesText;
        private Image[] p1StatBarsPower;
        private Image[] p1StatBarsSpeed;
        private Image[] p1StatBarsTank;
        private Image p1ReadyBtnImg;
        private TextMeshProUGUI p1ReadyBtnText;

        // Dossier 2P / Online
        private GameObject p2DossierPanel;
        private GameObject onlineConnectPanel;
        private TextMeshProUGUI p2HeaderTagText;
        private TextMeshProUGUI p2FighterNameText;
        private TextMeshProUGUI p2ClassPillText;
        private Image p2ClassPillBg;
        private TextMeshProUGUI p2MasteryText;
        private TextMeshProUGUI p2BioText;
        private TextMeshProUGUI p2MovesText;
        private Image[] p2StatBarsPower;
        private Image[] p2StatBarsSpeed;
        private Image[] p2StatBarsTank;
        private Image p2ReadyBtnImg;
        private TextMeshProUGUI p2ReadyBtnText;

        // Online inputs (TMP_InputField) y Sala Lobby Online (hasta 4 jugadores + votacion Arena)
        private TMP_InputField ipInputField;
        private TMP_InputField portInputField;
        private TextMeshProUGUI lanIpHintText;
        private Button hostRuleModeBtn;
        private Button hostTimeLimitBtn;
        private TextMeshProUGUI hostTimeLimitBtnText;
        private TextMeshProUGUI hostRuleModeBtnText;
        private GameObject localMatchRulesBar;
        private TextMeshProUGUI localRuleModeBtnText;
        private TextMeshProUGUI localTimeLimitBtnText;
        private static readonly int[] MatchTimeOptionsSeconds = { 60, 90, 120, 180, 0 };
        private int selectedMatchTimeIndex = 2; // 120s (2:00) por defecto

        private GameObject onlineLobbyRoomPanel;
        private TextMeshProUGUI lobbyHeaderText;
        private TextMeshProUGUI lobbyIpInfoText;
        private Image[] lobbySlotBgs;
        private TextMeshProUGUI[] lobbySlotTitles;
        private TextMeshProUGUI[] lobbySlotDetails;
        private TextMeshProUGUI[] lobbySlotReadyBadges;
        private Image[] voteArenaBtnImgs;
        private TextMeshProUGUI[] voteArenaBtnTexts;
        private TextMeshProUGUI voteStatusBannerText;
        private Button hostLaunchLobbyBtn;
        private Image hostLaunchLobbyBtnImg;
        private TextMeshProUGUI hostLaunchLobbyBtnText;
        private PerretesOnlineLobbyState subscribedLobbyState;

        // Cursor & Launch
        private GameObject cursorSlotToggleBar;
        private Image btnCursorP1Img;
        private TextMeshProUGUI btnCursorP1Label;
        private Image btnCursorP2Img;
        private TextMeshProUGUI btnCursorP2Label;
        private GameObject launchMatchBtnObj;
        private Image launchMatchBtnImg;
        private TextMeshProUGUI launchMatchBtnLabel;

        private readonly Dictionary<DogFighterClass, Image> filterTabImages = new Dictionary<DogFighterClass, Image>();
        private readonly Dictionary<DogFighterClass, TextMeshProUGUI> filterTabLabels = new Dictionary<DogFighterClass, TextMeshProUGUI>();

        private class RosterCardWidgets
        {
            public bool IsUnlocked;
            public DogCharacterId CharacterId;
            public DogFighterClass FighterClass;
            public GameObject RootObj;
            public Image OuterBorderP1;
            public Image OuterBorderP2;
            public Image CardBodyBg;
            public GameObject Badge1PObj;
            public GameObject Badge2PObj;
            public TextMeshProUGUI Badge2PText;
        }
        private readonly List<RosterCardWidgets> rosterCards = new List<RosterCardWidgets>();

        public enum SettingsTabType
        {
            Gameplay = 0,
            Graphics = 1,
            Audio = 2,
            Interface = 3,
            Controls = 4
        }

        private class VolumeMeterWidgets
        {
            public string PrefKey;
            public float DefaultValue;
            public TextMeshProUGUI ValueText;
            public Image[] Bars;
            public Color ActiveColor;
        }

        // Ajustes divididos en 5 pestanas: Jugabilidad, Graficos, Sonido, Interfaz y Controles
        private SettingsTabType activeSettingsTab = SettingsTabType.Audio;
        private readonly Dictionary<SettingsTabType, GameObject> settingsTabPanels = new Dictionary<SettingsTabType, GameObject>();
        private readonly Dictionary<SettingsTabType, Image> settingsTabBtnImgs = new Dictionary<SettingsTabType, Image>();
        private readonly Dictionary<SettingsTabType, TextMeshProUGUI> settingsTabBtnTexts = new Dictionary<SettingsTabType, TextMeshProUGUI>();

        // Pestana 1: Jugabilidad
        private Image btnAdaptiveOnImg, btnAdaptiveOffImg;
        private Image btnFaceFreeImg, btnFaceAutoImg;
        private Image btnDashTapOnImg, btnDashTapOffImg;
        private Image btnCamAllImg, btnCamClassicImg;

        // Pestana 2: Graficos (Sub-panel Basico + Sub-panel Ajustes Avanzados GPU)
        private class AdvancedStepperWidgets
        {
            public string PrefKey;
            public int DefaultVal;
            public string[] Labels;
            public TextMeshProUGUI ValueText;
            public Color AccentColor;
        }

        private bool showAdvancedGraphicsSubTab;
        private GameObject gfxBasicSubPanel;
        private GameObject gfxAdvancedSubPanel;
        private Image btnGfxSubBasicImg, btnGfxSubAdvImg, btnGfxShowFpsImg;
        private TextMeshProUGUI btnGfxSubBasicTxt, btnGfxSubAdvTxt, btnGfxShowFpsTxt;

        private Image[] qualityBtnImgs;       // 5: BAJA, MEDIA, ALTA, ULTRA, CUSTOM
        private TextMeshProUGUI[] qualityBtnTxts;
        private TextMeshProUGUI txtResolutionValue;
        private Image[] screenModeBtnImgs;    // 3: VENTANA, COMPLETA, EXCLUSIVA
        private Image btnVsyncOnImg, btnVsyncOffImg;
        private Image[] fpsBtnImgs;           // 5: 30, 60, 120, 144, SIN LIMITE
        private readonly List<AdvancedStepperWidgets> advGfxSteppers = new List<AdvancedStepperWidgets>();

        // Pestana 3: Sonido (5 barras: General, Musica Menu, Musica Partida, SFX Menus, SFX Perros)
        private readonly Dictionary<string, VolumeMeterWidgets> audioMeters = new Dictionary<string, VolumeMeterWidgets>();

        // Pestana 4: Interfaz
        private Image btnShowHintsImg, btnHideHintsImg;
        private Image[] hudScaleBtnImgs;
        private Image btnJuiceOnImg, btnJuiceOffImg;

        // Pestana 5: Controles
        private int rebindPlayerSlot = 1;
        private bool isListeningForRebind;
        private DogControlAction rebindTargetAction;
        private Image btnRebindP1Img;
        private TextMeshProUGUI btnRebindP1Txt;
        private Image btnRebindP2Img;
        private TextMeshProUGUI btnRebindP2Txt;
        private TextMeshProUGUI rebindHintText;
        private readonly Dictionary<DogControlAction, Image> rebindKeyBtnImgs = new Dictionary<DogControlAction, Image>();
        private readonly Dictionary<DogControlAction, TextMeshProUGUI> rebindKeyBtnTexts = new Dictionary<DogControlAction, TextMeshProUGUI>();

        private PerretesMatchManager GetManager()
        {
            if (PerretesMatchManager.Instance != null)
            {
                MatchManager = PerretesMatchManager.Instance;
                return MatchManager;
            }
            if (MatchManager == null)
            {
                MatchManager = FindFirstObjectByType<PerretesMatchManager>();
            }
            return MatchManager;
        }

        private void Awake()
        {
            GetManager();
            if (DioramaController == null) DioramaController = FindFirstObjectByType<MainMenuDioramaController>();

            EnsureEventSystem();
            EnsureShowroomPodiumAnchors();
            if (transform.Find("Screen_Home") != null && transform.Find("Screen_CharacterSelect") != null)
            {
                BindExistingCanvasHierarchy();
            }
            else
            {
                BuildAllScreens();
            }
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
            BuildAllScreens();
            RefreshCharacterSelectVisuals();
            RefreshSettingsWidgets();

            if (screenHomeRoot != null) screenHomeRoot.SetActive(true);
            if (screenCssRoot != null) screenCssRoot.SetActive(false);
            if (screenSettingsRoot != null) screenSettingsRoot.SetActive(false);
        }

        private void BindExistingCanvasHierarchy()
        {
            Transform homeTr = transform.Find("Screen_Home");
            Transform cssTr = transform.Find("Screen_CharacterSelect");
            Transform setTr = transform.Find("Screen_Settings");
            Transform footerTr = transform.Find("FooterTicker");

            screenHomeRoot = homeTr != null ? homeTr.gameObject : null;
            screenCssRoot = cssTr != null ? cssTr.gameObject : null;
            screenSettingsRoot = setTr != null ? setTr.gameObject : null;
            statusFooterText = footerTr != null ? footerTr.Find("StatusText")?.GetComponent<TextMeshProUGUI>() : null;

            // 1. Botones de Home
            if (homeTr != null)
            {
                BindButton(homeTr, "Btn1_Online", () => OpenCharacterSelect(LobbyFlowType.Online));
                BindButton(homeTr, "Btn2_Local", () => OpenCharacterSelect(LobbyFlowType.Local2P));
                BindButton(homeTr, "Btn3_Train", () => OpenCharacterSelect(LobbyFlowType.Training));
                BindButton(homeTr, "Btn4_Settings", () => SwitchScreen(MenuScreenState.Settings));
                BindButton(homeTr, "Btn5_Quit", QuitGame);
                BindButton(homeTr, "BtnSwapHero", () =>
                {
                    homeShowcaseDog = homeShowcaseDog == DogCharacterId.Lola ? DogCharacterId.Dafne : DogCharacterId.Lola;
                    Refresh3DPodiumShowroom();
                });
            }

            // 2. Pantalla Selector de Personajes (MultiVersus)
            if (cssTr != null)
            {
                Transform topBar = cssTr.Find("TopHeaderBar");
                if (topBar != null)
                {
                    BindButton(topBar, "BtnBackHome", OnBackHomeFromCssClicked);
                    Transform modeBadge = topBar.Find("ModeBadge");
                    if (modeBadge != null)
                    {
                        cssModeBadgeBg = modeBadge.GetComponent<Image>();
                        cssModeTitleText = modeBadge.GetComponentInChildren<TextMeshProUGUI>(true);
                    }

                    filterTabImages.Clear();
                    filterTabLabels.Clear();
                    BindFilterTab(topBar, DogFighterClass.All);
                    BindFilterTab(topBar, DogFighterClass.Tank);
                    BindFilterTab(topBar, DogFighterClass.Assassin);

                    Transform arenaBox = topBar.Find("ArenaSelectorBox");
                    if (arenaBox != null)
                    {
                        arenaAccentBar = arenaBox.Find("ArenaAccent")?.GetComponent<Image>();
                        BindButton(arenaBox, "BtnPrevArena", () => CycleArena(-1));
                        BindButton(arenaBox, "BtnNextArena", () => CycleArena(1));
                        arenaNameText = arenaBox.Find("ArenaName")?.GetComponent<TextMeshProUGUI>();
                        arenaSubText = arenaBox.Find("ArenaSub")?.GetComponent<TextMeshProUGUI>();
                    }
                }

                BindExistingDossier(cssTr.Find("Dossier_1P"), isPlayerOne: true);
                BindExistingDossier(cssTr.Find("Dossier_2P"), isPlayerOne: false);

                Transform onlineTr = cssTr.Find("OnlineConnectCard");
                if (onlineTr != null)
                {
                    onlineConnectPanel = onlineTr.gameObject;
                    lanIpHintText = onlineTr.Find("LanHint")?.GetComponent<TextMeshProUGUI>();
                    BindButton(onlineTr, "HostBox/BtnStartHost", OnOnlineHostClicked);
                    // Limpiar botones antiguos de tiempo/modo en HostBox si existian (ahora viven DENTRO de la Lobby!)
                    Transform oldTime = onlineTr.Find("HostBox/BtnCycleMatchTime");
                    if (oldTime != null) oldTime.gameObject.SetActive(false);
                    Transform oldRule = onlineTr.Find("HostBox/BtnToggleRuleMode");
                    if (oldRule != null) oldRule.gameObject.SetActive(false);
                    ipInputField = onlineTr.Find("JoinBox/InputIP")?.GetComponent<TMP_InputField>();
                    portInputField = onlineTr.Find("JoinBox/InputPort")?.GetComponent<TMP_InputField>();
                    BindButton(onlineTr, "JoinBox/BtnJoinClient", OnOnlineJoinClicked);
                }

                BindExistingOnlineLobbyPanel(cssTr.Find("OnlineLobbyRoomPanel"));

                Transform dock = cssTr.Find("BottomRosterDock");
                if (dock != null)
                {
                    EnsureLocalMatchRulesBar(dock);
                    Transform curBar = dock.Find("CursorSlotBar");
                    if (curBar != null)
                    {
                        cursorSlotToggleBar = curBar.gameObject;
                        Button b1 = BindButton(curBar, "BtnCur1", () =>
                        {
                            activeMouseCursorSlot = 1;
                            RefreshCharacterSelectVisuals();
                        });
                        if (b1 != null)
                        {
                            btnCursorP1Img = b1.GetComponent<Image>();
                            btnCursorP1Label = b1.GetComponentInChildren<TextMeshProUGUI>(true);
                        }
                        Button b2 = BindButton(curBar, "BtnCur2", () =>
                        {
                            activeMouseCursorSlot = 2;
                            RefreshCharacterSelectVisuals();
                        });
                        if (b2 != null)
                        {
                            btnCursorP2Img = b2.GetComponent<Image>();
                            btnCursorP2Label = b2.GetComponentInChildren<TextMeshProUGUI>(true);
                        }
                    }

                    BuildDynamicRosterCardsInDock(dock);

                    Button launchBtn = BindButton(dock, "BtnLaunchFight", OnLaunchOfflineMatchClicked);
                    if (launchBtn != null)
                    {
                        launchMatchBtnObj = launchBtn.gameObject;
                        launchMatchBtnImg = launchBtn.GetComponent<Image>();
                        launchMatchBtnLabel = launchBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                }
            }

            // 3. Pantalla Ajustes (5 pestanas: Jugabilidad, Graficos, Sonido, Interfaz, Controles)
            if (setTr != null)
            {
                Transform modal = setTr.Find("SettingsModal");
                if (modal != null)
                {
                    settingsTabPanels.Clear();
                    settingsTabBtnImgs.Clear();
                    settingsTabBtnTexts.Clear();

                    foreach (SettingsTabType tab in System.Enum.GetValues(typeof(SettingsTabType)))
                    {
                        SettingsTabType capturedTab = tab;
                        Button bt = BindButton(modal, $"BtnTab_{tab}", () => SwitchSettingsTab(capturedTab));
                        if (bt != null)
                        {
                            settingsTabBtnImgs[tab] = bt.GetComponent<Image>();
                            settingsTabBtnTexts[tab] = bt.GetComponentInChildren<TextMeshProUGUI>(true);
                        }
                        Transform panelTr = modal.Find($"Panel_Tab_{tab}");
                        if (panelTr != null) settingsTabPanels[tab] = panelTr.gameObject;
                    }

                    // Jugabilidad
                    if (settingsTabPanels.TryGetValue(SettingsTabType.Gameplay, out var gpGo))
                    {
                        Transform gp = gpGo.transform;
                        btnAdaptiveOnImg = BindButton(gp, "BtnAdaptiveOn", () => SetBoolPref("Perretes_AdaptiveMusic", true))?.GetComponent<Image>();
                        btnAdaptiveOffImg = BindButton(gp, "BtnAdaptiveOff", () => SetBoolPref("Perretes_AdaptiveMusic", false))?.GetComponent<Image>();
                        btnFaceFreeImg = BindButton(gp, "BtnFaceFree", () => SetBoolPref("Perretes_AutoFaceOpponent", false))?.GetComponent<Image>();
                        btnFaceAutoImg = BindButton(gp, "BtnFaceAuto", () => SetBoolPref("Perretes_AutoFaceOpponent", true))?.GetComponent<Image>();
                        btnDashTapOnImg = BindButton(gp, "BtnDashOn", () => SetBoolPref("Perretes_DoubleTapDash", true))?.GetComponent<Image>();
                        btnDashTapOffImg = BindButton(gp, "BtnDashOff", () => SetBoolPref("Perretes_DoubleTapDash", false))?.GetComponent<Image>();
                        btnCamAllImg = BindButton(gp, "BtnCamAll", () => SetBoolPref("Perretes_CameraAlwaysAll", true))?.GetComponent<Image>();
                        btnCamClassicImg = BindButton(gp, "BtnCamClassic", () => SetBoolPref("Perretes_CameraAlwaysAll", false))?.GetComponent<Image>();
                    }

                    // Graficos (Sub-panel Basico + Sub-panel Avanzado)
                    if (settingsTabPanels.TryGetValue(SettingsTabType.Graphics, out var grGo))
                    {
                        BindGraphicsSettingsTab(grGo.transform);
                    }

                    // Sonido (5 canales separados)
                    audioMeters.Clear();
                    if (settingsTabPanels.TryGetValue(SettingsTabType.Audio, out var auGo))
                    {
                        Transform au = auGo.transform;
                        BindVolumeMeterRow(au, "VolRow_Master", "Perretes_Volume", 0.85f, ColSunsetGold, playDogPreview: false);
                        BindVolumeMeterRow(au, "VolRow_MenuMusic", "Perretes_Vol_MenuMusic", 0.75f, ColP1Cyan, playDogPreview: false);
                        BindVolumeMeterRow(au, "VolRow_BattleMusic", "Perretes_Vol_BattleMusic", 0.75f, ColComicViolet, playDogPreview: false);
                        BindVolumeMeterRow(au, "VolRow_MenuSfx", "Perretes_Vol_MenuSfx", 0.85f, ColOnlineBlue, playDogPreview: false);
                        BindVolumeMeterRow(au, "VolRow_DogSfx", "Perretes_Vol_DogSfx", 0.90f, ColFaberGreen, playDogPreview: true);
                    }

                    // Interfaz
                    if (settingsTabPanels.TryGetValue(SettingsTabType.Interface, out var uiGo))
                    {
                        Transform ui = uiGo.transform;
                        btnShowHintsImg = BindButton(ui, "BtnShowH", () => SetShowControlsHint(true))?.GetComponent<Image>();
                        btnHideHintsImg = BindButton(ui, "BtnHideH", () => SetShowControlsHint(false))?.GetComponent<Image>();
                        hudScaleBtnImgs = new Image[3];
                        float[] scales = { 0.85f, 1.0f, 1.15f };
                        for (int s = 0; s < 3; s++)
                        {
                            float cs = scales[s];
                            hudScaleBtnImgs[s] = BindButton(ui, $"BtnHudScale_{s}", () => SetHudScale(cs))?.GetComponent<Image>();
                        }
                        btnJuiceOnImg = BindButton(ui, "BtnJuiceOn", () => SetBoolPref("Perretes_UiJuice", true))?.GetComponent<Image>();
                        btnJuiceOffImg = BindButton(ui, "BtnJuiceOff", () => SetBoolPref("Perretes_UiJuice", false))?.GetComponent<Image>();
                    }

                    // Controles
                    if (settingsTabPanels.TryGetValue(SettingsTabType.Controls, out var ctrlGo))
                    {
                        Transform ctrlRoot = ctrlGo.transform;
                        Button bp1 = BindButton(ctrlRoot, "BtnRebindP1", () => { rebindPlayerSlot = 1; CancelRebindListen(); RefreshControlsRebindWidgets(); });
                        if (bp1 != null) { btnRebindP1Img = bp1.GetComponent<Image>(); btnRebindP1Txt = bp1.GetComponentInChildren<TextMeshProUGUI>(true); }
                        Button bp2 = BindButton(ctrlRoot, "BtnRebindP2", () => { rebindPlayerSlot = 2; CancelRebindListen(); RefreshControlsRebindWidgets(); });
                        if (bp2 != null) { btnRebindP2Img = bp2.GetComponent<Image>(); btnRebindP2Txt = bp2.GetComponentInChildren<TextMeshProUGUI>(true); }
                        rebindHintText = ctrlRoot.Find("RebindHint")?.GetComponent<TextMeshProUGUI>();

                        rebindKeyBtnImgs.Clear();
                        rebindKeyBtnTexts.Clear();
                        foreach (DogControlAction act in System.Enum.GetValues(typeof(DogControlAction)))
                        {
                            DogControlAction capturedAct = act;
                            Button bk = BindButton(ctrlRoot, $"BtnKey_{act}", () => BeginListeningForKey(capturedAct));
                            if (bk != null)
                            {
                                rebindKeyBtnImgs[act] = bk.GetComponent<Image>();
                                rebindKeyBtnTexts[act] = bk.GetComponentInChildren<TextMeshProUGUI>(true);
                            }
                        }

                        BindButton(ctrlRoot, "BtnResetControls", () =>
                        {
                            CancelRebindListen();
                            PerretesControlBindings.ResetDefaults();
                            PerretesAudioManager.Instance?.PlayUiConfirm();
                            RefreshControlsRebindWidgets();
                        });
                    }

                    BindButton(modal, "BtnSaveBack", () =>
                    {
                        CancelRebindListen();
                        PlayerPrefs.Save();
                        PerretesAudioManager.Instance?.PlayUiBack();
                        SwitchScreen(MenuScreenState.Home);
                    });
                }
            }
        }

        private static Button BindButton(Transform parent, string relativePath, UnityEngine.Events.UnityAction action)
        {
            if (parent == null) return null;
            Transform tr = parent.Find(relativePath);
            if (tr == null) return null;
            Button btn = tr.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(action);
            }
            return btn;
        }

        private void BindFilterTab(Transform topBar, DogFighterClass cls)
        {
            Button btn = BindButton(topBar, $"Filter_{cls}", () =>
            {
                activeClassFilter = cls;
                RefreshCharacterSelectVisuals();
            });
            if (btn != null)
            {
                var img = btn.GetComponent<Image>();
                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (img != null) filterTabImages[cls] = img;
                if (lbl != null) filterTabLabels[cls] = lbl;
            }
        }

        private void BindExistingDossier(Transform card, bool isPlayerOne)
        {
            if (card == null) return;
            if (!isPlayerOne) p2DossierPanel = card.gameObject;

            var slotTxt = card.Find("SlotPill")?.GetComponentInChildren<TextMeshProUGUI>(true);
            var masteryTxt = card.Find("Mastery")?.GetComponent<TextMeshProUGUI>();
            var dogName = card.Find("DogName")?.GetComponent<TextMeshProUGUI>();
            Transform classPill = card.Find("ClassPill");
            var classTxt = classPill != null ? classPill.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            var classBg = classPill != null ? classPill.GetComponent<Image>() : null;
            var bio = card.Find("Bio")?.GetComponent<TextMeshProUGUI>();
            var movesTxt = card.Find("KitBox/MovesTxt")?.GetComponent<TextMeshProUGUI>();

            Image[] barsPow = FindStatRowSegments(card, "PODER");
            Image[] barsSpd = FindStatRowSegments(card, "VELOCIDAD");
            Image[] barsTnk = FindStatRowSegments(card, "AGUANTE");

            int slotNum = isPlayerOne ? 1 : 2;
            Button readyBtn = BindButton(card, "BtnReady", () => ToggleReadySlot(slotNum));
            Image readyImg = readyBtn != null ? readyBtn.GetComponent<Image>() : null;
            TextMeshProUGUI readyTxt = readyBtn != null ? readyBtn.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            if (isPlayerOne)
            {
                p1HeaderTagText = slotTxt;
                p1MasteryText = masteryTxt;
                p1FighterNameText = dogName;
                p1ClassPillText = classTxt;
                p1ClassPillBg = classBg;
                p1BioText = bio;
                p1MovesText = movesTxt;
                p1StatBarsPower = barsPow;
                p1StatBarsSpeed = barsSpd;
                p1StatBarsTank = barsTnk;
                p1ReadyBtnImg = readyImg;
                p1ReadyBtnText = readyTxt;
            }
            else
            {
                p2HeaderTagText = slotTxt;
                p2MasteryText = masteryTxt;
                p2FighterNameText = dogName;
                p2ClassPillText = classTxt;
                p2ClassPillBg = classBg;
                p2BioText = bio;
                p2MovesText = movesTxt;
                p2StatBarsPower = barsPow;
                p2StatBarsSpeed = barsSpd;
                p2StatBarsTank = barsTnk;
                p2ReadyBtnImg = readyImg;
                p2ReadyBtnText = readyTxt;
            }
        }

        private static Image[] FindStatRowSegments(Transform parent, string statName)
        {
            Image[] segs = new Image[10];
            for (int i = 0; i < 10; i++)
                segs[i] = parent.Find($"Seg_{statName}_{i}")?.GetComponent<Image>();
            return segs;
        }

        private void BindExistingRosterCard(Transform dock, string cardName, bool unlocked, DogCharacterId id, string nameUpper, string breedUpper, DogFighterClass cls)
        {
            Transform root = dock.Find(cardName);
            if (root == null) return;

            Transform bodyTr = root.Find("CardBody");
            var w = new RosterCardWidgets
            {
                IsUnlocked = unlocked,
                CharacterId = id,
                FighterClass = cls,
                RootObj = root.gameObject,
                OuterBorderP1 = root.Find("Border1P")?.GetComponent<Image>(),
                OuterBorderP2 = root.Find("Border2P")?.GetComponent<Image>(),
                CardBodyBg = bodyTr != null ? bodyTr.GetComponent<Image>() : null,
                Badge1PObj = root.Find("CursorBadge1P")?.gameObject,
                Badge2PObj = root.Find("CursorBadge2P")?.gameObject,
                Badge2PText = root.Find("CursorBadge2P")?.GetComponentInChildren<TextMeshProUGUI>(true)
            };

            if (bodyTr != null)
            {
                var btn = bodyTr.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    if (unlocked)
                    {
                        btn.onClick.AddListener(() =>
                        {
                            int targetSlot = currentFlow == LobbyFlowType.Online ? 1 : activeMouseCursorSlot;
                            SelectCharacterForSlot(targetSlot, id);
                        });
                    }
                    else
                    {
                        btn.onClick.AddListener(() => HandleStatusMessage($"{nameUpper} ({breedUpper}) se unirá al barrio en una futura actualización."));
                    }
                }

                var trig = bodyTr.GetComponent<EventTrigger>();
                if (trig != null && unlocked)
                {
                    trig.triggers.Clear();
                    var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                    entry.callback.AddListener(evData =>
                    {
                        var pev = evData as PointerEventData;
                        if (pev != null && pev.button == PointerEventData.InputButton.Right && currentFlow != LobbyFlowType.Online)
                            SelectCharacterForSlot(2, id);
                    });
                    trig.triggers.Add(entry);
                }
            }

            rosterCards.Add(w);
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            var mm = GetManager();
            if (mm != null)
            {
                mm.OnStatusMessage -= HandleStatusMessage;
                mm.OnStatusMessage += HandleStatusMessage;
                mm.OnLobbyConnectionChanged -= HandleLobbyConnectionChanged;
                mm.OnLobbyConnectionChanged += HandleLobbyConnectionChanged;
            }
            if (lanIpHintText != null)
            {
                lanIpHintText.text = $"TU IP LAN: {PerretesMatchManager.GetLocalLanIPv4()}  ·  PUERTO UDP 7777";
            }

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                // Volvemos desde una partida Online manteniendo la Lobby conectada!
                EnsureLobbyStateSubscription();
                OpenCharacterSelect(LobbyFlowType.Online);
            }
            else if (mm != null && mm.OpenLocalCharacterSelectOnMenuLoad)
            {
                mm.OpenLocalCharacterSelectOnMenuLoad = false;
                OpenCharacterSelect(LobbyFlowType.Local2P);
            }
            else
            {
                SwitchScreen(MenuScreenState.Home, immediateCamera: true);
            }
        }

        private void OnDestroy()
        {
            if (PerretesMatchManager.Instance != null)
            {
                PerretesMatchManager.Instance.OnStatusMessage -= HandleStatusMessage;
                PerretesMatchManager.Instance.OnLobbyConnectionChanged -= HandleLobbyConnectionChanged;
            }
            if (MatchManager != null)
            {
                MatchManager.OnStatusMessage -= HandleStatusMessage;
                MatchManager.OnLobbyConnectionChanged -= HandleLobbyConnectionChanged;
            }
            UnsubscribeLobbyState();
            ClearPodiumDogs();
        }

        private void HandleLobbyConnectionChanged(bool connected)
        {
            EnsureLobbyStateSubscription();
            if (currentScreen == MenuScreenState.CharacterSelect)
            {
                RefreshCharacterSelectVisuals();
            }
        }

        private void EnsureLobbyStateSubscription()
        {
            var inst = PerretesOnlineLobbyState.Instance;
            if (inst == subscribedLobbyState) return;
            UnsubscribeLobbyState();
            if (inst != null)
            {
                subscribedLobbyState = inst;
                subscribedLobbyState.OnLobbyStateChanged += HandleOnlineLobbyStateChanged;
            }
        }

        private void UnsubscribeLobbyState()
        {
            if (subscribedLobbyState != null)
            {
                subscribedLobbyState.OnLobbyStateChanged -= HandleOnlineLobbyStateChanged;
                subscribedLobbyState = null;
            }
        }

        private void HandleOnlineLobbyStateChanged()
        {
            if (currentScreen == MenuScreenState.CharacterSelect)
            {
                RefreshOnlineLobbyWidgets();
                RefreshHostTimeLimitLabel();
            }
        }

        private void Update()
        {
            AnimatePodiumFeedback(Time.deltaTime);

            // Detectar cuando se sincroniza PerretesOnlineLobbyState en clientes tras conectar
            if (currentScreen == MenuScreenState.CharacterSelect && currentFlow == LobbyFlowType.Online)
            {
                if (PerretesOnlineLobbyState.Instance != subscribedLobbyState)
                {
                    EnsureLobbyStateSubscription();
                    RefreshCharacterSelectVisuals();
                }
            }

            var kb = Keyboard.current;
            if (kb == null) return;

            // Captura de nueva tecla si el usuario esta remapeando controles en Ajustes
            if (isListeningForRebind && currentScreen == MenuScreenState.Settings)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    CancelRebindListen();
                    PerretesAudioManager.Instance?.PlayUiBack();
                    return;
                }
                foreach (var keyCtrl in kb.allKeys)
                {
                    if (keyCtrl != null && keyCtrl.wasPressedThisFrame)
                    {
                        Key k = keyCtrl.keyCode;
                        if (k == Key.None || k == Key.Escape) continue;
                        PerretesControlBindings.SetKey(rebindPlayerSlot, rebindTargetAction, k);
                        isListeningForRebind = false;
                        PerretesAudioManager.Instance?.PlayUiConfirm();
                        RefreshControlsRebindWidgets();
                        return;
                    }
                }
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame && currentScreen != MenuScreenState.Home)
            {
                var mmEsc = GetManager();
                if (mmEsc != null && mmEsc.IsInOnlineLobby) mmEsc.LeaveOnlineLobby();
                PerretesAudioManager.Instance?.PlayUiBack();
                SwitchScreen(MenuScreenState.Home);
                return;
            }

            if (currentScreen == MenuScreenState.CharacterSelect)
            {
                // Si el usuario esta escribiendo una IP en un InputField, no robar teclas
                var ev = EventSystem.current;
                if (ev != null && ev.currentSelectedGameObject != null &&
                    ev.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
                {
                    return;
                }

                if (kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                    CycleRosterSelection(1, kb.aKey.wasPressedThisFrame ? -1 : 1);
                if (kb.fKey.wasPressedThisFrame)
                    ToggleReadySlot(1);

                if (currentFlow != LobbyFlowType.Online)
                {
                    if (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                        CycleRosterSelection(2, kb.leftArrowKey.wasPressedThisFrame ? -1 : 1);
                    if (kb.jKey.wasPressedThisFrame)
                        ToggleReadySlot(2);
                    if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                        OnLaunchOfflineMatchClicked();
                }
            }
        }

        private void HandleStatusMessage(string msg)
        {
            if (statusFooterText != null) statusFooterText.text = msg;
        }

        // =====================================================================
        // TRANSICIONES DE PANTALLA, CAMARA DEL DIORAMA Y PODIOS 3D
        // =====================================================================
        private void SwitchScreen(MenuScreenState next, bool immediateCamera = false)
        {
            currentScreen = next;
            if (screenHomeRoot != null) screenHomeRoot.SetActive(next == MenuScreenState.Home);
            if (screenCssRoot != null) screenCssRoot.SetActive(next == MenuScreenState.CharacterSelect);
            if (screenSettingsRoot != null) screenSettingsRoot.SetActive(next == MenuScreenState.Settings);

            if (DioramaController != null)
            {
                var camMode = next == MenuScreenState.CharacterSelect
                    ? MainMenuDioramaController.CameraFocusMode.CharacterSelect
                    : (next == MenuScreenState.Settings
                        ? MainMenuDioramaController.CameraFocusMode.SettingsCorner
                        : MainMenuDioramaController.CameraFocusMode.HomeSaloon);
                DioramaController.SetCameraFocus(camMode, immediateCamera);
            }

            if (next == MenuScreenState.Settings) RefreshSettingsWidgets();
            Refresh3DPodiumShowroom();
            if (next == MenuScreenState.CharacterSelect) RefreshCharacterSelectVisuals();
        }

        private void OpenCharacterSelect(LobbyFlowType flow)
        {
            currentFlow = flow;
            activeMouseCursorSlot = 1;
            p1LockedReady = false;
            p2LockedReady = flow == LobbyFlowType.Training;
            activeClassFilter = DogFighterClass.All;

            SwitchScreen(MenuScreenState.CharacterSelect);

            if (flow == LobbyFlowType.Online)
                HandleStatusMessage("ONLINE: Elige perro, escoge la Arena si creas sala o únete por IP.");
            else if (flow == LobbyFlowType.Local2P)
                HandleStatusMessage("LOCAL 2P: Elige perro para 1P y 2P (clic o A/D y Flechas), selecciona Arena y ¡A PELEAR!");
            else
                HandleStatusMessage("ENTRENAMIENTO: Prueba a Lola o a Dafne contra el Maniquí regenerable en cualquier Arena.");
        }

        private void Refresh3DPodiumShowroom()
        {
            bool isHomeOrSettings = currentScreen == MenuScreenState.Home || currentScreen == MenuScreenState.Settings;
            bool showP1 = currentScreen == MenuScreenState.CharacterSelect;
            bool showP2 = currentScreen == MenuScreenState.CharacterSelect && currentFlow != LobbyFlowType.Online;

            if (PodiumBaseHome != null) PodiumBaseHome.SetActive(isHomeOrSettings);
            if (PodiumBaseP1 != null) PodiumBaseP1.SetActive(showP1);
            if (PodiumBaseP2 != null) PodiumBaseP2.SetActive(showP2);

            ClearPodiumDogs();

            if (isHomeOrSettings && PodiumSpotHome != null)
            {
                previewDogHome = SpawnShowroomDog(homeShowcaseDog, PodiumSpotHome, 44f);
            }
            else if (showP1)
            {
                if (PodiumSpotP1 != null)
                {
                    float yaw1 = showP2 ? -46f : -28f;
                    previewDogP1 = SpawnShowroomDog(p1Choice, PodiumSpotP1, yaw1);
                }
                if (showP2 && PodiumSpotP2 != null)
                {
                    previewDogP2 = SpawnShowroomDog(p2Choice, PodiumSpotP2, 46f);
                }
            }

            if (Application.isPlaying && PerretesGraphicsManager.Instance != null)
            {
                PerretesGraphicsManager.Instance.ApplyAllSavedGraphics(applyDisplayResolution: false);
            }
        }

        private GameObject SpawnShowroomDog(DogCharacterId id, Transform spot, float yawLocalDeg)
        {
            var mm = GetManager();
            if (mm == null || spot == null) return null;
            GameObject prefab = mm.GetPrefabForCharacter(id);
            if (prefab == null) return null;

            GameObject go = Instantiate(prefab, spot.position, spot.rotation);
            go.name = $"Showroom3D_{id}";

            var netF = go.GetComponent<DogNetworkFighter>();
            if (netF != null) { netF.enabled = false; Destroy(netF); }
            var netO = go.GetComponent<NetworkObject>();
            if (netO != null) Destroy(netO);
            var combat = go.GetComponent<DogCombatController>();
            if (combat != null) { combat.enabled = false; Destroy(combat); }
            var hp = go.GetComponent<DogHealthAndStatus>();
            if (hp != null) { hp.enabled = false; Destroy(hp); }

            var mov = go.GetComponent<DogFighterMovement25D>();
            float modelOffset = mov != null ? mov.ModelYawOffsetDegrees : 0f;
            if (mov != null) { mov.enabled = false; Destroy(mov); }
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) { cc.enabled = false; Destroy(cc); }

            // Orientacion heroica 3/4 hacia camara DESPUES de desactivar DogFighterMovement25D
            go.transform.rotation = spot.rotation * Quaternion.Euler(0f, yawLocalDeg + modelOffset, 0f);

            var blunt = go.transform.Find("Blunt");
            if (blunt != null) blunt.gameObject.SetActive(false);
            var libro = go.transform.Find("Libro");
            if (libro != null) libro.gameObject.SetActive(false);

            go.transform.localScale *= 1.15f;

            var procAnim = go.GetComponent<DogProceduralAnimator25D>();
            if (procAnim != null)
            {
                procAnim.InitializeIfNeeded();
                procAnim.TriggerProceduralBite(0.08f, 0.11f, 0.18f);
            }
            return go;
        }

        private void ClearPodiumDogs()
        {
            if (previewDogHome != null) { Destroy(previewDogHome); previewDogHome = null; }
            if (previewDogP1 != null) { Destroy(previewDogP1); previewDogP1 = null; }
            if (previewDogP2 != null) { Destroy(previewDogP2); previewDogP2 = null; }
        }

        private void AnimatePodiumFeedback(float dt)
        {
            if (podiumBounceTimerP1 > 0f)
            {
                podiumBounceTimerP1 = Mathf.Max(0f, podiumBounceTimerP1 - dt * 4.5f);
                if (previewDogP1 != null && PodiumSpotP1 != null)
                    previewDogP1.transform.position = PodiumSpotP1.position + Vector3.up * (Mathf.Sin((1f - podiumBounceTimerP1) * Mathf.PI) * 0.15f);
            }
            if (podiumBounceTimerP2 > 0f)
            {
                podiumBounceTimerP2 = Mathf.Max(0f, podiumBounceTimerP2 - dt * 4.5f);
                if (previewDogP2 != null && PodiumSpotP2 != null)
                    previewDogP2.transform.position = PodiumSpotP2.position + Vector3.up * (Mathf.Sin((1f - podiumBounceTimerP2) * Mathf.PI) * 0.15f);
            }
        }

        private void TriggerDogTauntOnPodium(int slot)
        {
            GameObject target = slot == 1 ? previewDogP1 : previewDogP2;
            if (target != null)
            {
                var proc = target.GetComponent<DogProceduralAnimator25D>();
                if (proc != null) proc.TriggerProceduralBite(0.07f, 0.12f, 0.18f);
            }
            if (slot == 1) podiumBounceTimerP1 = 1f;
            else podiumBounceTimerP2 = 1f;
        }

        // =====================================================================
        // CONSTRUCCION DE INTERFACES ESTILIZADAS (COMIC STICKERS + TMP BANGERS)
        // =====================================================================
        private void BuildAllScreens()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            BuildHomeScreen();
            BuildCharacterSelectScreen();
            BuildSettingsScreen();

            // Ticker inferior estilizado
            GameObject footerBg = CreateComicCard(transform, "FooterTicker", new Color(0.06f, 0.05f, 0.10f, 0.90f), addHalftone: false, addDropShadow: false);
            PlaceAnchored(footerBg.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1860f, 32f));
            statusFooterText = PerretesCartoonUIArt.CreateTMP(
                footerBg.transform, "StatusText",
                "RACHIDIA STREET DOG FIGHTS · TORRE CURIS BATTLE JUMPERS — ¡ELIGE MODO Y SALTA A LA ARENA!",
                15f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.HeaderFont
            );
            Stretch(statusFooterText.rectTransform, 14f, 0f);
        }

        // ---------------------------------------------------------------------
        // 1. HOME: TARJETAS CALLEJERAS FLOTANTES A LA IZQ. + SALOON 3D CON TITULO A LA DER.
        // ---------------------------------------------------------------------
        private void BuildHomeScreen()
        {
            screenHomeRoot = new GameObject("Screen_Home", typeof(RectTransform));
            screenHomeRoot.transform.SetParent(transform, false);
            Stretch(screenHomeRoot.GetComponent<RectTransform>(), 0f, 0f);

            // Etiqueta inclinada estilo sticker en la esquina superior izquierda (dejando libre el gran letrero 3D del Saloon!)
            GameObject crestPill = CreateSkewedTag(screenHomeRoot.transform, "TopCrestPill", ColSunsetGold, "EDICIÓN CALLEJERA 2.5D", 22f, ColInk);
            var crestRt = crestPill.GetComponent<RectTransform>();
            PlaceAnchored(crestRt, new Vector2(0f, 1f), new Vector2(215f, -58f), new Vector2(350f, 44f));
            crestRt.localRotation = Quaternion.Euler(0f, 0f, -2.2f);

            // Sub-etiqueta juguetona con el espiritu del juego
            GameObject miniSub = CreateComicCard(screenHomeRoot.transform, "MiniTagCard", new Color(0.08f, 0.07f, 0.14f, 0.88f), addHalftone: false, addDropShadow: true);
            PlaceAnchored(miniSub.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(315f, -116f), new Vector2(545f, 42f));
            var miniTxt = PerretesCartoonUIArt.CreateTMP(miniSub.transform, "Txt", "LOLA vs DAFNE  ·  DIBUJO TÉCNICO, LIBROS Y PORROS", 17f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.HeaderFont);
            Stretch(miniTxt.rectTransform, 10f, 0f);

            // LOS 5 BOTONES PRINCIPALES EN ORDEN EXACTO — Stickers flotantes sin caja pesada detras!
            CreateStreetMenuButton(
                screenHomeRoot.transform, "Btn1_Online",
                "JUGAR MULTIJUGADOR ONLINE",
                "Salas hasta 4 perretes · Host o Unirse por IP",
                "ONLINE", ColOnlineBlue,
                yFromTop: -222f, tiltDeg: -1.1f,
                () => OpenCharacterSelect(LobbyFlowType.Online)
            );

            CreateStreetMenuButton(
                screenHomeRoot.transform, "Btn2_Local",
                "JUGAR EN LOCAL",
                "1 contra 1 en el mismo PC · Teclado o Mandos",
                "2P VERSUS", ColSunsetGold,
                yFromTop: -366f, tiltDeg: 0.7f,
                () => OpenCharacterSelect(LobbyFlowType.Local2P)
            );

            CreateStreetMenuButton(
                screenHomeRoot.transform, "Btn3_Train",
                "ENTRENAR",
                "Prueba perros, combos y proyectiles contra el Maniquí",
                "DOJO", ColFaberGreen,
                yFromTop: -510f, tiltDeg: -0.9f,
                () => OpenCharacterSelect(LobbyFlowType.Training)
            );

            CreateStreetMenuButton(
                screenHomeRoot.transform, "Btn4_Settings",
                "AJUSTES",
                "Sonido, pantalla completa, calidad gráfica y ayudas",
                "CONFIG", ColComicViolet,
                yFromTop: -654f, tiltDeg: 0.6f,
                () => SwitchScreen(MenuScreenState.Settings)
            );

            CreateStreetMenuButton(
                screenHomeRoot.transform, "Btn5_Quit",
                "CERRAR JUEGO",
                "Salir al escritorio",
                "SALIR", ColQuitRed,
                yFromTop: -798f, tiltDeg: -0.7f,
                QuitGame
            );

            // Sticker compacto abajo-derecha para cambiar el perrete que posa frente al Saloon
            Button swapHeroBtn = CreateComicActionButton(
                screenHomeRoot.transform, "BtnSwapHero",
                "CAMBIAR PERRETE DEL SALOON >>", 21f,
                ColSunsetGold, ColInk, baseTilt: 1.4f, hoverSlideX: 0f,
                () =>
                {
                    homeShowcaseDog = homeShowcaseDog == DogCharacterId.Lola ? DogCharacterId.Dafne : DogCharacterId.Lola;
                    Refresh3DPodiumShowroom();
                }
            );
            PlaceAnchored(swapHeroBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-240f, 84f), new Vector2(370f, 56f));
        }

        private void CreateStreetMenuButton(
            Transform parent,
            string name,
            string title,
            string subtitle,
            string badgeText,
            Color accent,
            float yFromTop,
            float tiltDeg,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(StylizedButtonJuice));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            PlaceAnchored(rt, new Vector2(0f, 1f), new Vector2(328f, yFromTop), new Vector2(575f, 118f));
            rt.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);

            // Sombra dura tipo comic (+8, -8)
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = ColInkShadow;
            shadow.effectDistance = new Vector2(8f, -8f);

            var bg = go.GetComponent<Image>();
            PerretesCartoonUIArt.ApplyComicImage(bg, ColCardDark);

            // Trama halftone sutil encima
            AddHalftoneLayer(go.transform, new Color(accent.r, accent.g, accent.b, 0.25f));

            // Franja gruesa lateral con color vivo
            GameObject stripe = CreateComicCard(go.transform, "ColorStripe", accent, addHalftone: false, addDropShadow: false);
            PlaceAnchored(stripe.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(20f, 106f));

            // Etiqueta inclinada arriba-derecha
            GameObject pill = CreateSkewedTag(go.transform, "Badge", accent, badgeText, 16f, ColInk);
            var pillRt = pill.GetComponent<RectTransform>();
            PlaceAnchored(pillRt, new Vector2(1f, 1f), new Vector2(-78f, -26f), new Vector2(118f, 30f));
            pillRt.localRotation = Quaternion.Euler(0f, 0f, 2.5f);

            // Titulo en Bangers SDF (comic arcade con contorno de tinta)
            var tMain = PerretesCartoonUIArt.CreateTMP(go.transform, "Title", title, 34f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(tMain.rectTransform, new Vector2(0f, 1f), new Vector2(280f, -43f), new Vector2(465f, 44f));

            // Subtitulo limpio en Roboto-Bold
            var tSub = PerretesCartoonUIArt.CreateTMP(go.transform, "Subtitle", subtitle, 15.5f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.BodyFont);
            PlaceAnchored(tSub.rectTransform, new Vector2(0f, 0f), new Vector2(302f, 29f), new Vector2(510f, 26f));

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.22f, 1.22f, 1.26f, 1f);
            cols.pressedColor = new Color(0.88f, 0.90f, 0.96f, 1f);
            btn.colors = cols;
            btn.onClick.AddListener(onClick);

            var juice = go.GetComponent<StylizedButtonJuice>();
            juice.BaseTiltDeg = tiltDeg;
            juice.HoverTiltDeg = tiltDeg + (tiltDeg >= 0f ? 1.2f : -1.2f);
            juice.HoverScale = 1.048f;
            juice.HoverSlideX = 18f;
        }

        // ---------------------------------------------------------------------
        // 2. SELECTOR MULTIVERSUS ESTILIZADO (COMIC DOSSIERS + PODIOS 3D EN CALLE)
        // ---------------------------------------------------------------------
        private void BuildCharacterSelectScreen()
        {
            screenCssRoot = new GameObject("Screen_CharacterSelect", typeof(RectTransform));
            screenCssRoot.transform.SetParent(transform, false);
            Stretch(screenCssRoot.GetComponent<RectTransform>(), 0f, 0f);

            // A) Barra superior estilo Arcade Banner
            GameObject topBar = CreateComicCard(screenCssRoot.transform, "TopHeaderBar", new Color(0.07f, 0.06f, 0.13f, 0.92f), addHalftone: true, addDropShadow: true);
            PlaceAnchored(topBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1860f, 78f));

            Button backBtn = CreateComicActionButton(topBar.transform, "BtnBackHome", "< SALOON", 24f, ColCardSoft, ColCream, -1.0f, 0f, OnBackHomeFromCssClicked);
            PlaceAnchored(backBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(154f, 50f));

            GameObject modePill = CreateSkewedTag(topBar.transform, "ModeBadge", ColSunsetGold, "VERSUS LOCAL 2P", 26f, ColInk);
            cssModeBadgeBg = modePill.GetComponent<Image>();
            cssModeTitleText = modePill.GetComponentInChildren<TextMeshProUGUI>();
            PlaceAnchored(modePill.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(345f, 0f), new Vector2(310f, 52f));

            // Filtros de Clase estilo MultiVersus
            filterTabImages.Clear();
            filterTabLabels.Clear();
            CreateClassFilterTab(topBar.transform, DogFighterClass.All, "TODOS", -185f);
            CreateClassFilterTab(topBar.transform, DogFighterClass.Tank, "TANQUE", -40f);
            CreateClassFilterTab(topBar.transform, DogFighterClass.Assassin, "ASESINA", 112f);

            // Postal / Selector de Arena Multi-Escena
            GameObject arenaBox = CreateComicCard(topBar.transform, "ArenaSelectorBox", ColCardWarm, addHalftone: false, addDropShadow: false);
            PlaceAnchored(arenaBox.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-285f, 0f), new Vector2(540f, 60f));

            GameObject aStripe = new GameObject("ArenaAccent", typeof(RectTransform), typeof(Image));
            aStripe.transform.SetParent(arenaBox.transform, false);
            arenaAccentBar = aStripe.GetComponent<Image>();
            arenaAccentBar.color = ColSunsetGold;
            PlaceAnchored(aStripe.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(510f, 5f));

            Button prevArenaBtn = CreateComicActionButton(arenaBox.transform, "BtnPrevArena", "<", 26f, ColCardSoft, ColCream, 0f, 0f, () => CycleArena(-1));
            PlaceAnchored(prevArenaBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(30f, 2f), new Vector2(44f, 42f));

            Button nextArenaBtn = CreateComicActionButton(arenaBox.transform, "BtnNextArena", ">", 26f, ColCardSoft, ColCream, 0f, 0f, () => CycleArena(1));
            PlaceAnchored(nextArenaBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-30f, 2f), new Vector2(44f, 42f));

            arenaNameText = PerretesCartoonUIArt.CreateTMP(arenaBox.transform, "ArenaName", "ARENA: CAÑÓN DEL DESIERTO", 22f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(arenaNameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(420f, 26f));

            arenaSubText = PerretesCartoonUIArt.CreateTMP(arenaBox.transform, "ArenaSub", "SampleScene", 13f, TextAlignmentOptions.Center, ColMuted, PerretesCartoonUIArt.BodyFont);
            PlaceAnchored(arenaSubText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(420f, 20f));

            // B) Dossiers laterales de luchadores (dejando libre el centro para los 2 perros 3D frente al Saloon!)
            BuildFighterDossierCard(screenCssRoot.transform, isPlayerOne: true, anchoredX: -700f, accentColor: ColP1Cyan);
            BuildFighterDossierCard(screenCssRoot.transform, isPlayerOne: false, anchoredX: 700f, accentColor: ColP2Coral);
            BuildOnlineConnectionCard(screenCssRoot.transform, anchoredX: 700f);
            BuildOnlineLobbyRoomPanel(screenCssRoot.transform, anchoredX: 700f);

            // C) Parrilla inferior estilo MultiVersus + sello ¡A PELEAR!
            BuildBottomRosterDock(screenCssRoot.transform);
        }

        private void CreateClassFilterTab(Transform parent, DogFighterClass cls, string label, float offsetX)
        {
            Button btn = CreateComicActionButton(parent, $"Filter_{cls}", label, 18f, ColCardSoft, ColCream, 0f, 0f, () =>
            {
                activeClassFilter = cls;
                RefreshCharacterSelectVisuals();
            }, useSkewed: true);
            PlaceAnchored(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(offsetX, 0f), new Vector2(138f, 44f));
            filterTabImages[cls] = btn.GetComponent<Image>();
            filterTabLabels[cls] = btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildFighterDossierCard(Transform parent, bool isPlayerOne, float anchoredX, Color accentColor)
        {
            GameObject card = CreateComicCard(parent, isPlayerOne ? "Dossier_1P" : "Dossier_2P", ColCardDark, addHalftone: true, addDropShadow: true);
            var cardRt = card.GetComponent<RectTransform>();
            PlaceAnchored(cardRt, new Vector2(0.5f, 0.5f), new Vector2(anchoredX, 62f), new Vector2(465f, 515f));
            cardRt.localRotation = Quaternion.Euler(0f, 0f, isPlayerOne ? -0.9f : 0.9f);

            if (!isPlayerOne) p2DossierPanel = card;

            // Franja de color superior
            GameObject topRibbon = CreateComicCard(card.transform, "TopAccent", accentColor, addHalftone: false, addDropShadow: false);
            PlaceAnchored(topRibbon.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(445f, 14f));

            // Pastilla 1P/2P + Maestria
            GameObject slotPill = CreateSkewedTag(card.transform, "SlotPill", accentColor, isPlayerOne ? "JUGADOR 1 (1P)" : "JUGADOR 2 (2P)", 18f, ColInk);
            PlaceAnchored(slotPill.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(115f, -46f), new Vector2(190f, 34f));
            var slotTxt = slotPill.GetComponentInChildren<TextMeshProUGUI>();

            var masteryTxt = PerretesCartoonUIArt.CreateTMP(card.transform, "Mastery", "MAESTRÍA NV. 15", 17f, TextAlignmentOptions.MidlineRight, ColSunsetGold, PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            PlaceAnchored(masteryTxt.rectTransform, new Vector2(1f, 1f), new Vector2(-115f, -46f), new Vector2(180f, 28f));

            // Nombre gigante estilo comic
            var dogName = PerretesCartoonUIArt.CreateTMP(card.transform, "DogName", "LOLA", 56f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(dogName.rectTransform, new Vector2(0f, 1f), new Vector2(232f, -104f), new Vector2(420f, 60f));

            GameObject classPill = CreateSkewedTag(card.transform, "ClassPill", ColSunsetGold, "TANQUE · LABRADOR", 15f, ColInk);
            PlaceAnchored(classPill.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(160f, -152f), new Vector2(280f, 32f));
            var classTxt = classPill.GetComponentInChildren<TextMeshProUGUI>();

            // Bio con personalidad
            var bio = PerretesCartoonUIArt.CreateTMP(card.transform, "Bio", "", 15.5f, TextAlignmentOptions.TopLeft, ColCream, PerretesCartoonUIArt.BodyFont);
            bio.textWrappingMode = TextWrappingModes.Normal;
            PlaceAnchored(bio.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -216f), new Vector2(416f, 76f));

            // Barras de estadisticas
            Image[] barsPow = BuildStatRow(card.transform, "PODER", -278f, ColArcadeOrange);
            Image[] barsSpd = BuildStatRow(card.transform, "VELOCIDAD", -312f, ColP1Cyan);
            Image[] barsTnk = BuildStatRow(card.transform, "AGUANTE", -346f, ColFaberGreen);

            // Kit de habilidades
            GameObject kitBox = CreateComicCard(card.transform, "KitBox", ColCardWarm, addHalftone: false, addDropShadow: false);
            PlaceAnchored(kitBox.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -402f), new Vector2(422f, 54f));
            var movesTxt = PerretesCartoonUIArt.CreateTMP(kitBox.transform, "MovesTxt", "", 15f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.HeaderFont);
            movesTxt.textWrappingMode = TextWrappingModes.Normal;
            Stretch(movesTxt.rectTransform, 10f, 4f);

            int slotNum = isPlayerOne ? 1 : 2;
            Button readyBtn = CreateComicActionButton(card.transform, "BtnReady", "¡CONFIRMAR LUCHADOR!", 24f, accentColor, ColInk, 0f, 0f, () => ToggleReadySlot(slotNum));
            PlaceAnchored(readyBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(422f, 54f));

            if (isPlayerOne)
            {
                p1HeaderTagText = slotTxt;
                p1MasteryText = masteryTxt;
                p1FighterNameText = dogName;
                p1ClassPillText = classTxt;
                p1ClassPillBg = classPill.GetComponent<Image>();
                p1BioText = bio;
                p1MovesText = movesTxt;
                p1StatBarsPower = barsPow;
                p1StatBarsSpeed = barsSpd;
                p1StatBarsTank = barsTnk;
                p1ReadyBtnImg = readyBtn.GetComponent<Image>();
                p1ReadyBtnText = readyBtn.GetComponentInChildren<TextMeshProUGUI>();
            }
            else
            {
                p2HeaderTagText = slotTxt;
                p2MasteryText = masteryTxt;
                p2FighterNameText = dogName;
                p2ClassPillText = classTxt;
                p2ClassPillBg = classPill.GetComponent<Image>();
                p2BioText = bio;
                p2MovesText = movesTxt;
                p2StatBarsPower = barsPow;
                p2StatBarsSpeed = barsSpd;
                p2StatBarsTank = barsTnk;
                p2ReadyBtnImg = readyBtn.GetComponent<Image>();
                p2ReadyBtnText = readyBtn.GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        private Image[] BuildStatRow(Transform parent, string statName, float yFromTop, Color barColor)
        {
            var lbl = PerretesCartoonUIArt.CreateTMP(parent, $"Stat_{statName}", statName, 15f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(82f, yFromTop), new Vector2(115f, 22f));

            Image[] segments = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                var seg = new GameObject($"Seg_{statName}_{i}", typeof(RectTransform), typeof(Image));
                seg.transform.SetParent(parent, false);
                var img = seg.GetComponent<Image>();
                img.color = barColor;
                var srt = seg.GetComponent<RectTransform>();
                PlaceAnchored(srt, new Vector2(0f, 1f), new Vector2(150f + i * 29f, yFromTop), new Vector2(23f, 15f));
                srt.localRotation = Quaternion.Euler(0f, 0f, -8f);
                segments[i] = img;
            }
            return segments;
        }

        private void BuildOnlineConnectionCard(Transform parent, float anchoredX)
        {
            onlineConnectPanel = CreateComicCard(parent, "OnlineConnectCard", ColCardDark, addHalftone: true, addDropShadow: true);
            var rt = onlineConnectPanel.GetComponent<RectTransform>();
            PlaceAnchored(rt, new Vector2(0.5f, 0.5f), new Vector2(anchoredX, 62f), new Vector2(465f, 515f));
            rt.localRotation = Quaternion.Euler(0f, 0f, 0.9f);

            GameObject topBar = CreateComicCard(onlineConnectPanel.transform, "TopAccent", ColOnlineBlue, addHalftone: false, addDropShadow: false);
            PlaceAnchored(topBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(445f, 14f));

            var title = PerretesCartoonUIArt.CreateTMP(onlineConnectPanel.transform, "Title", "SALA MULTIJUGADOR ONLINE", 30f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(420f, 36f));

            lanIpHintText = PerretesCartoonUIArt.CreateTMP(onlineConnectPanel.transform, "LanHint", "TU IP LAN: 127.0.0.1", 15f, TextAlignmentOptions.Center, ColP1Cyan, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(lanIpHintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(420f, 24f));

            // HOST
            GameObject hostBox = CreateComicCard(onlineConnectPanel.transform, "HostBox", ColCardWarm, addHalftone: false, addDropShadow: false);
            PlaceAnchored(hostBox.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(422f, 130f));

            var hDesc = PerretesCartoonUIArt.CreateTMP(hostBox.transform, "HDesc", "CREAR SALA ONLINE MUNDIAL (UNITY RELAY)\nGenera un Código de Sala para hasta 4 perros", 14.5f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.BodyFont);
            hDesc.textWrappingMode = TextWrappingModes.Normal;
            PlaceAnchored(hDesc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(395f, 44f));

            Button btnHost = CreateComicActionButton(hostBox.transform, "BtnStartHost", "CREAR SALA RELAY >>", 22f, ColFaberGreen, ColInk, 0f, 0f, OnOnlineHostClicked);
            PlaceAnchored(btnHost.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(382f, 52f));

            // CLIENTE
            GameObject joinBox = CreateComicCard(onlineConnectPanel.transform, "JoinBox", ColCardWarm, addHalftone: false, addDropShadow: false);
            PlaceAnchored(joinBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(422f, 218f));

            var jTitle = PerretesCartoonUIArt.CreateTMP(joinBox.transform, "JTitle", "UNIRSE CON CÓDIGO DE SALA (O IP)", 19f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(jTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(395f, 26f));

            var ipLbl = PerretesCartoonUIArt.CreateTMP(joinBox.transform, "IpLbl", "Código/IP:", 15f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(ipLbl.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -68f), new Vector2(94f, 26f));
            ipInputField = CreateTMPInputField(joinBox.transform, "InputIP", "", new Vector2(58f, -68f), new Vector2(262f, 38f));
            if (ipInputField.placeholder is TextMeshProUGUI ph) ph.text = "Ej: K8P3QX  o  127.0.0.1";

            var portLbl = PerretesCartoonUIArt.CreateTMP(joinBox.transform, "PortLbl", "Puerto IP:", 15f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(portLbl.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -116f), new Vector2(94f, 26f));
            portInputField = CreateTMPInputField(joinBox.transform, "InputPort", "7777", new Vector2(-12f, -116f), new Vector2(124f, 38f));

            Button btnJoin = CreateComicActionButton(joinBox.transform, "BtnJoinClient", "UNIRSE A LA LOBBY >>", 22f, ColOnlineBlue, ColCream, 0f, 0f, OnOnlineJoinClicked);
            PlaceAnchored(btnJoin.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(382f, 52f));
        }

        private void OnToggleRuleModeClicked()
        {
            var mm = PerretesMatchManager.Instance ?? MatchManager;
            if (mm != null)
            {
                PerretesMatchRuleMode next = mm.ConfiguredRuleMode == PerretesMatchRuleMode.Normal
                    ? PerretesMatchRuleMode.Cadenas
                    : PerretesMatchRuleMode.Normal;
                mm.SetConfiguredRuleMode(next);
            }
            RefreshHostTimeLimitLabel();
        }

        private void OnCycleMatchTimeLimitClicked()
        {
            selectedMatchTimeIndex = (selectedMatchTimeIndex + 1) % MatchTimeOptionsSeconds.Length;
            int sec = MatchTimeOptionsSeconds[selectedMatchTimeIndex];
            var mm = PerretesMatchManager.Instance ?? MatchManager;
            if (mm != null)
            {
                mm.SetConfiguredMatchTimeLimit(sec);
            }
            RefreshHostTimeLimitLabel();
        }

        private void RefreshHostTimeLimitLabel()
        {
            var mm = PerretesMatchManager.Instance ?? MatchManager;
            var lobby = PerretesOnlineLobbyState.Instance;
            bool inOnline = lobby != null && lobby.IsSpawned;
            bool isHost = !inOnline || lobby.IsServer;

            PerretesMatchRuleMode mode = inOnline
                ? (PerretesMatchRuleMode)lobby.MatchRuleMode.Value
                : (mm != null ? mm.ConfiguredRuleMode : PerretesMatchRuleMode.Normal);

            int sec = inOnline
                ? lobby.MatchTimeLimitSeconds.Value
                : (mm != null ? mm.ConfiguredMatchTimeLimitSeconds : MatchTimeOptionsSeconds[selectedMatchTimeIndex]);

            string modeTxt = mode == PerretesMatchRuleMode.Cadenas ? "MODO: CADENAS" : "MODO: NORMAL";
            string timeTxt = mode == PerretesMatchRuleMode.Cadenas
                ? "CADENAS: 1:00"
                : $"TIEMPO: {(sec <= 0 ? "SIN LÍMITE" : $"{sec / 60}:{sec % 60:00}")}";

            if (hostRuleModeBtn != null) hostRuleModeBtn.interactable = isHost;
            if (hostTimeLimitBtn != null) hostTimeLimitBtn.interactable = isHost && mode != PerretesMatchRuleMode.Cadenas;
            if (hostRuleModeBtnText != null) hostRuleModeBtnText.text = modeTxt;
            if (hostTimeLimitBtnText != null) hostTimeLimitBtnText.text = timeTxt;
            if (localRuleModeBtnText != null) localRuleModeBtnText.text = modeTxt;
            if (localTimeLimitBtnText != null) localTimeLimitBtnText.text = timeTxt;
        }

        private void EnsureOnlineLobbyRuleButtons(Transform lobbyTr)
        {
            if (lobbyTr == null) return;
            // Ajustar ArenaVoteBox ligeramente arriba para dejar hueco limpio a los botones de Modo y Tiempo
            Transform voteTr = lobbyTr.Find("ArenaVoteBox");
            if (voteTr != null)
            {
                PlaceAnchored(voteTr.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(426f, 114f));
            }
            hostRuleModeBtn = BindButton(lobbyTr, "BtnLobbyRuleMode", OnToggleRuleModeClicked);
            if (hostRuleModeBtn == null)
            {
                hostRuleModeBtn = CreateComicActionButton(lobbyTr, "BtnLobbyRuleMode", "MODO: NORMAL", 14f, ColP1Cyan, ColInk, 0f, 0f, OnToggleRuleModeClicked);
                PlaceAnchored(hostRuleModeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-108f, 88f), new Vector2(206f, 32f));
            }
            hostRuleModeBtnText = hostRuleModeBtn.GetComponentInChildren<TextMeshProUGUI>(true);

            hostTimeLimitBtn = BindButton(lobbyTr, "BtnLobbyTimeLimit", OnCycleMatchTimeLimitClicked);
            if (hostTimeLimitBtn == null)
            {
                hostTimeLimitBtn = CreateComicActionButton(lobbyTr, "BtnLobbyTimeLimit", "TIEMPO: 2:00", 14f, ColSunsetGold, ColInk, 0f, 0f, OnCycleMatchTimeLimitClicked);
                PlaceAnchored(hostTimeLimitBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(108f, 88f), new Vector2(206f, 32f));
            }
            hostTimeLimitBtnText = hostTimeLimitBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            RefreshHostTimeLimitLabel();
        }

        private void EnsureLocalMatchRulesBar(Transform dock)
        {
            if (dock == null) return;
            Transform existing = dock.Find("LocalMatchRulesBar");
            if (existing != null)
            {
                localMatchRulesBar = existing.gameObject;
                Button bR = BindButton(existing, "BtnLocalRuleMode", OnToggleRuleModeClicked);
                Button bT = BindButton(existing, "BtnLocalTimeLimit", OnCycleMatchTimeLimitClicked);
                if (bR != null) localRuleModeBtnText = bR.GetComponentInChildren<TextMeshProUGUI>(true);
                if (bT != null) localTimeLimitBtnText = bT.GetComponentInChildren<TextMeshProUGUI>(true);
                RefreshHostTimeLimitLabel();
                return;
            }

            localMatchRulesBar = new GameObject("LocalMatchRulesBar", typeof(RectTransform));
            localMatchRulesBar.transform.SetParent(dock, false);
            PlaceAnchored(localMatchRulesBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(115f, -26f), new Vector2(430f, 36f));

            Button btnLR = CreateComicActionButton(localMatchRulesBar.transform, "BtnLocalRuleMode", "MODO: NORMAL", 15f, ColP1Cyan, ColInk, 0f, 0f, OnToggleRuleModeClicked);
            PlaceAnchored(btnLR.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-108f, 0f), new Vector2(204f, 34f));
            localRuleModeBtnText = btnLR.GetComponentInChildren<TextMeshProUGUI>(true);

            Button btnLT = CreateComicActionButton(localMatchRulesBar.transform, "BtnLocalTimeLimit", "TIEMPO: 2:00", 15f, ColSunsetGold, ColInk, 0f, 0f, OnCycleMatchTimeLimitClicked);
            PlaceAnchored(btnLT.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(108f, 0f), new Vector2(204f, 34f));
            localTimeLimitBtnText = btnLT.GetComponentInChildren<TextMeshProUGUI>(true);
            RefreshHostTimeLimitLabel();
        }

        private void BuildOnlineLobbyRoomPanel(Transform parent, float anchoredX)
        {
            onlineLobbyRoomPanel = CreateComicCard(parent, "OnlineLobbyRoomPanel", ColCardDark, addHalftone: true, addDropShadow: true);
            var rt = onlineLobbyRoomPanel.GetComponent<RectTransform>();
            PlaceAnchored(rt, new Vector2(0.5f, 0.5f), new Vector2(anchoredX, 62f), new Vector2(465f, 515f));
            rt.localRotation = Quaternion.Euler(0f, 0f, 0.9f);

            GameObject topBar = CreateComicCard(onlineLobbyRoomPanel.transform, "TopAccent", ColP1Cyan, addHalftone: false, addDropShadow: false);
            PlaceAnchored(topBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(445f, 14f));

            lobbyHeaderText = PerretesCartoonUIArt.CreateTMP(onlineLobbyRoomPanel.transform, "LobbyHeader", "LOBBY ONLINE (1/4)", 28f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(lobbyHeaderText.rectTransform, new Vector2(0f, 1f), new Vector2(180f, -44f), new Vector2(315f, 34f));

            Button leaveBtn = CreateComicActionButton(onlineLobbyRoomPanel.transform, "BtnLeaveLobby", "SALIR", 16f, ColQuitRed, ColCream, 0f, 0f, OnLeaveOnlineLobbyClicked);
            PlaceAnchored(leaveBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-58f, -44f), new Vector2(88f, 32f));

            lobbyIpInfoText = PerretesCartoonUIArt.CreateTMP(onlineLobbyRoomPanel.transform, "LobbyIpInfo", "IP LAN: 127.0.0.1:7777 · MÁX. 4 PERROS", 14f, TextAlignmentOptions.Center, ColP1Cyan, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(lobbyIpInfoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(428f, 22f));

            // 4 Slots de Jugadores (P1..P4)
            Color[] slotColors = { ColP1Cyan, ColP2Coral, ColSunsetGold, ColFaberGreen };
            lobbySlotBgs = new Image[4];
            lobbySlotTitles = new TextMeshProUGUI[4];
            lobbySlotDetails = new TextMeshProUGUI[4];
            lobbySlotReadyBadges = new TextMeshProUGUI[4];

            for (int i = 0; i < 4; i++)
            {
                float yPos = -112f - i * 48f;
                GameObject row = CreateComicCard(onlineLobbyRoomPanel.transform, $"LobbySlot_{i + 1}", ColCardWarm, addHalftone: false, addDropShadow: false);
                PlaceAnchored(row.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, yPos), new Vector2(426f, 42f));
                lobbySlotBgs[i] = row.GetComponent<Image>();

                GameObject stripe = new GameObject("SlotStripe", typeof(RectTransform), typeof(Image));
                stripe.transform.SetParent(row.transform, false);
                stripe.GetComponent<Image>().color = slotColors[i];
                PlaceAnchored(stripe.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(9f, 0f), new Vector2(10f, 32f));

                lobbySlotTitles[i] = PerretesCartoonUIArt.CreateTMP(row.transform, "SlotTitle", $"P{i + 1}", 16f, TextAlignmentOptions.MidlineLeft, slotColors[i], PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
                PlaceAnchored(lobbySlotTitles[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(106f, 26f));

                lobbySlotDetails[i] = PerretesCartoonUIArt.CreateTMP(row.transform, "SlotDetail", "ESPERANDO JUGADOR...", 14f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.BodyFont);
                PlaceAnchored(lobbySlotDetails[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(204f, 26f));

                lobbySlotReadyBadges[i] = PerretesCartoonUIArt.CreateTMP(row.transform, "SlotReady", "LIBRE", 14f, TextAlignmentOptions.MidlineRight, ColMuted, PerretesCartoonUIArt.HeaderFont);
                PlaceAnchored(lobbySlotReadyBadges[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(76f, 26f));
            }

            // Caja de Votacion de Arena
            GameObject voteBox = CreateComicCard(onlineLobbyRoomPanel.transform, "ArenaVoteBox", ColCardWarm, addHalftone: false, addDropShadow: false);
            PlaceAnchored(voteBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(426f, 126f));

            var voteHdr = PerretesCartoonUIArt.CreateTMP(voteBox.transform, "VoteHeader", "VOTA LA ARENA (SI HAY EMPATE = AUTOMÁTICA)", 15f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            PlaceAnchored(voteHdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(408f, 24f));

            voteArenaBtnImgs = new Image[2];
            voteArenaBtnTexts = new TextMeshProUGUI[2];
            string[] defaultArenaBtns = { "CAÑÓN DESIERTO\n(0 VOTOS)", "COLISEO NEÓN\n(0 VOTOS)" };
            for (int a = 0; a < 2; a++)
            {
                int capturedIdx = a;
                Button vBtn = CreateComicActionButton(voteBox.transform, $"BtnVoteArena_{a}", defaultArenaBtns[a], 16f, ColCardSoft, ColCream, 0f, 0f, () => OnVoteArenaClicked(capturedIdx));
                PlaceAnchored(vBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(a == 0 ? -102f : 102f, -4f), new Vector2(194f, 54f));
                voteArenaBtnImgs[a] = vBtn.GetComponent<Image>();
                voteArenaBtnTexts[a] = vBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (voteArenaBtnTexts[a] != null) voteArenaBtnTexts[a].textWrappingMode = TextWrappingModes.Normal;
            }

            voteStatusBannerText = PerretesCartoonUIArt.CreateTMP(voteBox.transform, "VoteResultBanner", "Haz clic en una Arena para votar · Elige tu perro abajo", 13f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.BodyFont);
            PlaceAnchored(voteStatusBannerText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(406f, 24f));

            // Botones de Modo (Normal/Cadenas) y Tiempo DENTRO de la Lobby Online
            EnsureOnlineLobbyRuleButtons(onlineLobbyRoomPanel.transform);

            // Boton de Lanzamiento del Host
            hostLaunchLobbyBtn = CreateComicActionButton(onlineLobbyRoomPanel.transform, "BtnHostLaunchLobby", "¡INICIAR PARTIDA! >>", 24f, ColFaberGreen, ColInk, 0f, 0f, OnHostStartLobbyMatchClicked);
            PlaceAnchored(hostLaunchLobbyBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(426f, 48f));
            hostLaunchLobbyBtnImg = hostLaunchLobbyBtn.GetComponent<Image>();
            hostLaunchLobbyBtnText = hostLaunchLobbyBtn.GetComponentInChildren<TextMeshProUGUI>();

            onlineLobbyRoomPanel.SetActive(false);
        }

        private void BindExistingOnlineLobbyPanel(Transform lobbyTr)
        {
            if (lobbyTr == null) return;
            onlineLobbyRoomPanel = lobbyTr.gameObject;
            lobbyHeaderText = lobbyTr.Find("LobbyHeader")?.GetComponent<TextMeshProUGUI>();
            lobbyIpInfoText = lobbyTr.Find("LobbyIpInfo")?.GetComponent<TextMeshProUGUI>();
            BindButton(lobbyTr, "BtnLeaveLobby", OnLeaveOnlineLobbyClicked);

            lobbySlotBgs = new Image[4];
            lobbySlotTitles = new TextMeshProUGUI[4];
            lobbySlotDetails = new TextMeshProUGUI[4];
            lobbySlotReadyBadges = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                Transform row = lobbyTr.Find($"LobbySlot_{i + 1}");
                if (row == null) continue;
                lobbySlotBgs[i] = row.GetComponent<Image>();
                lobbySlotTitles[i] = row.Find("SlotTitle")?.GetComponent<TextMeshProUGUI>();
                lobbySlotDetails[i] = row.Find("SlotDetail")?.GetComponent<TextMeshProUGUI>();
                lobbySlotReadyBadges[i] = row.Find("SlotReady")?.GetComponent<TextMeshProUGUI>();
            }

            Transform voteBox = lobbyTr.Find("ArenaVoteBox");
            if (voteBox != null)
            {
                voteArenaBtnImgs = new Image[2];
                voteArenaBtnTexts = new TextMeshProUGUI[2];
                for (int a = 0; a < 2; a++)
                {
                    int capturedIdx = a;
                    Button b = BindButton(voteBox, $"BtnVoteArena_{a}", () => OnVoteArenaClicked(capturedIdx));
                    if (b != null)
                    {
                        voteArenaBtnImgs[a] = b.GetComponent<Image>();
                        voteArenaBtnTexts[a] = b.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                }
                voteStatusBannerText = voteBox.Find("VoteResultBanner")?.GetComponent<TextMeshProUGUI>();
            }

            EnsureOnlineLobbyRuleButtons(lobbyTr);

            hostLaunchLobbyBtn = BindButton(lobbyTr, "BtnHostLaunchLobby", OnHostStartLobbyMatchClicked);
            if (hostLaunchLobbyBtn != null)
            {
                hostLaunchLobbyBtnImg = hostLaunchLobbyBtn.GetComponent<Image>();
                hostLaunchLobbyBtnText = hostLaunchLobbyBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        private void BuildBottomRosterDock(Transform parent)
        {
            GameObject dock = CreateComicCard(parent, "BottomRosterDock", new Color(0.07f, 0.06f, 0.13f, 0.93f), addHalftone: true, addDropShadow: true);
            PlaceAnchored(dock.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 152f), new Vector2(1860f, 224f));

            EnsureLocalMatchRulesBar(dock.transform);

            cursorSlotToggleBar = new GameObject("CursorSlotBar", typeof(RectTransform));
            cursorSlotToggleBar.transform.SetParent(dock.transform, false);
            PlaceAnchored(cursorSlotToggleBar.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(385f, -26f), new Vector2(720f, 36f));

            var curLbl = PerretesCartoonUIArt.CreateTMP(cursorSlotToggleBar.transform, "Lbl", "CLIC ELIGE PARA:", 16f, TextAlignmentOptions.MidlineLeft, ColMuted, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(curLbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(85f, 0f), new Vector2(150f, 28f));

            Button bCur1 = CreateComicActionButton(cursorSlotToggleBar.transform, "BtnCur1", "1P JUGADOR 1", 16f, ColP1Cyan, ColInk, 0f, 0f, () =>
            {
                activeMouseCursorSlot = 1;
                RefreshCharacterSelectVisuals();
            }, useSkewed: true);
            PlaceAnchored(bCur1.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(248f, 0f), new Vector2(174f, 32f));
            btnCursorP1Img = bCur1.GetComponent<Image>();
            btnCursorP1Label = bCur1.GetComponentInChildren<TextMeshProUGUI>();

            Button bCur2 = CreateComicActionButton(cursorSlotToggleBar.transform, "BtnCur2", "2P JUGADOR 2", 16f, ColCardSoft, ColCream, 0f, 0f, () =>
            {
                activeMouseCursorSlot = 2;
                RefreshCharacterSelectVisuals();
            }, useSkewed: true);
            PlaceAnchored(bCur2.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(442f, 0f), new Vector2(194f, 32f));
            btnCursorP2Img = bCur2.GetComponent<Image>();
            btnCursorP2Label = bCur2.GetComponentInChildren<TextMeshProUGUI>();

            BuildDynamicRosterCardsInDock(dock.transform);

            // Sello gigante inclinado ¡A PELEAR! estilo arcade
            Button fightBtn = CreateComicActionButton(dock.transform, "BtnLaunchFight", "¡A PELEAR! >>", 42f, ColSunsetGold, ColInk, -2.0f, 0f, OnLaunchOfflineMatchClicked);
            PlaceAnchored(fightBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-245f, -4f), new Vector2(420f, 140f));
            launchMatchBtnObj = fightBtn.gameObject;
            launchMatchBtnImg = fightBtn.GetComponent<Image>();
            launchMatchBtnLabel = fightBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildDynamicRosterCardsInDock(Transform dock)
        {
            if (dock == null) return;
            rosterCards.Clear();

            // Limpiar tarjetas previas Card_* dentro del dock para reflejar siempre el catalogo real de PerretesMatchManager
            for (int i = dock.childCount - 1; i >= 0; i--)
            {
                Transform ch = dock.GetChild(i);
                if (ch.name.StartsWith("Card_") || ch.name == "RosterScroll" || ch.name == "RosterScrollbar")
                {
                    ch.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(ch.gameObject);
                    else DestroyImmediate(ch.gameObject);
                }
            }

            var mm = GetManager();
            var unlockedList = new List<DogCharacterEntry>();
            if (mm != null && mm.Characters != null && mm.Characters.Length > 0)
            {
                for (int i = 0; i < mm.Characters.Length; i++)
                    unlockedList.Add(mm.Characters[i]);
            }
            else
            {
                unlockedList.Add(GetFallbackCharacterMetadata(DogCharacterId.Lola));
                unlockedList.Add(GetFallbackCharacterMetadata(DogCharacterId.Dafne));
            }

            // Rellenar hasta 5 huecos con tarjetas bloqueadas de vista previa si hay menos de 5 personajes desbloqueados
            (string name, string breed, string clsLbl, DogFighterClass cls)[] lockedTeasers =
            {
                ("BRUNO", "BULLDOG", "TANQUE", DogFighterClass.Tank),
                ("RAYO", "GALGO", "ASESINO", DogFighterClass.Assassin),
                ("KIRA", "HUSKY", "MAGA", DogFighterClass.Mage)
            };
            int lockedNeeded = Mathf.Max(0, 5 - unlockedList.Count);
            int totalSlots = unlockedList.Count + Mathf.Min(lockedNeeded, lockedTeasers.Length);

            const float spacing = 224f;
            const float visibleWidth = 1140f;
            float contentWidth = Mathf.Max(visibleWidth, spacing * totalSlots);
            RectTransform content = BuildRosterScroll(dock, visibleWidth, contentWidth, spacing);
            float startX = (spacing - contentWidth) * 0.5f;

            int idx = 0;
            for (int i = 0; i < unlockedList.Count; i++)
            {
                var c = unlockedList[i];
                string nUp = string.IsNullOrWhiteSpace(c.DisplayName) ? c.Id.ToString().ToUpperInvariant() : c.DisplayName.ToUpperInvariant();
                string bUp = string.IsNullOrWhiteSpace(c.BreedLabel) ? "PERRETE" : c.BreedLabel.ToUpperInvariant();
                string clsUp = string.IsNullOrWhiteSpace(c.ClassDisplayLabel) ? c.FighterClass.ToString().ToUpperInvariant() : c.ClassDisplayLabel.ToUpperInvariant();
                if (clsUp.Length > 10) clsUp = clsUp.Substring(0, 10);
                Color col = c.ThemeColor.maxColorComponent > 0.05f ? c.ThemeColor : new Color(0.24f, 0.78f, 0.96f, 1f);

                CreateRosterPortraitCard(content, startX + spacing * idx, true, c.Id, nUp, bUp, clsUp, $"NV. {Mathf.Max(1, c.MasteryLevel)}", c.FighterClass, col);
                idx++;
            }

            for (int k = 0; k < lockedNeeded && k < lockedTeasers.Length; k++)
            {
                var lt = lockedTeasers[k];
                CreateRosterPortraitCard(content, startX + spacing * idx, false, DogCharacterId.Lola, lt.name, lt.breed, lt.clsLbl, "BLOQ.", lt.cls, new Color(0.24f, 0.27f, 0.38f));
                idx++;
            }
        }

        private static RectTransform BuildRosterScroll(Transform dock, float visibleWidth, float contentWidth, float cardSpacing)
        {
            const float leftInset = 118f;
            var left = new Vector2(0f, 0.5f);
            var viewport = new GameObject("RosterScroll", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(dock, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            PlaceAnchored(viewportRect, left, new Vector2(leftInset + visibleWidth * 0.5f, -11f),
                new Vector2(visibleWidth, 174f));
            viewport.GetComponent<Image>().color = Color.clear;

            var row = new GameObject("RosterCards", typeof(RectTransform));
            row.transform.SetParent(viewport.transform, false);
            var content = row.GetComponent<RectTransform>();
            content.anchorMin = content.anchorMax = content.pivot = left;
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(contentWidth, 174f);

            var scroll = viewport.GetComponent<ScrollRect>();
            scroll.viewport = viewportRect;
            scroll.content = content;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            if (contentWidth <= visibleWidth)
            {
                scroll.enabled = false;
                return content;
            }

            var bar = new GameObject("RosterScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            bar.transform.SetParent(dock, false);
            var barRect = bar.GetComponent<RectTransform>();
            PlaceAnchored(barRect, left, new Vector2(leftInset + visibleWidth * 0.5f, -104f), new Vector2(214f, 18f));
            bar.GetComponent<Image>().color = Color.clear;

            var rail = new GameObject("Rail", typeof(RectTransform), typeof(Image));
            rail.transform.SetParent(bar.transform, false);
            var railRect = rail.GetComponent<RectTransform>();
            railRect.anchorMin = new Vector2(0f, 0.5f);
            railRect.anchorMax = new Vector2(1f, 0.5f);
            railRect.sizeDelta = new Vector2(0f, 4f);
            var railImage = rail.GetComponent<Image>();
            railImage.color = new Color(0.39f, 0.30f, 0.26f, 0.8f);
            railImage.raycastTarget = false;

            var track = new GameObject("SlidingArea", typeof(RectTransform));
            track.transform.SetParent(bar.transform, false);
            Stretch(track.GetComponent<RectTransform>(), 0f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform));
            handle.transform.SetParent(track.transform, false);
            Stretch(handle.GetComponent<RectTransform>(), 0f, 0f);
            var grip = new GameObject("Grip", typeof(RectTransform), typeof(Image));
            grip.transform.SetParent(handle.transform, false);
            var gripRect = grip.GetComponent<RectTransform>();
            gripRect.anchorMin = new Vector2(0f, 0.5f);
            gripRect.anchorMax = new Vector2(1f, 0.5f);
            gripRect.sizeDelta = new Vector2(0f, 8f);
            var gripImage = grip.GetComponent<Image>();
            gripImage.sprite = PerretesCartoonUIArt.GetSkewedPillSprite();
            gripImage.type = Image.Type.Sliced;
            gripImage.color = new Color(0.86f, 0.66f, 0.37f);
            gripImage.raycastTarget = false;

            var scrollbar = bar.GetComponent<Scrollbar>();
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            scrollbar.targetGraphic = gripImage;
            scroll.horizontalScrollbar = scrollbar;
            scroll.horizontalNormalizedPosition = 0f;

            float step = cardSpacing / (contentWidth - visibleWidth);
            Button back = CreateRosterScrollArrow(barRect, "<", -126f, scroll, -step);
            Button next = CreateRosterScrollArrow(barRect, ">", 126f, scroll, step);
            scroll.onValueChanged.AddListener(position =>
            {
                back.interactable = position.x > 0.001f;
                next.interactable = position.x < 0.999f;
            });
            back.interactable = false;
            return content;
        }

        private static Button CreateRosterScrollArrow(RectTransform parent, string glyph, float x, ScrollRect scroll, float step)
        {
            var button = new GameObject(step < 0f ? "PreviousCards" : "NextCards", typeof(RectTransform), typeof(Image), typeof(Button));
            button.transform.SetParent(parent, false);
            PlaceAnchored(button.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(26f, 18f));
            button.GetComponent<Image>().color = Color.clear;

            var label = PerretesCartoonUIArt.CreateTMP(button.transform, "Arrow", glyph, 16f,
                TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.HeaderFont);
            Stretch(label.rectTransform, 0f, 0f);
            label.raycastTarget = false;

            var control = button.GetComponent<Button>();
            control.targetGraphic = label;
            var colors = control.colors;
            colors.normalColor = new Color(0.84f, 0.72f, 0.55f);
            colors.highlightedColor = ColSunsetGold;
            colors.pressedColor = new Color(0.78f, 0.54f, 0.25f);
            colors.disabledColor = new Color(0.48f, 0.43f, 0.40f, 0.55f);
            control.colors = colors;
            control.onClick.AddListener(() =>
            {
                scroll.StopMovement();
                scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + step);
            });
            return control;
        }

        private void CreateRosterPortraitCard(
            Transform parent,
            float offsetX,
            bool unlocked,
            DogCharacterId id,
            string nameUpper,
            string breedUpper,
            string classLabel,
            string levelTag,
            DogFighterClass fighterClass,
            Color portraitTint)
        {
            var w = new RosterCardWidgets { IsUnlocked = unlocked, CharacterId = id, FighterClass = fighterClass };

            GameObject root = new GameObject($"Card_{nameUpper}", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            PlaceAnchored(root.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(offsetX, 0f), new Vector2(204f, 158f));
            w.RootObj = root;

            // Marcos biselados luminosos 1P (Cyan) y 2P (Coral)
            var b1 = new GameObject("Border1P", typeof(RectTransform), typeof(Image));
            b1.transform.SetParent(root.transform, false);
            Stretch(b1.GetComponent<RectTransform>(), -7f, -7f);
            w.OuterBorderP1 = b1.GetComponent<Image>();
            w.OuterBorderP1.sprite = PerretesCartoonUIArt.GetChamferedFrameSprite();
            w.OuterBorderP1.type = Image.Type.Sliced;
            w.OuterBorderP1.color = ColP1Cyan;

            var b2 = new GameObject("Border2P", typeof(RectTransform), typeof(Image));
            b2.transform.SetParent(root.transform, false);
            Stretch(b2.GetComponent<RectTransform>(), -3f, -3f);
            w.OuterBorderP2 = b2.GetComponent<Image>();
            w.OuterBorderP2.sprite = PerretesCartoonUIArt.GetChamferedFrameSprite();
            w.OuterBorderP2.type = Image.Type.Sliced;
            w.OuterBorderP2.color = ColP2Coral;

            var bodyGo = new GameObject("CardBody", typeof(RectTransform), typeof(Image), typeof(Button), typeof(EventTrigger), typeof(StylizedButtonJuice));
            bodyGo.transform.SetParent(root.transform, false);
            Stretch(bodyGo.GetComponent<RectTransform>(), 3f, 3f);
            var bodyImg = bodyGo.GetComponent<Image>();
            PerretesCartoonUIArt.ApplyComicImage(bodyImg, unlocked ? ColCardWarm : new Color(0.08f, 0.08f, 0.14f, 0.88f));
            w.CardBodyBg = bodyImg;

            var juice = bodyGo.GetComponent<StylizedButtonJuice>();
            juice.HoverScale = unlocked ? 1.055f : 1.01f;
            juice.HoverSlideX = 0f;
            juice.HoverTiltDeg = unlocked ? -1.4f : 0f;

            // Fondo de retrato estilizado con trama halftone
            GameObject artBg = CreateComicCard(bodyGo.transform, "PortraitBackdrop",
                unlocked ? new Color(portraitTint.r, portraitTint.g, portraitTint.b, 0.42f) : new Color(0.16f, 0.17f, 0.25f, 0.45f),
                addHalftone: true, addDropShadow: false);
            PlaceAnchored(artBg.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(180f, 94f));

            string bigEmblem = unlocked ? nameUpper.Substring(0, 1) : "?";
            var emblem = PerretesCartoonUIArt.CreateTMP(artBg.transform, "Emblem", bigEmblem, 62f, TextAlignmentOptions.Center,
                unlocked ? ColCream : new Color(0.50f, 0.54f, 0.66f, 0.55f), PerretesCartoonUIArt.DisplayFont, addComicOutline: unlocked);
            Stretch(emblem.rectTransform, 0f, 0f);

            GameObject clsTag = CreateSkewedTag(bodyGo.transform, "ClassMini", unlocked ? portraitTint : new Color(0.24f, 0.26f, 0.36f), classLabel, 12f, unlocked ? ColInk : ColMuted);
            PlaceAnchored(clsTag.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(56f, -18f), new Vector2(96f, 22f));

            var lvlTxt = PerretesCartoonUIArt.CreateTMP(bodyGo.transform, "LvlTxt", levelTag, 13f, TextAlignmentOptions.MidlineRight, unlocked ? ColSunsetGold : ColMuted, PerretesCartoonUIArt.HeaderFont, addComicOutline: unlocked);
            PlaceAnchored(lvlTxt.rectTransform, new Vector2(1f, 1f), new Vector2(-42f, -18f), new Vector2(72f, 22f));

            GameObject namePlate = new GameObject("NamePlate", typeof(RectTransform), typeof(Image));
            namePlate.transform.SetParent(bodyGo.transform, false);
            namePlate.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.10f, 0.96f);
            PlaceAnchored(namePlate.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(188f, 44f));

            var nTxt = PerretesCartoonUIArt.CreateTMP(namePlate.transform, "Name", nameUpper, 24f, TextAlignmentOptions.Center, unlocked ? ColCream : ColMuted, PerretesCartoonUIArt.DisplayFont);
            PlaceAnchored(nTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(180f, 24f));

            var bTxt = PerretesCartoonUIArt.CreateTMP(namePlate.transform, "Breed", unlocked ? breedUpper : "PRÓXIMAMENTE", 11.5f, TextAlignmentOptions.Center, unlocked ? portraitTint : ColMuted, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(bTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(180f, 16f));

            // Stickers de cursor 1P y 2P
            w.Badge1PObj = CreateSkewedTag(root.transform, "CursorBadge1P", ColP1Cyan, "1P", 16f, ColInk);
            PlaceAnchored(w.Badge1PObj.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(28f, 62f), new Vector2(52f, 26f));

            w.Badge2PObj = CreateSkewedTag(root.transform, "CursorBadge2P", ColP2Coral, "2P", 16f, ColCream);
            PlaceAnchored(w.Badge2PObj.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-28f, 62f), new Vector2(58f, 26f));
            w.Badge2PText = w.Badge2PObj.GetComponentInChildren<TextMeshProUGUI>();

            var btn = bodyGo.GetComponent<Button>();
            btn.targetGraphic = bodyImg;
            if (unlocked)
            {
                btn.onClick.AddListener(() =>
                {
                    int targetSlot = currentFlow == LobbyFlowType.Online ? 1 : activeMouseCursorSlot;
                    SelectCharacterForSlot(targetSlot, id);
                });

                var trig = bodyGo.GetComponent<EventTrigger>();
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                entry.callback.AddListener(evData =>
                {
                    var pev = evData as PointerEventData;
                    if (pev != null && pev.button == PointerEventData.InputButton.Right && currentFlow != LobbyFlowType.Online)
                        SelectCharacterForSlot(2, id);
                });
                trig.triggers.Add(entry);
            }
            else
            {
                btn.onClick.AddListener(() => HandleStatusMessage($"{nameUpper} ({breedUpper}) se unirá al barrio en una futura actualización."));
            }

            rosterCards.Add(w);
        }

        // ---------------------------------------------------------------------
        // 3. AJUSTES ESTILO COMIC — 5 PESTANAS: JUGABILIDAD, GRAFICOS, SONIDO, INTERFAZ Y CONTROLES
        // ---------------------------------------------------------------------
        private void BuildSettingsScreen()
        {
            screenSettingsRoot = new GameObject("Screen_Settings", typeof(RectTransform));
            screenSettingsRoot.transform.SetParent(transform, false);
            Stretch(screenSettingsRoot.GetComponent<RectTransform>(), 0f, 0f);

            GameObject modal = CreateComicCard(screenSettingsRoot.transform, "SettingsModal", ColCardDark, addHalftone: true, addDropShadow: true);
            var rt = modal.GetComponent<RectTransform>();
            PlaceAnchored(rt, new Vector2(0f, 0.5f), new Vector2(535f, 10f), new Vector2(960f, 820f));
            rt.localRotation = Quaternion.Euler(0f, 0f, -0.45f);

            GameObject topStripe = CreateComicCard(modal.transform, "TopStripe", ColComicViolet, addHalftone: false, addDropShadow: false);
            PlaceAnchored(topStripe.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(940f, 14f));

            var hdr = PerretesCartoonUIArt.CreateTMP(modal.transform, "Title", "AJUSTES DEL BARRIO", 42f, TextAlignmentOptions.MidlineLeft, ColSunsetGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(235f, -54f), new Vector2(400f, 48f));

            var sub = PerretesCartoonUIArt.CreateTMP(modal.transform, "Sub", "Cambios guardados automáticamente para todas las Arenas", 14.5f, TextAlignmentOptions.MidlineRight, ColMuted, PerretesCartoonUIArt.BodyFont);
            PlaceAnchored(sub.rectTransform, new Vector2(1f, 1f), new Vector2(-245f, -54f), new Vector2(430f, 26f));

            // Barra de 5 pestanas: JUGABILIDAD | GRAFICOS | SONIDO | INTERFAZ | CONTROLES
            settingsTabPanels.Clear();
            settingsTabBtnImgs.Clear();
            settingsTabBtnTexts.Clear();

            var tabDefs = new (SettingsTabType tab, string label)[]
            {
                (SettingsTabType.Gameplay,  "JUGABILIDAD"),
                (SettingsTabType.Graphics,  "GRÁFICOS"),
                (SettingsTabType.Audio,     "SONIDO"),
                (SettingsTabType.Interface, "INTERFAZ"),
                (SettingsTabType.Controls,  "CONTROLES")
            };

            float tabW = 172f;
            float tabGap = 10f;
            float startTabX = -((tabDefs.Length - 1) * (tabW + tabGap)) * 0.5f;
            for (int i = 0; i < tabDefs.Length; i++)
            {
                SettingsTabType captured = tabDefs[i].tab;
                Button tb = CreateComicActionButton(modal.transform, $"BtnTab_{captured}", tabDefs[i].label, 20f, ColCardSoft, ColCream, 0f, 0f, () => SwitchSettingsTab(captured), useSkewed: true);
                PlaceAnchored(tb.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(startTabX + i * (tabW + tabGap), -114f), new Vector2(tabW, 44f));
                settingsTabBtnImgs[captured] = tb.GetComponent<Image>();
                settingsTabBtnTexts[captured] = tb.GetComponentInChildren<TextMeshProUGUI>();
            }

            // --- PESTANA 1: JUGABILIDAD ---
            GameObject gpPanel = CreateSettingsTabContainer(modal.transform, SettingsTabType.Gameplay);
            CreateSettingsRowLabel(gpPanel.transform, "MÚSICA ADAPTATIVA (VIDA)", -210f);
            btnAdaptiveOnImg = CreateComicActionButton(gpPanel.transform, "BtnAdaptiveOn", "ACTIVADA", 20f, ColFaberGreen, ColInk, 0f, 0f, () => SetBoolPref("Perretes_AdaptiveMusic", true)).GetComponent<Image>();
            PlaceAnchored(btnAdaptiveOnImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -210f), new Vector2(215f, 50f));
            btnAdaptiveOffImg = CreateComicActionButton(gpPanel.transform, "BtnAdaptiveOff", "DESACTIVADA", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetBoolPref("Perretes_AdaptiveMusic", false)).GetComponent<Image>();
            PlaceAnchored(btnAdaptiveOffImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -210f), new Vector2(215f, 50f));

            CreateSettingsRowLabel(gpPanel.transform, "GIRO DEL PERRO", -310f);
            btnFaceFreeImg = CreateComicActionButton(gpPanel.transform, "BtnFaceFree", "LIBRE (SMASH)", 20f, ColP1Cyan, ColInk, 0f, 0f, () => SetBoolPref("Perretes_AutoFaceOpponent", false)).GetComponent<Image>();
            PlaceAnchored(btnFaceFreeImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -310f), new Vector2(215f, 50f));
            btnFaceAutoImg = CreateComicActionButton(gpPanel.transform, "BtnFaceAuto", "AUTO-ENCARAR", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetBoolPref("Perretes_AutoFaceOpponent", true)).GetComponent<Image>();
            PlaceAnchored(btnFaceAutoImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -310f), new Vector2(215f, 50f));

            CreateSettingsRowLabel(gpPanel.transform, "DOBLE TOQUE PARA DASH", -410f);
            btnDashTapOnImg = CreateComicActionButton(gpPanel.transform, "BtnDashOn", "ACTIVADO", 20f, ColFaberGreen, ColInk, 0f, 0f, () => SetBoolPref("Perretes_DoubleTapDash", true)).GetComponent<Image>();
            PlaceAnchored(btnDashTapOnImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -410f), new Vector2(215f, 50f));
            btnDashTapOffImg = CreateComicActionButton(gpPanel.transform, "BtnDashOff", "DESACTIVADO", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetBoolPref("Perretes_DoubleTapDash", false)).GetComponent<Image>();
            PlaceAnchored(btnDashTapOffImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -410f), new Vector2(215f, 50f));

            CreateSettingsRowLabel(gpPanel.transform, "CÁMARA DE COMBATE 2.5D", -510f);
            btnCamAllImg = CreateComicActionButton(gpPanel.transform, "BtnCamAll", "TODOS VISIBLES", 20f, ColSunsetGold, ColInk, 0f, 0f, () => SetBoolPref("Perretes_CameraAlwaysAll", true)).GetComponent<Image>();
            PlaceAnchored(btnCamAllImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -510f), new Vector2(215f, 50f));
            btnCamClassicImg = CreateComicActionButton(gpPanel.transform, "BtnCamClassic", "CLÁSICA", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetBoolPref("Perretes_CameraAlwaysAll", false)).GetComponent<Image>();
            PlaceAnchored(btnCamClassicImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -510f), new Vector2(215f, 50f));

            // --- PESTANA 2: GRAFICOS (CALIDAD GENERAL + AJUSTES AVANZADOS GPU) ---
            GameObject grPanel = CreateSettingsTabContainer(modal.transform, SettingsTabType.Graphics);
            BuildGraphicsSettingsTab(grPanel.transform);

            // --- PESTANA 3: SONIDO (5 CANALES INDEPENDIENTES) ---
            audioMeters.Clear();
            GameObject auPanel = CreateSettingsTabContainer(modal.transform, SettingsTabType.Audio);
            BuildVolumeMeterRow(auPanel.transform, "VolRow_Master", "VOLUMEN GENERAL", "Perretes_Volume", 0.85f, -205f, ColSunsetGold, playDogPreview: false);
            BuildVolumeMeterRow(auPanel.transform, "VolRow_MenuMusic", "MÚSICA MENÚ PRINCIPAL", "Perretes_Vol_MenuMusic", 0.75f, -300f, ColP1Cyan, playDogPreview: false);
            BuildVolumeMeterRow(auPanel.transform, "VolRow_BattleMusic", "MÚSICA DE PARTIDA", "Perretes_Vol_BattleMusic", 0.75f, -395f, ColComicViolet, playDogPreview: false);
            BuildVolumeMeterRow(auPanel.transform, "VolRow_MenuSfx", "EFECTOS DE MENÚS (UI)", "Perretes_Vol_MenuSfx", 0.85f, -490f, ColOnlineBlue, playDogPreview: false);
            BuildVolumeMeterRow(auPanel.transform, "VolRow_DogSfx", "EFECTOS DE PERROS", "Perretes_Vol_DogSfx", 0.90f, -585f, ColFaberGreen, playDogPreview: true);

            // --- PESTANA 4: INTERFAZ ---
            GameObject uiPanel = CreateSettingsTabContainer(modal.transform, SettingsTabType.Interface);
            CreateSettingsRowLabel(uiPanel.transform, "GUÍA DE CONTROLES HUD", -225f);
            btnShowHintsImg = CreateComicActionButton(uiPanel.transform, "BtnShowH", "MOSTRAR", 20f, ColFaberGreen, ColInk, 0f, 0f, () => SetShowControlsHint(true)).GetComponent<Image>();
            PlaceAnchored(btnShowHintsImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -225f), new Vector2(215f, 50f));
            btnHideHintsImg = CreateComicActionButton(uiPanel.transform, "BtnHideH", "OCULTAR", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetShowControlsHint(false)).GetComponent<Image>();
            PlaceAnchored(btnHideHintsImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -225f), new Vector2(215f, 50f));

            CreateSettingsRowLabel(uiPanel.transform, "TAMAÑO DEL HUD COMBATE", -335f);
            hudScaleBtnImgs = new Image[3];
            string[] scaleLabels = { "COMPACTO", "NORMAL", "GRANDE" };
            float[] scaleVals = { 0.85f, 1.0f, 1.15f };
            for (int s = 0; s < 3; s++)
            {
                float cs = scaleVals[s];
                Button bS = CreateComicActionButton(uiPanel.transform, $"BtnHudScale_{s}", scaleLabels[s], 19f, ColCardSoft, ColCream, 0f, 0f, () => SetHudScale(cs));
                PlaceAnchored(bS.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(460f + s * 155f, -335f), new Vector2(142f, 50f));
                hudScaleBtnImgs[s] = bS.GetComponent<Image>();
            }

            CreateSettingsRowLabel(uiPanel.transform, "ANIMACIONES DE BOTONES", -445f);
            btnJuiceOnImg = CreateComicActionButton(uiPanel.transform, "BtnJuiceOn", "ACTIVADAS", 20f, ColP1Cyan, ColInk, 0f, 0f, () => SetBoolPref("Perretes_UiJuice", true)).GetComponent<Image>();
            PlaceAnchored(btnJuiceOnImg.rectTransform, new Vector2(0f, 1f), new Vector2(495f, -445f), new Vector2(215f, 50f));
            btnJuiceOffImg = CreateComicActionButton(uiPanel.transform, "BtnJuiceOff", "ESTÁTICAS", 20f, ColCardSoft, ColCream, 0f, 0f, () => SetBoolPref("Perretes_UiJuice", false)).GetComponent<Image>();
            PlaceAnchored(btnJuiceOffImg.rectTransform, new Vector2(0f, 1f), new Vector2(730f, -445f), new Vector2(215f, 50f));

            // --- PESTANA 5: CONTROLES REMAPEABLES (P1 / P2) ---
            GameObject ctrlPanel = CreateSettingsTabContainer(modal.transform, SettingsTabType.Controls);
            Button bP1 = CreateComicActionButton(ctrlPanel.transform, "BtnRebindP1", "JUGADOR 1 (1P / ONLINE)", 20f, ColP1Cyan, ColInk, 0f, 0f, () =>
            {
                rebindPlayerSlot = 1;
                CancelRebindListen();
                RefreshControlsRebindWidgets();
            }, useSkewed: true);
            PlaceAnchored(bP1.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(-180f, -182f), new Vector2(320f, 42f));
            btnRebindP1Img = bP1.GetComponent<Image>();
            btnRebindP1Txt = bP1.GetComponentInChildren<TextMeshProUGUI>();

            Button bP2 = CreateComicActionButton(ctrlPanel.transform, "BtnRebindP2", "JUGADOR 2 (LOCAL 2P)", 20f, ColCardSoft, ColCream, 0f, 0f, () =>
            {
                rebindPlayerSlot = 2;
                CancelRebindListen();
                RefreshControlsRebindWidgets();
            }, useSkewed: true);
            PlaceAnchored(bP2.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(180f, -182f), new Vector2(320f, 42f));
            btnRebindP2Img = bP2.GetComponent<Image>();
            btnRebindP2Txt = bP2.GetComponentInChildren<TextMeshProUGUI>();

            rebindHintText = PerretesCartoonUIArt.CreateTMP(ctrlPanel.transform, "RebindHint", "Haz clic en una tecla para cambiarla · Se guarda al instante", 14.5f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(rebindHintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(820f, 22f));

            rebindKeyBtnImgs.Clear();
            rebindKeyBtnTexts.Clear();
            DogControlAction[] actions = (DogControlAction[])System.Enum.GetValues(typeof(DogControlAction));
            for (int i = 0; i < actions.Length; i++)
            {
                DogControlAction act = actions[i];
                float yPos = -264f - i * 52f;

                var lbl = PerretesCartoonUIArt.CreateTMP(ctrlPanel.transform, $"LblBind_{act}", PerretesControlBindings.GetActionDisplayName(act), 19f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.HeaderFont);
                PlaceAnchored(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(270f, yPos), new Vector2(390f, 38f));

                string keyTxt = $"[ {PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(1, act))} ]";
                Button bKey = CreateComicActionButton(ctrlPanel.transform, $"BtnKey_{act}", keyTxt, 19f, ColCardSoft, ColCream, 0f, 0f, () => BeginListeningForKey(act));
                PlaceAnchored(bKey.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-235f, yPos), new Vector2(320f, 42f));
                rebindKeyBtnImgs[act] = bKey.GetComponent<Image>();
                rebindKeyBtnTexts[act] = bKey.GetComponentInChildren<TextMeshProUGUI>();
            }

            Button bResetKeys = CreateComicActionButton(ctrlPanel.transform, "BtnResetControls", "RESTAURAR CONTROLES POR DEFECTO", 18f, ColArcadeOrange, ColInk, 0f, 0f, () =>
            {
                CancelRebindListen();
                PerretesControlBindings.ResetDefaults();
                PerretesAudioManager.Instance?.PlayUiConfirm();
                RefreshControlsRebindWidgets();
            });
            PlaceAnchored(bResetKeys.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(430f, 42f));

            Button saveBackBtn = CreateComicActionButton(modal.transform, "BtnSaveBack", "< GUARDAR Y VOLVER AL SALOON", 26f, ColSunsetGold, ColInk, 0f, 0f, () =>
            {
                CancelRebindListen();
                PlayerPrefs.Save();
                PerretesAudioManager.Instance?.PlayUiBack();
                SwitchScreen(MenuScreenState.Home);
            });
            PlaceAnchored(saveBackBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(490f, 58f));
        }

        private GameObject CreateSettingsTabContainer(Transform modalParent, SettingsTabType tab)
        {
            var go = new GameObject($"Panel_Tab_{tab}", typeof(RectTransform));
            go.transform.SetParent(modalParent, false);
            Stretch(go.GetComponent<RectTransform>(), 0f, 0f);
            settingsTabPanels[tab] = go;
            return go;
        }

        private void BuildVolumeMeterRow(Transform parent, string rowName, string label, string prefKey, float defaultVal, float yFromTop, Color barCol, bool playDogPreview)
        {
            var row = new GameObject(rowName, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            PlaceAnchored(row.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, yFromTop), new Vector2(880f, 54f));

            var lbl = PerretesCartoonUIArt.CreateTMP(row.transform, "Label", label, 18.5f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(lbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(165f, 0f), new Vector2(300f, 36f));

            Button bMinus = CreateComicActionButton(row.transform, "BtnMinus", "-", 26f, ColCardSoft, ColCream, 0f, 0f, () => AdjustAudioChannel(prefKey, defaultVal, -0.1f, playDogPreview));
            PlaceAnchored(bMinus.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(360f, 0f), new Vector2(52f, 44f));

            Image[] bars = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                var bar = new GameObject($"Bar_{i}", typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(row.transform, false);
                var img = bar.GetComponent<Image>();
                img.color = barCol;
                var brt = bar.GetComponent<RectTransform>();
                PlaceAnchored(brt, new Vector2(0f, 0.5f), new Vector2(414f + i * 27f, 0f), new Vector2(21f, 32f));
                brt.localRotation = Quaternion.Euler(0f, 0f, -6f);
                bars[i] = img;
            }

            Button bPlus = CreateComicActionButton(row.transform, "BtnPlus", "+", 26f, ColCardSoft, ColCream, 0f, 0f, () => AdjustAudioChannel(prefKey, defaultVal, 0.1f, playDogPreview));
            PlaceAnchored(bPlus.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(710f, 0f), new Vector2(52f, 44f));

            var pct = PerretesCartoonUIArt.CreateTMP(row.transform, "Pct", "80%", 24f, TextAlignmentOptions.MidlineRight, ColSunsetGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceAnchored(pct.rectTransform, new Vector2(1f, 0.5f), new Vector2(-52f, 0f), new Vector2(88f, 34f));

            audioMeters[prefKey] = new VolumeMeterWidgets
            {
                PrefKey = prefKey,
                DefaultValue = defaultVal,
                ValueText = pct,
                Bars = bars,
                ActiveColor = barCol
            };
        }

        private void BindVolumeMeterRow(Transform audioPanel, string rowName, string prefKey, float defaultVal, Color barCol, bool playDogPreview)
        {
            Transform row = audioPanel.Find(rowName);
            if (row == null) return;

            BindButton(row, "BtnMinus", () => AdjustAudioChannel(prefKey, defaultVal, -0.1f, playDogPreview));
            BindButton(row, "BtnPlus", () => AdjustAudioChannel(prefKey, defaultVal, 0.1f, playDogPreview));
            var pct = row.Find("Pct")?.GetComponent<TextMeshProUGUI>();
            Image[] bars = new Image[10];
            for (int i = 0; i < 10; i++) bars[i] = row.Find($"Bar_{i}")?.GetComponent<Image>();

            audioMeters[prefKey] = new VolumeMeterWidgets
            {
                PrefKey = prefKey,
                DefaultValue = defaultVal,
                ValueText = pct,
                Bars = bars,
                ActiveColor = barCol
            };
        }

        private void CreateSettingsRowLabel(Transform parent, string label, float yFromTop)
        {
            var t = PerretesCartoonUIArt.CreateTMP(parent, $"Lbl_{label}", label, 19.5f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(t.rectTransform, new Vector2(0f, 1f), new Vector2(200f, yFromTop), new Vector2(325f, 36f));
        }

        // =====================================================================
        // LOGICA DE SELECCION, ARENAS, AJUSTES Y LANZAMIENTO
        // =====================================================================
        private void CycleRosterSelection(int slot, int direction)
        {
            DogCharacterId current = slot == 1 ? p1Choice : p2Choice;
            int count = rosterCards.Count;
            int index = rosterCards.FindIndex(card => card.IsUnlocked && card.CharacterId == current);
            if (index < 0 && direction < 0) index = count;

            for (int step = 0; step < count; step++)
            {
                index = (index + direction + count) % count;
                var card = rosterCards[index];
                if (!card.IsUnlocked) continue;

                SelectCharacterForSlot(slot, card.CharacterId);
                var scroll = card.RootObj.GetComponentInParent<ScrollRect>();
                if (scroll != null && scroll.enabled)
                {
                    var rect = (RectTransform)card.RootObj.transform;
                    float viewportWidth = scroll.viewport.rect.width;
                    float travel = scroll.content.rect.width - viewportWidth;
                    if (travel > 0f)
                    {
                        float center = rect.anchoredPosition.x + scroll.content.rect.width * 0.5f;
                        float halfWidth = rect.rect.width * 0.5f + 7f;
                        float leftEdge = scroll.horizontalNormalizedPosition * travel;
                        leftEdge = Mathf.Clamp(leftEdge, center + halfWidth - viewportWidth, center - halfWidth);
                        scroll.StopMovement();
                        scroll.horizontalNormalizedPosition = Mathf.Clamp01(leftEdge / travel);
                    }
                }
                return;
            }
        }

        private void SelectCharacterForSlot(int slot, DogCharacterId id)
        {
            if (slot == 1) { p1Choice = id; p1LockedReady = false; }
            else { p2Choice = id; if (currentFlow != LobbyFlowType.Training) p2LockedReady = false; }

            if (slot == 1 && currentFlow == LobbyFlowType.Online && PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                PerretesOnlineLobbyState.Instance.RequestSetCharacter(id);
            }

            Refresh3DPodiumShowroom();
            TriggerDogTauntOnPodium(slot);
            PerretesAudioManager.Instance?.PlayDogBark(id.ToString(), heavy: false);
            RefreshCharacterSelectVisuals();
        }

        private void ToggleReadySlot(int slot)
        {
            if (slot == 1) p1LockedReady = !p1LockedReady;
            else p2LockedReady = !p2LockedReady;

            if (slot == 1 && currentFlow == LobbyFlowType.Online && PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                PerretesOnlineLobbyState.Instance.RequestToggleReady();
            }

            TriggerDogTauntOnPodium(slot);
            PerretesAudioManager.Instance?.PlayUiConfirm();
            RefreshCharacterSelectVisuals();
        }

        private void OnBackHomeFromCssClicked()
        {
            var mm = GetManager();
            if (mm != null && mm.IsInOnlineLobby)
            {
                mm.LeaveOnlineLobby();
            }
            SwitchScreen(MenuScreenState.Home);
        }

        private void OnLeaveOnlineLobbyClicked()
        {
            var mm = GetManager();
            if (mm != null) mm.LeaveOnlineLobby();
            RefreshCharacterSelectVisuals();
        }

        private void OnVoteArenaClicked(int arenaIndex)
        {
            selectedArenaIndex = arenaIndex;
            if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                PerretesOnlineLobbyState.Instance.RequestVoteArena(arenaIndex);
            }
            RefreshOnlineLobbyWidgets();
        }

        private void OnHostStartLobbyMatchClicked()
        {
            if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                PerretesOnlineLobbyState.Instance.RequestHostStartMatch();
            }
        }

        private void CycleArena(int dir)
        {
            var mm = GetManager();
            if (mm == null || mm.Arenas == null || mm.Arenas.Length == 0) return;
            selectedArenaIndex = (selectedArenaIndex + dir + mm.Arenas.Length) % mm.Arenas.Length;
            RefreshCharacterSelectVisuals();
        }

        private string GetSelectedArenaSceneName()
        {
            var mm = GetManager();
            if (mm != null && mm.Arenas != null && mm.Arenas.Length > 0)
            {
                int idx = Mathf.Clamp(selectedArenaIndex, 0, mm.Arenas.Length - 1);
                return mm.Arenas[idx].SceneName;
            }
            return "SampleScene";
        }

        private void RefreshCharacterSelectVisuals()
        {
            if (currentFlow == LobbyFlowType.Online)
            {
                if (cssModeTitleText != null) { cssModeTitleText.text = "MULTIJUGADOR ONLINE"; cssModeTitleText.color = ColCream; }
                if (cssModeBadgeBg != null) cssModeBadgeBg.color = ColOnlineBlue;
            }
            else if (currentFlow == LobbyFlowType.Local2P)
            {
                if (cssModeTitleText != null) { cssModeTitleText.text = "VERSUS LOCAL (2P)"; cssModeTitleText.color = ColInk; }
                if (cssModeBadgeBg != null) cssModeBadgeBg.color = ColSunsetGold;
            }
            else
            {
                if (cssModeTitleText != null) { cssModeTitleText.text = "ENTRENAMIENTO"; cssModeTitleText.color = ColInk; }
                if (cssModeBadgeBg != null) cssModeBadgeBg.color = ColFaberGreen;
            }

            foreach (var kv in filterTabImages)
            {
                bool active = kv.Key == activeClassFilter;
                if (kv.Value != null) kv.Value.color = active ? ColSunsetGold : ColCardSoft;
                if (filterTabLabels.TryGetValue(kv.Key, out var lbl) && lbl != null)
                    lbl.color = active ? ColInk : ColCream;
            }

            var mm = GetManager();
            if (mm != null && mm.Arenas != null && mm.Arenas.Length > 0)
            {
                selectedArenaIndex = Mathf.Clamp(selectedArenaIndex, 0, mm.Arenas.Length - 1);
                var arena = mm.Arenas[selectedArenaIndex];
                if (arenaNameText != null) arenaNameText.text = $"ARENA ({selectedArenaIndex + 1}/{mm.Arenas.Length}): {arena.DisplayName}";
                if (arenaSubText != null) arenaSubText.text = $"{arena.Subtitle}  [{arena.SceneName}]";
                if (arenaAccentBar != null) arenaAccentBar.color = arena.AccentColor.a > 0.05f ? arena.AccentColor : ColSunsetGold;
            }

            bool isOnline = currentFlow == LobbyFlowType.Online;
            bool isTraining = currentFlow == LobbyFlowType.Training;
            bool inOnlineLobby = isOnline && mm != null && mm.IsInOnlineLobby;

            if (p2DossierPanel != null) p2DossierPanel.SetActive(!isOnline);
            if (onlineConnectPanel != null) onlineConnectPanel.SetActive(isOnline && !inOnlineLobby);
            if (onlineLobbyRoomPanel != null) onlineLobbyRoomPanel.SetActive(inOnlineLobby);
            if (cursorSlotToggleBar != null) cursorSlotToggleBar.SetActive(!isOnline);
            if (localMatchRulesBar != null) localMatchRulesBar.SetActive(currentFlow == LobbyFlowType.Local2P);
            if (launchMatchBtnObj != null) launchMatchBtnObj.SetActive(!isOnline);

            if (inOnlineLobby) RefreshOnlineLobbyWidgets();
            RefreshHostTimeLimitLabel();

            PopulateDossier(true, p1Choice, p1LockedReady, "JUGADOR 1 (1P)");
            if (!isOnline)
                PopulateDossier(false, p2Choice, p2LockedReady, isTraining ? "MANIQUÍ DE PRUEBAS" : "JUGADOR 2 (2P)");

            if (!isOnline)
            {
                if (btnCursorP1Img != null) btnCursorP1Img.color = activeMouseCursorSlot == 1 ? ColP1Cyan : ColCardSoft;
                if (btnCursorP1Label != null) btnCursorP1Label.color = activeMouseCursorSlot == 1 ? ColInk : ColCream;

                if (btnCursorP2Label != null)
                {
                    btnCursorP2Label.text = isTraining ? "MANIQUÍ RIVAL" : "2P JUGADOR 2";
                    btnCursorP2Label.color = ColCream;
                }
                if (btnCursorP2Img != null) btnCursorP2Img.color = activeMouseCursorSlot == 2 ? ColP2Coral : ColCardSoft;

                if (launchMatchBtnLabel != null) launchMatchBtnLabel.text = isTraining ? "¡A ENTRENAR! >>" : "¡A PELEAR! >>";
                if (launchMatchBtnImg != null) launchMatchBtnImg.color = isTraining ? ColFaberGreen : ColSunsetGold;
            }

            for (int i = 0; i < rosterCards.Count; i++)
            {
                var c = rosterCards[i];
                if (c.RootObj == null) continue;
                bool matchesFilter = activeClassFilter == DogFighterClass.All || c.FighterClass == activeClassFilter;
                c.RootObj.transform.localScale = matchesFilter ? Vector3.one : new Vector3(0.92f, 0.92f, 1f);
                if (c.CardBodyBg != null)
                {
                    c.CardBodyBg.color = !c.IsUnlocked
                        ? new Color(0.08f, 0.08f, 0.14f, matchesFilter ? 0.88f : 0.35f)
                        : new Color(ColCardWarm.r, ColCardWarm.g, ColCardWarm.b, matchesFilter ? 0.96f : 0.42f);
                }

                bool selP1 = c.IsUnlocked && c.CharacterId == p1Choice;
                bool selP2 = !isOnline && c.IsUnlocked && c.CharacterId == p2Choice;

                if (c.OuterBorderP1 != null) c.OuterBorderP1.enabled = selP1;
                if (c.OuterBorderP2 != null) c.OuterBorderP2.enabled = selP2;
                if (c.Badge1PObj != null) c.Badge1PObj.SetActive(selP1);
                if (c.Badge2PObj != null) c.Badge2PObj.SetActive(selP2);
                if (c.Badge2PText != null) c.Badge2PText.text = isTraining ? "BOT" : "2P";
            }
        }

        private void PopulateDossier(bool isP1, DogCharacterId choice, bool ready, string headerLabel)
        {
            var mm = GetManager();
            DogCharacterEntry entry = mm != null ? mm.GetCharacterEntry(choice) : GetFallbackCharacterMetadata(choice);
            if (string.IsNullOrWhiteSpace(entry.ClassDisplayLabel)) entry = GetFallbackCharacterMetadata(choice);

            if (isP1)
            {
                if (p1HeaderTagText != null) p1HeaderTagText.text = headerLabel;
                if (p1FighterNameText != null) p1FighterNameText.text = entry.DisplayName.ToUpperInvariant();
                if (p1MasteryText != null) p1MasteryText.text = $"MAESTRÍA NV. {Mathf.Max(1, entry.MasteryLevel)}";
                if (p1ClassPillText != null) p1ClassPillText.text = $"{entry.ClassDisplayLabel} · {entry.BreedLabel.ToUpperInvariant()}";
                if (p1ClassPillBg != null) p1ClassPillBg.color = entry.ThemeColor;
                if (p1BioText != null) p1BioText.text = entry.Description;
                if (p1MovesText != null) p1MovesText.text = entry.MovesSummary;
                FillStatSegments(p1StatBarsPower, entry.StatPower, ColArcadeOrange);
                FillStatSegments(p1StatBarsSpeed, entry.StatSpeed, ColP1Cyan);
                FillStatSegments(p1StatBarsTank, entry.StatTankiness, ColFaberGreen);
                if (p1ReadyBtnImg != null) p1ReadyBtnImg.color = ready ? ColFaberGreen : ColP1Cyan;
                if (p1ReadyBtnText != null) p1ReadyBtnText.text = ready ? "¡LISTO PARA PELEAR! [OK]" : "CONFIRMAR LUCHADOR";
            }
            else
            {
                if (p2HeaderTagText != null) p2HeaderTagText.text = headerLabel;
                if (p2FighterNameText != null) p2FighterNameText.text = entry.DisplayName.ToUpperInvariant();
                if (p2MasteryText != null) p2MasteryText.text = $"MAESTRÍA NV. {Mathf.Max(1, entry.MasteryLevel)}";
                if (p2ClassPillText != null) p2ClassPillText.text = $"{entry.ClassDisplayLabel} · {entry.BreedLabel.ToUpperInvariant()}";
                if (p2ClassPillBg != null) p2ClassPillBg.color = entry.ThemeColor;
                if (p2BioText != null) p2BioText.text = entry.Description;
                if (p2MovesText != null) p2MovesText.text = entry.MovesSummary;
                FillStatSegments(p2StatBarsPower, entry.StatPower, ColArcadeOrange);
                FillStatSegments(p2StatBarsSpeed, entry.StatSpeed, ColP1Cyan);
                FillStatSegments(p2StatBarsTank, entry.StatTankiness, ColFaberGreen);
                if (p2ReadyBtnImg != null) p2ReadyBtnImg.color = ready ? ColFaberGreen : ColP2Coral;
                if (p2ReadyBtnText != null) p2ReadyBtnText.text = ready ? "¡LISTO PARA PELEAR! [OK]" : "CONFIRMAR LUCHADOR";
            }
        }

        private const int DossierStatOffset = 3;

        private static void FillStatSegments(Image[] bars, int rating, Color activeCol)
        {
            if (bars == null || bars.Length == 0) return;

            // Give the current roster more room on the visual scale while keeping each rating step distinct.
            int filledSegments = Mathf.Clamp(rating - DossierStatOffset, 1, bars.Length);
            for (int i = 0; i < bars.Length; i++)
                if (bars[i] != null) bars[i].color = i < filledSegments ? activeCol : new Color(0.22f, 0.22f, 0.34f, 0.55f);
        }

        private static DogCharacterEntry GetFallbackCharacterMetadata(DogCharacterId id)
        {
            if (id == DogCharacterId.Lola)
            {
                return new DogCharacterEntry
                {
                    Id = DogCharacterId.Lola,
                    DisplayName = "Lola",
                    BreedLabel = "Labrador",
                    FighterClass = DogFighterClass.Tank,
                    ClassDisplayLabel = "TANQUE / SOPORTE",
                    Description = "Relajada, carismática y dura como una roca. Duerme a sus rivales leyendo filosofía a ladridos y se cura caminando.",
                    MovesSummary = "KIT: Mordisco · Leer Libro (Duerme) · Porro en Movimiento",
                    StatPower = 8, StatSpeed = 9, StatTankiness = 9, MasteryLevel = 15,
                    ThemeColor = new Color(0.96f, 0.66f, 0.12f, 1f)
                };
            }
            return new DogCharacterEntry
            {
                Id = DogCharacterId.Dafne,
                DisplayName = "Dafne",
                BreedLabel = "Chihuahua",
                FighterClass = DogFighterClass.Assassin,
                ClassDisplayLabel = "PROF. DIBUJO TÉCNICO",
                Description = "Profesora de Dibujo Técnico con 100% de nervio concentrado. Lanza escuadras, cartabones y reglas verde Faber-Castell.",
                MovesSummary = "KIT: Mordisco · Escuadra / Cartabón / Regla · Cigarrillo",
                StatPower = 7, StatSpeed = 10, StatTankiness = 5, MasteryLevel = 12,
                ThemeColor = new Color(0.95f, 0.24f, 0.38f, 1f)
            };
        }

        private void OnLaunchOfflineMatchClicked()
        {
            var mm = GetManager();
            if (mm == null) return;
            PerretesAudioManager.Instance?.PlayUiStartMatch();
            string arenaScene = GetSelectedArenaSceneName();
            if (currentFlow == LobbyFlowType.Training) mm.StartTrainingMatch(p1Choice, p2Choice, arenaScene);
            else mm.StartLocalTwoPlayerMatch(p1Choice, p2Choice, arenaScene);
        }

        private void OnOnlineHostClicked()
        {
            var mm = GetManager();
            if (mm == null) return;
            mm.StartOnlineHostRelay(p1Choice, GetSelectedArenaSceneName());
        }

        private void OnOnlineJoinClicked()
        {
            var mm = GetManager();
            if (mm == null) return;
            string codeOrIp = ipInputField != null ? ipInputField.text : string.Empty;
            mm.StartOnlineClientRelayOrIp(p1Choice, codeOrIp, ParsePort());
        }

        private void RefreshOnlineLobbyWidgets()
        {
            var mm = GetManager();
            var lobby = PerretesOnlineLobbyState.Instance;
            var nm = NetworkManager.Singleton;
            bool isHost = nm != null && nm.IsServer;

            int connectedCount = lobby != null ? lobby.ConnectedPlayerCount : (isHost ? 1 : 0);
            if (lobbyHeaderText != null)
                lobbyHeaderText.text = $"LOBBY ONLINE ({connectedCount}/4)";

            if (lobbyIpInfoText != null)
            {
                if (mm != null && mm.IsUsingRelay && !string.IsNullOrEmpty(mm.ActiveRelayJoinCode))
                {
                    lobbyIpInfoText.text = $"CÓDIGO DE SALA: {mm.ActiveRelayJoinCode}  (COPIADO · MÁX. 4)";
                    lobbyIpInfoText.color = ColSunsetGold;
                }
                else
                {
                    lobbyIpInfoText.text = isHost
                        ? $"TU IP LAN: {PerretesMatchManager.GetLocalLanIPv4()}:{ParsePort()} · MÁX. 4 PERROS"
                        : "CONECTADO A LA SALA · ELIGE PERRO Y VOTA ARENA";
                    lobbyIpInfoText.color = ColP1Cyan;
                }
            }

            int myVote = -1;
            if (lobby != null && lobby.TryGetLocalPlayer(out var localSlot))
            {
                myVote = localSlot.ArenaVoteIndex;
                p1LockedReady = localSlot.IsReady;
            }

            // Actualizar los 4 huecos de jugador (P1..P4)
            Color[] slotColors = { ColP1Cyan, ColP2Coral, ColSunsetGold, ColFaberGreen };
            for (int i = 0; i < 4; i++)
            {
                int slotNum = i + 1;
                LobbyPlayerSlotData slotData = default;
                bool occupied = lobby != null && lobby.TryGetSlotData(slotNum, out slotData);
                if (occupied)
                {
                    if (lobbySlotBgs != null && i < lobbySlotBgs.Length && lobbySlotBgs[i] != null)
                        lobbySlotBgs[i].color = ColCardSoft;
                    if (lobbySlotTitles != null && i < lobbySlotTitles.Length && lobbySlotTitles[i] != null)
                    {
                        lobbySlotTitles[i].text = slotData.PlayerLabel.ToString();
                        lobbySlotTitles[i].color = slotColors[i];
                    }
                    if (lobbySlotDetails != null && i < lobbySlotDetails.Length && lobbySlotDetails[i] != null)
                    {
                        string dogName = mm != null ? mm.GetNameForCharacter((DogCharacterId)slotData.CharacterId).ToUpperInvariant() : ((DogCharacterId)slotData.CharacterId).ToString().ToUpperInvariant();
                        string voteTxt = "SIN VOTO";
                        if (slotData.ArenaVoteIndex >= 0 && mm != null && mm.Arenas != null && slotData.ArenaVoteIndex < mm.Arenas.Length)
                        {
                            string rawName = mm.Arenas[slotData.ArenaVoteIndex].DisplayName;
                            voteTxt = rawName.Length > 12 ? rawName.Substring(0, 12) : rawName;
                        }
                        lobbySlotDetails[i].text = $"{dogName}  ·  VOTO: {voteTxt}";
                        lobbySlotDetails[i].color = ColCream;
                    }
                    if (lobbySlotReadyBadges != null && i < lobbySlotReadyBadges.Length && lobbySlotReadyBadges[i] != null)
                    {
                        lobbySlotReadyBadges[i].text = slotData.IsReady ? "LISTO [OK]" : "EN SALA";
                        lobbySlotReadyBadges[i].color = slotData.IsReady ? ColFaberGreen : ColSunsetGold;
                    }
                }
                else
                {
                    if (lobbySlotBgs != null && i < lobbySlotBgs.Length && lobbySlotBgs[i] != null)
                        lobbySlotBgs[i].color = new Color(0.11f, 0.10f, 0.18f, 0.72f);
                    if (lobbySlotTitles != null && i < lobbySlotTitles.Length && lobbySlotTitles[i] != null)
                    {
                        lobbySlotTitles[i].text = $"P{slotNum}";
                        lobbySlotTitles[i].color = ColMuted;
                    }
                    if (lobbySlotDetails != null && i < lobbySlotDetails.Length && lobbySlotDetails[i] != null)
                    {
                        lobbySlotDetails[i].text = "ESPERANDO JUGADOR...";
                        lobbySlotDetails[i].color = ColMuted;
                    }
                    if (lobbySlotReadyBadges != null && i < lobbySlotReadyBadges.Length && lobbySlotReadyBadges[i] != null)
                    {
                        lobbySlotReadyBadges[i].text = "LIBRE";
                        lobbySlotReadyBadges[i].color = ColMuted;
                    }
                }
            }

            // Actualizar botones de votacion de Arena
            if (voteArenaBtnImgs != null && voteArenaBtnTexts != null)
            {
                for (int a = 0; a < voteArenaBtnImgs.Length; a++)
                {
                    string arenaLabel = (mm != null && mm.Arenas != null && a < mm.Arenas.Length)
                        ? mm.Arenas[a].DisplayName
                        : $"ARENA {a + 1}";
                    int votes = lobby != null ? lobby.GetVoteCountForArena(a) : 0;
                    string votoStr = votes == 1 ? "1 VOTO" : $"{votes} VOTOS";

                    if (voteArenaBtnTexts[a] != null)
                    {
                        voteArenaBtnTexts[a].text = $"{arenaLabel}\n[{votoStr}]";
                        voteArenaBtnTexts[a].color = myVote == a ? ColInk : ColCream;
                    }
                    if (voteArenaBtnImgs[a] != null)
                    {
                        voteArenaBtnImgs[a].color = myVote == a ? ColSunsetGold : ColCardSoft;
                    }
                }
            }

            // Banner de estado de votacion / resultado automatico en empate
            if (voteStatusBannerText != null)
            {
                if (lobby != null && lobby.MatchLaunching.Value && lobby.ResolvedArenaIndex.Value >= 0)
                {
                    int winIdx = lobby.ResolvedArenaIndex.Value;
                    string winName = (mm != null && mm.Arenas != null && winIdx < mm.Arenas.Length)
                        ? mm.Arenas[winIdx].DisplayName
                        : "ARENA";
                    voteStatusBannerText.text = lobby.WasTieAutoResolved.Value
                        ? $"¡EMPATE! ELEGIDA AUTOMÁTICAMENTE: {winName}"
                        : $"¡ARENA ELEGIDA POR VOTACIÓN: {winName}!";
                    voteStatusBannerText.color = ColSunsetGold;
                }
                else
                {
                    voteStatusBannerText.text = "Vota tu Arena favorita · Si votáis distinto se elige sola";
                    voteStatusBannerText.color = ColCream;
                }
            }

            // Boton de lanzamiento (solo activo para el Host)
            if (hostLaunchLobbyBtn != null)
            {
                bool launching = lobby != null && lobby.MatchLaunching.Value;
                hostLaunchLobbyBtn.interactable = isHost && !launching;
                if (hostLaunchLobbyBtnImg != null)
                    hostLaunchLobbyBtnImg.color = launching ? ColSunsetGold : (isHost ? ColFaberGreen : ColCardSoft);
                if (hostLaunchLobbyBtnText != null)
                {
                    hostLaunchLobbyBtnText.text = launching
                        ? "¡CARGANDO ARENA...!"
                        : (isHost ? "¡INICIAR PARTIDA (VOTACIÓN)! >>" : "ESPERANDO AL HOST...");
                    hostLaunchLobbyBtnText.color = (isHost || launching) ? ColInk : ColMuted;
                }
            }
        }

        private ushort ParsePort()
        {
            if (portInputField != null && ushort.TryParse(portInputField.text, out ushort parsed) && parsed > 0)
                return parsed;
            return 7777;
        }

        private void AdjustAudioChannel(string prefKey, float defaultVal, float delta, bool playDogPreview)
        {
            float cur = PlayerPrefs.GetFloat(prefKey, defaultVal);
            float next = Mathf.Clamp01(Mathf.Round((cur + delta) * 10f) / 10f);
            PlayerPrefs.SetFloat(prefKey, next);
            if (prefKey == "Perretes_Volume") AudioListener.volume = next;
            PerretesAudioManager.Instance?.ApplySavedAudioPrefs();

            if (playDogPreview)
                PerretesAudioManager.Instance?.PlayDogBark("Lola", heavy: false);
            else if (prefKey == "Perretes_Vol_MenuSfx")
                PerretesAudioManager.Instance?.PlayUiConfirm();

            RefreshSettingsWidgets();
        }

        private void SetBoolPref(string prefKey, bool val)
        {
            PlayerPrefs.SetInt(prefKey, val ? 1 : 0);
            PerretesAudioManager.Instance?.ApplySavedAudioPrefs();
            RefreshSettingsWidgets();
        }

        // =====================================================================
        // CONSTRUCCION Y BINDING DE LA PESTANA GRAFICOS (BASICOS + AVANZADOS)
        // =====================================================================
        private void BuildGraphicsSettingsTab(Transform grRoot)
        {
            advGfxSteppers.Clear();

            // Barra superior: [CALIDAD Y PANTALLA] | [AJUSTES AVANZADOS (GPU)] | [CONTADOR FPS]
            Button bBasic = CreateComicActionButton(grRoot, "BtnGfxSub_Basic", "CALIDAD Y PANTALLA", 19f, ColP1Cyan, ColInk, 0f, 0f, () => SetGraphicsSubTab(false), useSkewed: true);
            PlaceAnchored(bBasic.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(-280f, -180f), new Vector2(280f, 40f));
            btnGfxSubBasicImg = bBasic.GetComponent<Image>();
            btnGfxSubBasicTxt = bBasic.GetComponentInChildren<TextMeshProUGUI>();

            Button bAdv = CreateComicActionButton(grRoot, "BtnGfxSub_Adv", "AJUSTES AVANZADOS (GPU)", 19f, ColCardSoft, ColCream, 0f, 0f, () => SetGraphicsSubTab(true), useSkewed: true);
            PlaceAnchored(bAdv.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(25f, -180f), new Vector2(305f, 40f));
            btnGfxSubAdvImg = bAdv.GetComponent<Image>();
            btnGfxSubAdvTxt = bAdv.GetComponentInChildren<TextMeshProUGUI>();

            Button bFpsMeter = CreateComicActionButton(grRoot, "BtnGfxShowFps", "MOSTRAR FPS: NO", 17.5f, ColCardSoft, ColCream, 0f, 0f, ToggleShowFpsOverlay, useSkewed: true);
            PlaceAnchored(bFpsMeter.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(315f, -180f), new Vector2(235f, 40f));
            btnGfxShowFpsImg = bFpsMeter.GetComponent<Image>();
            btnGfxShowFpsTxt = bFpsMeter.GetComponentInChildren<TextMeshProUGUI>();

            // --- SUB-PANEL 1: CALIDAD GENERAL Y PANTALLA ---
            gfxBasicSubPanel = new GameObject("GfxSubPanel_Basic", typeof(RectTransform));
            gfxBasicSubPanel.transform.SetParent(grRoot, false);
            Stretch(gfxBasicSubPanel.GetComponent<RectTransform>(), 0f, 0f);

            // 1. Preajuste de Calidad (BAJA | MEDIA | ALTA | ULTRA | CUSTOM)
            CreateSettingsRowLabel(gfxBasicSubPanel.transform, "CALIDAD GRÁFICA", -255f);
            qualityBtnImgs = new Image[5];
            qualityBtnTxts = new TextMeshProUGUI[5];
            string[] qNames = { "BAJA", "MEDIA", "ALTA", "ULTRA", "CUSTOM" };
            for (int q = 0; q < 5; q++)
            {
                int cq = q;
                Button bQ = CreateComicActionButton(gfxBasicSubPanel.transform, $"BtnQ_{q}", qNames[q], 18f, ColCardSoft, ColCream, 0f, 0f, () => OnQualityButtonClicked(cq));
                PlaceAnchored(bQ.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(416f + q * 108f, -255f), new Vector2(100f, 46f));
                qualityBtnImgs[q] = bQ.GetComponent<Image>();
                qualityBtnTxts[q] = bQ.GetComponentInChildren<TextMeshProUGUI>();
            }

            // 2. Resolucion del Monitor (< 1920 x 1080 >)
            CreateSettingsRowLabel(gfxBasicSubPanel.transform, "RESOLUCIÓN", -340f);
            Button bResPrev = CreateComicActionButton(gfxBasicSubPanel.transform, "BtnResPrev", "<", 24f, ColCardSoft, ColCream, 0f, 0f, () => StepDisplayResolution(-1));
            PlaceAnchored(bResPrev.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(396f, -340f), new Vector2(58f, 46f));

            GameObject resBox = CreateComicCard(gfxBasicSubPanel.transform, "ResValueBox", ColCardSoft, addHalftone: false, addDropShadow: false);
            PlaceAnchored(resBox.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(632f, -340f), new Vector2(390f, 46f));
            txtResolutionValue = PerretesCartoonUIArt.CreateTMP(resBox.transform, "TxtResValue", "1920 x 1080", 21f, TextAlignmentOptions.Center, ColSunsetGold, PerretesCartoonUIArt.HeaderFont);
            Stretch(txtResolutionValue.rectTransform, 6f, 2f);

            Button bResNext = CreateComicActionButton(gfxBasicSubPanel.transform, "BtnResNext", ">", 24f, ColCardSoft, ColCream, 0f, 0f, () => StepDisplayResolution(1));
            PlaceAnchored(bResNext.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(868f, -340f), new Vector2(58f, 46f));

            // 3. Modo de Pantalla (VENTANA | COMPLETA | EXCLUSIVA)
            CreateSettingsRowLabel(gfxBasicSubPanel.transform, "MODO DE PANTALLA", -425f);
            screenModeBtnImgs = new Image[3];
            string[] smLabels = { "VENTANA", "COMPLETA", "EXCLUSIVA" };
            for (int m = 0; m < 3; m++)
            {
                int cm = m;
                Button bSm = CreateComicActionButton(gfxBasicSubPanel.transform, $"BtnScreen_{m}", smLabels[m], 18.5f, ColCardSoft, ColCream, 0f, 0f, () => SetScreenModeOption(cm));
                PlaceAnchored(bSm.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(452f + m * 184f, -425f), new Vector2(170f, 46f));
                screenModeBtnImgs[m] = bSm.GetComponent<Image>();
            }

            // 4. VSync
            CreateSettingsRowLabel(gfxBasicSubPanel.transform, "SINCRONIZACIÓN (V-SYNC)", -510f);
            btnVsyncOnImg = CreateComicActionButton(gfxBasicSubPanel.transform, "BtnVsyncOn", "ACTIVADO", 19f, ColFaberGreen, ColInk, 0f, 0f, () => SetVsyncMode(true)).GetComponent<Image>();
            PlaceAnchored(btnVsyncOnImg.rectTransform, new Vector2(0f, 1f), new Vector2(502f, -510f), new Vector2(262f, 46f));
            btnVsyncOffImg = CreateComicActionButton(gfxBasicSubPanel.transform, "BtnVsyncOff", "DESACTIVADO", 19f, ColCardSoft, ColCream, 0f, 0f, () => SetVsyncMode(false)).GetComponent<Image>();
            PlaceAnchored(btnVsyncOffImg.rectTransform, new Vector2(0f, 1f), new Vector2(778f, -510f), new Vector2(262f, 46f));

            // 5. Limite de FPS (30 | 60 | 120 | 144 | SIN LIMITE)
            CreateSettingsRowLabel(gfxBasicSubPanel.transform, "LÍMITE DE FPS", -595f);
            fpsBtnImgs = new Image[5];
            string[] fpsLabels = { "30", "60", "120", "144", "LIBRES" };
            for (int f = 0; f < 5; f++)
            {
                int cf = PerretesGraphicsManager.FpsLimitValues[f];
                Button bF = CreateComicActionButton(gfxBasicSubPanel.transform, $"BtnFps_{f}", fpsLabels[f], 18f, ColCardSoft, ColCream, 0f, 0f, () => SetTargetFps(cf));
                PlaceAnchored(bF.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(416f + f * 108f, -595f), new Vector2(100f, 46f));
                fpsBtnImgs[f] = bF.GetComponent<Image>();
            }

            // --- SUB-PANEL 2: 8 AJUSTES AVANZADOS GPU (2 COLUMNAS x 4 FILAS) ---
            gfxAdvancedSubPanel = new GameObject("GfxSubPanel_Advanced", typeof(RectTransform));
            gfxAdvancedSubPanel.transform.SetParent(grRoot, false);
            Stretch(gfxAdvancedSubPanel.GetComponent<RectTransform>(), 0f, 0f);

            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_RenderScale",  "ESCALA DE RENDERIZADO",  PerretesGraphicsManager.KeyRenderScale,  3, PerretesGraphicsManager.RenderScaleLabels,  -222f, -262f, ColP1Cyan);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_AntiAliasing", "ANTI-ALIASING (BORDES)", PerretesGraphicsManager.KeyAntiAliasing, 3, PerretesGraphicsManager.AntiAliasingLabels,  222f, -262f, ColOnlineBlue);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_Shadows",      "CALIDAD DE SOMBRAS",     PerretesGraphicsManager.KeyShadows,      3, PerretesGraphicsManager.ShadowLabels,       -222f, -364f, ColComicViolet);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_Textures",     "CALIDAD DE TEXTURAS",    PerretesGraphicsManager.KeyTextures,     2, PerretesGraphicsManager.TextureLabels,       222f, -364f, ColSunsetGold);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_PostFx",       "POST-PROCESADO Y BLOOM", PerretesGraphicsManager.KeyPostFx,       2, PerretesGraphicsManager.PostFxLabels,       -222f, -466f, ColP2Coral);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_SSAO",         "OCLUSIÓN AMBIENTAL",     PerretesGraphicsManager.KeySsao,         1, PerretesGraphicsManager.SsaoLabels,          222f, -466f, ColFaberGreen);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_Outlines",     "REBORDES CARTOON",       PerretesGraphicsManager.KeyOutlines,     2, PerretesGraphicsManager.OutlineLabels,      -222f, -568f, ColSunsetGold);
            BuildAdvancedStepperCard(gfxAdvancedSubPanel.transform, "AdvCard_VfxDensity",   "PARTÍCULAS Y VFX SMASH", PerretesGraphicsManager.KeyVfxDensity,   2, PerretesGraphicsManager.VfxDensityLabels,    222f, -568f, ColP1Cyan);

            Button bResetGfx = CreateComicActionButton(gfxAdvancedSubPanel.transform, "BtnResetGfxDefaults", "RESTAURAR GRÁFICOS RECOMENDADOS (ALTA)", 17.5f, ColArcadeOrange, ColInk, 0f, 0f, () =>
            {
                PerretesGraphicsManager.EnsureInstance().ResetToRecommendedDefaults();
                PerretesAudioManager.Instance?.PlayUiConfirm();
                RefreshSettingsWidgets();
            });
            PlaceAnchored(bResetGfx.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 124f), new Vector2(475f, 40f));

            gfxAdvancedSubPanel.SetActive(false);
        }

        private void BuildAdvancedStepperCard(
            Transform parent,
            string cardName,
            string title,
            string prefKey,
            int defaultVal,
            string[] labels,
            float posX,
            float posY,
            Color accentCol)
        {
            GameObject card = CreateComicCard(parent, cardName, new Color(0.12f, 0.13f, 0.22f, 0.94f), addHalftone: false, addDropShadow: false);
            PlaceAnchored(card.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(posX, posY), new Vector2(422f, 92f));

            var lbl = PerretesCartoonUIArt.CreateTMP(card.transform, "Title", title, 16.5f, TextAlignmentOptions.Center, ColCream, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(lbl.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -19f), new Vector2(396f, 24f));

            Button bPrev = CreateComicActionButton(card.transform, "BtnPrev", "<", 21f, ColCardSoft, ColCream, 0f, 0f, () => StepAdvancedGraphicsOption(prefKey, defaultVal, labels.Length, -1));
            PlaceAnchored(bPrev.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(42f, 26f), new Vector2(52f, 38f));

            var valTxt = PerretesCartoonUIArt.CreateTMP(card.transform, "ValueText", labels[Mathf.Clamp(defaultVal, 0, labels.Length - 1)], 18.5f, TextAlignmentOptions.Center, accentCol, PerretesCartoonUIArt.HeaderFont);
            PlaceAnchored(valTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(280f, 38f));

            Button bNext = CreateComicActionButton(card.transform, "BtnNext", ">", 21f, ColCardSoft, ColCream, 0f, 0f, () => StepAdvancedGraphicsOption(prefKey, defaultVal, labels.Length, 1));
            PlaceAnchored(bNext.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-42f, 26f), new Vector2(52f, 38f));

            advGfxSteppers.Add(new AdvancedStepperWidgets
            {
                PrefKey = prefKey,
                DefaultVal = defaultVal,
                Labels = labels,
                ValueText = valTxt,
                AccentColor = accentCol
            });
        }

        private void BindGraphicsSettingsTab(Transform gr)
        {
            Transform subBasicTr = gr.Find("GfxSubPanel_Basic");
            Transform subAdvTr = gr.Find("GfxSubPanel_Advanced");

            // Si la escena tenia el layout viejo sin sub-paneles avanzados, reconstruir limpiamente esta pestana
            if (subBasicTr == null || subAdvTr == null)
            {
                for (int i = gr.childCount - 1; i >= 0; i--)
                {
                    if (Application.isPlaying) Destroy(gr.GetChild(i).gameObject);
                    else DestroyImmediate(gr.GetChild(i).gameObject);
                }
                BuildGraphicsSettingsTab(gr);
                return;
            }

            gfxBasicSubPanel = subBasicTr.gameObject;
            gfxAdvancedSubPanel = subAdvTr.gameObject;

            Button bBasic = BindButton(gr, "BtnGfxSub_Basic", () => SetGraphicsSubTab(false));
            btnGfxSubBasicImg = bBasic != null ? bBasic.GetComponent<Image>() : null;
            btnGfxSubBasicTxt = bBasic != null ? bBasic.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            Button bAdv = BindButton(gr, "BtnGfxSub_Adv", () => SetGraphicsSubTab(true));
            btnGfxSubAdvImg = bAdv != null ? bAdv.GetComponent<Image>() : null;
            btnGfxSubAdvTxt = bAdv != null ? bAdv.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            Button bFps = BindButton(gr, "BtnGfxShowFps", ToggleShowFpsOverlay);
            btnGfxShowFpsImg = bFps != null ? bFps.GetComponent<Image>() : null;
            btnGfxShowFpsTxt = bFps != null ? bFps.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            // Basico
            qualityBtnImgs = new Image[5];
            qualityBtnTxts = new TextMeshProUGUI[5];
            for (int q = 0; q < 5; q++)
            {
                int cq = q;
                Button bQ = BindButton(subBasicTr, $"BtnQ_{q}", () => OnQualityButtonClicked(cq));
                qualityBtnImgs[q] = bQ != null ? bQ.GetComponent<Image>() : null;
                qualityBtnTxts[q] = bQ != null ? bQ.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            }

            BindButton(subBasicTr, "BtnResPrev", () => StepDisplayResolution(-1));
            BindButton(subBasicTr, "BtnResNext", () => StepDisplayResolution(1));
            Transform resBox = subBasicTr.Find("ResValueBox");
            txtResolutionValue = resBox != null ? resBox.Find("TxtResValue")?.GetComponent<TextMeshProUGUI>() : null;

            screenModeBtnImgs = new Image[3];
            for (int m = 0; m < 3; m++)
            {
                int cm = m;
                Button bSm = BindButton(subBasicTr, $"BtnScreen_{m}", () => SetScreenModeOption(cm));
                screenModeBtnImgs[m] = bSm != null ? bSm.GetComponent<Image>() : null;
            }

            btnVsyncOnImg = BindButton(subBasicTr, "BtnVsyncOn", () => SetVsyncMode(true))?.GetComponent<Image>();
            btnVsyncOffImg = BindButton(subBasicTr, "BtnVsyncOff", () => SetVsyncMode(false))?.GetComponent<Image>();

            fpsBtnImgs = new Image[5];
            for (int f = 0; f < 5; f++)
            {
                int cf = PerretesGraphicsManager.FpsLimitValues[f];
                Button bF = BindButton(subBasicTr, $"BtnFps_{f}", () => SetTargetFps(cf));
                fpsBtnImgs[f] = bF != null ? bF.GetComponent<Image>() : null;
            }

            // Avanzado
            advGfxSteppers.Clear();
            BindAdvancedStepperCard(subAdvTr, "AdvCard_RenderScale",  PerretesGraphicsManager.KeyRenderScale,  3, PerretesGraphicsManager.RenderScaleLabels,  ColP1Cyan);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_AntiAliasing", PerretesGraphicsManager.KeyAntiAliasing, 3, PerretesGraphicsManager.AntiAliasingLabels, ColOnlineBlue);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_Shadows",      PerretesGraphicsManager.KeyShadows,      3, PerretesGraphicsManager.ShadowLabels,       ColComicViolet);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_Textures",     PerretesGraphicsManager.KeyTextures,     2, PerretesGraphicsManager.TextureLabels,      ColSunsetGold);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_PostFx",       PerretesGraphicsManager.KeyPostFx,       2, PerretesGraphicsManager.PostFxLabels,       ColP2Coral);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_SSAO",         PerretesGraphicsManager.KeySsao,         1, PerretesGraphicsManager.SsaoLabels,         ColFaberGreen);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_Outlines",     PerretesGraphicsManager.KeyOutlines,     2, PerretesGraphicsManager.OutlineLabels,      ColSunsetGold);
            BindAdvancedStepperCard(subAdvTr, "AdvCard_VfxDensity",   PerretesGraphicsManager.KeyVfxDensity,   2, PerretesGraphicsManager.VfxDensityLabels,   ColP1Cyan);

            BindButton(subAdvTr, "BtnResetGfxDefaults", () =>
            {
                PerretesGraphicsManager.EnsureInstance().ResetToRecommendedDefaults();
                PerretesAudioManager.Instance?.PlayUiConfirm();
                RefreshSettingsWidgets();
            });
        }

        private void BindAdvancedStepperCard(Transform subAdvRoot, string cardName, string prefKey, int defaultVal, string[] labels, Color accentCol)
        {
            Transform cardTr = subAdvRoot.Find(cardName);
            if (cardTr == null) return;
            BindButton(cardTr, "BtnPrev", () => StepAdvancedGraphicsOption(prefKey, defaultVal, labels.Length, -1));
            BindButton(cardTr, "BtnNext", () => StepAdvancedGraphicsOption(prefKey, defaultVal, labels.Length, 1));
            TextMeshProUGUI valTxt = cardTr.Find("ValueText")?.GetComponent<TextMeshProUGUI>();

            advGfxSteppers.Add(new AdvancedStepperWidgets
            {
                PrefKey = prefKey,
                DefaultVal = defaultVal,
                Labels = labels,
                ValueText = valTxt,
                AccentColor = accentCol
            });
        }

        private void SetGraphicsSubTab(bool showAdvanced)
        {
            showAdvancedGraphicsSubTab = showAdvanced;
            RefreshSettingsWidgets();
        }

        private void ToggleShowFpsOverlay()
        {
            bool cur = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyShowFps, 0) == 1;
            PerretesGraphicsManager.EnsureInstance().SetShowFpsCounter(!cur);
            RefreshSettingsWidgets();
        }

        private void OnQualityButtonClicked(int index0To4)
        {
            if (index0To4 >= 4)
            {
                // El boton CUSTOM abre directamente el panel de Ajustes Avanzados GPU
                showAdvancedGraphicsSubTab = true;
                RefreshSettingsWidgets();
                return;
            }
            PerretesGraphicsManager.EnsureInstance().SetQualityPreset(index0To4);
            RefreshSettingsWidgets();
        }

        private void StepDisplayResolution(int delta)
        {
            var gfx = PerretesGraphicsManager.EnsureInstance();
            var list = gfx.GetAvailableResolutions();
            if (list.Count == 0) return;
            int nextIdx = gfx.GetCurrentResolutionIndex() + delta;
            gfx.SetDisplayResolutionByIndex(nextIdx);
            RefreshSettingsWidgets();
        }

        private void SetScreenModeOption(int mode0To2)
        {
            PerretesGraphicsManager.EnsureInstance().SetScreenMode(mode0To2);
            RefreshSettingsWidgets();
        }

        private void StepAdvancedGraphicsOption(string prefKey, int defaultVal, int count, int delta)
        {
            int cur = PlayerPrefs.GetInt(prefKey, defaultVal);
            PerretesGraphicsManager.EnsureInstance().SetAdvancedOption(prefKey, cur + delta, count);
            RefreshSettingsWidgets();
        }

        private void SetVsyncMode(bool enabled)
        {
            PerretesGraphicsManager.EnsureInstance().SetVSync(enabled);
            RefreshSettingsWidgets();
        }

        private void SetTargetFps(int fps)
        {
            PerretesGraphicsManager.EnsureInstance().SetTargetFps(fps);
            RefreshSettingsWidgets();
        }

        private void SetShowControlsHint(bool show)
        {
            PlayerPrefs.SetInt("Perretes_ShowControls", show ? 1 : 0);
            RefreshSettingsWidgets();
        }

        private void SetHudScale(float scale)
        {
            PlayerPrefs.SetFloat("Perretes_HudScale", scale);
            RefreshSettingsWidgets();
        }

        private void SwitchSettingsTab(SettingsTabType tab)
        {
            activeSettingsTab = tab;
            CancelRebindListen();
            RefreshSettingsWidgets();
        }

        private void BeginListeningForKey(DogControlAction action)
        {
            isListeningForRebind = true;
            rebindTargetAction = action;
            RefreshControlsRebindWidgets();
        }

        private void CancelRebindListen()
        {
            if (!isListeningForRebind) return;
            isListeningForRebind = false;
            RefreshControlsRebindWidgets();
        }

        private void RefreshControlsRebindWidgets()
        {
            if (btnRebindP1Img != null) btnRebindP1Img.color = rebindPlayerSlot == 1 ? ColP1Cyan : ColCardSoft;
            if (btnRebindP1Txt != null) btnRebindP1Txt.color = rebindPlayerSlot == 1 ? ColInk : ColCream;
            if (btnRebindP2Img != null) btnRebindP2Img.color = rebindPlayerSlot == 2 ? ColP2Coral : ColCardSoft;
            if (btnRebindP2Txt != null) btnRebindP2Txt.color = ColCream;

            if (rebindHintText != null)
            {
                rebindHintText.text = isListeningForRebind
                    ? $"PULSA LA NUEVA TECLA PARA {PerretesControlBindings.GetActionDisplayName(rebindTargetAction)} (P{rebindPlayerSlot})... [ESC CANCELA]"
                    : "Haz clic en cualquier botón de tecla para cambiarla · Se guarda al instante";
                rebindHintText.color = isListeningForRebind ? ColFaberGreen : ColSunsetGold;
            }

            foreach (var kv in rebindKeyBtnTexts)
            {
                bool waitingThis = isListeningForRebind && kv.Key == rebindTargetAction;
                if (kv.Value != null)
                {
                    kv.Value.text = waitingThis
                        ? ">> PULSA UNA TECLA... <<"
                        : $"[ {PerretesControlBindings.GetPrettyKeyName(PerretesControlBindings.GetKey(rebindPlayerSlot, kv.Key))} ]";
                    kv.Value.color = waitingThis ? ColInk : ColCream;
                }
                if (rebindKeyBtnImgs.TryGetValue(kv.Key, out var img) && img != null)
                {
                    img.color = waitingThis ? ColSunsetGold : ColCardSoft;
                }
            }
        }

        private void RefreshSettingsWidgets()
        {
            foreach (var kv in settingsTabPanels)
            {
                if (kv.Value != null) kv.Value.SetActive(kv.Key == activeSettingsTab);
            }
            foreach (var kv in settingsTabBtnImgs)
            {
                bool active = kv.Key == activeSettingsTab;
                if (kv.Value != null) kv.Value.color = active ? ColSunsetGold : ColCardSoft;
                if (settingsTabBtnTexts.TryGetValue(kv.Key, out var t) && t != null)
                    t.color = active ? ColInk : ColCream;
            }

            // 1. Jugabilidad
            bool adaptOn = PlayerPrefs.GetInt("Perretes_AdaptiveMusic", 1) == 1;
            if (btnAdaptiveOnImg != null) btnAdaptiveOnImg.color = adaptOn ? ColFaberGreen : ColCardSoft;
            if (btnAdaptiveOffImg != null) btnAdaptiveOffImg.color = !adaptOn ? ColArcadeOrange : ColCardSoft;

            bool autoFace = PlayerPrefs.GetInt("Perretes_AutoFaceOpponent", 0) == 1;
            if (btnFaceFreeImg != null) btnFaceFreeImg.color = !autoFace ? ColP1Cyan : ColCardSoft;
            if (btnFaceAutoImg != null) btnFaceAutoImg.color = autoFace ? ColP1Cyan : ColCardSoft;

            bool dashTap = PlayerPrefs.GetInt("Perretes_DoubleTapDash", 1) == 1;
            if (btnDashTapOnImg != null) btnDashTapOnImg.color = dashTap ? ColFaberGreen : ColCardSoft;
            if (btnDashTapOffImg != null) btnDashTapOffImg.color = !dashTap ? ColArcadeOrange : ColCardSoft;

            bool camAll = PlayerPrefs.GetInt("Perretes_CameraAlwaysAll", 1) == 1;
            if (btnCamAllImg != null) btnCamAllImg.color = camAll ? ColSunsetGold : ColCardSoft;
            if (btnCamClassicImg != null) btnCamClassicImg.color = !camAll ? ColSunsetGold : ColCardSoft;

            // 2. Graficos (Sub-panel Basico + Sub-panel Ajustes Avanzados GPU)
            if (gfxBasicSubPanel != null) gfxBasicSubPanel.SetActive(!showAdvancedGraphicsSubTab);
            if (gfxAdvancedSubPanel != null) gfxAdvancedSubPanel.SetActive(showAdvancedGraphicsSubTab);

            if (btnGfxSubBasicImg != null) btnGfxSubBasicImg.color = !showAdvancedGraphicsSubTab ? ColP1Cyan : ColCardSoft;
            if (btnGfxSubBasicTxt != null) btnGfxSubBasicTxt.color = !showAdvancedGraphicsSubTab ? ColInk : ColCream;
            if (btnGfxSubAdvImg != null) btnGfxSubAdvImg.color = showAdvancedGraphicsSubTab ? ColComicViolet : ColCardSoft;
            if (btnGfxSubAdvTxt != null) btnGfxSubAdvTxt.color = ColCream;

            bool showFps = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyShowFps, 0) == 1;
            if (btnGfxShowFpsImg != null) btnGfxShowFpsImg.color = showFps ? ColFaberGreen : ColCardSoft;
            if (btnGfxShowFpsTxt != null)
            {
                btnGfxShowFpsTxt.text = showFps ? "MOSTRAR FPS: SÍ" : "MOSTRAR FPS: NO";
                btnGfxShowFpsTxt.color = showFps ? ColInk : ColCream;
            }

            int activePreset = Mathf.Clamp(PlayerPrefs.GetInt(PerretesGraphicsManager.KeyPreset, 2), 0, 4);
            if (qualityBtnImgs != null)
            {
                for (int i = 0; i < qualityBtnImgs.Length; i++)
                {
                    bool sel = i == activePreset;
                    Color selCol = i == 4 ? ColSunsetGold : ColComicViolet;
                    if (qualityBtnImgs[i] != null) qualityBtnImgs[i].color = sel ? selCol : ColCardSoft;
                    if (qualityBtnTxts != null && i < qualityBtnTxts.Length && qualityBtnTxts[i] != null)
                        qualityBtnTxts[i].color = (sel && i == 4) ? ColInk : ColCream;
                }
            }

            if (txtResolutionValue != null)
            {
                var gfx = PerretesGraphicsManager.Instance;
                List<Vector2Int> resList = gfx != null ? gfx.GetAvailableResolutions() : null;
                if (resList != null && resList.Count > 0)
                {
                    int rIdx = gfx.GetCurrentResolutionIndex();
                    Vector2Int r = resList[rIdx];
                    txtResolutionValue.text = $"{r.x} x {r.y}";
                }
                else
                {
                    int w = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyResWidth, Screen.width);
                    int h = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyResHeight, Screen.height);
                    txtResolutionValue.text = $"{w} x {h}";
                }
            }

            int screenMode = Mathf.Clamp(PlayerPrefs.GetInt(PerretesGraphicsManager.KeyScreenMode, 1), 0, 2);
            if (screenModeBtnImgs != null)
            {
                for (int m = 0; m < screenModeBtnImgs.Length; m++)
                    if (screenModeBtnImgs[m] != null) screenModeBtnImgs[m].color = m == screenMode ? ColOnlineBlue : ColCardSoft;
            }

            bool vsync = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyVSync, 1) == 1;
            if (btnVsyncOnImg != null) btnVsyncOnImg.color = vsync ? ColFaberGreen : ColCardSoft;
            if (btnVsyncOffImg != null) btnVsyncOffImg.color = !vsync ? ColArcadeOrange : ColCardSoft;

            int fps = PlayerPrefs.GetInt(PerretesGraphicsManager.KeyTargetFps, -1);
            if (fpsBtnImgs != null)
            {
                for (int i = 0; i < fpsBtnImgs.Length && i < PerretesGraphicsManager.FpsLimitValues.Length; i++)
                {
                    bool sel = fps == PerretesGraphicsManager.FpsLimitValues[i];
                    if (fpsBtnImgs[i] != null) fpsBtnImgs[i].color = sel ? ColOnlineBlue : ColCardSoft;
                }
            }

            for (int i = 0; i < advGfxSteppers.Count; i++)
            {
                AdvancedStepperWidgets st = advGfxSteppers[i];
                if (st.ValueText == null || st.Labels == null || st.Labels.Length == 0) continue;
                int val = Mathf.Clamp(PlayerPrefs.GetInt(st.PrefKey, st.DefaultVal), 0, st.Labels.Length - 1);
                st.ValueText.text = st.Labels[val];
                st.ValueText.color = st.AccentColor;
            }

            // 3. Sonido (5 canales separados)
            foreach (var kv in audioMeters)
            {
                var m = kv.Value;
                float val = Mathf.Clamp01(PlayerPrefs.GetFloat(m.PrefKey, m.DefaultValue));
                int barsOn = Mathf.RoundToInt(val * 10f);
                if (m.ValueText != null) m.ValueText.text = $"{barsOn * 10}%";
                if (m.Bars != null)
                {
                    for (int i = 0; i < m.Bars.Length; i++)
                        if (m.Bars[i] != null) m.Bars[i].color = i < barsOn ? m.ActiveColor : new Color(0.20f, 0.22f, 0.34f, 0.55f);
                }
            }

            // 4. Interfaz
            bool showHints = PlayerPrefs.GetInt("Perretes_ShowControls", 1) == 1;
            if (btnShowHintsImg != null) btnShowHintsImg.color = showHints ? ColFaberGreen : ColCardSoft;
            if (btnHideHintsImg != null) btnHideHintsImg.color = !showHints ? ColArcadeOrange : ColCardSoft;

            float hudScale = PlayerPrefs.GetFloat("Perretes_HudScale", 1.0f);
            int scaleIdx = hudScale < 0.92f ? 0 : (hudScale > 1.08f ? 2 : 1);
            if (hudScaleBtnImgs != null)
                for (int i = 0; i < hudScaleBtnImgs.Length; i++)
                    if (hudScaleBtnImgs[i] != null) hudScaleBtnImgs[i].color = i == scaleIdx ? ColSunsetGold : ColCardSoft;

            bool uiJuice = PlayerPrefs.GetInt("Perretes_UiJuice", 1) == 1;
            if (btnJuiceOnImg != null) btnJuiceOnImg.color = uiJuice ? ColP1Cyan : ColCardSoft;
            if (btnJuiceOffImg != null) btnJuiceOffImg.color = !uiJuice ? ColArcadeOrange : ColCardSoft;

            // 5. Controles
            RefreshControlsRebindWidgets();
        }

        private void QuitGame()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // =====================================================================
        // UTILIDADES UI COMIC / STREET-BRAWLER
        // =====================================================================
        private static void EnsureEventSystem()
        {
            var ev = FindFirstObjectByType<EventSystem>();
            if (ev == null)
            {
                var evGo = new GameObject("EventSystem");
                evGo.AddComponent<EventSystem>();
                evGo.AddComponent<InputSystemUIInputModule>();
            }
            else if (ev.GetComponent<InputSystemUIInputModule>() == null)
            {
                var old = ev.GetComponent<StandaloneInputModule>();
                if (old != null) Destroy(old);
                ev.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void EnsureShowroomPodiumAnchors()
        {
            if (PodiumSpotHome != null && PodiumSpotP1 != null && PodiumSpotP2 != null) return;
            Transform stageRoot = GameObject.Find("Showroom_Multiversus3D")?.transform;
            if (stageRoot == null) return;

            if (PodiumSpotHome == null) PodiumSpotHome = stageRoot.Find("Podium_Home/DogSpawnSpot");
            if (PodiumSpotP1 == null) PodiumSpotP1 = stageRoot.Find("Podium_1P/DogSpawnSpot");
            if (PodiumSpotP2 == null) PodiumSpotP2 = stageRoot.Find("Podium_2P/DogSpawnSpot");
            if (PodiumBaseHome == null) PodiumBaseHome = stageRoot.Find("Podium_Home")?.gameObject;
            if (PodiumBaseP1 == null) PodiumBaseP1 = stageRoot.Find("Podium_1P")?.gameObject;
            if (PodiumBaseP2 == null) PodiumBaseP2 = stageRoot.Find("Podium_2P")?.gameObject;
        }

        private static GameObject CreateComicCard(Transform parent, string name, Color tint, bool addHalftone, bool addDropShadow)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            PerretesCartoonUIArt.ApplyComicImage(img, tint);

            if (addDropShadow)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = ColInkShadow;
                sh.effectDistance = new Vector2(7f, -7f);
            }
            if (addHalftone)
            {
                AddHalftoneLayer(go.transform, new Color(1f, 0.96f, 0.88f, 0.25f));
            }
            return go;
        }

        private static void AddHalftoneLayer(Transform parent, Color tint)
        {
            var ht = new GameObject("Halftone", typeof(RectTransform), typeof(Image));
            ht.transform.SetParent(parent, false);
            var img = ht.GetComponent<Image>();
            img.sprite = PerretesCartoonUIArt.GetHalftoneOverlaySprite();
            img.color = tint;
            img.raycastTarget = false;
            Stretch(ht.GetComponent<RectTransform>(), 4f, 4f);
        }

        private static GameObject CreateSkewedTag(Transform parent, string name, Color bgCol, string text, float fontSize, Color txtCol)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            PerretesCartoonUIArt.ApplyComicImage(go.GetComponent<Image>(), bgCol, useSkewedPill: true);
            var tmp = PerretesCartoonUIArt.CreateTMP(go.transform, "Txt", text, fontSize, TextAlignmentOptions.Center, txtCol, PerretesCartoonUIArt.DisplayFont);
            Stretch(tmp.rectTransform, 10f, 0f);
            return go;
        }

        private static Button CreateComicActionButton(
            Transform parent,
            string name,
            string label,
            float fontSize,
            Color bgColor,
            Color textColor,
            float baseTilt,
            float hoverSlideX,
            UnityEngine.Events.UnityAction onClick,
            bool useSkewed = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(StylizedButtonJuice));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            PerretesCartoonUIArt.ApplyComicImage(img, bgColor, useSkewed);

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = ColInkShadow;
            sh.effectDistance = new Vector2(5f, -5f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.16f, 1.16f, 1.20f, 1f);
            cols.pressedColor = new Color(0.86f, 0.88f, 0.94f, 1f);
            btn.colors = cols;
            btn.onClick.AddListener(onClick);

            var juice = go.GetComponent<StylizedButtonJuice>();
            juice.BaseTiltDeg = baseTilt;
            juice.HoverTiltDeg = baseTilt - 1.2f;
            juice.HoverScale = 1.05f;
            juice.HoverSlideX = hoverSlideX;

            bool outline = textColor.r > 0.6f && textColor.g > 0.6f;
            var tmp = PerretesCartoonUIArt.CreateTMP(go.transform, "Label", label, fontSize, TextAlignmentOptions.Center, textColor, PerretesCartoonUIArt.DisplayFont, addComicOutline: outline);
            Stretch(tmp.rectTransform, 10f, 2f);
            return btn;
        }

        private static TMP_InputField CreateTMPInputField(Transform parent, string name, string defaultValue, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(parent, false);
            PerretesCartoonUIArt.ApplyComicImage(go.GetComponent<Image>(), new Color(0.05f, 0.05f, 0.11f, 1f));
            PlaceAnchored(go.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), anchoredPos, size);

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(go.transform, false);
            Stretch(textArea.GetComponent<RectTransform>(), 10f, 4f);

            var textComp = PerretesCartoonUIArt.CreateTMP(textArea.transform, "Text", defaultValue, 18f, TextAlignmentOptions.MidlineLeft, ColCream, PerretesCartoonUIArt.BodyFont);
            Stretch(textComp.rectTransform, 2f, 0f);

            var placeholder = PerretesCartoonUIArt.CreateTMP(textArea.transform, "Placeholder", defaultValue, 18f, TextAlignmentOptions.MidlineLeft, new Color(0.50f, 0.55f, 0.68f, 0.55f), PerretesCartoonUIArt.BodyFont);
            Stretch(placeholder.rectTransform, 2f, 0f);

            var input = go.GetComponent<TMP_InputField>();
            input.textViewport = textArea.GetComponent<RectTransform>();
            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.text = defaultValue;
            return input;
        }

        private static void PlaceAnchored(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
