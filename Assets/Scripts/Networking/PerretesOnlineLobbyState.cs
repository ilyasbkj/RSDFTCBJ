using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Perretes.Networking
{
    public struct LobbyPlayerSlotData : INetworkSerializable, IEquatable<LobbyPlayerSlotData>
    {
        public ulong ClientId;
        public byte SlotIndex;        // 1..4
        public byte CharacterId;      // DogCharacterId
        public sbyte ArenaVoteIndex;  // -1 = sin voto, 0..N-1 = indice de Arena
        public bool IsReady;
        public bool IsHost;
        public FixedString32Bytes PlayerLabel;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref SlotIndex);
            serializer.SerializeValue(ref CharacterId);
            serializer.SerializeValue(ref ArenaVoteIndex);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref IsHost);
            serializer.SerializeValue(ref PlayerLabel);
        }

        public bool Equals(LobbyPlayerSlotData other)
        {
            return ClientId == other.ClientId &&
                   SlotIndex == other.SlotIndex &&
                   CharacterId == other.CharacterId &&
                   ArenaVoteIndex == other.ArenaVoteIndex &&
                   IsReady == other.IsReady &&
                   IsHost == other.IsHost &&
                   PlayerLabel.Equals(other.PlayerLabel);
        }
    }

    /// <summary>
    /// Estado sincronizado en red (Netcode for GameObjects) de la Lobby Multijugador Online para hasta 4 jugadores:
    ///   - Lista en tiempo real de jugadores conectados (P1..P4), su perro elegido y estado LISTO.
    ///   - Votacion de Arena en vivo: si todos coinciden o hay mayoria gana esa Arena; si hay empate entre arenas distintas,
    ///     el servidor elige automaticamente al azar entre las empatadas y lo anuncia antes de cargar la Arena.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PerretesOnlineLobbyState : NetworkBehaviour
    {
        public const int MaxLobbyPlayers = 4;

        public static PerretesOnlineLobbyState Instance { get; private set; }

        public NetworkList<LobbyPlayerSlotData> Players;

        public readonly NetworkVariable<int> ResolvedArenaIndex = new NetworkVariable<int>(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> WasTieAutoResolved = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> MatchLaunching = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Estado Post-Partida estilo Super Smash Bros. (Ganador + Votacion de Siguiente Mapa)
        public readonly NetworkVariable<bool> MatchOver = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> WinnerSlotIndex = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString64Bytes> WinnerName = new NetworkVariable<FixedString64Bytes>(
            "", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> WinnerCharacterId = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Temporizador de Combate (elegible al crear sala) + Muerte Subita a 3 golpes
        public readonly NetworkVariable<int> MatchTimeLimitSeconds = new NetworkVariable<int>(
            120, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> MatchTimeRemaining = new NetworkVariable<float>(
            120f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> SuddenDeathActive = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> SuddenDeathHitsP1 = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> SuddenDeathHitsP2 = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> SuddenDeathHitsP3 = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> SuddenDeathHitsP4 = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Modo de juego (Normal vs Cadenas), cuenta regresiva de 3s y estado de la Cadena
        public readonly NetworkVariable<byte> MatchRuleMode = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> PreMatchCountdown = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ChainHolderSlot = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> ChainDroppedOnGround = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<Vector3> DroppedChainPos = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action OnLobbyStateChanged;

        private Coroutine launchRoutine;

        private void Awake()
        {
            Players = new NetworkList<LobbyPlayerSlotData>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;

            Players.OnListChanged += HandlePlayersListChanged;
            ResolvedArenaIndex.OnValueChanged += HandleIntVarChanged;
            WasTieAutoResolved.OnValueChanged += HandleBoolVarChanged;
            MatchLaunching.OnValueChanged += HandleBoolVarChanged;
            MatchOver.OnValueChanged += HandleBoolVarChanged;
            WinnerSlotIndex.OnValueChanged += HandleIntVarChanged;
            WinnerName.OnValueChanged += HandleStringVarChanged;
            WinnerCharacterId.OnValueChanged += HandleByteVarChanged;
            MatchTimeLimitSeconds.OnValueChanged += HandleIntVarChanged;
            MatchRuleMode.OnValueChanged += HandleByteVarChanged;

            if (IsServer)
            {
                Players.Clear();
                ResolvedArenaIndex.Value = -1;
                WasTieAutoResolved.Value = false;
                MatchLaunching.Value = false;
                MatchOver.Value = false;
                WinnerSlotIndex.Value = 0;
                WinnerName.Value = "";
                WinnerCharacterId.Value = 0;
                int cfgSec = PerretesMatchManager.Instance != null ? PerretesMatchManager.Instance.ConfiguredMatchTimeLimitSeconds : 120;
                MatchTimeLimitSeconds.Value = cfgSec;
                MatchTimeRemaining.Value = cfgSec;
                SuddenDeathActive.Value = false;
                SuddenDeathHitsP1.Value = 0;
                SuddenDeathHitsP2.Value = 0;
                SuddenDeathHitsP3.Value = 0;
                SuddenDeathHitsP4.Value = 0;
                MatchRuleMode.Value = (byte)(PerretesMatchManager.Instance != null ? PerretesMatchManager.Instance.ConfiguredRuleMode : PerretesMatchRuleMode.Normal);
                PreMatchCountdown.Value = 0f;
                ChainHolderSlot.Value = 0;
                ChainDroppedOnGround.Value = false;
                DroppedChainPos.Value = Vector3.zero;

                var mm = PerretesMatchManager.Instance;
                var nm = NetworkManager.Singleton;
                if (nm != null)
                {
                    foreach (ulong cid in nm.ConnectedClientsIds)
                    {
                        DogCharacterId ch = mm != null ? mm.GetPendingClientCharacter(cid) : DogCharacterId.Lola;
                        int slot = mm != null ? mm.GetClientSlot(cid) : 1;
                        ServerRegisterOrUpdateClient(cid, slot, ch);
                    }
                }
            }

            OnLobbyStateChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            if (Players != null) Players.OnListChanged -= HandlePlayersListChanged;
            ResolvedArenaIndex.OnValueChanged -= HandleIntVarChanged;
            WasTieAutoResolved.OnValueChanged -= HandleBoolVarChanged;
            MatchLaunching.OnValueChanged -= HandleBoolVarChanged;
            MatchOver.OnValueChanged -= HandleBoolVarChanged;
            WinnerSlotIndex.OnValueChanged -= HandleIntVarChanged;
            WinnerName.OnValueChanged -= HandleStringVarChanged;
            WinnerCharacterId.OnValueChanged -= HandleByteVarChanged;
            MatchTimeLimitSeconds.OnValueChanged -= HandleIntVarChanged;
            MatchRuleMode.OnValueChanged -= HandleByteVarChanged;

            if (Instance == this) Instance = null;
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            if (Players != null)
            {
                Players.Dispose();
                Players = null;
            }
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void HandlePlayersListChanged(NetworkListEvent<LobbyPlayerSlotData> _)
        {
            OnLobbyStateChanged?.Invoke();
        }

        private void HandleIntVarChanged(int _, int __)
        {
            OnLobbyStateChanged?.Invoke();
        }

        private void HandleBoolVarChanged(bool _, bool __)
        {
            OnLobbyStateChanged?.Invoke();
        }

        private void HandleStringVarChanged(FixedString64Bytes _, FixedString64Bytes __)
        {
            OnLobbyStateChanged?.Invoke();
        }

        private void HandleByteVarChanged(byte _, byte __)
        {
            OnLobbyStateChanged?.Invoke();
        }

        /// <summary>
        /// Devuelve a todos los jugadores conectados a la escena del Menu Principal manteniendo la Lobby viva
        /// para volver a elegir modo, tiempo, perro y arena sin desconectar a nadie.
        /// </summary>
        public void ServerReturnEveryoneToLobby()
        {
            if (!IsServer || !IsSpawned) return;
            ServerResetForNewArena();

            var mm = PerretesMatchManager.Instance;
            if (mm != null) mm.ClearSpawnedOnlineClientsForLobbyReturn();

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.SceneManager != null)
            {
                string menuScene = mm != null ? mm.MainMenuSceneName : "MainMenuScene";
                nm.SceneManager.LoadScene(menuScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
            }
        }

        public event Action<byte> OnVictoryDance;
        public event Action<int, string, DogCharacterId> OnMatchVictoryAnnounced;
        private double victoryDanceDeadline;

        public void ServerAnnounceMatchVictory(int winnerSlot, string winnerDisplayName, DogCharacterId winnerChar)
        {
            if (!IsServer || !IsSpawned) return;

            if (Players != null)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var d = Players[i];
                    d.ArenaVoteIndex = -1;
                    d.IsReady = false;
                    Players[i] = d;
                }
            }

            string finalName = string.IsNullOrWhiteSpace(winnerDisplayName) ? "EMPATE" : winnerDisplayName;
            ResolvedArenaIndex.Value = -1;
            WasTieAutoResolved.Value = false;
            MatchLaunching.Value = false;
            WinnerSlotIndex.Value = winnerSlot;
            WinnerName.Value = finalName;
            WinnerCharacterId.Value = (byte)winnerChar;
            victoryDanceDeadline = Time.realtimeSinceStartupAsDouble + PerretesMatchManager.VictoryShowcaseDuration;
            MatchOver.Value = true;

            // Enviar los 3 datos juntos en un unico RPC atomico para evitar condiciones de carrera de orden
            // de NetworkVariables en los Clientes (donde MatchOver llegaba antes que WinnerSlotIndex/WinnerCharacterId).
            AnnounceVictoryClientRpc(winnerSlot, new FixedString64Bytes(finalName), (byte)winnerChar);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AnnounceVictoryClientRpc(int winnerSlot, FixedString64Bytes winnerName, byte winnerCharId)
        {
            OnMatchVictoryAnnounced?.Invoke(winnerSlot, winnerName.ToString(), (DogCharacterId)winnerCharId);
        }

        public void ServerResetForNewArena()
        {
            if (!IsServer || !IsSpawned) return;

            if (Players != null)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var d = Players[i];
                    d.ArenaVoteIndex = -1;
                    d.IsReady = false;
                    Players[i] = d;
                }
            }

            MatchOver.Value = false;
            MatchLaunching.Value = false;
            ResolvedArenaIndex.Value = -1;
            WasTieAutoResolved.Value = false;
            int cfgSec = PerretesMatchManager.Instance != null ? PerretesMatchManager.Instance.ConfiguredMatchTimeLimitSeconds : MatchTimeLimitSeconds.Value;
            MatchTimeLimitSeconds.Value = cfgSec;
            MatchTimeRemaining.Value = cfgSec;
            SuddenDeathActive.Value = false;
            SuddenDeathHitsP1.Value = 0;
            SuddenDeathHitsP2.Value = 0;
            SuddenDeathHitsP3.Value = 0;
            SuddenDeathHitsP4.Value = 0;
            PreMatchCountdown.Value = 3.0f;
            ChainHolderSlot.Value = 0;
            ChainDroppedOnGround.Value = false;
            DroppedChainPos.Value = Vector3.zero;
        }

        public void ServerSetMatchRuleMode(PerretesMatchRuleMode mode)
        {
            if (!IsServer || !IsSpawned) return;
            MatchRuleMode.Value = (byte)mode;
            OnLobbyStateChanged?.Invoke();
        }

        public void ServerUpdateCountdownAndChain(float preMatchCountdown, int chainHolderSlot, bool chainDropped, Vector3 droppedPos)
        {
            if (!IsServer || !IsSpawned) return;
            PreMatchCountdown.Value = Mathf.Max(0f, preMatchCountdown);
            ChainHolderSlot.Value = chainHolderSlot;
            ChainDroppedOnGround.Value = chainDropped;
            DroppedChainPos.Value = droppedPos;
        }

        public void ServerSetMatchTimeLimit(int seconds)
        {
            if (!IsServer || !IsSpawned) return;
            MatchTimeLimitSeconds.Value = Mathf.Max(0, seconds);
            MatchTimeRemaining.Value = Mathf.Max(0, seconds);
            OnLobbyStateChanged?.Invoke();
        }

        public void ServerUpdateMatchClock(float timeRemaining, bool suddenDeath, int h1, int h2, int h3, int h4)
        {
            if (!IsServer || !IsSpawned) return;
            MatchTimeRemaining.Value = Mathf.Max(0f, timeRemaining);
            SuddenDeathActive.Value = suddenDeath;
            SuddenDeathHitsP1.Value = h1;
            SuddenDeathHitsP2.Value = h2;
            SuddenDeathHitsP3.Value = h3;
            SuddenDeathHitsP4.Value = h4;
        }

        public int GetSyncedSuddenDeathHits(int slot)
        {
            switch (slot)
            {
                case 1: return SuddenDeathHitsP1.Value;
                case 2: return SuddenDeathHitsP2.Value;
                case 3: return SuddenDeathHitsP3.Value;
                case 4: return SuddenDeathHitsP4.Value;
                default: return 0;
            }
        }

        // =====================================================================
        // GESTION DE JUGADORES EN EL SERVIDOR (HASTA 4 SLOTS)
        // =====================================================================
        public void ServerRegisterOrUpdateClient(ulong clientId, int slotIndex, DogCharacterId initialChar)
        {
            if (!IsServer || Players == null) return;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == clientId) return;
            }

            bool isHost = clientId == NetworkManager.ServerClientId;
            int clampedSlot = Mathf.Clamp(slotIndex, 1, MaxLobbyPlayers);
            var entry = new LobbyPlayerSlotData
            {
                ClientId = clientId,
                SlotIndex = (byte)clampedSlot,
                CharacterId = (byte)initialChar,
                ArenaVoteIndex = -1,
                IsReady = false,
                IsHost = isHost,
                PlayerLabel = isHost ? $"P{clampedSlot} (HOST)" : $"P{clampedSlot}"
            };
            Players.Add(entry);
        }

        public void ServerRemoveClient(ulong clientId)
        {
            if (!IsServer || Players == null) return;
            for (int i = Players.Count - 1; i >= 0; i--)
            {
                if (Players[i].ClientId == clientId)
                {
                    Players.RemoveAt(i);
                }
            }
        }

        // =====================================================================
        // ACCIONES DEL JUGADOR LOCAL (ELEGIR PERRO, VOTAR ARENA, LISTO, LANZAR)
        // =====================================================================
        public void RequestSetCharacter(DogCharacterId characterId)
        {
            if (!IsSpawned || MatchLaunching.Value) return;
            SetMyCharacterServerRpc((byte)characterId);
        }

        public void RequestVictoryDance(byte dance)
        {
            if (IsSpawned && MatchOver.Value && dance >= 1 && dance <= 3)
                RequestVictoryDanceRpc(dance);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestVictoryDanceRpc(byte dance, RpcParams rpcParams = default)
        {
            if (!MatchOver.Value || WinnerSlotIndex.Value <= 0 || dance < 1 || dance > 3
                || Players == null || Time.realtimeSinceStartupAsDouble > victoryDanceDeadline) return;

            ulong sender = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId != sender || Players[i].SlotIndex != WinnerSlotIndex.Value) continue;
                ShowVictoryDanceRpc(dance);
                return;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShowVictoryDanceRpc(byte dance)
        {
            OnVictoryDance?.Invoke(dance);
        }

        public void RequestVoteArena(int arenaIndex)
        {
            if (!IsSpawned || MatchLaunching.Value) return;
            SetMyArenaVoteServerRpc((sbyte)arenaIndex);
        }

        public void RequestToggleReady()
        {
            if (!IsSpawned || MatchLaunching.Value) return;
            ToggleMyReadyServerRpc();
        }

        public void RequestHostStartMatch()
        {
            if (!IsSpawned || !IsServer || MatchLaunching.Value) return;
            StartMatchWithVoteResolution();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SetMyCharacterServerRpc(byte charIdByte, RpcParams rpcParams = default)
        {
            if (MatchLaunching.Value || Players == null) return;
            ulong sender = rpcParams.Receive.SenderClientId;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == sender)
                {
                    var d = Players[i];
                    d.CharacterId = charIdByte;
                    d.IsReady = false;
                    Players[i] = d;

                    if (PerretesMatchManager.Instance != null)
                    {
                        PerretesMatchManager.Instance.SetClientCharacter(sender, (DogCharacterId)charIdByte);
                    }
                    break;
                }
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SetMyArenaVoteServerRpc(sbyte arenaIndex, RpcParams rpcParams = default)
        {
            if (MatchLaunching.Value || Players == null) return;
            ulong sender = rpcParams.Receive.SenderClientId;

            var mm = PerretesMatchManager.Instance;
            int arenaCount = (mm != null && mm.Arenas != null && mm.Arenas.Length > 0) ? mm.Arenas.Length : 2;
            sbyte clamped = (arenaIndex >= 0 && arenaIndex < arenaCount) ? arenaIndex : (sbyte)-1;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == sender)
                {
                    var d = Players[i];
                    d.ArenaVoteIndex = clamped;
                    Players[i] = d;
                    break;
                }
            }

            // En pantalla post-partida (MatchOver), si TODOS los jugadores ya votaron mapa, lanzar la siguiente Arena automaticamente!
            if (MatchOver.Value && Players.Count > 0)
            {
                bool allVoted = true;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].ArenaVoteIndex < 0)
                    {
                        allVoted = false;
                        break;
                    }
                }
                if (allVoted)
                {
                    StartMatchWithVoteResolution();
                }
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ToggleMyReadyServerRpc(RpcParams rpcParams = default)
        {
            if (MatchLaunching.Value || Players == null) return;
            ulong sender = rpcParams.Receive.SenderClientId;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == sender)
                {
                    var d = Players[i];
                    d.IsReady = !d.IsReady;
                    Players[i] = d;
                    break;
                }
            }
        }

        // =====================================================================
        // RESOLUCION DE VOTACION DE ARENA (MAYORIA O ELECCION AUTOMATICA EN EMPATE)
        // =====================================================================
        private void StartMatchWithVoteResolution()
        {
            var mm = PerretesMatchManager.Instance;
            int arenaCount = (mm != null && mm.Arenas != null && mm.Arenas.Length > 0) ? mm.Arenas.Length : 1;

            int[] counts = new int[arenaCount];
            int totalVotes = 0;
            if (Players != null)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    int v = Players[i].ArenaVoteIndex;
                    if (v >= 0 && v < arenaCount)
                    {
                        counts[v]++;
                        totalVotes++;
                    }
                }
            }

            int chosenIdx;
            bool autoResolvedTie;

            if (totalVotes == 0)
            {
                chosenIdx = UnityEngine.Random.Range(0, arenaCount);
                autoResolvedTie = arenaCount > 1;
            }
            else
            {
                int maxVotes = 0;
                for (int i = 0; i < arenaCount; i++)
                    if (counts[i] > maxVotes) maxVotes = counts[i];

                var winners = new List<int>();
                for (int i = 0; i < arenaCount; i++)
                    if (counts[i] == maxVotes) winners.Add(i);

                if (winners.Count == 1)
                {
                    chosenIdx = winners[0];
                    autoResolvedTie = false;
                }
                else
                {
                    // Empate entre arenas diferentes -> eleccion automatica aleatoria entre las empatadas
                    chosenIdx = winners[UnityEngine.Random.Range(0, winners.Count)];
                    autoResolvedTie = true;
                }
            }

            ResolvedArenaIndex.Value = chosenIdx;
            WasTieAutoResolved.Value = autoResolvedTie;
            MatchLaunching.Value = true;

            if (launchRoutine != null) StopCoroutine(launchRoutine);
            launchRoutine = StartCoroutine(LaunchAfterAnnouncementRoutine(chosenIdx));
        }

        private IEnumerator LaunchAfterAnnouncementRoutine(int arenaIdx)
        {
            yield return new WaitForSeconds(1.35f);

            var mm = PerretesMatchManager.Instance;
            string sceneName = "SampleScene";
            if (mm != null && mm.Arenas != null && arenaIdx >= 0 && arenaIdx < mm.Arenas.Length)
            {
                sceneName = mm.Arenas[arenaIdx].SceneName;
            }

            if (mm != null)
            {
                ServerResetForNewArena();
                mm.LaunchOnlineMatchFromLobby(sceneName);
            }
            launchRoutine = null;
        }

        // =====================================================================
        // CONSULTAS PARA LA UI DE LA LOBBY
        // =====================================================================
        public int GetVoteCountForArena(int arenaIndex)
        {
            if (Players == null) return 0;
            int total = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ArenaVoteIndex == arenaIndex) total++;
            }
            return total;
        }

        public bool TryGetLocalPlayer(out LobbyPlayerSlotData data)
        {
            data = default;
            var nm = NetworkManager.Singleton;
            if (nm == null || Players == null) return false;
            ulong myId = nm.LocalClientId;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == myId)
                {
                    data = Players[i];
                    return true;
                }
            }
            return false;
        }

        public bool TryGetSlotData(int slotIndex1To4, out LobbyPlayerSlotData data)
        {
            data = default;
            if (Players == null) return false;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].SlotIndex == slotIndex1To4)
                {
                    data = Players[i];
                    return true;
                }
            }
            return false;
        }

        public int ConnectedPlayerCount => Players != null ? Players.Count : 0;

        public bool AreAllPlayersReady()
        {
            if (Players == null || Players.Count == 0) return false;
            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].IsReady) return false;
            }
            return true;
        }
    }
}
