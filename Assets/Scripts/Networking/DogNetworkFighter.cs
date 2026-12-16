using Perretes.Combat;
using Perretes.Movement;
using Perretes.UI;
using Unity.Netcode;
using UnityEngine;

namespace Perretes.Networking
{
    /// <summary>
    /// Componente Netcode for GameObjects (NGO) que sincroniza cualquier perro luchador en Online:
    ///   - Movimiento compacto escrito por el Owner (0ms de lag local, interpolacion suave en remotos
    ///     donde DogProceduralAnimator25D calcula las 4 patas e IK localmente sin gastar ancho de banda).
    ///   - Vida, estados (Dormido/Aturdido), KO y slot P1..P4 autoritativos desde el Host/Servidor.
    ///   - Disparos de habilidades y animaciones sincronizados por RPC para que ambos vean el Porro/Libro/Mordisco.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(NetworkObject))]
    public class DogNetworkFighter : NetworkBehaviour
    {
        // Estado de movimiento compacto escrito por el propietario del perro
        private readonly NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector2> netVelocity = new NetworkVariable<Vector2>(
            Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<sbyte> netFacingSign = new NetworkVariable<sbyte>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> netMotionFlags = new NetworkVariable<byte>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Estado de combate autoritativo (escrito solo por el Host/Servidor)
        public readonly NetworkVariable<int> NetPlayerSlot = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(
            100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> netMaxHealth = new NetworkVariable<float>(
            100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> netStatus = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> netStatusTime = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> netInvisibleTime = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> netBurning = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> netIsKO = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<Vector2> netKODir = new NetworkVariable<Vector2>(
            new Vector2(0.8f, 0.6f), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private DogFighterMovement25D movement;
        private DogHealthAndStatus health;
        private DogCombatController combat;
        private bool suppressLocalAbilityBroadcast;

        private void Awake()
        {
            movement = GetComponent<DogFighterMovement25D>();
            health = GetComponent<DogHealthAndStatus>();
            combat = GetComponent<DogCombatController>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (movement != null)
            {
                movement.IsPlayerControlled = IsOwner;
                movement.IsRemoteNetworkProxy = !IsOwner;
                movement.InputScheme = DogFighterMovement25D.FighterInputScheme.AllDevices;
            }

            if (health != null)
            {
                health.IsTrainingDummy = false;
                health.PlayerSlotIndex = Mathf.Clamp(NetPlayerSlot.Value, 1, 4);
                NetPlayerSlot.OnValueChanged += (_, newSlot) =>
                {
                    if (health != null) health.PlayerSlotIndex = Mathf.Clamp(newSlot, 1, 4);
                    if (SmashFighterHUD.Instance != null) SmashFighterHUD.Instance.RefreshFighters();
                };

                if (IsServer)
                {
                    netMaxHealth.Value = health.MaxHealth;
                    netHealth.Value = health.CurrentHealth;
                    netInvisibleTime.Value = health.InvisibilityRemainingTime;
                    netBurning.Value = health.IsBurning;
                    health.OnBurnChanged += PushBurnToNetwork;
                    health.OnHealthChanged += PushServerHealthToNetwork;
                    health.OnStatusChanged += PushServerStatusToNetwork;
                    health.OnInvisibilityChanged += PushServerInvisibilityToNetwork;
                    health.OnKO += PushServerKOToNetwork;
                }
                else
                {
                    netHealth.OnValueChanged += (_, _) => PullHealthFromNetwork();
                    netStatus.OnValueChanged += (_, _) => PullHealthFromNetwork();
                    netStatusTime.OnValueChanged += (_, _) => PullHealthFromNetwork();
                    netIsKO.OnValueChanged += (_, _) => PullHealthFromNetwork();
                    netInvisibleTime.OnValueChanged += (_, newTime) =>
                    {
                        if (health != null) health.SyncInvisibilityFromServer(newTime);
                    };
                    netKODir.OnValueChanged += (_, dir) =>
                    {
                        if (health != null) health.SetLastKnockbackDir(dir);
                    };
                    PullHealthFromNetwork();
                    netBurning.OnValueChanged += PullBurnFromNetwork;
                    health.SyncBurnFromServer(netBurning.Value);
                    if (netInvisibleTime.Value > 0f) health.SyncInvisibilityFromServer(netInvisibleTime.Value);
                }
            }

            if (combat != null && IsOwner)
            {
                combat.OnAbilityTriggered += HandleLocalOwnerAbilityTriggered;
            }

            if (IsOwner)
            {
                netPosition.Value = transform.position;
                netFacingSign.Value = (sbyte)(movement != null ? movement.CurrentFacingSign : 1);
            }

            if (SmashFighterHUD.Instance != null)
            {
                SmashFighterHUD.Instance.RefreshFighters();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (health != null && IsServer)
            {
                health.OnBurnChanged -= PushBurnToNetwork;
                health.OnHealthChanged -= PushServerHealthToNetwork;
                health.OnStatusChanged -= PushServerStatusToNetwork;
                health.OnInvisibilityChanged -= PushServerInvisibilityToNetwork;
                health.OnKO -= PushServerKOToNetwork;
            }
            if (combat != null)
            {
                combat.OnAbilityTriggered -= HandleLocalOwnerAbilityTriggered;
            }
            netBurning.OnValueChanged -= PullBurnFromNetwork;
            if (!IsServer && health != null) health.SyncBurnFromServer(false);
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned || movement == null) return;
            // Si el perro esta en K.O. volando fuera de la arena, dejar que DogSmashVisualAgent anime el vuelo localmente sin pelear con la posicion de red
            if (health != null && health.IsKO) return;

            if (IsOwner)
            {
                netPosition.Value = transform.position;
                Vector2 v = movement.Velocity;
                // En suelo CharacterController aplica -5.5f de empuje hacia abajo: NO enviar eso por red o hunde al perro remoto bajo el suelo!
                if (movement.IsGroundedForAnimation && v.y < 0f) v.y = 0f;
                netVelocity.Value = v;
                netFacingSign.Value = (sbyte)movement.CurrentFacingSign;

                byte flags = 0;
                if (movement.IsGroundedForAnimation) flags |= 1;
                if (movement.IsDashing) flags |= 2;
                if (movement.IsCrouching) flags |= 4;
                if (movement.IsFastFalling) flags |= 8;
                netMotionFlags.Value = flags;
            }
            else
            {
                byte flags = netMotionFlags.Value;
                bool grounded = (flags & 1) != 0;
                bool dashing = (flags & 2) != 0;
                bool crouching = (flags & 4) != 0;
                bool fastFalling = (flags & 8) != 0;

                movement.ApplyRemoteNetworkMotion(
                    netPosition.Value,
                    netVelocity.Value,
                    grounded,
                    dashing,
                    crouching,
                    fastFalling,
                    netFacingSign.Value,
                    Time.deltaTime
                );
            }
        }

        private void PushBurnToNetwork(DogHealthAndStatus fighter, bool burning)
        {
            if (IsServer && IsSpawned) netBurning.Value = burning;
        }

        private void PullBurnFromNetwork(bool previous, bool burning)
        {
            if (health != null) health.SyncBurnFromServer(burning);
        }

        private void PushServerHealthToNetwork(DogHealthAndStatus h)
        {
            if (!IsServer || !IsSpawned) return;
            netMaxHealth.Value = h.MaxHealth;
            netHealth.Value = h.CurrentHealth;
            if (h.IsKO) netKODir.Value = h.LastKnockbackDir;
            netIsKO.Value = h.IsKO;
        }

        private void PushServerKOToNetwork(DogHealthAndStatus h)
        {
            if (!IsServer || !IsSpawned) return;
            Vector2 dir = h.LastKnockbackDir;
            netKODir.Value = dir;
            netHealth.Value = 0f;
            netIsKO.Value = true;
            TriggerKOFlyOutClientRpc(dir);
        }

        [Rpc(SendTo.NotServer)]
        private void TriggerKOFlyOutClientRpc(Vector2 launchDir)
        {
            if (health == null) return;
            health.SetLastKnockbackDir(launchDir);
            if (!health.IsKO)
            {
                health.ApplyNetworkStateFromServer(
                    0f,
                    health.MaxHealth,
                    Combat.DogStatusType.None,
                    0f,
                    true
                );
            }
        }

        private void PushServerStatusToNetwork(DogHealthAndStatus h, DogStatusType st, float rem)
        {
            if (!IsServer || !IsSpawned) return;
            netStatusTime.Value = rem;
            netStatus.Value = (byte)st;
            SyncStatusClientRpc((byte)st, rem);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncStatusClientRpc(byte statusByte, float duration)
        {
            if (health == null) return;
            var st = (DogStatusType)statusByte;
            if (st == DogStatusType.None || duration <= 0f)
                health.ClearStatus();
            else
                health.ApplyStatus(st, duration);
        }

        private void PushServerInvisibilityToNetwork(DogHealthAndStatus h, bool isInv, float rem)
        {
            if (!IsServer || !IsSpawned) return;
            float syncedDur = isInv ? rem : 0f;
            netInvisibleTime.Value = syncedDur;
            SyncInvisibilityClientRpc(syncedDur);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncInvisibilityClientRpc(float remainingTime)
        {
            if (health != null)
            {
                health.SyncInvisibilityFromServer(remainingTime);
            }
        }

        private void PullHealthFromNetwork()
        {
            if (IsServer || health == null) return;
            health.SetLastKnockbackDir(netKODir.Value);
            health.ApplyNetworkStateFromServer(
                netHealth.Value,
                netMaxHealth.Value,
                (DogStatusType)netStatus.Value,
                netStatusTime.Value,
                netIsKO.Value
            );
        }

        internal void ServerShowHealingFlag(Vector3 start, Vector3 landing, float radius)
        {
            if (IsServer && IsSpawned) ShowHealingFlagRpc(start, landing, radius);
        }

        [Rpc(SendTo.NotServer)]
        private void ShowHealingFlagRpc(Vector3 start, Vector3 landing, float radius)
        {
            if (combat != null) combat.ShowHealingFlag(start, landing, radius);
        }

        internal void ServerUpdateHealingFlag(int remaining)
        {
            if (IsServer && IsSpawned) UpdateHealingFlagRpc(remaining);
        }

        [Rpc(SendTo.NotServer)]
        private void UpdateHealingFlagRpc(int remaining)
        {
            if (combat != null) combat.ApplyHealingFlagBites(remaining);
        }

        private void HandleLocalOwnerAbilityTriggered(DogAbilitySlot slot)
        {
            if (suppressLocalAbilityBroadcast || !IsSpawned) return;
            BroadcastAbilityServerRpc((byte)slot);
        }

        [Rpc(SendTo.Server)]
        private void BroadcastAbilityServerRpc(byte slotByte)
        {
            if (health != null && health.AreAbilitiesLocked) return;
            PlayRemoteAbilityClientRpc(slotByte);
        }

        internal void ServerSyncDirectorEffect(float duration, bool runBoost)
        {
            if (IsServer && IsSpawned) SyncDirectorEffectRpc(duration, runBoost);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncDirectorEffectRpc(float duration, bool runBoost)
        {
            if (health == null) return;
            if (runBoost) health.ApplyDirectorRunBoost(duration);
            else health.ApplyAbilityLock(duration);
        }

        [Rpc(SendTo.NotOwner)]
        private void PlayRemoteAbilityClientRpc(byte slotByte)
        {
            if (combat == null) return;
            suppressLocalAbilityBroadcast = true;
            combat.TryStartAbility((DogAbilitySlot)slotByte, forceRemote: true);
            suppressLocalAbilityBroadcast = false;
        }

        /// <summary>
        /// Llamado por el Servidor cuando este perro recibe un golpe autoritativo:
        /// envia el empujon (knockback) exacto al Owner para que vuele sincronizado en su pantalla!
        /// </summary>
        public void ServerSendKnockbackToOwner(Vector2 knockbackWorld)
        {
            if (!IsServer || !IsSpawned) return;
            if (IsOwner)
            {
                if (movement != null) movement.ApplyExternalImpulse(knockbackWorld);
                return;
            }
            ApplyKnockbackOwnerRpc(knockbackWorld);
        }

        [Rpc(SendTo.Owner)]
        private void ApplyKnockbackOwnerRpc(Vector2 knockbackWorld)
        {
            if (movement != null && (health == null || !health.IsKO))
            {
                float resist = (health != null && health.Profile != null) ? Mathf.Max(0.4f, health.Profile.KnockbackResistance) : 1f;
                movement.ApplyExternalImpulse(knockbackWorld / resist);
            }
        }

        /// <summary>
        /// Respawn autoritativo desde el Servidor (usado en Modo Cadenas 3s despues de morir).
        /// </summary>
        public void ServerRespawnFighter(Vector3 spawnPos, int facingSign)
        {
            if (!IsServer || !IsSpawned) return;
            if (health != null) health.ResetFullHealth();
            netHealth.Value = health != null ? health.MaxHealth : 100f;
            netIsKO.Value = false;
            RespawnFighterClientRpc(spawnPos, (sbyte)(facingSign >= 0 ? 1 : -1));
        }

        [Rpc(SendTo.Everyone)]
        private void RespawnFighterClientRpc(Vector3 spawnPos, sbyte facingSign)
        {
            if (health != null && health.IsKO)
            {
                health.ResetFullHealth();
            }
            var vfx = GetComponent<Perretes.VFX.DogSmashVisualAgent>();
            if (vfx != null) vfx.ForceRestoreAfterRespawn();
            if (combat != null) combat.ResetStateForRespawn();

            bool shouldEnableCc = IsOwner || !IsSpawned;
            if (movement != null)
            {
                movement.ResetForRespawn(spawnPos, facingSign >= 0 ? 1 : -1, enableController: shouldEnableCc);
            }
            else
            {
                transform.position = spawnPos;
            }

            var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
            if (feelDir != null) feelDir.SpawnImpactSmokeBurst(spawnPos + Vector3.up * 0.4f, Vector2.up, 6, 0.9f);
        }

        public void ServerBroadcastLootChestVfx(Vector3 chestWorldPos, int facingSign, byte tier, float healAmount)
        {
            if (!IsServer || !IsSpawned) return;
            SpawnLootChestClientRpc(chestWorldPos, (sbyte)(facingSign >= 0 ? 1 : -1), tier, healAmount);
        }

        [Rpc(SendTo.Everyone)]
        private void SpawnLootChestClientRpc(Vector3 chestWorldPos, sbyte facingSign, byte tier, float healAmount)
        {
            Perretes.VFX.DogLootChestHealVfx.SpawnOnEmbeddedOrWorld(transform, chestWorldPos, facingSign, tier, healAmount);
        }

        /// <summary>
        /// Envia todos los efectos visuales y de sonido de impacto (chispas, onomatopeyas comic, hitlag,
        /// shake, rayos letales, contador de combos) a todos los Clientes cuando el Servidor registra un golpe.
        /// </summary>
        public void ServerBroadcastCombatImpact(
            GameObject attackerObj,
            Vector3 impactWorldPos,
            float damage,
            Vector2 knockbackWorld,
            bool isProjectile,
            DogStatusType appliedStatus,
            Color attackAccentColor,
            bool showComicCallout = true)
        {
            if (!IsServer || !IsSpawned) return;
            ulong attackerId = 0;
            if (attackerObj != null && attackerObj.TryGetComponent<NetworkObject>(out var attNet) && attNet.IsSpawned)
            {
                attackerId = attNet.NetworkObjectId;
            }
            PlayCombatImpactClientRpc(
                attackerId,
                impactWorldPos,
                damage,
                knockbackWorld,
                isProjectile,
                (byte)appliedStatus,
                attackAccentColor,
                showComicCallout);
        }

        [Rpc(SendTo.NotServer)]
        private void PlayCombatImpactClientRpc(
            ulong attackerNetObjId,
            Vector3 impactWorldPos,
            float damage,
            Vector2 knockbackWorld,
            bool isProjectile,
            byte appliedStatusByte,
            Color attackAccentColor,
            bool showComicCallout)
        {
            GameObject attackerObj = null;
            var nm = NetworkManager.Singleton;
            if (attackerNetObjId != 0 && nm != null && nm.SpawnManager != null &&
                nm.SpawnManager.SpawnedObjects.TryGetValue(attackerNetObjId, out var attNetObj) && attNetObj != null)
            {
                attackerObj = attNetObj.gameObject;
            }

            if (health != null)
            {
                var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
                if (feelDir != null)
                {
                    feelDir.NotifyCombatImpact(
                        attackerObj,
                        health,
                        impactWorldPos,
                        damage,
                        knockbackWorld,
                        isProjectile,
                        (DogStatusType)appliedStatusByte,
                        attackAccentColor,
                        showComicCallout);
                }
            }

            if (isProjectile)
                Perretes.Audio.PerretesAudioManager.Instance?.PlayProjectileHit();
            else
                Perretes.Audio.PerretesAudioManager.Instance?.PlayHitImpact(damage);
        }

        public void ServerBroadcastEarFlightStart(float duration)
        {
            if (!IsServer || !IsSpawned) return;
            StartEarFlightClientRpc(duration);
        }

        [Rpc(SendTo.NotServer)]
        private void StartEarFlightClientRpc(float duration)
        {
            if (movement != null) movement.StartEarFlight(duration);
            Perretes.VFX.DogEarFlightVfx.SpawnTakeoffBurst(transform.position);
        }

        public void ServerBroadcastEarShockwave(Vector3 origin, float radius)
        {
            if (!IsServer || !IsSpawned) return;
            SpawnEarShockwaveClientRpc(origin, radius);
        }

        [Rpc(SendTo.NotServer)]
        private void SpawnEarShockwaveClientRpc(Vector3 origin, float radius)
        {
            Perretes.VFX.DogEarFlightVfx.SpawnShockwavePulse(origin, radius, isTakeoff: false);
        }
    }
}
