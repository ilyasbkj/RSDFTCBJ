using System.Collections.Generic;
using Perretes.Combat;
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
    /// Overlay estilizado estilo comic/arcade dentro de cualquier Arena (guardado en un Canvas editable en la escena):
    ///   - Si el Canvas ya tiene sus hijos en la Jerarquia (editados en Unity Editor), los reutiliza tal cual sin sobrescribir cambios!
    ///   - Boton "MENÚ (ESC)", etiqueta de Arena/Modo y barra rapida de ENTRENAMIENTO ([R] Reiniciar, [T] Cambiar Maniqui).
    ///   - Banner de MODO ESPECTADOR cuando el jugador local muere y queda viendo el combate restante.
    ///   - Pantalla de VICTORIA estilo Super Smash Bros. (Ganador + Medallon + Eleccion/Votacion de Siguiente Mapa).
    /// </summary>
    public class PerretesArenaOverlayUI : MonoBehaviour
    {
        private static readonly Color[] SlotColors =
        {
            new Color(0.93f, 0.22f, 0.26f, 1f), // P1
            new Color(0.18f, 0.54f, 0.98f, 1f), // P2
            new Color(0.97f, 0.70f, 0.12f, 1f), // P3
            new Color(0.14f, 0.82f, 0.46f, 1f)  // P4
        };

        private static readonly Color ColInk = new Color(0.05f, 0.04f, 0.09f, 1f);
        private static readonly Color ColGold = new Color(0.98f, 0.80f, 0.26f, 1f);

        private GameObject trainingToolbarObj;
        private TextMeshProUGUI modeInfoText;

        // Modo Espectador
        private GameObject spectatorBannerObj;
        private float spectatorPollTimer;

        // Reloj de Combate + Banner de Muerte Subita + Modo Cadenas + Cuenta Regresiva 3s
        private GameObject matchTimerPanelObj;
        private UnityEngine.UI.Image matchTimerBgImg;
        private TextMeshProUGUI matchTimerTmp;
        private TextMeshProUGUI suddenDeathScoresTmp;

        private GameObject countdownPanelObj;
        private TextMeshProUGUI countdownNumberTmp;
        private TextMeshProUGUI countdownSubTmp;
        private float goBannerTimer;
        private bool wasCountingDown;

        // Pantalla de Victoria + Eleccion/Votacion de Siguiente Mapa (Estilo Super Smash Bros.)
        private GameObject victoryPanelObj;
        private TextMeshProUGUI victoryHeadlineTmp;
        private TextMeshProUGUI victorySlotBadgeTmp;
        private UnityEngine.UI.Image victorySlotBadgeBg;
        private UnityEngine.UI.Image victoryPortraitImg;
        private UnityEngine.UI.Image victoryCollarRingImg;
        private TextMeshProUGUI victoryWinnerNameTmp;
        private TextMeshProUGUI victoryVoteStatusTmp;
        private RectTransform victoryArenasRowRt;
        private UnityEngine.UI.Button victoryLaunchBtn;
        private TextMeshProUGUI victoryLaunchBtnTmp;

        private readonly List<UnityEngine.UI.Image> arenaBtnBgs = new List<UnityEngine.UI.Image>();
        private readonly List<TextMeshProUGUI> arenaVoteTmps = new List<TextMeshProUGUI>();
        private int localSelectedArenaIdx = 0;
        private bool localVictoryShown;
        private PerretesOnlineLobbyState subscribedLobby;
        private bool onlineVictoryQueued;
        private Coroutine victoryTransition;
        private PerretesVictoryShowcase showcase;
        private bool canChooseVictoryDance;
        private bool relayVictoryDance;

        private void Awake()
        {
            EnsureEventSystemInArena();
            if (transform.Find("BtnReturnMenu") != null)
            {
                BindExistingOverlayHierarchy();
            }
            else
            {
                BuildArenaOverlay();
            }

            EnsureSpectatorAndVictoryPanels();
            EnsureMatchTimerHud();
            EnsurePreMatchCountdownBanner();
            EnsureChainVisualsInArena();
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
            BuildArenaOverlay();
        }

        private void BindExistingOverlayHierarchy()
        {
            Transform badge = transform.Find("ArenaModeBadge");
            if (badge != null) modeInfoText = badge.GetComponentInChildren<TextMeshProUGUI>(true);

            Transform backTr = transform.Find("BtnReturnMenu");
            if (backTr != null)
            {
                var btn = backTr.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (PerretesMatchManager.Instance != null)
                            PerretesMatchManager.Instance.ReturnToMainMenu();
                    });
                }
            }

            Transform toolbar = transform.Find("TrainingToolbar");
            if (toolbar != null)
            {
                trainingToolbarObj = toolbar.gameObject;
                Transform resetTr = toolbar.Find("BtnReset");
                if (resetTr != null)
                {
                    var btn = resetTr.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            if (PerretesMatchManager.Instance != null)
                                PerretesMatchManager.Instance.ResetTrainingPositionsAndHealth();
                        });
                    }
                }
                Transform swapTr = toolbar.Find("BtnSwapDummy");
                if (swapTr != null)
                {
                    var btn = swapTr.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            if (PerretesMatchManager.Instance != null)
                                PerretesMatchManager.Instance.SwapTrainingDummyCharacter();
                        });
                    }
                }
            }
        }

        private void Start()
        {
            RefreshModeBanner();
            if (PerretesMatchManager.Instance != null)
            {
                PerretesMatchManager.Instance.OnMatchVictory += HandleLocalMatchVictory;
                PerretesMatchManager.Instance.OnMatchActiveChanged += HandleMatchActiveChanged;
                PickDefaultNextLocalArena();
            }
            TryBindOnlineLobbyEvents();
            SyncOnlineVictoryPanelState();
        }

        private void OnDestroy()
        {
            ClearVictoryPresentation();
            if (PerretesMatchManager.Instance != null)
            {
                PerretesMatchManager.Instance.OnMatchVictory -= HandleLocalMatchVictory;
                PerretesMatchManager.Instance.OnMatchActiveChanged -= HandleMatchActiveChanged;
            }
            if (subscribedLobby != null)
            {
                subscribedLobby.OnLobbyStateChanged -= SyncOnlineVictoryPanelState;
                subscribedLobby.OnVictoryDance -= PlayOnlineVictoryDance;
                subscribedLobby.OnMatchVictoryAnnounced -= HandleOnlineVictoryAnnounced;
                subscribedLobby = null;
            }
        }

        private void Update()
        {
            if (subscribedLobby == null && PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                TryBindOnlineLobbyEvents();
                SyncOnlineVictoryPanelState();
            }

            spectatorPollTimer -= Time.unscaledDeltaTime;
            if (spectatorPollTimer <= 0f)
            {
                spectatorPollTimer = 0.25f;
                UpdateSpectatorBannerState();
            }

            UpdateMatchTimerHud();
            UpdatePreMatchCountdownBanner();

            var kb = Keyboard.current;
            if (kb == null) return;

            var mm = PerretesMatchManager.Instance;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (mm != null) mm.ReturnToMainMenu();
                return;
            }

            if (canChooseVictoryDance && showcase != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) ChooseVictoryDance(1);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) ChooseVictoryDance(2);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) ChooseVictoryDance(3);
            }

            if (mm != null && mm.CurrentMode == PerretesGameMode.Training)
            {
                if (kb.rKey.wasPressedThisFrame) mm.ResetTrainingPositionsAndHealth();
                else if (kb.tKey.wasPressedThisFrame) mm.SwapTrainingDummyCharacter();
            }
        }

        private void TryBindOnlineLobbyEvents()
        {
            var lobby = PerretesOnlineLobbyState.Instance;
            if (lobby == null || !lobby.IsSpawned || subscribedLobby == lobby) return;
            if (subscribedLobby != null)
            {
                subscribedLobby.OnLobbyStateChanged -= SyncOnlineVictoryPanelState;
                subscribedLobby.OnVictoryDance -= PlayOnlineVictoryDance;
                subscribedLobby.OnMatchVictoryAnnounced -= HandleOnlineVictoryAnnounced;
            }
            subscribedLobby = lobby;
            subscribedLobby.OnLobbyStateChanged += SyncOnlineVictoryPanelState;
            subscribedLobby.OnVictoryDance += PlayOnlineVictoryDance;
            subscribedLobby.OnMatchVictoryAnnounced += HandleOnlineVictoryAnnounced;
        }

        private void PickDefaultNextLocalArena()
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null || mm.Arenas == null || mm.Arenas.Length == 0)
            {
                localSelectedArenaIdx = 0;
                return;
            }
            // Preseleccionar automaticamente un mapa distinto al actual para rotar arenas como en Smash!
            int currentIdx = 0;
            for (int i = 0; i < mm.Arenas.Length; i++)
            {
                if (string.Equals(mm.Arenas[i].SceneName, mm.ActiveArenaSceneName, System.StringComparison.OrdinalIgnoreCase))
                {
                    currentIdx = i;
                    break;
                }
            }
            localSelectedArenaIdx = (currentIdx + 1) % mm.Arenas.Length;
        }

        private void UpdateSpectatorBannerState()
        {
            if (spectatorBannerObj == null) return;
            var mm = PerretesMatchManager.Instance;
            bool victoryOpen = victoryTransition != null || (victoryPanelObj != null && victoryPanelObj.activeSelf);

            if (mm == null || mm.CurrentMode == PerretesGameMode.Training || victoryOpen)
            {
                if (spectatorBannerObj.activeSelf) spectatorBannerObj.SetActive(false);
                return;
            }

            bool showSpectator = false;
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening && (mm.CurrentMode == PerretesGameMode.OnlineHost || mm.CurrentMode == PerretesGameMode.OnlineClient))
            {
                var netFighters = FindObjectsByType<DogNetworkFighter>(FindObjectsSortMode.None);
                for (int i = 0; i < netFighters.Length; i++)
                {
                    DogNetworkFighter nf = netFighters[i];
                    if (nf != null && nf.IsSpawned && nf.IsOwner)
                    {
                        var hp = nf.GetComponent<DogHealthAndStatus>();
                        if (hp != null && hp.IsKO) showSpectator = true;
                        break;
                    }
                }
            }

            if (spectatorBannerObj.activeSelf != showSpectator)
                spectatorBannerObj.SetActive(showSpectator);
        }

        private void EnsureMatchTimerHud()
        {
            Transform existing = transform.Find("MatchTimerHudPanel");
            if (existing != null)
            {
                matchTimerPanelObj = existing.gameObject;
                matchTimerBgImg = existing.GetComponent<Image>();
                matchTimerTmp = existing.Find("TimerText")?.GetComponent<TextMeshProUGUI>();
                suddenDeathScoresTmp = existing.Find("SuddenDeathScores")?.GetComponent<TextMeshProUGUI>();
                return;
            }

            matchTimerPanelObj = new GameObject("MatchTimerHudPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
            matchTimerPanelObj.transform.SetParent(transform, false);
            var rt = matchTimerPanelObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -14f);
            rt.sizeDelta = new Vector2(260f, 64f);

            matchTimerBgImg = matchTimerPanelObj.GetComponent<Image>();
            matchTimerBgImg.color = new Color(0.07f, 0.05f, 0.13f, 0.90f);
            var outline = matchTimerPanelObj.GetComponent<Outline>();
            outline.effectColor = ColInk;
            outline.effectDistance = new Vector2(4f, -4f);

            matchTimerTmp = PerretesCartoonUIArt.CreateTMP(
                matchTimerPanelObj.transform, "TimerText", "02:00",
                34f, TextAlignmentOptions.Center, ColGold,
                PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            var trt = matchTimerTmp.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.34f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            suddenDeathScoresTmp = PerretesCartoonUIArt.CreateTMP(
                matchTimerPanelObj.transform, "SuddenDeathScores", "",
                17f, TextAlignmentOptions.Center, Color.white,
                PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            var srt = suddenDeathScoresTmp.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.42f);
            srt.offsetMin = new Vector2(8f, 4f);
            srt.offsetMax = new Vector2(-8f, 0f);
            suddenDeathScoresTmp.gameObject.SetActive(false);

            matchTimerPanelObj.SetActive(false);
        }

        private void UpdateMatchTimerHud()
        {
            if (matchTimerPanelObj == null) return;
            var mm = PerretesMatchManager.Instance;
            bool victoryOpen = victoryPanelObj != null && victoryPanelObj.activeSelf;

            if (mm == null || victoryOpen || mm.CurrentMode == PerretesGameMode.Training || mm.CurrentMode == PerretesGameMode.None || mm.ActiveMatchTimeLimitSeconds <= 0)
            {
                if (matchTimerPanelObj.activeSelf) matchTimerPanelObj.SetActive(false);
                return;
            }

            if (!matchTimerPanelObj.activeSelf) matchTimerPanelObj.SetActive(true);
            var rt = matchTimerPanelObj.GetComponent<RectTransform>();

            if (mm.IsSuddenDeathActive)
            {
                rt.sizeDelta = new Vector2(540f, 82f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                if (matchTimerBgImg != null)
                    matchTimerBgImg.color = Color.Lerp(new Color(0.55f, 0.05f, 0.14f, 0.94f), new Color(0.14f, 0.05f, 0.24f, 0.94f), pulse);

                if (matchTimerTmp != null)
                {
                    matchTimerTmp.fontSize = 26f;
                    matchTimerTmp.color = Color.Lerp(ColGold, Color.white, pulse);
                    matchTimerTmp.text = "¡MUERTE SÚBITA! PRIMERO A 3 GOLPES";
                }

                if (suddenDeathScoresTmp != null)
                {
                    if (!suddenDeathScoresTmp.gameObject.activeSelf) suddenDeathScoresTmp.gameObject.SetActive(true);
                    var fighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
                    var sb = new System.Text.StringBuilder();
                    for (int s = 1; s <= 4; s++)
                    {
                        for (int i = 0; i < fighters.Length; i++)
                        {
                            var f = fighters[i];
                            if (f == null || f.IsTrainingDummy || f.IsKO || f.PlayerSlotIndex != s) continue;
                            if (sb.Length > 0) sb.Append("   ·   ");
                            int hits = mm.GetSuddenDeathHits(s);
                            sb.Append($"P{s} {f.DisplayName}: {hits}/{PerretesMatchManager.SuddenDeathHitsToWin}");
                            break;
                        }
                    }
                    suddenDeathScoresTmp.text = sb.Length > 0 ? sb.ToString() : "P1: 0/3   ·   P2: 0/3";
                }
            }
            else if (mm.ActiveRuleMode == PerretesMatchRuleMode.Cadenas)
            {
                rt.sizeDelta = new Vector2(360f, 82f);
                float rem = Mathf.Max(0f, mm.MatchTimeRemaining);
                int totalSec = Mathf.CeilToInt(rem);
                int mins = totalSec / 60;
                int secs = totalSec % 60;
                bool urgent = rem <= 10.5f;

                if (matchTimerBgImg != null)
                {
                    matchTimerBgImg.color = urgent
                        ? Color.Lerp(new Color(0.50f, 0.06f, 0.12f, 0.92f), new Color(0.14f, 0.08f, 0.04f, 0.92f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f))
                        : new Color(0.10f, 0.07f, 0.16f, 0.92f);
                }
                if (matchTimerTmp != null)
                {
                    matchTimerTmp.fontSize = 30f;
                    matchTimerTmp.color = urgent ? new Color(1f, 0.32f, 0.32f, 1f) : ColGold;
                    matchTimerTmp.text = rem <= 0.01f ? "CADENAS · ¡PRÓRROGA!" : $"CADENAS · {mins:00}:{secs:00}";
                }
                if (suddenDeathScoresTmp != null)
                {
                    if (!suddenDeathScoresTmp.gameObject.activeSelf) suddenDeathScoresTmp.gameObject.SetActive(true);
                    if (mm.ChainDroppedOnGround)
                    {
                        suddenDeathScoresTmp.color = Color.Lerp(ColGold, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f));
                        suddenDeathScoresTmp.text = "¡CADENA EN EL SUELO! ¡PASA POR ENCIMA!";
                    }
                    else if (mm.ChainHolderSlot >= 1)
                    {
                        string holderName = $"P{mm.ChainHolderSlot}";
                        var fighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
                        for (int i = 0; i < fighters.Length; i++)
                        {
                            if (fighters[i] != null && !fighters[i].IsTrainingDummy && fighters[i].PlayerSlotIndex == mm.ChainHolderSlot)
                            {
                                holderName = $"P{mm.ChainHolderSlot} {fighters[i].DisplayName}";
                                break;
                            }
                        }
                        suddenDeathScoresTmp.color = ColGold;
                        suddenDeathScoresTmp.text = $"PORTADOR DE LA CADENA: {holderName}";
                    }
                    else
                    {
                        suddenDeathScoresTmp.color = Color.white;
                        suddenDeathScoresTmp.text = "ASIGNANDO CADENA AL AZAR...";
                    }
                }
            }
            else
            {
                rt.sizeDelta = new Vector2(210f, 58f);
                if (suddenDeathScoresTmp != null && suddenDeathScoresTmp.gameObject.activeSelf)
                    suddenDeathScoresTmp.gameObject.SetActive(false);

                float rem = Mathf.Max(0f, mm.MatchTimeRemaining);
                int totalSec = Mathf.CeilToInt(rem);
                int mins = totalSec / 60;
                int secs = totalSec % 60;
                bool urgent = rem <= 10.5f;

                if (matchTimerBgImg != null)
                {
                    matchTimerBgImg.color = urgent
                        ? Color.Lerp(new Color(0.50f, 0.06f, 0.12f, 0.92f), new Color(0.12f, 0.04f, 0.10f, 0.92f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f))
                        : new Color(0.07f, 0.05f, 0.13f, 0.88f);
                }
                if (matchTimerTmp != null)
                {
                    matchTimerTmp.fontSize = 34f;
                    matchTimerTmp.color = urgent ? new Color(1f, 0.32f, 0.32f, 1f) : ColGold;
                    matchTimerTmp.text = $"{mins:00}:{secs:00}";
                }
            }
        }

        private void EnsureChainVisualsInArena()
        {
            if (FindFirstObjectByType<Perretes.VFX.DogChainVisuals>() == null)
            {
                var go = new GameObject("DogChainVisuals_Runtime");
                go.AddComponent<Perretes.VFX.DogChainVisuals>();
            }
        }

        private void EnsurePreMatchCountdownBanner()
        {
            Transform existing = transform.Find("PreMatchCountdownBanner");
            if (existing != null)
            {
                countdownPanelObj = existing.gameObject;
                countdownNumberTmp = existing.Find("CountdownNumber")?.GetComponent<TextMeshProUGUI>();
                countdownSubTmp = existing.Find("CountdownSub")?.GetComponent<TextMeshProUGUI>();
                return;
            }

            countdownPanelObj = new GameObject("PreMatchCountdownBanner", typeof(RectTransform));
            countdownPanelObj.transform.SetParent(transform, false);
            var rt = countdownPanelObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            rt.sizeDelta = new Vector2(780f, 220f);

            countdownNumberTmp = PerretesCartoonUIArt.CreateTMP(
                countdownPanelObj.transform, "CountdownNumber", "3",
                118f, TextAlignmentOptions.Center, ColGold,
                PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            var nrt = countdownNumberTmp.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.32f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = Vector2.zero;
            nrt.offsetMax = Vector2.zero;

            countdownSubTmp = PerretesCartoonUIArt.CreateTMP(
                countdownPanelObj.transform, "CountdownSub", "¡PREPÁRATE!",
                26f, TextAlignmentOptions.Center, Color.white,
                PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            var srt = countdownSubTmp.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.35f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            countdownPanelObj.SetActive(false);
        }

        private void UpdatePreMatchCountdownBanner()
        {
            if (countdownPanelObj == null) return;
            var mm = PerretesMatchManager.Instance;
            if (mm == null || mm.CurrentMode == PerretesGameMode.Training || mm.CurrentMode == PerretesGameMode.None)
            {
                if (countdownPanelObj.activeSelf) countdownPanelObj.SetActive(false);
                wasCountingDown = false;
                goBannerTimer = 0f;
                return;
            }

            float rem = mm.PreMatchCountdownRemaining;
            if (rem > 0.01f)
            {
                wasCountingDown = true;
                if (!countdownPanelObj.activeSelf) countdownPanelObj.SetActive(true);
                int sec = Mathf.Clamp(Mathf.CeilToInt(rem), 1, 3);
                float frac = rem - Mathf.Floor(rem);
                float scale = 1.0f + Mathf.Pow(frac, 2f) * 0.35f;

                if (countdownNumberTmp != null)
                {
                    countdownNumberTmp.text = sec.ToString();
                    countdownNumberTmp.color = sec == 1 ? new Color(1f, 0.35f, 0.25f, 1f) : ColGold;
                    countdownNumberTmp.rectTransform.localScale = Vector3.one * scale;
                }
                if (countdownSubTmp != null)
                {
                    countdownSubTmp.text = mm.ActiveRuleMode == PerretesMatchRuleMode.Cadenas
                        ? "MODO CADENAS (1:00) · ¡ROBA LA CADENA CON MORDISCOS!"
                        : "¡PREPÁRATE PARA EL COMBATE!";
                }
            }
            else if (wasCountingDown)
            {
                wasCountingDown = false;
                goBannerTimer = 0.85f;
                if (!countdownPanelObj.activeSelf) countdownPanelObj.SetActive(true);
                if (countdownNumberTmp != null)
                {
                    countdownNumberTmp.text = "¡A PELEAR!";
                    countdownNumberTmp.color = new Color(0.24f, 1.0f, 0.56f, 1f);
                    countdownNumberTmp.rectTransform.localScale = Vector3.one * 1.15f;
                }
                if (countdownSubTmp != null)
                {
                    countdownSubTmp.text = mm.ActiveRuleMode == PerretesMatchRuleMode.Cadenas
                        ? "¡EL QUE TENGA LA CADENA AL ACABAR EL MINUTO GANA!"
                        : "";
                }
            }
            else if (goBannerTimer > 0f)
            {
                goBannerTimer -= Time.unscaledDeltaTime;
                if (goBannerTimer <= 0f && countdownPanelObj.activeSelf)
                {
                    countdownPanelObj.SetActive(false);
                }
            }
            else if (countdownPanelObj.activeSelf)
            {
                countdownPanelObj.SetActive(false);
            }
        }

        private void HandleLocalMatchVictory(int winnerSlot, string winnerName, DogCharacterId winnerChar)
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null || mm.CurrentMode != PerretesGameMode.LocalTwoPlayer) return;

            if (localVictoryShown) return;
            localVictoryShown = true;
            PickDefaultNextLocalArena();
            PresentVictory(winnerSlot, winnerName, winnerChar, isOnline: false);
        }

        private void HandleOnlineVictoryAnnounced(int winnerSlot, string winnerName, DogCharacterId character)
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null) return;
            if (mm.CurrentMode != PerretesGameMode.OnlineHost && mm.CurrentMode != PerretesGameMode.OnlineClient) return;
            if (onlineVictoryQueued) return;

            onlineVictoryQueued = true;
            PresentVictory(winnerSlot, winnerName, character, isOnline: true);
        }

        private void SyncOnlineVictoryPanelState()
        {
            var lobby = PerretesOnlineLobbyState.Instance;
            var mm = PerretesMatchManager.Instance;
            if (lobby == null || !lobby.IsSpawned || mm == null) return;
            if (mm.CurrentMode != PerretesGameMode.OnlineHost && mm.CurrentMode != PerretesGameMode.OnlineClient) return;

            if (!lobby.MatchOver.Value)
            {
                if (onlineVictoryQueued)
                {
                    onlineVictoryQueued = false;
                    ClearVictoryPresentation();
                }
                return;
            }

            if (onlineVictoryQueued)
            {
                if (victoryPanelObj != null && victoryPanelObj.activeSelf)
                    RefreshArenaVoteButtonsVisuals(isOnline: true);
                return;
            }

            // En Clientes, MatchOver puede deserializarse antes que WinnerSlotIndex/WinnerName en el mismo paquete.
            // Esperar a que lleguen los datos validos (o al RPC atomico AnnounceVictoryClientRpc) para no perder el podio 3D!
            string wName = lobby.WinnerName.Value.ToString();
            if (lobby.WinnerSlotIndex.Value <= 0 && string.IsNullOrWhiteSpace(wName))
            {
                return;
            }

            onlineVictoryQueued = true;
            PresentVictory(lobby.WinnerSlotIndex.Value, wName,
                (DogCharacterId)lobby.WinnerCharacterId.Value, isOnline: true);
        }

        private void PresentVictory(int winnerSlot, string winnerName, DogCharacterId character, bool isOnline)
        {
            if (winnerSlot <= 0)
            {
                ShowVictoryPanel(winnerSlot, winnerName, isOnline);
                return;
            }

            if (spectatorBannerObj != null) spectatorBannerObj.SetActive(false);
            victoryTransition = StartCoroutine(PlayVictoryShowcase(winnerSlot, winnerName, character, isOnline));
        }

        private System.Collections.IEnumerator PlayVictoryShowcase(int winnerSlot, string winnerName,
            DogCharacterId character, bool isOnline)
        {
            var manager = PerretesMatchManager.Instance;
            var prefab = manager != null ? manager.GetPrefabForCharacter(character) : null;
            Color accent = SlotColors[Mathf.Clamp(winnerSlot - 1, 0, SlotColors.Length - 1)];
            relayVictoryDance = isOnline;
            canChooseVictoryDance = !isOnline || (subscribedLobby != null
                && subscribedLobby.TryGetLocalPlayer(out var localPlayer) && localPlayer.SlotIndex == winnerSlot);
            showcase = PerretesVictoryShowcase.Create(transform, prefab, winnerName, accent,
                canChooseVictoryDance ? winnerSlot : 0);
            const float duration = PerretesMatchManager.VictoryShowcaseDuration;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                showcase.RenderPose(elapsed, duration);
                yield return null;
            }
            Destroy(showcase.gameObject);
            showcase = null;
            canChooseVictoryDance = false;
            victoryTransition = null;

            // Al acabar la celebracion del ganador, volver directamente a la Lobby para elegir modo, tiempo y perro!
            if (isOnline)
            {
                if (subscribedLobby != null && subscribedLobby.IsSpawned && subscribedLobby.IsServer)
                {
                    // Pequeno margen para que todos los clientes con latencia terminen de ver el podio 3D completo
                    yield return new WaitForSecondsRealtime(0.35f);
                    if (subscribedLobby != null && subscribedLobby.IsSpawned && subscribedLobby.IsServer)
                    {
                        subscribedLobby.ServerReturnEveryoneToLobby();
                    }
                }
            }
            else if (manager != null)
            {
                manager.ReturnToLocalLobbyAfterMatch();
            }
        }

        private void ChooseVictoryDance(byte dance)
        {
            // Local input is also the preview for the online winner. The server relays it to spectators.
            showcase.PlayDance(dance);
            if (relayVictoryDance && subscribedLobby != null) subscribedLobby.RequestVictoryDance(dance);
        }

        private void PlayOnlineVictoryDance(byte dance)
        {
            if (showcase != null && !canChooseVictoryDance) showcase.PlayDance(dance);
        }

        private void HandleMatchActiveChanged(bool active)
        {
            if (!localVictoryShown) return;
            localVictoryShown = false;
            ClearVictoryPresentation();
        }

        private void ClearVictoryPresentation()
        {
            if (victoryTransition != null) StopCoroutine(victoryTransition);
            victoryTransition = null;
            canChooseVictoryDance = false;
            if (showcase != null) Destroy(showcase.gameObject);
            showcase = null;
            if (victoryPanelObj != null) victoryPanelObj.SetActive(false);
        }

        private void ShowVictoryPanel(int winnerSlot, string winnerName, bool isOnline)
        {
            if (victoryPanelObj == null) EnsureSpectatorAndVictoryPanels();
            if (victoryPanelObj == null) return;

            if (spectatorBannerObj != null) spectatorBannerObj.SetActive(false);
            victoryPanelObj.SetActive(true);
            victoryPanelObj.transform.SetAsLastSibling();

            bool isDraw = winnerSlot <= 0;
            Color accent = isDraw ? ColGold : SlotColors[Mathf.Clamp(winnerSlot - 1, 0, SlotColors.Length - 1)];

            if (victoryHeadlineTmp != null)
                victoryHeadlineTmp.text = isDraw ? "¡EMPATE CANINO!" : "¡VICTORIA!";

            if (victorySlotBadgeTmp != null)
                victorySlotBadgeTmp.text = isDraw ? "K.O. DOBLE" : $"GANADOR · P{winnerSlot}";
            if (victorySlotBadgeBg != null)
                victorySlotBadgeBg.color = accent;

            if (victoryCollarRingImg != null)
                victoryCollarRingImg.color = accent;

            if (victoryPortraitImg != null)
            {
                victoryPortraitImg.sprite = PerretesSmashHudArt.GetPortraitSprite(isDraw ? "Lola" : winnerName, rageOrHit: false);
                victoryPortraitImg.color = Color.white;
            }

            if (victoryWinnerNameTmp != null)
                victoryWinnerNameTmp.text = isDraw ? "SIN GANADOR" : winnerName.ToUpperInvariant();

            RebuildArenaVoteButtonsIfNeeded();
            RefreshArenaVoteButtonsVisuals(isOnline);
            if (victoryArenasRowRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(victoryArenasRowRt);
                Canvas.ForceUpdateCanvases();
            }
        }

        private void RebuildArenaVoteButtonsIfNeeded()
        {
            if (victoryArenasRowRt == null) return;
            var mm = PerretesMatchManager.Instance;
            int count = (mm != null && mm.Arenas != null && mm.Arenas.Length > 0) ? mm.Arenas.Length : 2;
            if (arenaBtnBgs.Count == count) return;

            for (int i = victoryArenasRowRt.childCount - 1; i >= 0; i--)
                Destroy(victoryArenasRowRt.GetChild(i).gameObject);
            arenaBtnBgs.Clear();
            arenaVoteTmps.Clear();

            for (int i = 0; i < count; i++)
            {
                int capturedIdx = i;
                string arenaLabel = (mm != null && mm.Arenas != null && i < mm.Arenas.Length)
                    ? mm.Arenas[i].DisplayName
                    : (i == 0 ? "DESIERTO SALOON" : "COLISEO NEÓN");

                var btnGo = new GameObject($"ArenaVoteBtn_{i}", typeof(RectTransform), typeof(LayoutElement), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(StylizedButtonJuice));
                btnGo.transform.SetParent(victoryArenasRowRt, false);
                var rt = btnGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(310f, 88f);
                var le = btnGo.GetComponent<LayoutElement>();
                le.preferredWidth = 310f;
                le.preferredHeight = 88f;
                le.minWidth = 250f;
                le.flexibleWidth = 0f;

                var bg = btnGo.GetComponent<UnityEngine.UI.Image>();
                PerretesCartoonUIArt.ApplyComicImage(bg, new Color(0.14f, 0.16f, 0.28f, 0.96f));
                arenaBtnBgs.Add(bg);

                var juice = btnGo.GetComponent<StylizedButtonJuice>();
                juice.HoverScale = 1.05f;
                juice.HoverTiltDeg = -1.5f;

                var btn = btnGo.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => OnArenaOptionClicked(capturedIdx));

                var nameTmp = PerretesCartoonUIArt.CreateTMP(btnGo.transform, "ArenaTitle", arenaLabel.ToUpperInvariant(), 24f, TextAlignmentOptions.Top, Color.white, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
                nameTmp.rectTransform.anchorMin = new Vector2(0f, 0.42f);
                nameTmp.rectTransform.anchorMax = new Vector2(1f, 0.92f);
                nameTmp.rectTransform.offsetMin = new Vector2(10f, 0f);
                nameTmp.rectTransform.offsetMax = new Vector2(-10f, 0f);

                var voteTmp = PerretesCartoonUIArt.CreateTMP(btnGo.transform, "VoteCount", "SELECCIONAR", 15f, TextAlignmentOptions.Bottom, ColGold, PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
                voteTmp.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                voteTmp.rectTransform.anchorMax = new Vector2(1f, 0.44f);
                voteTmp.rectTransform.offsetMin = new Vector2(10f, 0f);
                voteTmp.rectTransform.offsetMax = new Vector2(-10f, 0f);
                arenaVoteTmps.Add(voteTmp);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(victoryArenasRowRt);
            Canvas.ForceUpdateCanvases();
        }

        private void OnArenaOptionClicked(int arenaIdx)
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null) return;

            if (mm.CurrentMode == PerretesGameMode.OnlineHost || mm.CurrentMode == PerretesGameMode.OnlineClient)
            {
                var lobby = PerretesOnlineLobbyState.Instance;
                if (lobby != null && lobby.IsSpawned && !lobby.MatchLaunching.Value)
                {
                    lobby.RequestVoteArena(arenaIdx);
                }
            }
            else
            {
                localSelectedArenaIdx = arenaIdx;
                RefreshArenaVoteButtonsVisuals(isOnline: false);
            }
        }

        private void OnLaunchNextMatchClicked()
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null) return;

            if (mm.CurrentMode == PerretesGameMode.OnlineHost)
            {
                var lobby = PerretesOnlineLobbyState.Instance;
                if (lobby != null && lobby.IsSpawned && lobby.IsServer && !lobby.MatchLaunching.Value)
                {
                    lobby.RequestHostStartMatch();
                }
            }
            else if (mm.CurrentMode == PerretesGameMode.LocalTwoPlayer)
            {
                string nextScene = "SampleScene";
                if (mm.Arenas != null && localSelectedArenaIdx >= 0 && localSelectedArenaIdx < mm.Arenas.Length)
                {
                    nextScene = mm.Arenas[localSelectedArenaIdx].SceneName;
                }
                ClearVictoryPresentation();
                localVictoryShown = false;
                mm.StartNextLocalMatchOnArena(nextScene);
            }
        }

        private void RefreshArenaVoteButtonsVisuals(bool isOnline)
        {
            var mm = PerretesMatchManager.Instance;
            var lobby = isOnline ? PerretesOnlineLobbyState.Instance : null;

            int myVote = localSelectedArenaIdx;
            bool launching = false;
            int resolvedIdx = -1;
            bool wasTie = false;
            bool isHost = mm != null && mm.CurrentMode == PerretesGameMode.OnlineHost;

            if (isOnline && lobby != null && lobby.IsSpawned)
            {
                myVote = lobby.TryGetLocalPlayer(out var me) ? me.ArenaVoteIndex : -1;
                launching = lobby.MatchLaunching.Value;
                resolvedIdx = lobby.ResolvedArenaIndex.Value;
                wasTie = lobby.WasTieAutoResolved.Value;
            }

            for (int i = 0; i < arenaBtnBgs.Count; i++)
            {
                bool isPicked = (i == myVote) || (launching && i == resolvedIdx);
                arenaBtnBgs[i].color = isPicked
                    ? new Color(0.95f, 0.56f, 0.12f, 0.98f)
                    : new Color(0.14f, 0.16f, 0.28f, 0.96f);

                if (i < arenaVoteTmps.Count && arenaVoteTmps[i] != null)
                {
                    if (isOnline && lobby != null && lobby.IsSpawned)
                    {
                        int votes = lobby.GetVoteCountForArena(i);
                        arenaVoteTmps[i].text = (i == myVote) ? $"TU VOTO · ({votes})" : $"VOTOS: {votes}";
                    }
                    else
                    {
                        arenaVoteTmps[i].text = (i == myVote) ? "MAPA ELEGIDO" : "PULSA PARA ELEGIR";
                    }
                }
            }

            if (victoryVoteStatusTmp != null)
            {
                if (isOnline)
                {
                    if (launching && resolvedIdx >= 0 && mm != null && mm.Arenas != null && resolvedIdx < mm.Arenas.Length)
                    {
                        string aName = mm.Arenas[resolvedIdx].DisplayName.ToUpperInvariant();
                        victoryVoteStatusTmp.text = wasTie
                            ? $"¡EMPATE! ELECCIÓN AUTOMÁTICA: {aName}..."
                            : $"¡MAPA GANADOR: {aName}! CARGANDO...";
                    }
                    else
                    {
                        victoryVoteStatusTmp.text = "VOTA EL SIGUIENTE MAPA (AL VOTAR TODOS EMPIEZA AUTOMÁTICAMENTE)";
                    }
                }
                else
                {
                    victoryVoteStatusTmp.text = "ELIGE EL SIGUIENTE MAPA PARA VOLVER A PELEAR";
                }
            }

            if (victoryLaunchBtn != null)
            {
                bool showLaunch = !isOnline || (isHost && !launching);
                victoryLaunchBtn.gameObject.SetActive(showLaunch);
                if (victoryLaunchBtnTmp != null)
                    victoryLaunchBtnTmp.text = isOnline ? "¡LANZAR SIGUIENTE COMBATE!" : "¡SIGUIENTE COMBATE!";
            }
        }

        private void EnsureSpectatorAndVictoryPanels()
        {
            // 1. Banner de Modo Espectador
            if (spectatorBannerObj == null)
            {
                Transform existingSpec = transform.Find("SpectatorBanner");
                if (existingSpec != null)
                {
                    spectatorBannerObj = existingSpec.gameObject;
                }
                else
                {
                    spectatorBannerObj = new GameObject("SpectatorBanner", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    spectatorBannerObj.transform.SetParent(transform, false);
                    var spRt = spectatorBannerObj.GetComponent<RectTransform>();
                    spRt.anchorMin = new Vector2(0.5f, 1f);
                    spRt.anchorMax = new Vector2(0.5f, 1f);
                    spRt.pivot = new Vector2(0.5f, 1f);
                    spRt.anchoredPosition = new Vector2(0f, -84f);
                    spRt.sizeDelta = new Vector2(460f, 40f);

                    var spBg = spectatorBannerObj.GetComponent<UnityEngine.UI.Image>();
                    PerretesCartoonUIArt.ApplyComicImage(spBg, new Color(0.08f, 0.09f, 0.18f, 0.92f), useSkewedPill: true);
                    spBg.raycastTarget = false;

                    var spTmp = PerretesCartoonUIArt.CreateTMP(spectatorBannerObj.transform, "SpectatorTxt", "MODO ESPECTADOR · VIENDO EL COMBATE", 19f, TextAlignmentOptions.Center, ColGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
                    spTmp.raycastTarget = false;
                    Stretch(spTmp.rectTransform, 12f, 2f);
                }
                spectatorBannerObj.SetActive(false);
            }

            // 2. Pantalla de Victoria + Votacion de Siguiente Mapa (Estilo Super Smash Bros.)
            if (victoryPanelObj != null) return;

            Transform existingVic = transform.Find("VictoryNextMapPanel");
            if (existingVic != null)
            {
                DestroyImmediate(existingVic.gameObject);
            }

            victoryPanelObj = new GameObject("VictoryNextMapPanel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            victoryPanelObj.transform.SetParent(transform, false);
            Stretch(victoryPanelObj.GetComponent<RectTransform>(), 0f, 0f);
            var backdrop = victoryPanelObj.GetComponent<UnityEngine.UI.Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.09f, 0.80f);

            var cardGo = new GameObject("VictoryCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            cardGo.transform.SetParent(victoryPanelObj.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(820f, 560f);
            PerretesCartoonUIArt.ApplyComicImage(cardGo.GetComponent<UnityEngine.UI.Image>(), new Color(0.09f, 0.11f, 0.20f, 0.98f));

            // Titulo gigante ¡VICTORIA!
            victoryHeadlineTmp = PerretesCartoonUIArt.CreateTMP(cardGo.transform, "VictoryHeadline", "¡VICTORIA!", 68f, TextAlignmentOptions.Center, ColGold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            var hlRt = victoryHeadlineTmp.rectTransform;
            hlRt.anchorMin = new Vector2(0.5f, 1f);
            hlRt.anchorMax = new Vector2(0.5f, 1f);
            hlRt.pivot = new Vector2(0.5f, 1f);
            hlRt.anchoredPosition = new Vector2(0f, -14f);
            hlRt.sizeDelta = new Vector2(680f, 82f);
            hlRt.localRotation = Quaternion.Euler(0f, 0f, -2.2f);

            // Medallon + Retrato + Chapa de Hueso del Ganador
            var medGo = new GameObject("WinnerMedallion", typeof(RectTransform));
            medGo.transform.SetParent(cardGo.transform, false);
            var medRt = medGo.GetComponent<RectTransform>();
            medRt.anchorMin = new Vector2(0.5f, 1f);
            medRt.anchorMax = new Vector2(0.5f, 1f);
            medRt.pivot = new Vector2(0.5f, 1f);
            medRt.anchoredPosition = new Vector2(0f, -96f);
            medRt.sizeDelta = new Vector2(168f, 168f);

            var discGo = new GameObject("BackDisc", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            discGo.transform.SetParent(medGo.transform, false);
            Stretch(discGo.GetComponent<RectTransform>(), 14f, 14f);
            var discImg = discGo.GetComponent<UnityEngine.UI.Image>();
            discImg.sprite = PerretesSmashHudArt.GetCircleFillSprite();
            discImg.color = new Color(0.06f, 0.07f, 0.12f, 1f);
            discImg.raycastTarget = false;

            var portGo = new GameObject("WinnerPortrait", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            portGo.transform.SetParent(medGo.transform, false);
            Stretch(portGo.GetComponent<RectTransform>(), 16f, 16f);
            victoryPortraitImg = portGo.GetComponent<UnityEngine.UI.Image>();
            victoryPortraitImg.preserveAspect = true;
            victoryPortraitImg.raycastTarget = false;

            var ringGo = new GameObject("CollarRing", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ringGo.transform.SetParent(medGo.transform, false);
            Stretch(ringGo.GetComponent<RectTransform>(), 0f, 0f);
            victoryCollarRingImg = ringGo.GetComponent<UnityEngine.UI.Image>();
            victoryCollarRingImg.sprite = PerretesSmashHudArt.GetCollarMedallionSprite();
            victoryCollarRingImg.color = ColGold;
            victoryCollarRingImg.raycastTarget = false;

            var slotGo = new GameObject("WinnerSlotBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            slotGo.transform.SetParent(medGo.transform, false);
            var slRt = slotGo.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0.5f, 1f);
            slRt.anchorMax = new Vector2(0.5f, 1f);
            slRt.anchoredPosition = new Vector2(0f, 6f);
            slRt.sizeDelta = new Vector2(180f, 32f);
            victorySlotBadgeBg = slotGo.GetComponent<UnityEngine.UI.Image>();
            PerretesCartoonUIArt.ApplyComicImage(victorySlotBadgeBg, SlotColors[0], useSkewedPill: true);
            victorySlotBadgeTmp = PerretesCartoonUIArt.CreateTMP(slotGo.transform, "SlotTxt", "GANADOR · P1", 18f, TextAlignmentOptions.Center, Color.white, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            Stretch(victorySlotBadgeTmp.rectTransform, 8f, 2f);

            var boneGo = new GameObject("WinnerBoneTag", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            boneGo.transform.SetParent(medGo.transform, false);
            var bnRt = boneGo.GetComponent<RectTransform>();
            bnRt.anchorMin = new Vector2(0.5f, 0f);
            bnRt.anchorMax = new Vector2(0.5f, 0f);
            bnRt.anchoredPosition = new Vector2(0f, -8f);
            bnRt.sizeDelta = new Vector2(174f, 52f);
            var bnImg = boneGo.GetComponent<UnityEngine.UI.Image>();
            bnImg.sprite = PerretesSmashHudArt.GetBoneTagSprite();
            bnImg.color = ColGold;
            bnImg.raycastTarget = false;
            victoryWinnerNameTmp = PerretesCartoonUIArt.CreateTMP(boneGo.transform, "WinnerName", "LOLA", 25f, TextAlignmentOptions.Center, ColInk, PerretesCartoonUIArt.DisplayFont, addComicOutline: false);
            Stretch(victoryWinnerNameTmp.rectTransform, 18f, 4f);

            // Subtitulo de votacion de siguiente mapa
            victoryVoteStatusTmp = PerretesCartoonUIArt.CreateTMP(cardGo.transform, "VoteStatus", "ELIGE EL SIGUIENTE MAPA PARA VOLVER A PELEAR", 19f, TextAlignmentOptions.Center, new Color(0.90f, 0.95f, 1f), PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            var stRt = victoryVoteStatusTmp.rectTransform;
            stRt.anchorMin = new Vector2(0.5f, 0.5f);
            stRt.anchorMax = new Vector2(0.5f, 0.5f);
            stRt.anchoredPosition = new Vector2(0f, -24f);
            stRt.sizeDelta = new Vector2(760f, 34f);

            // Fila de botones de Arena (Desierto Saloon / Coliseo Neon / etc.)
            var rowGo = new GameObject("NextArenasRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(cardGo.transform, false);
            victoryArenasRowRt = rowGo.GetComponent<RectTransform>();
            victoryArenasRowRt.anchorMin = new Vector2(0.5f, 0.5f);
            victoryArenasRowRt.anchorMax = new Vector2(0.5f, 0.5f);
            victoryArenasRowRt.anchoredPosition = new Vector2(0f, -94f);
            victoryArenasRowRt.sizeDelta = new Vector2(740f, 92f);
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 22f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Botones inferiores: ¡SIGUIENTE COMBATE! y VOLVER AL MENU
            victoryLaunchBtn = CreateStyledButton(cardGo.transform, "BtnNextMatch", "¡SIGUIENTE COMBATE!", 26f, new Color(0.10f, 0.84f, 0.44f, 1f), ColInk, OnLaunchNextMatchClicked);
            var lnRt = victoryLaunchBtn.GetComponent<RectTransform>();
            lnRt.anchorMin = new Vector2(0.5f, 0f);
            lnRt.anchorMax = new Vector2(0.5f, 0f);
            lnRt.pivot = new Vector2(0.5f, 0f);
            lnRt.anchoredPosition = new Vector2(-115f, 26f);
            lnRt.sizeDelta = new Vector2(330f, 58f);
            victoryLaunchBtnTmp = victoryLaunchBtn.GetComponentInChildren<TextMeshProUGUI>(true);

            var menuBtn = CreateStyledButton(cardGo.transform, "BtnVictoryMenu", "VOLVER AL MENÚ", 23f, new Color(0.90f, 0.22f, 0.34f, 1f), Color.white, () =>
            {
                if (PerretesMatchManager.Instance != null)
                    PerretesMatchManager.Instance.ReturnToMainMenu();
            });
            var mnRt = menuBtn.GetComponent<RectTransform>();
            mnRt.anchorMin = new Vector2(0.5f, 0f);
            mnRt.anchorMax = new Vector2(0.5f, 0f);
            mnRt.pivot = new Vector2(0.5f, 0f);
            mnRt.anchoredPosition = new Vector2(185f, 26f);
            mnRt.sizeDelta = new Vector2(230f, 58f);

            victoryPanelObj.SetActive(false);
        }

        public void RefreshModeBanner()
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null) return;

            bool isTraining = mm.CurrentMode == PerretesGameMode.Training;
            if (trainingToolbarObj != null) trainingToolbarObj.SetActive(isTraining);

            if (modeInfoText != null)
            {
                string arenaLabel = mm.GetArenaDisplayName(mm.ActiveArenaSceneName);
                if (mm.CurrentMode == PerretesGameMode.OnlineHost)
                {
                    string roomTag = mm.IsUsingRelay && !string.IsNullOrEmpty(mm.ActiveRelayJoinCode)
                        ? $"CÓDIGO: {mm.ActiveRelayJoinCode}"
                        : $"IP: {PerretesMatchManager.GetLocalLanIPv4()}:7777";
                    modeInfoText.text = $"ONLINE HOST · {arenaLabel} · {roomTag}";
                }
                else if (mm.CurrentMode == PerretesGameMode.OnlineClient)
                    modeInfoText.text = $"ONLINE CLIENTE · {arenaLabel}";
                else if (isTraining)
                    modeInfoText.text = $"ENTRENAMIENTO · {arenaLabel}";
                else
                    modeInfoText.text = $"VERSUS LOCAL 2P · {arenaLabel}";
            }
        }

        private static void EnsureEventSystemInArena()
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

        private void BuildArenaOverlay()
        {
            var canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            var scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (gameObject.GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();

            var badgeGo = new GameObject("ArenaModeBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(transform, false);
            PerretesCartoonUIArt.ApplyComicImage(badgeGo.GetComponent<Image>(), new Color(0.08f, 0.08f, 0.15f, 0.90f), useSkewedPill: true);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(1f, 1f);
            badgeRt.anchorMax = new Vector2(1f, 1f);
            badgeRt.pivot = new Vector2(1f, 1f);
            badgeRt.anchoredPosition = new Vector2(-224f, -18f);
            badgeRt.sizeDelta = new Vector2(530f, 44f);

            modeInfoText = PerretesCartoonUIArt.CreateTMP(badgeGo.transform, "ModeInfo", "ENTRENAMIENTO · ARENA", 18f, TextAlignmentOptions.Center, new Color(1f, 0.95f, 0.84f), PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            Stretch(modeInfoText.rectTransform, 14f, 0f);

            Button backBtn = CreateStyledButton(transform, "BtnReturnMenu", "MENÚ (ESC)", 22f, new Color(0.92f, 0.20f, 0.34f, 1f), Color.white, () =>
            {
                if (PerretesMatchManager.Instance != null)
                    PerretesMatchManager.Instance.ReturnToMainMenu();
            });
            var backRt = backBtn.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(1f, 1f);
            backRt.anchorMax = new Vector2(1f, 1f);
            backRt.pivot = new Vector2(1f, 1f);
            backRt.anchoredPosition = new Vector2(-22f, -18f);
            backRt.sizeDelta = new Vector2(190f, 44f);

            trainingToolbarObj = new GameObject("TrainingToolbar", typeof(RectTransform), typeof(Image));
            trainingToolbarObj.transform.SetParent(transform, false);
            PerretesCartoonUIArt.ApplyComicImage(trainingToolbarObj.GetComponent<Image>(), new Color(0.08f, 0.08f, 0.15f, 0.88f));
            var trRt = trainingToolbarObj.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-22f, -70f);
            trRt.sizeDelta = new Vector2(464f, 48f);

            Button resetBtn = CreateStyledButton(trainingToolbarObj.transform, "BtnReset", "[R] REINICIAR VIDA", 17f, new Color(0.08f, 0.82f, 0.44f, 1f), new Color(0.05f, 0.05f, 0.09f), () =>
            {
                if (PerretesMatchManager.Instance != null)
                    PerretesMatchManager.Instance.ResetTrainingPositionsAndHealth();
            });
            var rRt = resetBtn.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0f, 0.5f);
            rRt.anchorMax = new Vector2(0f, 0.5f);
            rRt.pivot = new Vector2(0f, 0.5f);
            rRt.anchoredPosition = new Vector2(10f, 0f);
            rRt.sizeDelta = new Vector2(216f, 34f);

            Button swapBtn = CreateStyledButton(trainingToolbarObj.transform, "BtnSwapDummy", "[T] CAMBIAR MANIQUÍ", 17f, new Color(0.10f, 0.58f, 1.0f, 1f), Color.white, () =>
            {
                if (PerretesMatchManager.Instance != null)
                    PerretesMatchManager.Instance.SwapTrainingDummyCharacter();
            });
            var sRt = swapBtn.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.pivot = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-10f, 0f);
            sRt.sizeDelta = new Vector2(216f, 34f);
        }

        private static Button CreateStyledButton(Transform parent, string name, string label, float fontSize, Color bgColor, Color txtCol, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(StylizedButtonJuice));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            PerretesCartoonUIArt.ApplyComicImage(img, bgColor);

            var juice = go.GetComponent<StylizedButtonJuice>();
            juice.HoverScale = 1.045f;
            juice.HoverSlideX = 0f;
            juice.HoverTiltDeg = -1.2f;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var tmp = PerretesCartoonUIArt.CreateTMP(go.transform, "Label", label, fontSize, TextAlignmentOptions.Center, txtCol, PerretesCartoonUIArt.DisplayFont, addComicOutline: txtCol.r > 0.6f);
            Stretch(tmp.rectTransform, 6f, 2f);
            return btn;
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
