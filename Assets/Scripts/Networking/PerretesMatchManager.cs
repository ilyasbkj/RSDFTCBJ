using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Perretes.CameraSystem;
using Perretes.Combat;
using Perretes.Core;
using Perretes.Movement;
using Perretes.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.Networking
{
    /// <summary>
    /// Gestor persistente (DontDestroyOnLoad) de sesion, seleccion de Arena y modos de juego:
    ///   1) Multijugador Online (Host / Client con sincronizacion automatica de escena de Arena via NGO).
    ///   2) Multijugador Local (2 Jugadores en el mismo PC).
    ///   3) Entrenamiento (1 Jugador + Maniqui con regeneracion automatica y reinicio rapido).
    /// </summary>
    public class PerretesMatchManager : MonoBehaviour
    {
        public static PerretesMatchManager Instance { get; private set; }

        [Header("Escena de Menu y Catalogos")]
        public string MainMenuSceneName = "MainMenuScene";
        public GameObject OnlineLobbyPrefab;
        public DogCharacterEntry[] Characters;
        public PerretesArenaEntry[] Arenas;

        [Header("Referencias de la Arena Actual (Auto-detectadas al cargar escena)")]
        public StageBounds25D StageBounds;
        public FightingCamera25D FightingCamera;
        public SmashFighterHUD SmashHUD;

        [Header("Spawns en el Plano 2.5D")]
        public float[] SpawnPositionsX = { -2.5f, 2.5f, -4.4f, 4.4f };

        private static readonly Color[] SlotAccentColors =
        {
            new Color(0.05f, 0.78f, 1.00f, 1f), // P1 Cyan MultiVersus
            new Color(1.00f, 0.24f, 0.42f, 1f), // P2 Coral/Rojo MultiVersus
            new Color(1.00f, 0.74f, 0.12f, 1f), // P3 Oro
            new Color(0.12f, 0.86f, 0.56f, 1f)  // P4 Esmeralda
        };

        private readonly List<GameObject> localSpawnedFighters = new List<GameObject>();
        private readonly Dictionary<ulong, DogCharacterId> pendingClientCharacters = new Dictionary<ulong, DogCharacterId>();
        private readonly Dictionary<ulong, int> clientSlotAssignments = new Dictionary<ulong, int>();
        private readonly HashSet<ulong> spawnedOnlineClients = new HashSet<ulong>();

        private DogCharacterId pendingLocalP1 = DogCharacterId.Lola;
        private DogCharacterId pendingLocalP2 = DogCharacterId.Dafne;
        private string targetArenaSceneName = "SampleScene";
        private bool waitingForOfflineArenaLoad;

        // Estado de fin de partida (Victoria del ultimo perro en pie + seleccion de nuevo mapa)
        private bool matchVictoryDeclared;
        private float victoryDelayTimer;
        private float matchVictoryPollTimer;

        public PerretesGameMode CurrentMode { get; private set; } = PerretesGameMode.None;
        public string ActiveArenaSceneName => targetArenaSceneName;
        public string ActiveRelayJoinCode { get; private set; } = string.Empty;
        public bool IsUsingRelay { get; private set; }
        public bool IsConnectingOnline { get; private set; }
        public bool IsMatchVictoryActive => matchVictoryDeclared;

        public event Action<string> OnStatusMessage;
        public event Action<bool> OnMatchActiveChanged;
        public event Action<bool> OnLobbyConnectionChanged;
        public const float VictoryShowcaseDuration = 3.8f;
        public event Action<int, string, DogCharacterId> OnMatchVictory;

        public bool IsInOnlineLobby
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening &&
                       (CurrentMode == PerretesGameMode.OnlineHost || CurrentMode == PerretesGameMode.OnlineClient) &&
                       IsMainMenuScene(SceneManager.GetActiveScene().name);
            }
        }

        public DogCharacterId GetPendingClientCharacter(ulong clientId)
        {
            return pendingClientCharacters.TryGetValue(clientId, out var c) ? c : DogCharacterId.Lola;
        }

        public int GetClientSlot(ulong clientId)
        {
            return clientSlotAssignments.TryGetValue(clientId, out int s) ? s : 1;
        }

        public void SetClientCharacter(ulong clientId, DogCharacterId chosen)
        {
            pendingClientCharacters[clientId] = chosen;
        }

        private void Awake()
        {
            DeduplicateNetworkManagers();

            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            ApplySavedAudioAndVideoPrefs();
            SceneManager.sceneLoaded += HandleUnitySceneLoaded;
        }

        private static void DeduplicateNetworkManagers()
        {
            var allNms = FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            for (int i = 0; i < allNms.Length; i++)
            {
                if (allNms[i] == null) continue;
                if (NetworkManager.Singleton != null && allNms[i] != NetworkManager.Singleton)
                {
                    allNms[i].gameObject.SetActive(false);
                    Destroy(allNms[i].gameObject);
                }
                else
                {
                    DontDestroyOnLoad(allNms[i].gameObject);
                }
            }
        }

        private void Start()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!IsMainMenuScene(active.name))
            {
                BindCurrentArenaSceneObjects();
                PurgeEditorPreviewDogsInScene();

                // Si el desarrollador pulsa Play directamente dentro de una escena de Arena en Unity Editor,
                // arrancar automaticamente una sesion rapida de Entrenamiento para probar esa Arena al instante.
                if (CurrentMode == PerretesGameMode.None)
                {
                    targetArenaSceneName = active.name;
                    pendingLocalP1 = DogCharacterId.Lola;
                    pendingLocalP2 = DogCharacterId.Dafne;
                    CurrentMode = PerretesGameMode.Training;
                    SpawnOfflineMatchInLoadedArena();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                DogHealthAndStatus.OnAnyFighterDamaged -= HandleAnyFighterDamagedForSuddenDeath;
                DogHealthAndStatus.OnAnyFighterDamagedDetailed -= HandleAnyFighterDamagedDetailedForCadenas;
                SceneManager.sceneLoaded -= HandleUnitySceneLoaded;
                UnregisterNetworkCallbacks();
                Instance = null;
            }
        }

        // =====================================================================
        // MODO CADENAS (1 MIN) + CUENTA REGRESIVA 3s + TIEMPO LIMITE + MUERTE SUBITA
        // =====================================================================
        public const int SuddenDeathHitsToWin = 3;
        public const float CadenasMatchDurationSeconds = 60f;
        public const float CadenasRespawnDelaySeconds = 3.0f;
        public const float PreMatchCountdownDuration = 3.0f;

        public PerretesMatchRuleMode ConfiguredRuleMode = PerretesMatchRuleMode.Normal;
        public int ConfiguredMatchTimeLimitSeconds = 120; // 0 = Sin limite (en modo Normal)
        public bool OpenLocalCharacterSelectOnMenuLoad;

        public void ClearSpawnedOnlineClientsForLobbyReturn()
        {
            spawnedOnlineClients.Clear();
            ResetMatchVictoryState();
        }

        public void ReturnToLocalLobbyAfterMatch()
        {
            OpenLocalCharacterSelectOnMenuLoad = true;
            ReturnToMainMenu();
        }

        private float localPreMatchCountdown;
        private int localChainHolderSlot;
        private bool localChainDroppedOnGround;
        private Vector3 localDroppedChainPos;
        private float nextChainStealAllowedTime;
        private readonly Dictionary<DogHealthAndStatus, float> cadenasRespawnTimers = new Dictionary<DogHealthAndStatus, float>();

        private float localMatchTimeRemaining = 120f;
        private bool localSuddenDeathActive;
        private readonly int[] localSuddenDeathHits = new int[5]; // indices 1..4
        private float clockNetSyncTimer;
        private bool suddenDeathHookRegistered;

        public PerretesMatchRuleMode ActiveRuleMode
        {
            get
            {
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return (PerretesMatchRuleMode)PerretesOnlineLobbyState.Instance.MatchRuleMode.Value;
                }
                return ConfiguredRuleMode;
            }
        }

        public float PreMatchCountdownRemaining
        {
            get
            {
                if (CurrentMode == PerretesGameMode.Training || CurrentMode == PerretesGameMode.None) return 0f;
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.PreMatchCountdown.Value;
                }
                return localPreMatchCountdown;
            }
        }

        public bool IsPreMatchCountdownActive => PreMatchCountdownRemaining > 0.01f;

        public int ChainHolderSlot
        {
            get
            {
                if (ActiveRuleMode != PerretesMatchRuleMode.Cadenas) return 0;
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.ChainHolderSlot.Value;
                }
                return localChainHolderSlot;
            }
        }

        public bool ChainDroppedOnGround
        {
            get
            {
                if (ActiveRuleMode != PerretesMatchRuleMode.Cadenas) return false;
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.ChainDroppedOnGround.Value;
                }
                return localChainDroppedOnGround;
            }
        }

        public Vector3 DroppedChainWorldPos
        {
            get
            {
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.DroppedChainPos.Value;
                }
                return localDroppedChainPos;
            }
        }

        public void SetConfiguredRuleMode(PerretesMatchRuleMode mode)
        {
            ConfiguredRuleMode = mode;
            if (PerretesOnlineLobbyState.Instance != null &&
                PerretesOnlineLobbyState.Instance.IsSpawned &&
                PerretesOnlineLobbyState.Instance.IsServer)
            {
                PerretesOnlineLobbyState.Instance.ServerSetMatchRuleMode(mode);
            }
        }

        public int ActiveMatchTimeLimitSeconds
        {
            get
            {
                if (ActiveRuleMode == PerretesMatchRuleMode.Cadenas) return Mathf.RoundToInt(CadenasMatchDurationSeconds);
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.MatchTimeLimitSeconds.Value;
                }
                return ConfiguredMatchTimeLimitSeconds;
            }
        }

        public float MatchTimeRemaining
        {
            get
            {
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.MatchTimeRemaining.Value;
                }
                return localMatchTimeRemaining;
            }
        }

        public bool IsSuddenDeathActive
        {
            get
            {
                if (CurrentMode == PerretesGameMode.OnlineClient &&
                    PerretesOnlineLobbyState.Instance != null &&
                    PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    return PerretesOnlineLobbyState.Instance.SuddenDeathActive.Value;
                }
                return localSuddenDeathActive;
            }
        }

        public int GetSuddenDeathHits(int slotIndex)
        {
            if (slotIndex < 1 || slotIndex > 4) return 0;
            if (CurrentMode == PerretesGameMode.OnlineClient &&
                PerretesOnlineLobbyState.Instance != null &&
                PerretesOnlineLobbyState.Instance.IsSpawned)
            {
                return PerretesOnlineLobbyState.Instance.GetSyncedSuddenDeathHits(slotIndex);
            }
            return localSuddenDeathHits[slotIndex];
        }

        public void SetConfiguredMatchTimeLimit(int seconds)
        {
            ConfiguredMatchTimeLimitSeconds = Mathf.Max(0, seconds);
            if (PerretesOnlineLobbyState.Instance != null &&
                PerretesOnlineLobbyState.Instance.IsSpawned &&
                PerretesOnlineLobbyState.Instance.IsServer)
            {
                PerretesOnlineLobbyState.Instance.ServerSetMatchTimeLimit(ConfiguredMatchTimeLimitSeconds);
            }
        }

        private void EnsureSuddenDeathDamageHook()
        {
            if (suddenDeathHookRegistered) return;
            DogHealthAndStatus.OnAnyFighterDamaged += HandleAnyFighterDamagedForSuddenDeath;
            DogHealthAndStatus.OnAnyFighterDamagedDetailed += HandleAnyFighterDamagedDetailedForCadenas;
            suddenDeathHookRegistered = true;
        }

        private void Update()
        {
            EnsureSuddenDeathDamageHook();
            MonitorPreMatchCountdown();
            MonitorMatchTimerAndSuddenDeath();
            if (ActiveRuleMode == PerretesMatchRuleMode.Cadenas)
            {
                MonitorCadenasMode();
            }
            else
            {
                MonitorMatchVictoryCondition();
            }
        }

        private void ResetMatchVictoryState()
        {
            matchVictoryDeclared = false;
            victoryDelayTimer = 0f;
            matchVictoryPollTimer = 0f;
            localPreMatchCountdown = (CurrentMode == PerretesGameMode.LocalTwoPlayer || CurrentMode == PerretesGameMode.OnlineHost)
                ? PreMatchCountdownDuration
                : 0f;
            localMatchTimeRemaining = ActiveRuleMode == PerretesMatchRuleMode.Cadenas
                ? CadenasMatchDurationSeconds
                : Mathf.Max(0, ConfiguredMatchTimeLimitSeconds);
            localSuddenDeathActive = false;
            localChainHolderSlot = 0;
            localChainDroppedOnGround = false;
            localDroppedChainPos = Vector3.zero;
            nextChainStealAllowedTime = 0f;
            cadenasRespawnTimers.Clear();
            for (int i = 0; i < localSuddenDeathHits.Length; i++) localSuddenDeathHits[i] = 0;
            clockNetSyncTimer = 0f;
            PushMatchClockToNetwork();
        }

        private void PushMatchClockToNetwork()
        {
            if (CurrentMode != PerretesGameMode.OnlineHost) return;
            var lobby = PerretesOnlineLobbyState.Instance;
            if (lobby != null && lobby.IsSpawned && lobby.IsServer)
            {
                lobby.ServerSetMatchRuleMode(ConfiguredRuleMode);
                lobby.ServerUpdateMatchClock(
                    localMatchTimeRemaining,
                    localSuddenDeathActive,
                    localSuddenDeathHits[1],
                    localSuddenDeathHits[2],
                    localSuddenDeathHits[3],
                    localSuddenDeathHits[4]
                );
                lobby.ServerUpdateCountdownAndChain(
                    localPreMatchCountdown,
                    localChainHolderSlot,
                    localChainDroppedOnGround,
                    localDroppedChainPos
                );
            }
        }

        private void MonitorPreMatchCountdown()
        {
            if (localPreMatchCountdown <= 0f) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || IsMainMenuScene(active.name)) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            localPreMatchCountdown = Mathf.Max(0f, localPreMatchCountdown - Time.deltaTime);
            if (localPreMatchCountdown <= 0f)
            {
                if (ActiveRuleMode == PerretesMatchRuleMode.Cadenas && localChainHolderSlot == 0 && !localChainDroppedOnGround)
                {
                    AssignRandomInitialChainHolder();
                }
                PushMatchClockToNetwork();
            }
            else
            {
                clockNetSyncTimer -= Time.unscaledDeltaTime;
                if (clockNetSyncTimer <= 0f)
                {
                    clockNetSyncTimer = 0.10f;
                    PushMatchClockToNetwork();
                }
            }
        }

        private void AssignRandomInitialChainHolder()
        {
            var all = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            var aliveSlots = new List<int>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsTrainingDummy && !all[i].IsKO)
                {
                    aliveSlots.Add(Mathf.Clamp(all[i].PlayerSlotIndex, 1, 4));
                }
            }
            if (aliveSlots.Count > 0)
            {
                localChainHolderSlot = aliveSlots[UnityEngine.Random.Range(0, aliveSlots.Count)];
                localChainDroppedOnGround = false;
                PushMatchClockToNetwork();
            }
        }

        private void MonitorMatchTimerAndSuddenDeath()
        {
            if (matchVictoryDeclared) return;
            if (localPreMatchCountdown > 0.01f) return; // Esperar a que termine la cuenta regresiva de 3s!
            if (ActiveMatchTimeLimitSeconds <= 0) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || IsMainMenuScene(active.name)) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            if (ActiveRuleMode == PerretesMatchRuleMode.Cadenas)
            {
                if (localMatchTimeRemaining > 0f)
                {
                    localMatchTimeRemaining = Mathf.Max(0f, localMatchTimeRemaining - Time.deltaTime);
                }
                if (localMatchTimeRemaining <= 0f && localChainHolderSlot >= 1 && !localChainDroppedOnGround)
                {
                    DeclareCadenasWinnerBySlot(localChainHolderSlot);
                    return;
                }
            }
            else if (!localSuddenDeathActive)
            {
                localMatchTimeRemaining = Mathf.Max(0f, localMatchTimeRemaining - Time.deltaTime);
                if (localMatchTimeRemaining <= 0f)
                {
                    localSuddenDeathActive = true;
                    for (int i = 0; i < localSuddenDeathHits.Length; i++) localSuddenDeathHits[i] = 0;
                    PushMatchClockToNetwork();
                }
            }

            clockNetSyncTimer -= Time.unscaledDeltaTime;
            if (clockNetSyncTimer <= 0f)
            {
                clockNetSyncTimer = 0.15f;
                PushMatchClockToNetwork();
            }
        }

        private void MonitorCadenasMode()
        {
            if (matchVictoryDeclared || localPreMatchCountdown > 0.01f) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || IsMainMenuScene(active.name)) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            // Si aun no se asigno cadena (ej. perros spawnearon un frame tarde), asignarla al azar
            if (localChainHolderSlot == 0 && !localChainDroppedOnGround)
            {
                AssignRandomInitialChainHolder();
            }

            var all = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            float dt = Time.deltaTime;
            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;

            for (int i = 0; i < all.Length; i++)
            {
                DogHealthAndStatus f = all[i];
                if (f == null || f.IsTrainingDummy) continue;
                int slot = Mathf.Clamp(f.PlayerSlotIndex, 1, 4);

                if (f.IsKO)
                {
                    // Si muere el portador de la cadena y nadie se la robo con mordisco (ej. proyectil/bomba),
                    // la cadena cae al suelo hasta que alguien pase por encima!
                    if (slot == localChainHolderSlot)
                    {
                        localChainHolderSlot = 0;
                        localChainDroppedOnGround = true;
                        localDroppedChainPos = SnapChainToArenaFloor(f.transform.position, planeZ);
                        PushMatchClockToNetwork();
                    }

                    if (!cadenasRespawnTimers.TryGetValue(f, out float rem))
                    {
                        cadenasRespawnTimers[f] = CadenasRespawnDelaySeconds;
                    }
                    else
                    {
                        rem -= dt;
                        if (rem <= 0f)
                        {
                            cadenasRespawnTimers.Remove(f);
                            RespawnFighterInCadenas(f, slot, planeZ);
                        }
                        else
                        {
                            cadenasRespawnTimers[f] = rem;
                        }
                    }
                }
                else
                {
                    cadenasRespawnTimers.Remove(f);

                    // Comprobar si este perro vivo pasa por encima de la cadena caida en el suelo
                    if (localChainDroppedOnGround)
                    {
                        Vector2 d = new Vector2(f.transform.position.x - localDroppedChainPos.x,
                                                (f.transform.position.y + 0.35f) - localDroppedChainPos.y);
                        if (d.magnitude <= 1.25f)
                        {
                            localChainDroppedOnGround = false;
                            localChainHolderSlot = slot;
                            nextChainStealAllowedTime = Time.time + 0.45f;
                            PushMatchClockToNetwork();
                            if (localMatchTimeRemaining <= 0f)
                            {
                                DeclareCadenasWinnerBySlot(slot);
                                return;
                            }
                        }
                    }
                }
            }
        }

        private void HandleAnyFighterDamagedDetailedForCadenas(DogHealthAndStatus victim, GameObject attackerGo, float damageAmount, bool isBasicBite)
        {
            if (ActiveRuleMode != PerretesMatchRuleMode.Cadenas || matchVictoryDeclared || localPreMatchCountdown > 0.01f) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            if (!isBasicBite || victim == null || victim.IsTrainingDummy || attackerGo == null) return;
            var attackerHp = attackerGo.GetComponentInParent<DogHealthAndStatus>();
            if (attackerHp == null || attackerHp == victim || attackerHp.IsKO || attackerHp.IsTrainingDummy) return;

            int victimSlot = Mathf.Clamp(victim.PlayerSlotIndex, 1, 4);
            int attackerSlot = Mathf.Clamp(attackerHp.PlayerSlotIndex, 1, 4);

            // Mordisco normal quita la cadena al portador (ademas de hacer dano normal!)
            if (victimSlot == localChainHolderSlot && Time.time >= nextChainStealAllowedTime)
            {
                localChainHolderSlot = attackerSlot;
                localChainDroppedOnGround = false;
                nextChainStealAllowedTime = Time.time + 0.40f;
                PushMatchClockToNetwork();
            }
        }

        private Vector3 SnapChainToArenaFloor(Vector3 rawPos, float planeZ)
        {
            Vector3 origin = new Vector3(rawPos.x, Mathf.Max(rawPos.y + 1.5f, 3.0f), planeZ);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            float floorY = 0.15f;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.GetComponentInParent<DogHealthAndStatus>() != null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    floorY = hits[i].point.y + 0.18f;
                }
            }
            float clampedX = StageBounds != null ? StageBounds.ClampFighterX(rawPos.x, 0.5f) : rawPos.x;
            return new Vector3(clampedX, floorY, planeZ);
        }

        private void RespawnFighterInCadenas(DogHealthAndStatus fighter, int slot, float planeZ)
        {
            float spawnX = SpawnPositionsX[Mathf.Clamp(slot - 1, 0, SpawnPositionsX.Length - 1)];
            int facing = (slot % 2 == 1) ? 1 : -1;
            Vector3 spawnPos = new Vector3(spawnX, 1.2f, planeZ);

            var netFighter = fighter.GetComponent<DogNetworkFighter>();
            if (CurrentMode == PerretesGameMode.OnlineHost && netFighter != null && netFighter.IsSpawned)
            {
                netFighter.ServerRespawnFighter(spawnPos, facing);
                return;
            }

            fighter.ResetFullHealth();
            var vfx = fighter.GetComponent<Perretes.VFX.DogSmashVisualAgent>();
            if (vfx != null) vfx.ForceRestoreAfterRespawn();
            var combatCtrl = fighter.GetComponent<DogCombatController>();
            if (combatCtrl != null) combatCtrl.ResetStateForRespawn();
            var mov = fighter.GetComponent<DogFighterMovement25D>();
            if (mov != null)
            {
                mov.ResetForRespawn(spawnPos, facing, enableController: true);
            }
            else
            {
                var cc = fighter.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                fighter.transform.position = spawnPos;
                if (cc != null) cc.enabled = true;
            }

            var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
            if (feelDir != null) feelDir.SpawnImpactSmokeBurst(spawnPos + Vector3.up * 0.4f, Vector2.up, 6, 0.9f);
        }

        private void DeclareCadenasWinnerBySlot(int winnerSlot)
        {
            if (matchVictoryDeclared) return;
            matchVictoryDeclared = true;

            DogHealthAndStatus winnerHp = null;
            var all = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsTrainingDummy && all[i].PlayerSlotIndex == winnerSlot)
                {
                    winnerHp = all[i];
                    break;
                }
            }

            string winnerName = winnerHp != null ? winnerHp.DisplayName : $"P{winnerSlot}";
            DogCharacterId winnerChar = winnerHp != null ? ResolveWinnerCharacter(winnerHp) : DogCharacterId.Lola;

            if (CurrentMode == PerretesGameMode.OnlineHost)
            {
                if (PerretesOnlineLobbyState.Instance == null || !PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    SpawnOnlineLobbyStateObject();
                }
                if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
                {
                    PerretesOnlineLobbyState.Instance.ServerAnnounceMatchVictory(winnerSlot, winnerName, winnerChar);
                }
            }

            OnMatchVictory?.Invoke(winnerSlot, winnerName, winnerChar);
        }

        private void HandleAnyFighterDamagedForSuddenDeath(DogHealthAndStatus victim, GameObject attackerGo, float damageAmount)
        {
            if (!localSuddenDeathActive || matchVictoryDeclared) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            if (victim == null || victim.IsTrainingDummy || attackerGo == null) return;
            var attackerHp = attackerGo.GetComponentInParent<DogHealthAndStatus>();
            if (attackerHp == null || attackerHp == victim || attackerHp.IsKO || attackerHp.IsTrainingDummy) return;

            int slot = Mathf.Clamp(attackerHp.PlayerSlotIndex, 1, 4);
            localSuddenDeathHits[slot] = Mathf.Min(localSuddenDeathHits[slot] + 1, SuddenDeathHitsToWin);

            if (localSuddenDeathHits[slot] >= SuddenDeathHitsToWin)
            {
                // Marcar victoria ANTES de aplicar K.O. para evitar recursion infinita en OnAnyFighterDamaged!
                matchVictoryDeclared = true;
                PushMatchClockToNetwork();

                // ¡PRIMER JUGADOR EN PEGAR 3 GOLPES GANA LA MUERTE SUBITA!
                var allFighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
                for (int i = 0; i < allFighters.Length; i++)
                {
                    DogHealthAndStatus f = allFighters[i];
                    if (f == null || f == attackerHp || f.IsKO || f.IsTrainingDummy) continue;
                    float dirX = f.transform.position.x >= attackerHp.transform.position.x ? 1f : -1f;
                    f.TakeDamage(9999f, new Vector2(dirX * 14f, 10f), attackerGo);
                }

                string winnerName = attackerHp.DisplayName;
                DogCharacterId winnerChar = ResolveWinnerCharacter(attackerHp);

                if (CurrentMode == PerretesGameMode.OnlineHost)
                {
                    if (PerretesOnlineLobbyState.Instance == null || !PerretesOnlineLobbyState.Instance.IsSpawned)
                    {
                        SpawnOnlineLobbyStateObject();
                    }
                    if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
                    {
                        PerretesOnlineLobbyState.Instance.ServerAnnounceMatchVictory(slot, winnerName, winnerChar);
                    }
                }

                OnMatchVictory?.Invoke(slot, winnerName, winnerChar);
                return;
            }

            PushMatchClockToNetwork();
        }

        private void MonitorMatchVictoryCondition()
        {
            if (matchVictoryDeclared) return;
            if (CurrentMode != PerretesGameMode.LocalTwoPlayer && CurrentMode != PerretesGameMode.OnlineHost) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || IsMainMenuScene(active.name)) return;

            var nm = NetworkManager.Singleton;
            if (CurrentMode == PerretesGameMode.OnlineHost && (nm == null || !nm.IsServer)) return;

            // Comprobar cada 0.15s cuantos perros siguen vivos
            matchVictoryPollTimer -= Time.unscaledDeltaTime;
            if (matchVictoryPollTimer > 0f && victoryDelayTimer <= 0f) return;
            matchVictoryPollTimer = 0.15f;

            var allFighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            int totalReal = 0;
            int aliveCount = 0;
            DogHealthAndStatus lastAlive = null;

            for (int i = 0; i < allFighters.Length; i++)
            {
                DogHealthAndStatus f = allFighters[i];
                if (f == null || f.IsTrainingDummy) continue;
                totalReal++;
                if (!f.IsKO)
                {
                    aliveCount++;
                    lastAlive = f;
                }
            }

            if (totalReal < 2)
            {
                victoryDelayTimer = 0f;
                return;
            }

            if (aliveCount <= 1)
            {
                // Esperar ~0.95s para que se vea completo el vuelo de K.O. y la explosion de Blast Zone estilo Smash Bros!
                victoryDelayTimer += Time.unscaledDeltaTime;
                if (victoryDelayTimer < 0.95f) return;

                matchVictoryDeclared = true;

                int winnerSlot = lastAlive != null ? lastAlive.PlayerSlotIndex : 0;
                string winnerName = lastAlive != null ? lastAlive.DisplayName : "EMPATE";
                DogCharacterId winnerChar = ResolveWinnerCharacter(lastAlive);

                if (CurrentMode == PerretesGameMode.OnlineHost)
                {
                    if (PerretesOnlineLobbyState.Instance == null || !PerretesOnlineLobbyState.Instance.IsSpawned)
                    {
                        SpawnOnlineLobbyStateObject();
                    }
                    if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
                    {
                        PerretesOnlineLobbyState.Instance.ServerAnnounceMatchVictory(winnerSlot, winnerName, winnerChar);
                    }
                }

                OnMatchVictory?.Invoke(winnerSlot, winnerName, winnerChar);
            }
            else
            {
                victoryDelayTimer = 0f;
            }
        }

        private DogCharacterId ResolveWinnerCharacter(DogHealthAndStatus fighter)
        {
            if (fighter == null) return DogCharacterId.Lola;
            if (CurrentMode == PerretesGameMode.LocalTwoPlayer)
                return fighter.PlayerSlotIndex == 2 ? pendingLocalP2 : pendingLocalP1;

            var networkFighter = fighter.GetComponent<NetworkObject>();
            if (networkFighter != null && pendingClientCharacters.TryGetValue(networkFighter.OwnerClientId, out var selected))
            {
                var prefab = GetPrefabForCharacter(selected);
                if (prefab != null && prefab.GetComponent<NetworkObject>() != null) return selected;
            }

            if (Characters != null)
                foreach (var character in Characters)
                    if (string.Equals(character.DisplayName, fighter.DisplayName, StringComparison.OrdinalIgnoreCase))
                        return character.Id;

            return DogCharacterId.Lola;
        }

        public void StartNextLocalMatchOnArena(string chosenArenaScene)
        {
            StartLocalTwoPlayerMatch(pendingLocalP1, pendingLocalP2, chosenArenaScene);
        }

        public bool IsMainMenuScene(string sceneName)
        {
            return string.Equals(sceneName, MainMenuSceneName, StringComparison.OrdinalIgnoreCase);
        }

        public string ResolveValidArenaScene(string requestedScene)
        {
            if (!string.IsNullOrWhiteSpace(requestedScene) && Application.CanStreamedLevelBeLoaded(requestedScene))
            {
                return requestedScene;
            }
            if (Arenas != null && Arenas.Length > 0 && !string.IsNullOrWhiteSpace(Arenas[0].SceneName))
            {
                return Arenas[0].SceneName;
            }
            return "SampleScene";
        }

        public string GetArenaDisplayName(string sceneName)
        {
            if (Arenas != null)
            {
                for (int i = 0; i < Arenas.Length; i++)
                {
                    if (string.Equals(Arenas[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                        return Arenas[i].DisplayName;
                }
            }
            return sceneName;
        }

        public DogCharacterEntry GetCharacterEntry(DogCharacterId id)
        {
            if (Characters != null)
            {
                for (int i = 0; i < Characters.Length; i++)
                {
                    if (Characters[i].Id == id) return Characters[i];
                }
            }
            return new DogCharacterEntry { Id = id, DisplayName = id.ToString(), BreedLabel = "Perrete", ThemeColor = Color.white };
        }

        public GameObject GetPrefabForCharacter(DogCharacterId id)
        {
            if (Characters != null)
            {
                for (int i = 0; i < Characters.Length; i++)
                {
                    if (Characters[i].Id == id && Characters[i].FighterPrefab != null)
                        return Characters[i].FighterPrefab;
                }
            }
            return null;
        }

        public string GetNameForCharacter(DogCharacterId id)
        {
            if (Characters != null)
            {
                for (int i = 0; i < Characters.Length; i++)
                {
                    if (Characters[i].Id == id) return Characters[i].DisplayName;
                }
            }
            return id.ToString();
        }

        // =====================================================================
        // MODO 1: MULTIJUGADOR LOCAL (2 JUGADORES EN LA ARENA ELEGIDA)
        // =====================================================================
        public void StartLocalTwoPlayerMatch(DogCharacterId p1Char, DogCharacterId p2Char, string arenaScene = null)
        {
            CleanupCurrentMatch();
            pendingLocalP1 = p1Char;
            pendingLocalP2 = p2Char;
            targetArenaSceneName = ResolveValidArenaScene(arenaScene);
            CurrentMode = PerretesGameMode.LocalTwoPlayer;

            if (SceneManager.GetActiveScene().name == targetArenaSceneName)
            {
                BindCurrentArenaSceneObjects();
                PurgeEditorPreviewDogsInScene();
                SpawnOfflineMatchInLoadedArena();
            }
            else
            {
                waitingForOfflineArenaLoad = true;
                OnStatusMessage?.Invoke($"Viajando a {GetArenaDisplayName(targetArenaSceneName)}...");
                SceneManager.LoadScene(targetArenaSceneName, LoadSceneMode.Single);
            }
        }

        // =====================================================================
        // MODO 2: ENTRENAMIENTO (1 JUGADOR + MANIQUI REGENERABLE EN ARENA ELEGIDA)
        // =====================================================================
        public void StartTrainingMatch(DogCharacterId playerChar, DogCharacterId dummyChar, string arenaScene = null)
        {
            CleanupCurrentMatch();
            pendingLocalP1 = playerChar;
            pendingLocalP2 = dummyChar;
            targetArenaSceneName = ResolveValidArenaScene(arenaScene);
            CurrentMode = PerretesGameMode.Training;

            if (SceneManager.GetActiveScene().name == targetArenaSceneName)
            {
                BindCurrentArenaSceneObjects();
                PurgeEditorPreviewDogsInScene();
                SpawnOfflineMatchInLoadedArena();
            }
            else
            {
                waitingForOfflineArenaLoad = true;
                OnStatusMessage?.Invoke($"Cargando entrenamiento en {GetArenaDisplayName(targetArenaSceneName)}...");
                SceneManager.LoadScene(targetArenaSceneName, LoadSceneMode.Single);
            }
        }

        public void ResetTrainingPositionsAndHealth()
        {
            if (CurrentMode != PerretesGameMode.Training) return;
            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;

            for (int i = 0; i < localSpawnedFighters.Count; i++)
            {
                GameObject go = localSpawnedFighters[i];
                if (go == null) continue;

                var cc = go.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                float spawnX = SpawnPositionsX[Mathf.Clamp(i, 0, SpawnPositionsX.Length - 1)];
                go.transform.position = new Vector3(spawnX, 0.05f, planeZ);
                if (cc != null) cc.enabled = true;

                var hp = go.GetComponent<DogHealthAndStatus>();
                if (hp != null) hp.ResetFullHealth();
            }
        }

        public void SwapTrainingDummyCharacter()
        {
            if (CurrentMode != PerretesGameMode.Training) return;
            pendingLocalP2 = pendingLocalP2 == DogCharacterId.Lola ? DogCharacterId.Dafne : DogCharacterId.Lola;
            SpawnOfflineMatchInLoadedArena();
        }

        private void SpawnOfflineMatchInLoadedArena()
        {
            waitingForOfflineArenaLoad = false;
            ResetMatchVictoryState();

            for (int i = 0; i < localSpawnedFighters.Count; i++)
            {
                if (localSpawnedFighters[i] != null) Destroy(localSpawnedFighters[i]);
            }
            localSpawnedFighters.Clear();

            bool isTraining = CurrentMode == PerretesGameMode.Training;

            var p1Scheme = isTraining
                ? DogFighterMovement25D.FighterInputScheme.AllDevices
                : DogFighterMovement25D.FighterInputScheme.Player1_WASD;

            GameObject p1 = SpawnLocalFighter(pendingLocalP1, slotIndex: 1, spawnX: SpawnPositionsX[0], facingSign: 1, p1Scheme, isDummy: false);
            GameObject p2 = SpawnLocalFighter(pendingLocalP2, slotIndex: 2, spawnX: SpawnPositionsX[1], facingSign: -1, DogFighterMovement25D.FighterInputScheme.Player2_Arrows, isDummy: isTraining);

            if (p1 != null) localSpawnedFighters.Add(p1);
            if (p2 != null) localSpawnedFighters.Add(p2);

            EnsureArenaOverlayHUD();
            RefreshCameraAndHUD();
            OnMatchActiveChanged?.Invoke(true);
        }

        private GameObject SpawnLocalFighter(
            DogCharacterId charId,
            int slotIndex,
            float spawnX,
            int facingSign,
            DogFighterMovement25D.FighterInputScheme scheme,
            bool isDummy)
        {
            GameObject prefab = GetPrefabForCharacter(charId);
            if (prefab == null)
            {
                Debug.LogError($"[PerretesMatchManager] No se encontro prefab para {charId}");
                return null;
            }

            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;
            GameObject go = Instantiate(prefab, new Vector3(spawnX, 0.05f, planeZ), Quaternion.identity);
            go.name = isDummy ? $"Maniqui_{GetNameForCharacter(charId)}" : $"P{slotIndex}_{GetNameForCharacter(charId)}";

            // Quitar componentes de red en partidas offline
            var netFighter = go.GetComponent<DogNetworkFighter>();
            if (netFighter != null)
            {
                netFighter.enabled = false;
                Destroy(netFighter);
            }
            var netObj = go.GetComponent<NetworkObject>();
            if (netObj != null) Destroy(netObj);

            var mov = go.GetComponent<DogFighterMovement25D>();
            if (mov != null)
            {
                mov.StageBounds = StageBounds;
                mov.IsPlayerControlled = !isDummy;
                mov.IsRemoteNetworkProxy = false;
                mov.InputScheme = scheme;
                mov.FacingSign = facingSign;
                mov.SnapVisualFacingImmediate();
            }

            var hp = go.GetComponent<DogHealthAndStatus>();
            if (hp != null)
            {
                hp.PlayerSlotIndex = slotIndex;
                hp.IsTrainingDummy = isDummy;
                hp.DummyAutoResetDelay = 3.5f;
                hp.DummyKORespawnDelay = 1.2f;
                hp.FallbackFighterName = GetNameForCharacter(charId);
                hp.FallbackAccentColor = SlotAccentColors[Mathf.Clamp(slotIndex - 1, 0, SlotAccentColors.Length - 1)];
                hp.InitializeStats();
            }

            return go;
        }

        // =====================================================================
        // MODO 3A: MULTIJUGADOR ONLINE MUNDIAL VIA UNITY RELAY (CODIGO DE SALA)
        // =====================================================================
        private async Task<bool> EnsureUnityServicesSignedInAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PerretesMatchManager] Error iniciando Unity Services / Auth: {ex.Message}");
                OnStatusMessage?.Invoke($"Error Unity Services: {ex.Message}");
                return false;
            }
        }

        public async void StartOnlineHostRelay(DogCharacterId hostChar, string arenaScene = null)
        {
            if (IsConnectingOnline) return;
            IsConnectingOnline = true;
            CleanupCurrentMatch();
            targetArenaSceneName = ResolveValidArenaScene(arenaScene);

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                IsConnectingOnline = false;
                OnStatusMessage?.Invoke("Error: Falta NetworkManager en la escena.");
                return;
            }

            OnStatusMessage?.Invoke("Conectando a servidores Unity Relay (creando sala para hasta 4 perros)...");
            if (!await EnsureUnityServicesSignedInAsync())
            {
                IsConnectingOnline = false;
                return;
            }

            try
            {
                // maxConnections = 3 clientes remotos + 1 Host = 4 jugadores maximo
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(3);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                var transport = nm.GetComponent<UnityTransport>();
                if (transport == null)
                {
                    IsConnectingOnline = false;
                    OnStatusMessage?.Invoke("Error: Falta UnityTransport en NetworkManager.");
                    return;
                }

                transport.SetRelayServerData(new RelayServerData(allocation, "dtls"));

                pendingClientCharacters.Clear();
                clientSlotAssignments.Clear();
                spawnedOnlineClients.Clear();

                nm.NetworkConfig.EnableSceneManagement = true;
                nm.NetworkConfig.ConnectionApproval = true;
                nm.NetworkConfig.ConnectionData = new byte[] { (byte)hostChar };

                RegisterNetworkCallbacks();

                bool ok = nm.StartHost();
                IsConnectingOnline = false;

                if (ok)
                {
                    ActiveRelayJoinCode = joinCode;
                    IsUsingRelay = true;
                    GUIUtility.systemCopyBuffer = joinCode;
                    CurrentMode = PerretesGameMode.OnlineHost;

                    if (nm.SceneManager != null)
                    {
                        nm.SceneManager.OnLoadEventCompleted -= HandleNetworkSceneLoadCompleted;
                        nm.SceneManager.OnLoadEventCompleted += HandleNetworkSceneLoadCompleted;
                    }

                    if (IsMainMenuScene(SceneManager.GetActiveScene().name))
                    {
                        SpawnOnlineLobbyStateObject();
                        OnStatusMessage?.Invoke($"¡SALA RELAY CREADA! CÓDIGO: {joinCode} (copiado al portapapeles) · Pásaselo a tus amigos.");
                        OnLobbyConnectionChanged?.Invoke(true);
                    }
                }
                else
                {
                    UnregisterNetworkCallbacks();
                    OnStatusMessage?.Invoke("No se pudo iniciar Host con Unity Relay.");
                }
            }
            catch (Exception ex)
            {
                IsConnectingOnline = false;
                Debug.LogError($"[PerretesMatchManager] Error creando sala Unity Relay: {ex}");
                OnStatusMessage?.Invoke($"Error Relay: {ex.Message} (comprueba que Relay esté activado en Unity Cloud)");
            }
        }

        public async void StartOnlineClientRelayOrIp(DogCharacterId clientChar, string codeOrIp, ushort fallbackPort = 7777)
        {
            if (IsConnectingOnline) return;
            string clean = string.IsNullOrWhiteSpace(codeOrIp) ? string.Empty : codeOrIp.Trim();
            if (string.IsNullOrEmpty(clean))
            {
                OnStatusMessage?.Invoke("Escribe un Código de Sala Relay (ej: K8P3QX) o una IP.");
                return;
            }

            // Si parece una IP (tiene punto o localhost), conectar directo por UDP LAN/VPN
            if (clean.Contains(".") || clean.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                StartOnlineClient(clientChar, clean, fallbackPort);
                return;
            }

            string joinCode = clean.ToUpperInvariant();
            IsConnectingOnline = true;
            CleanupCurrentMatch();

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                IsConnectingOnline = false;
                OnStatusMessage?.Invoke("Error: Falta NetworkManager en la escena.");
                return;
            }

            OnStatusMessage?.Invoke($"Uniéndose a la sala Relay [{joinCode}]...");
            if (!await EnsureUnityServicesSignedInAsync())
            {
                IsConnectingOnline = false;
                return;
            }

            try
            {
                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
                var transport = nm.GetComponent<UnityTransport>();
                if (transport == null)
                {
                    IsConnectingOnline = false;
                    OnStatusMessage?.Invoke("Error: Falta UnityTransport en NetworkManager.");
                    return;
                }

                transport.SetRelayServerData(new RelayServerData(joinAllocation, "dtls"));

                nm.NetworkConfig.EnableSceneManagement = true;
                nm.NetworkConfig.ConnectionApproval = true;
                nm.NetworkConfig.ConnectionData = new byte[] { (byte)clientChar };

                RegisterNetworkCallbacks();

                bool ok = nm.StartClient();
                IsConnectingOnline = false;

                if (ok)
                {
                    ActiveRelayJoinCode = joinCode;
                    IsUsingRelay = true;
                    CurrentMode = PerretesGameMode.OnlineClient;
                    OnStatusMessage?.Invoke($"Conectando a la Lobby [{joinCode}]...");
                    OnLobbyConnectionChanged?.Invoke(true);
                }
                else
                {
                    UnregisterNetworkCallbacks();
                    OnStatusMessage?.Invoke($"No se pudo conectar con el código [{joinCode}].");
                }
            }
            catch (Exception ex)
            {
                IsConnectingOnline = false;
                Debug.LogError($"[PerretesMatchManager] Error uniendose a Unity Relay ({joinCode}): {ex}");
                OnStatusMessage?.Invoke($"Código [{joinCode}] inválido o sala cerrada.");
            }
        }

        // =====================================================================
        // MODO 3B: MULTIJUGADOR ONLINE LAN / IP DIRECTA (RESPALDO)
        // =====================================================================
        public void StartOnlineHost(DogCharacterId hostChar, ushort port = 7777, string arenaScene = null)
        {
            CleanupCurrentMatch();
            targetArenaSceneName = ResolveValidArenaScene(arenaScene);

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                OnStatusMessage?.Invoke("Error: Falta NetworkManager en la escena.");
                return;
            }

            var transport = nm.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            }

            pendingClientCharacters.Clear();
            clientSlotAssignments.Clear();
            spawnedOnlineClients.Clear();

            nm.NetworkConfig.EnableSceneManagement = true;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.ConnectionData = new byte[] { (byte)hostChar };

            RegisterNetworkCallbacks();

            bool ok = nm.StartHost();
            if (ok)
            {
                CurrentMode = PerretesGameMode.OnlineHost;
                if (nm.SceneManager != null)
                {
                    nm.SceneManager.OnLoadEventCompleted -= HandleNetworkSceneLoadCompleted;
                    nm.SceneManager.OnLoadEventCompleted += HandleNetworkSceneLoadCompleted;
                }

                // Spawnear el estado compartido de la Lobby Online (hasta 4 jugadores) en MainMenuScene
                if (IsMainMenuScene(SceneManager.GetActiveScene().name))
                {
                    SpawnOnlineLobbyStateObject();
                    OnStatusMessage?.Invoke($"LOBBY CREADA (Puerto {port}) · IP LAN: {GetLocalLanIPv4()} · Esperando hasta 4 perros...");
                    OnLobbyConnectionChanged?.Invoke(true);
                }
                else
                {
                    BindCurrentArenaSceneObjects();
                    PurgeEditorPreviewDogsInScene();
                    SpawnAllPendingOnlinePlayers();
                    EnsureArenaOverlayHUD();
                    RefreshCameraAndHUD();
                    OnMatchActiveChanged?.Invoke(true);
                }
            }
            else
            {
                UnregisterNetworkCallbacks();
                OnStatusMessage?.Invoke("No se pudo crear la sala Host (revisa si el puerto 7777 está libre).");
            }
        }

        private void SpawnOnlineLobbyStateObject()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned) return;

            if (OnlineLobbyPrefab == null)
            {
                Debug.LogError("[PerretesMatchManager] Falta OnlineLobbyPrefab para la Lobby Online 4P.");
                return;
            }

            GameObject go = Instantiate(OnlineLobbyPrefab);
            go.name = "PerretesOnlineLobbyState";
            var netObj = go.GetComponent<NetworkObject>();
            if (netObj != null)
            {
                // Mantener vivo PerretesOnlineLobbyState entre Arenas para votar el siguiente mapa al acabar cada combate!
                netObj.Spawn(destroyWithScene: false);
            }
        }

        public void LaunchOnlineMatchFromLobby(string chosenArenaScene)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            targetArenaSceneName = ResolveValidArenaScene(chosenArenaScene);
            spawnedOnlineClients.Clear();
            ResetMatchVictoryState();
            OnMatchActiveChanged?.Invoke(true);
            OnStatusMessage?.Invoke($"¡Teletransportando a todos los perros a {GetArenaDisplayName(targetArenaSceneName)}!");

            if (nm.SceneManager != null)
            {
                nm.SceneManager.LoadScene(targetArenaSceneName, LoadSceneMode.Single);
            }
        }

        public void LeaveOnlineLobby()
        {
            CleanupCurrentMatch();
            CurrentMode = PerretesGameMode.None;
            OnLobbyConnectionChanged?.Invoke(false);
            OnStatusMessage?.Invoke("Has salido de la sala Online.");
        }

        public void StartOnlineClient(DogCharacterId clientChar, string ipAddress, ushort port = 7777)
        {
            CleanupCurrentMatch();

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                OnStatusMessage?.Invoke("Error: Falta NetworkManager en la escena.");
                return;
            }

            string cleanIp = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();
            var transport = nm.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData(cleanIp, port);
            }

            nm.NetworkConfig.EnableSceneManagement = true;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.ConnectionData = new byte[] { (byte)clientChar };

            RegisterNetworkCallbacks();

            bool ok = nm.StartClient();
            if (ok)
            {
                CurrentMode = PerretesGameMode.OnlineClient;
                OnStatusMessage?.Invoke($"Conectando a la Lobby {cleanIp}:{port}...");
                OnLobbyConnectionChanged?.Invoke(true);
            }
            else
            {
                UnregisterNetworkCallbacks();
                OnStatusMessage?.Invoke($"No se pudo conectar a {cleanIp}:{port}.");
            }
        }

        private void HandleUnitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            DeduplicateNetworkManagers();

            if (IsMainMenuScene(scene.name))
            {
                StageBounds = null;
                FightingCamera = null;
                SmashHUD = null;
                return;
            }

            BindCurrentArenaSceneObjects();
            PurgeEditorPreviewDogsInScene();
            EnsureArenaOverlayHUD();

            if (waitingForOfflineArenaLoad && (CurrentMode == PerretesGameMode.LocalTwoPlayer || CurrentMode == PerretesGameMode.Training))
            {
                SpawnOfflineMatchInLoadedArena();
            }
            else
            {
                RefreshCameraAndHUD();
            }
        }

        private void HandleNetworkSceneLoadCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (IsMainMenuScene(sceneName)) return;

            ResetMatchVictoryState();
            BindCurrentArenaSceneObjects();
            PurgeEditorPreviewDogsInScene();
            EnsureArenaOverlayHUD();

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsServer)
            {
                SpawnAllPendingOnlinePlayers();
            }

            RefreshCameraAndHUD();
        }

        private void RegisterNetworkCallbacks()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;
            UnregisterNetworkCallbacks();

            nm.ConnectionApprovalCallback += HandleConnectionApproval;
            nm.OnClientConnectedCallback += HandleClientConnected;
            nm.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void UnregisterNetworkCallbacks()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.ConnectionApprovalCallback -= HandleConnectionApproval;
            nm.OnClientConnectedCallback -= HandleClientConnected;
            nm.OnClientDisconnectCallback -= HandleClientDisconnected;
            if (nm.SceneManager != null)
            {
                nm.SceneManager.OnLoadEventCompleted -= HandleNetworkSceneLoadCompleted;
            }
        }

        private void HandleConnectionApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (clientSlotAssignments.Count >= 4)
            {
                response.Approved = false;
                response.Reason = "La sala esta llena (maximo 4 perros).";
                return;
            }

            DogCharacterId chosen = DogCharacterId.Lola;
            if (request.Payload != null && request.Payload.Length > 0)
            {
                byte raw = request.Payload[0];
                if (Enum.IsDefined(typeof(DogCharacterId), raw))
                {
                    chosen = (DogCharacterId)raw;
                }
            }

            pendingClientCharacters[request.ClientNetworkId] = chosen;
            response.Approved = true;
            response.CreatePlayerObject = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (nm.IsServer)
            {
                if (!clientSlotAssignments.ContainsKey(clientId))
                {
                    clientSlotAssignments[clientId] = AllocateFreeSlot();
                }

                // Registrar al jugador en la Lobby Online compartida si estamos en MainMenuScene
                if (IsMainMenuScene(SceneManager.GetActiveScene().name))
                {
                    if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsSpawned)
                    {
                        PerretesOnlineLobbyState.Instance.ServerRegisterOrUpdateClient(
                            clientId,
                            clientSlotAssignments[clientId],
                            GetPendingClientCharacter(clientId)
                        );
                    }
                    OnStatusMessage?.Invoke($"Jugador P{clientSlotAssignments[clientId]} unido a la Lobby ({clientSlotAssignments.Count}/4).");
                }
                else if (SceneManager.GetActiveScene().name == targetArenaSceneName)
                {
                    // Si la partida ya esta en la Arena, spawnear al nuevo cliente directamente
                    SpawnOnlinePlayerIfNeeded(clientId);
                }
            }
            else if (clientId == nm.LocalClientId)
            {
                OnStatusMessage?.Invoke("¡Conectado a la Lobby! Elige tu perro y vota la Arena.");
                OnLobbyConnectionChanged?.Invoke(true);
            }

            RefreshCameraAndHUD();
        }

        private void SpawnAllPendingOnlinePlayers()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                if (!clientSlotAssignments.ContainsKey(clientId))
                {
                    clientSlotAssignments[clientId] = AllocateFreeSlot();
                }
                SpawnOnlinePlayerIfNeeded(clientId);
            }
        }

        private void SpawnOnlinePlayerIfNeeded(ulong clientId)
        {
            if (spawnedOnlineClients.Contains(clientId)) return;

            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            DogCharacterId chosen = pendingClientCharacters.TryGetValue(clientId, out var id) ? id : DogCharacterId.Lola;
            int slot = clientSlotAssignments.TryGetValue(clientId, out int s) ? s : AllocateFreeSlot();

            GameObject prefab = GetPrefabForCharacter(chosen);
            if (prefab == null || prefab.GetComponent<NetworkObject>() == null)
            {
                Debug.LogError($"[PerretesMatchManager] El prefab de '{chosen}' no tiene NetworkObject (no es un NetFighter). Usando fallback valido para evitar que el Host controle dos perros!");
                prefab = GetPrefabForCharacter(DogCharacterId.Lola);
                if (prefab == null || prefab.GetComponent<NetworkObject>() == null) return;
            }

            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;
            float spawnX = SpawnPositionsX[Mathf.Clamp(slot - 1, 0, SpawnPositionsX.Length - 1)];
            int facing = (slot % 2 == 1) ? 1 : -1;

            GameObject go = Instantiate(prefab, new Vector3(spawnX, 0.05f, planeZ), Quaternion.identity);
            go.name = $"Online_P{slot}_{GetNameForCharacter(chosen)}";

            var mov = go.GetComponent<DogFighterMovement25D>();
            if (mov != null)
            {
                mov.StageBounds = StageBounds;
                mov.FacingSign = facing;
                mov.SnapVisualFacingImmediate();
            }

            var hp = go.GetComponent<DogHealthAndStatus>();
            if (hp != null)
            {
                hp.PlayerSlotIndex = slot;
                hp.IsTrainingDummy = false;
            }

            var netObj = go.GetComponent<NetworkObject>();
            if (netObj == null)
            {
                Debug.LogError($"[PerretesMatchManager] NetworkObject faltante en {go.name}. Cancelando spawn.");
                Destroy(go);
                return;
            }
            netObj.SpawnAsPlayerObject(clientId, destroyWithScene: true);
            spawnedOnlineClients.Add(clientId);

            var netFighter = go.GetComponent<DogNetworkFighter>();
            if (netFighter != null)
            {
                netFighter.NetPlayerSlot.Value = slot;
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            clientSlotAssignments.Remove(clientId);
            pendingClientCharacters.Remove(clientId);
            spawnedOnlineClients.Remove(clientId);

            if (PerretesOnlineLobbyState.Instance != null && PerretesOnlineLobbyState.Instance.IsServer)
            {
                PerretesOnlineLobbyState.Instance.ServerRemoveClient(clientId);
            }

            var nm = NetworkManager.Singleton;
            if (nm != null && !nm.IsServer && clientId == nm.LocalClientId)
            {
                OnStatusMessage?.Invoke("Desconectado de la sala del Host.");
                OnLobbyConnectionChanged?.Invoke(false);
                if (!IsMainMenuScene(SceneManager.GetActiveScene().name))
                {
                    ReturnToMainMenu();
                }
                else
                {
                    CurrentMode = PerretesGameMode.None;
                }
            }
        }

        private int AllocateFreeSlot()
        {
            for (int s = 1; s <= 4; s++)
            {
                bool taken = false;
                foreach (var kv in clientSlotAssignments)
                {
                    if (kv.Value == s) { taken = true; break; }
                }
                if (!taken) return s;
            }
            return 4;
        }

        public void ReturnToMainMenu()
        {
            CleanupCurrentMatch();
            CurrentMode = PerretesGameMode.None;
            OnMatchActiveChanged?.Invoke(false);

            if (!IsMainMenuScene(SceneManager.GetActiveScene().name) &&
                Application.CanStreamedLevelBeLoaded(MainMenuSceneName))
            {
                SceneManager.LoadScene(MainMenuSceneName, LoadSceneMode.Single);
            }
        }

        private void CleanupCurrentMatch()
        {
            waitingForOfflineArenaLoad = false;
            ResetMatchVictoryState();
            ActiveRelayJoinCode = string.Empty;
            IsUsingRelay = false;

            var nm = NetworkManager.Singleton;
            if (nm != null && (nm.IsListening || nm.IsClient || nm.IsServer))
            {
                UnregisterNetworkCallbacks();
                nm.Shutdown();
            }

            for (int i = 0; i < localSpawnedFighters.Count; i++)
            {
                if (localSpawnedFighters[i] != null) Destroy(localSpawnedFighters[i]);
            }
            localSpawnedFighters.Clear();

            if (!IsMainMenuScene(SceneManager.GetActiveScene().name))
            {
                var leftovers = FindObjectsByType<DogFighterMovement25D>(FindObjectsSortMode.None);
                for (int i = 0; i < leftovers.Length; i++)
                {
                    if (leftovers[i] != null) Destroy(leftovers[i].gameObject);
                }
            }

            pendingClientCharacters.Clear();
            clientSlotAssignments.Clear();
            spawnedOnlineClients.Clear();

            if (SmashHUD != null) SmashHUD.RefreshFighters();
        }

        private void BindCurrentArenaSceneObjects()
        {
            StageBounds = FindFirstObjectByType<StageBounds25D>();
            FightingCamera = FindFirstObjectByType<FightingCamera25D>();
            SmashHUD = FindFirstObjectByType<SmashFighterHUD>();
            if (SmashHUD != null)
            {
                SmashHUD.ShowTopControlsHint = PlayerPrefs.GetInt("Perretes_ShowControls", 1) == 1;
                SmashHUD.ApplySavedInterfacePrefs();
            }
            if (FightingCamera != null)
            {
                FightingCamera.AlwaysKeepAllFightersVisible = PlayerPrefs.GetInt("Perretes_CameraAlwaysAll", 1) == 1;
            }
        }

        private void PurgeEditorPreviewDogsInScene()
        {
            var previewDogs = FindObjectsByType<DogFighterMovement25D>(FindObjectsSortMode.None);
            for (int i = 0; i < previewDogs.Length; i++)
            {
                if (previewDogs[i] == null) continue;
                if (localSpawnedFighters.Contains(previewDogs[i].gameObject)) continue;
                var netObj = previewDogs[i].GetComponent<NetworkObject>();
                if (netObj != null && netObj.IsSpawned) continue;

                previewDogs[i].gameObject.SetActive(false);
                Destroy(previewDogs[i].gameObject);
            }
        }

        private void EnsureArenaOverlayHUD()
        {
            var overlay = FindFirstObjectByType<PerretesArenaOverlayUI>();
            if (overlay == null)
            {
                var overlayGo = new GameObject("Canvas_OverlayArena");
                overlay = overlayGo.AddComponent<PerretesArenaOverlayUI>();
            }
            overlay.RefreshModeBanner();
        }

        private void RefreshCameraAndHUD()
        {
            if (FightingCamera != null)
            {
                FightingCamera.Targets.Clear();
                var movers = FindObjectsByType<DogFighterMovement25D>(FindObjectsSortMode.None);
                for (int i = 0; i < movers.Length; i++)
                {
                    if (movers[i] != null && movers[i].gameObject.activeInHierarchy)
                        FightingCamera.Targets.Add(movers[i].transform);
                }
            }
            if (SmashHUD != null)
            {
                SmashHUD.RefreshFighters();
            }
        }

        public static void ApplySavedAudioAndVideoPrefs()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Volume", 0.85f));
            if (Perretes.Audio.PerretesAudioManager.Instance != null)
                Perretes.Audio.PerretesAudioManager.Instance.ApplySavedAudioPrefs();

            int qualityIdx = PlayerPrefs.GetInt("Perretes_Quality", QualitySettings.GetQualityLevel());
            if (qualityIdx >= 0 && qualityIdx < QualitySettings.names.Length)
            {
                QualitySettings.SetQualityLevel(qualityIdx, false);
            }

            QualitySettings.vSyncCount = PlayerPrefs.GetInt("Perretes_VSync", 1) == 1 ? 1 : 0;
            int targetFps = PlayerPrefs.GetInt("Perretes_TargetFps", -1);
            Application.targetFrameRate = targetFps;
        }

        public static string GetLocalLanIPv4()
        {
            try
            {
                string hostName = Dns.GetHostName();
                var addresses = Dns.GetHostAddresses(hostName);
                foreach (var ip in addresses)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch
            {
                // fallback
            }
            return "127.0.0.1";
        }
    }
}
