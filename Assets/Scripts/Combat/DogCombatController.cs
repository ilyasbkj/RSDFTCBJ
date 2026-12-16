using System.Collections.Generic;
using Perretes.AnimationSystem;
using Perretes.Audio;
using Perretes.Core;
using Perretes.Movement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace Perretes.Combat
{
    public enum CombatActionPhase
    {
        Ready,
        Startup,
        Active,
        Recovery
    }

    /// <summary>
    /// Controlador universal y modular de combate para cualquier perro luchador.
    ///
    /// - Lee las 3 habilidades del DogFighterProfileSO (o overrides directos en el Inspector).
    /// - Gestiona Startup -> Active -> Recovery, Cooldowns, Hitboxes 3D en el plano 2.5D y curaciones.
    /// - Puente automatico con futuras animaciones manuales: si arrastras cualquier AnimationClip (.anim)
    ///   a una DogAbilitySO, lo reproduce automaticamente via PlayableGraph mientras baja suavemente
    ///   DogProceduralAnimator25D.LocomotionWeight de 1 -> 0 -> 1 (sin tocar AnimatorControllers!).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DogHealthAndStatus))]
    public class DogCombatController : MonoBehaviour
    {
        [Header("Perfil y Sobrescrituras Opcionales")]
        public DogFighterProfileSO Profile;
        [Tooltip("Opcional: sobrescribe solo el ataque basico de este perro sin crear otro Profile.")]
        public DogAbilitySO BasicAttackOverride;
        public DogAbilitySO SpecialAbilityOverride;
        public DogAbilitySO HealAbilityOverride;

        [Header("Referencias (Auto-detectadas)")]
        public DogFighterMovement25D Movement;
        public DogHealthAndStatus HealthAndStatus;
        public DogProceduralAnimator25D ProceduralAnimator;
        public AudioSource AudioSource;

        [Header("Depuracion Visual")]
        public bool DrawHitboxGizmos = true;

        [Header("Estado de Combate (Solo Lectura)")]
        [SerializeField] private CombatActionPhase currentPhase = CombatActionPhase.Ready;
        [SerializeField] private string activeAbilityName;

        private readonly float[] cooldownTimers = new float[3];
        private readonly Queue<float>[] chargeRestoreTimes = new Queue<float>[3];
        private readonly HashSet<DogHealthAndStatus> hitTargetsThisCast = new HashSet<DogHealthAndStatus>();
        private readonly HashSet<DogHealingFlag> flagsHitThisCast = new HashSet<DogHealingFlag>();
        private DogHealingFlag activeHealingFlag;

        private DogAbilitySO currentAbility;
        private DogAbilitySlot currentSlot;
        private float phaseElapsed;
        private bool singleTriggerApplied;
        private int projectileCycleIndex;
        private GameObject spawnedPropInstance;

        // Puente PlayableGraph para reproducir cualquier AnimationClip manual sin AnimatorController
        private Animator cachedAnimator;
        private PlayableGraph clipGraph;
        private DirectorChalkboardCast chalkboardCast;
        private DirectorCalculatorCast calculatorCast;
        private bool clipGraphValid;
        private float targetLocomotionWeight = 1f;
        private float currentBlendSpeed = 12f;

        public CombatActionPhase CurrentPhase => currentPhase;
        public DogAbilitySO CurrentAbility => currentAbility;
        internal float ChalkboardBadgeLift => chalkboardCast != null ? chalkboardCast.BadgeLift : 0f;

        public DogAbilitySO GetAbility(DogAbilitySlot slot)
        {
            switch (slot)
            {
                case DogAbilitySlot.BasicAttack:
                    return BasicAttackOverride != null ? BasicAttackOverride : (Profile != null ? Profile.BasicAttack : null);
                case DogAbilitySlot.Special:
                    return SpecialAbilityOverride != null ? SpecialAbilityOverride : (Profile != null ? Profile.SpecialAbility : null);
                case DogAbilitySlot.Heal:
                    return HealAbilityOverride != null ? HealAbilityOverride : (Profile != null ? Profile.HealAbility : null);
                default:
                    return null;
            }
        }

        public float GetCooldownRemaining(DogAbilitySlot slot) => cooldownTimers[(int)slot];

        private Queue<float> GetPendingCharges(DogAbilitySlot slot)
        {
            var pending = chargeRestoreTimes[(int)slot];
            if (pending == null) return null;
            while (pending.Count > 0 && pending.Peek() <= Time.time) pending.Dequeue();
            return pending;
        }

        public int GetAvailableCharges(DogAbilitySlot slot)
        {
            var ability = GetAbility(slot);
            int capacity = ability != null ? ability.MaxCharges : 0;
            return Mathf.Max(0, capacity - (GetPendingCharges(slot)?.Count ?? 0));
        }

        public float GetNextChargeRemaining(DogAbilitySlot slot)
        {
            var pending = GetPendingCharges(slot);
            return pending != null && pending.Count > 0 ? Mathf.Max(0f, pending.Peek() - Time.time) : 0f;
        }

        private void SpendCharge(DogAbilitySlot slot, DogAbilitySO ability)
        {
            if (ability.MaxCharges <= 0) return;
            int index = (int)slot;
            var pending = GetPendingCharges(slot);
            if (pending == null)
            {
                pending = new Queue<float>(ability.MaxCharges);
                chargeRestoreTimes[index] = pending;
            }
            pending.Enqueue(Time.time + ability.ChargeRechargeSeconds);
        }

        private float GetEffectiveCooldown(DogAbilitySlot slot, DogAbilitySO ab)
        {
            if (ab == null) return 0f;
            if (slot == DogAbilitySlot.BasicAttack && Profile != null && Profile.BasicAttackCooldownOverride > 0.001f)
            {
                return Profile.BasicAttackCooldownOverride;
            }
            return ab.Cooldown;
        }

        public float GetCooldownNormalized(DogAbilitySlot slot)
        {
            DogAbilitySO ab = GetAbility(slot);
            float cd = GetEffectiveCooldown(slot, ab);
            if (ab == null || cd <= 0.001f) return 0f;
            return Mathf.Clamp01(cooldownTimers[(int)slot] / cd);
        }

        private readonly List<float> recentHitTimestamps = new List<float>();
        private float pendingChestHealAmount = 12f;

        private void OnEnable()
        {
            DogHealthAndStatus.OnAnyFighterDamaged += HandleTrackMyComboHit;
        }

        private void HandleTrackMyComboHit(DogHealthAndStatus victim, GameObject attackerGo, float damage)
        {
            if (attackerGo == null || damage <= 0.1f || victim == HealthAndStatus) return;
            if (attackerGo == gameObject || attackerGo.transform.IsChildOf(transform))
            {
                recentHitTimestamps.Add(Time.time);
            }
        }

        public int GetRecentComboHits(float windowSeconds = 10f)
        {
            float cutoff = Time.time - windowSeconds;
            for (int i = recentHitTimestamps.Count - 1; i >= 0; i--)
            {
                if (recentHitTimestamps[i] < cutoff) recentHitTimestamps.RemoveAt(i);
            }
            return recentHitTimestamps.Count;
        }

        public static void ResolveLootChestReward(int recentHits, out int tier, out float healAmount)
        {
            if (recentHits >= 6) { tier = 3; healAmount = 50f; }
            else if (recentHits >= 4) { tier = 2; healAmount = 34f; }
            else if (recentHits >= 2) { tier = 1; healAmount = 22f; }
            else { tier = 0; healAmount = 12f; }
        }

        private void Awake()
        {
            if (Movement == null) Movement = GetComponent<DogFighterMovement25D>();
            if (HealthAndStatus == null) HealthAndStatus = GetComponent<DogHealthAndStatus>();
            if (ProceduralAnimator == null) ProceduralAnimator = GetComponent<DogProceduralAnimator25D>();
            if (AudioSource == null) AudioSource = GetComponent<AudioSource>();

            if (Profile == null && HealthAndStatus != null)
            {
                Profile = HealthAndStatus.Profile;
            }
            else if (HealthAndStatus != null && HealthAndStatus.Profile == null && Profile != null)
            {
                HealthAndStatus.Profile = Profile;
            }

            cachedAnimator = GetComponent<Animator>();
            if (cachedAnimator == null) cachedAnimator = GetComponentInChildren<Animator>(true);
            if (cachedAnimator != null)
            {
                // En tiempo de ejecucion limpiar el AnimatorController de edicion (ej. Nordin_EditorAnim.controller)
                // para que no bloquee la rotacion de transform.rotation ni el IK procedural!
                // (En el prefab del Editor se conserva intacto para poder editar .anim en la ventana Animation.)
                cachedAnimator.runtimeAnimatorController = null;
                cachedAnimator.applyRootMotion = false;
            }
        }

        public void ResetStateForRespawn()
        {
            CancelCurrentAbility();
            for (int i = 0; i < cooldownTimers.Length; i++) cooldownTimers[i] = 0f;
            if (Movement != null) Movement.IsMovementLocked = false;
            if (ProceduralAnimator != null)
            {
                ProceduralAnimator.ClearClipBoneMask();
                ProceduralAnimator.LocomotionWeight = 1f;
            }
        }

        private void OnDisable()
        {
            DogHealthAndStatus.OnAnyFighterDamaged -= HandleTrackMyComboHit;
            StopClipPlayable();
            CleanupSpawnedProp();
        }

        private void OnDestroy()
        {
            StopClipPlayable();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateCooldowns(dt);
            UpdateLocomotionBlend(dt);

            // Bloquear movimiento y ataques durante la cuenta regresiva inicial de 3 segundos (Normal y Cadenas)
            if (Perretes.Networking.PerretesMatchManager.Instance != null &&
                Perretes.Networking.PerretesMatchManager.Instance.IsPreMatchCountdownActive)
            {
                if (Movement != null) Movement.IsMovementLocked = true;
                return;
            }

            // Si esta incapacitado (Dormido / Aturdido / KO), cancelar ataque en curso y bloquear movimiento
            if (HealthAndStatus != null && HealthAndStatus.IsIncapacitated)
            {
                if (currentPhase != CombatActionPhase.Ready)
                {
                    CancelCurrentAbility();
                }
                if (Movement != null)
                {
                    Movement.StopEarFlight();
                    Movement.IsMovementLocked = true;
                }
                return;
            }

            if (HealthAndStatus != null && HealthAndStatus.AreAbilitiesLocked && currentPhase != CombatActionPhase.Ready)
                CancelCurrentAbility();

            UpdateEarFlightShockwaves(dt);

            if (currentPhase == CombatActionPhase.Ready)
            {
                if (Movement != null) Movement.IsMovementLocked = false;
                if (Movement == null || Movement.IsPlayerControlled)
                {
                    PollCombatInputs();
                }
            }
            else
            {
                UpdateActiveAbility(dt);
            }
        }

        private void UpdateCooldowns(float dt)
        {
            for (int i = 0; i < cooldownTimers.Length; i++)
            {
                if (cooldownTimers[i] > 0f)
                {
                    cooldownTimers[i] = Mathf.Max(0f, cooldownTimers[i] - dt);
                }
            }
        }

        private void UpdateLocomotionBlend(float dt)
        {
            if (ProceduralAnimator == null) return;
            ProceduralAnimator.LocomotionWeight = Mathf.MoveTowards(
                ProceduralAnimator.LocomotionWeight,
                targetLocomotionWeight,
                dt * currentBlendSpeed
            );
        }

        public event System.Action<DogAbilitySlot> OnAbilityTriggered;

        private void PollCombatInputs()
        {
            bool basicPressed = false;
            bool specialPressed = false;
            bool healPressed = false;

            var scheme = Movement != null ? Movement.InputScheme : DogFighterMovement25D.FighterInputScheme.AllDevices;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (scheme == DogFighterMovement25D.FighterInputScheme.Player2_Arrows)
                {
                    basicPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 2, DogControlAction.BasicAttack) || kb.mKey.wasPressedThisFrame;
                    specialPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 2, DogControlAction.Special) || kb.commaKey.wasPressedThisFrame;
                    healPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 2, DogControlAction.Heal) || kb.periodKey.wasPressedThisFrame;
                }
                else if (scheme == DogFighterMovement25D.FighterInputScheme.Player1_WASD)
                {
                    basicPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.BasicAttack) || kb.fKey.wasPressedThisFrame;
                    specialPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.Special) || kb.gKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
                    healPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.Heal) || kb.hKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame;
                }
                else
                {
                    basicPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.BasicAttack) || kb.fKey.wasPressedThisFrame;
                    specialPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.Special) || kb.eKey.wasPressedThisFrame;
                    healPressed |= PerretesControlBindings.WasPressedThisFrame(kb, 1, DogControlAction.Heal) || kb.qKey.wasPressedThisFrame;
                }
            }

            var mouse = Mouse.current;
            if (mouse != null && scheme == DogFighterMovement25D.FighterInputScheme.AllDevices)
            {
                basicPressed |= mouse.leftButton.wasPressedThisFrame;
            }

            Gamepad gp = null;
            if (Gamepad.all.Count > 0)
            {
                gp = scheme == DogFighterMovement25D.FighterInputScheme.Player2_Arrows
                    ? (Gamepad.all.Count >= 2 ? Gamepad.all[1] : null)
                    : Gamepad.all[0];
            }
            if (gp != null)
            {
                basicPressed |= gp.buttonWest.wasPressedThisFrame;
                specialPressed |= gp.buttonNorth.wasPressedThisFrame;
                healPressed |= gp.buttonEast.wasPressedThisFrame;
            }

            if (basicPressed) TryStartAbility(DogAbilitySlot.BasicAttack);
            else if (specialPressed) TryStartAbility(DogAbilitySlot.Special);
            else if (healPressed) TryStartAbility(DogAbilitySlot.Heal);
        }

        public bool TryStartAbility(DogAbilitySlot slot, bool forceRemote = false)
        {
            if (HealthAndStatus != null && HealthAndStatus.AreAbilitiesLocked) return false;
            DogAbilitySO ability = GetAbility(slot);
            if (ability == null) return false;
            if (ability.MaxCharges > 0 && (GetAvailableCharges(slot) == 0
                || (forceRemote && currentAbility == ability && currentPhase == CombatActionPhase.Startup))) return false;

            if (forceRemote && currentPhase != CombatActionPhase.Ready)
            {
                FinishCurrentAbility();
            }
            if (!forceRemote)
            {
                if (currentPhase != CombatActionPhase.Ready) return false;
                if (HealthAndStatus != null && HealthAndStatus.IsIncapacitated) return false;
                if (cooldownTimers[(int)slot] > 0f) return false;
            }
            else if (HealthAndStatus != null && HealthAndStatus.IsKO)
            {
                return false;
            }

            currentAbility = ability;
            currentSlot = slot;
            activeAbilityName = ability.AbilityName;
            currentPhase = CombatActionPhase.Startup;
            phaseElapsed = 0f;
            singleTriggerApplied = false;
            hitTargetsThisCast.Clear();
            flagsHitThisCast.Clear();

            cooldownTimers[(int)slot] = GetEffectiveCooldown(slot, ability);

            if (Movement != null && ability.LockMovement)
            {
                Movement.IsMovementLocked = true;
            }

            if (ability.EffectType == DogAbilityEffectType.InstantSelfHeal && !IsOnlineClientWithoutAuthority())
                HealthAndStatus?.Heal(ability.HealAmount);

            if (ability.CastSound != null && AudioSource != null)
            {
                AudioSource.PlayOneShot(ability.CastSound);
            }
            else if (PerretesAudioManager.Instance != null)
            {
                string fName = HealthAndStatus != null ? HealthAndStatus.DisplayName : name;
                if (ability.EffectType == DogAbilityEffectType.SelfHeal)
                    PerretesAudioManager.Instance.PlaySmokeHeal();
                else if (ability.EffectType == DogAbilityEffectType.Projectile || ability.EffectType == DogAbilityEffectType.LobbedBomb)
                {
                    PerretesAudioManager.Instance.PlayDogBark(fName, heavy: false);
                    PerretesAudioManager.Instance.PlayThrowProjectile();
                }
                else if (ability.InflictedStatus == DogStatusType.Sleep)
                {
                    PerretesAudioManager.Instance.PlayDogBark(fName, heavy: true);
                    PerretesAudioManager.Instance.PlaySleepMagic();
                }
                else
                {
                    PerretesAudioManager.Instance.PlayDogBark(fName, heavy: slot != DogAbilitySlot.BasicAttack);
                }
            }

            SpawnAbilityProp(ability);
            if (ability.EffectType == DogAbilityEffectType.LootChestHeal && !IsOnlineClientWithoutAuthority())
            {
                // Aparecer el cofre 3D siempre al lanzar la habilidad (tanto con animacion procedural como con tu .anim manual!)
                int hits10s = GetRecentComboHits(10f);
                ResolveLootChestReward(hits10s, out int tier, out float healAmt);
                pendingChestHealAmount = healAmt;

                int chestFacing = Movement != null ? Movement.CurrentFacingSign : 1;
                Vector3 chestPos = transform.position + new Vector3(chestFacing * 0.85f, 0f, 0f);

                var netF = GetComponent<Perretes.Networking.DogNetworkFighter>();
                if (netF != null && netF.IsServer && netF.IsSpawned)
                {
                    netF.ServerBroadcastLootChestVfx(chestPos, chestFacing, (byte)tier, healAmt);
                }
                else
                {
                    Perretes.VFX.DogLootChestHealVfx.SpawnOnEmbeddedOrWorld(transform, chestPos, chestFacing, tier, healAmt);
                }
            }

            if (ability.EffectType == DogAbilityEffectType.DirectorChalkboard)
            {
                chalkboardCast = gameObject.AddComponent<DirectorChalkboardCast>();
                chalkboardCast.Begin(this, ability);
            }
            else if (ability.EffectType == DogAbilityEffectType.DirectorCalculator)
            {
                calculatorCast = gameObject.AddComponent<DirectorCalculatorCast>();
                calculatorCast.Begin(this, ability.StartupDuration);
            }
            else if (ability.Clip != null)
            {
                StartClipPlayable(ability);
            }
            else if (ability.UseNordinToyHideAnimation && ProceduralAnimator != null)
            {
                ProceduralAnimator.TriggerNordinHideAnimation(
                    ability.StartupDuration,
                    ability.ActiveDuration,
                    ability.RecoveryDuration
                );
            }
            else if (ability.UseDebugGlitchAnimation && ProceduralAnimator != null)
            {
                ProceduralAnimator.TriggerDebugGlitchAnimation(
                    ability.StartupDuration,
                    ability.ActiveDuration,
                    ability.RecoveryDuration
                );
                var ownVfx = GetComponent<Perretes.VFX.DogSmashVisualAgent>();
                if (ownVfx != null) ownVfx.TriggerHitFlash(new Color(1.0f, 0.08f, 0.90f, 1f), 0.35f);
            }
            else if (ability.EffectType == DogAbilityEffectType.LootChestHeal && ProceduralAnimator != null)
            {
                ProceduralAnimator.TriggerNordinChestOpenAnimation(
                    ability.StartupDuration,
                    ability.ActiveDuration,
                    ability.RecoveryDuration
                );
            }
            else if (ability.EffectType == DogAbilityEffectType.PoopBackHeal && ProceduralAnimator != null)
            {
                ProceduralAnimator.TriggerPoopBackHeal(
                    ability.StartupDuration,
                    ability.ActiveDuration,
                    ability.RecoveryDuration
                );
            }
            else if (ability.UseProceduralUniversalBite && ProceduralAnimator != null)
            {
                ProceduralAnimator.TriggerProceduralBite(
                    ability.StartupDuration,
                    ability.ActiveDuration,
                    ability.RecoveryDuration
                );
            }
            else if ((ability.EffectType == DogAbilityEffectType.Projectile || ability.EffectType == DogAbilityEffectType.LobbedBomb
                || ability.EffectType == DogAbilityEffectType.HealingFlag) && ProceduralAnimator != null)
            {
                // Gesto rapido de lanzamiento/ladrido mientras no haya AnimationClip manual
                ProceduralAnimator.TriggerProceduralBite(0.06f, 0.08f, 0.14f);
            }

            OnAbilityTriggered?.Invoke(slot);
            return true;
        }

        private void UpdateActiveAbility(float dt)
        {
            if (currentAbility == null)
            {
                FinishCurrentAbility();
                return;
            }

            phaseElapsed += dt;

            if (currentPhase == CombatActionPhase.Startup)
            {
                if (phaseElapsed >= currentAbility.StartupDuration)
                {
                    phaseElapsed -= currentAbility.StartupDuration;
                    currentPhase = CombatActionPhase.Active;
                }
            }

            if (currentPhase == CombatActionPhase.Active)
            {
                ExecuteActiveFrameEffect();

                if (phaseElapsed >= currentAbility.ActiveDuration)
                {
                    phaseElapsed -= currentAbility.ActiveDuration;
                    currentPhase = CombatActionPhase.Recovery;
                }
            }

            if (currentPhase == CombatActionPhase.Recovery)
            {
                if (phaseElapsed >= currentAbility.RecoveryDuration)
                {
                    FinishCurrentAbility();
                }
            }
        }

        private static bool IsOnlineClientWithoutAuthority()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            return nm != null && nm.IsListening && !nm.IsServer;
        }

        private void ExecuteActiveFrameEffect()
        {
            if (currentAbility.EffectType == DogAbilityEffectType.InstantSelfHeal) return;

            if (currentAbility.EffectType == DogAbilityEffectType.DirectorCalculator)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (calculatorCast != null) calculatorCast.Bite();
                    if (!IsOnlineClientWithoutAuthority()) HealthAndStatus?.Heal(currentAbility.HealAmount);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.DirectorChalkboard)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (chalkboardCast != null) chalkboardCast.Release(!IsOnlineClientWithoutAuthority());
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.HealingFlag)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (!IsOnlineClientWithoutAuthority()) LaunchHealingFlag(currentAbility);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.LootChestHeal)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (!IsOnlineClientWithoutAuthority())
                    {
                        HealthAndStatus.Heal(pendingChestHealAmount > 0.1f ? pendingChestHealAmount : 12f);
                    }
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.EarFlapFlight)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    BeginEarFlapFlight(currentAbility);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.PoopBackHeal)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (!IsOnlineClientWithoutAuthority())
                    {
                        float healAmt = currentAbility.HealAmount > 0.1f ? currentAbility.HealAmount : 24f;
                        HealthAndStatus.Heal(healAmt);
                    }

                    int poopFacing = Movement != null ? Movement.CurrentFacingSign : 1;
                    int behindDir = -poopFacing;
                    Vector3 buttPos = transform.position + new Vector3(behindDir * 0.42f, 0.34f, 0f);
                    if (ProceduralAnimator != null && ProceduralAnimator.RigBinder != null && ProceduralAnimator.RigBinder.Pelvis != null)
                    {
                        Vector3 p = ProceduralAnimator.RigBinder.Pelvis.position;
                        buttPos = new Vector3(p.x + behindDir * 0.32f, Mathf.Max(transform.position.y + 0.24f, p.y), transform.position.z);
                    }

                    float poopDmg = currentAbility.Damage > 0.01f ? currentAbility.Damage : 3f;
                    Vector2 poopKb = currentAbility.KnockbackForce.sqrMagnitude > 0.1f
                        ? currentAbility.KnockbackForce
                        : new Vector2(13.8f, 5.4f);

                    DogPoopProjectile.Launch(gameObject, buttPos, behindDir, speed: 11.5f, damage: poopDmg, knockback: poopKb);
                    PerretesAudioManager.Instance?.PlayThrowProjectile();
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.SelfHeal)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (!IsOnlineClientWithoutAuthority())
                    {
                        HealthAndStatus.Heal(currentAbility.HealAmount);
                    }
                    SpawnVfxAtSocket(currentAbility.ImpactVfxPrefab, currentAbility.PropSocket);

                    // Soltar bocanada comica de humo + anillos cartoon por la boca al fumar el porro/cigarro
                    var smokeCtrl = GetComponent<DogSmokeEffectController>();
                    if (smokeCtrl == null) smokeCtrl = gameObject.AddComponent<DogSmokeEffectController>();
                    smokeCtrl.TriggerSmokeExhale();

                    int smokeFacing = Movement != null ? Movement.CurrentFacingSign : 1;
                    Transform mouthSock = HealthAndStatus != null ? HealthAndStatus.GetSocketTransform(DogSocketSlot.Mouth) : transform;
                    Vector3 mouthPos = mouthSock != null ? mouthSock.position : (transform.position + Vector3.up * 0.55f);
                    Perretes.VFX.DogSignatureAbilityVfx.SpawnLolaSmokeRings(mouthPos, smokeFacing);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.LobbedBomb)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    SpendCharge(currentSlot, currentAbility);
                    LaunchBomb(currentAbility);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.Projectile)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    FireProjectileVariant(currentAbility);
                    int projFacing = Movement != null ? Movement.CurrentFacingSign : 1;
                    Vector3 castPos = transform.position + new Vector3(projFacing * 0.55f, 0.42f, 0f);
                    Perretes.VFX.DogSignatureAbilityVfx.SpawnDafneDraftingBurst(castPos, new Color(0.08f, 0.82f, 0.36f, 1f), isImpact: false);
                }
                return;
            }

            if (currentAbility.EffectType == DogAbilityEffectType.SelfInvisibility)
            {
                if (!singleTriggerApplied)
                {
                    singleTriggerApplied = true;
                    if (!IsOnlineClientWithoutAuthority())
                    {
                        float dur = currentAbility.InvisibilityDuration > 0.1f ? currentAbility.InvisibilityDuration : 5.0f;
                        HealthAndStatus.ApplyInvisibility(dur);
                    }

                    Perretes.VFX.DogSignatureAbilityVfx.SpawnNordinStealthPoof(transform.position + Vector3.up * 0.45f, entering: true);
                    var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
                    if (feelDir != null)
                    {
                        feelDir.SpawnImpactSmokeBurst(transform.position + Vector3.up * 0.45f, Vector2.up, 7, 1.1f);
                    }
                }
                return;
            }

            // VFX cliente/servidor para Leer Libro (Dormir) de Lola
            if (currentAbility.EffectType == DogAbilityEffectType.AreaEffect &&
                currentAbility.InflictedStatus == DogStatusType.Sleep &&
                !singleTriggerApplied)
            {
                singleTriggerApplied = true;
                Perretes.VFX.DogSignatureAbilityVfx.SpawnLolaBookWave(ComputeHitboxWorldCenter(currentAbility), currentAbility.HitboxRadius);
            }

            // VFX cliente/servidor para la habilidad Easter-Egg "Error 404: Glitch" de Modelo_PruebaRig
            if (currentAbility.UseDebugGlitchAnimation && !singleTriggerApplied)
            {
                singleTriggerApplied = true;
                Perretes.VFX.DogDebugGlitchVfx.SpawnAt(transform.position + Vector3.up * 0.55f, currentAbility.HitboxRadius);
                var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
                if (feelDir != null)
                {
                    feelDir.SpawnImpactSmokeBurst(transform.position + Vector3.up * 0.45f, Vector2.up, 8, 1.25f);
                }
            }

            // En Multijugador Online, SOLO el Servidor aplica dano/KO/estados autoritativos
            // (evita muertes falsas en clientes por latencia de red!)
            if (IsOnlineClientWithoutAuthority()) return;

            // MeleeHit o AreaEffect: buscar otros DogHealthAndStatus dentro del radio de la hitbox
            Vector3 hitboxCenter = ComputeHitboxWorldCenter(currentAbility);
            float radius = currentAbility.HitboxRadius;

            if (currentSlot == DogAbilitySlot.BasicAttack && currentAbility.EffectType == DogAbilityEffectType.MeleeHit)
                foreach (var flag in DogHealingFlag.Active)
                    if (flag != null && flag.IntersectsBite(HealthAndStatus, hitboxCenter, radius)
                        && flagsHitThisCast.Add(flag))
                        flag.Bite();

            var allFighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;

            for (int i = 0; i < allFighters.Length; i++)
            {
                DogHealthAndStatus target = allFighters[i];
                if (target == null || target == HealthAndStatus || target.IsKO) continue;
                if (hitTargetsThisCast.Contains(target)) continue;

                // Comprobar distancia 2.5D contra el torso del objetivo
                Vector3 targetCenter = target.transform.position + Vector3.up * 0.45f;
                float dist = Vector3.Distance(hitboxCenter, targetCenter);

                // Incluir radio aproximado del objetivo (0.35m) para sensacion justa de impacto
                if (dist <= radius + 0.35f)
                {
                    hitTargetsThisCast.Add(target);

                    float dirX = target.transform.position.x >= transform.position.x ? 1f : -1f;
                    if (Mathf.Abs(target.transform.position.x - transform.position.x) < 0.05f)
                    {
                        dirX = facing;
                    }

                    Vector2 kb = new Vector2(dirX * currentAbility.KnockbackForce.x, currentAbility.KnockbackForce.y);
                    Vector3 contactPoint = Vector3.Lerp(hitboxCenter, targetCenter, 0.55f);
                    Color hitAccent = currentAbility.UseDebugGlitchAnimation
                        ? new Color(1.0f, 0.08f, 0.90f, 1f)
                        : (currentAbility.InflictedStatus == DogStatusType.Sleep
                            ? new Color(0.88f, 0.55f, 1.0f, 1f)
                            : new Color(1.0f, 0.72f, 0.20f, 1f));
                    float baseDamage = currentAbility.Damage;
                    if (currentSlot == DogAbilitySlot.BasicAttack && currentAbility.BasicDamageAgainstOwnBurn > 0f &&
                        target.IsBurningFrom(gameObject))
                    {
                        baseDamage = currentAbility.BasicDamageAgainstOwnBurn;
                    }
                    float outgoingDamage = baseDamage * GetOutgoingDamageMultiplier();

                    var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();
                    if (feelDir != null)
                    {
                        feelDir.NotifyCombatImpact(
                            gameObject,
                            target,
                            contactPoint,
                            outgoingDamage,
                            kb,
                            isProjectile: false,
                            currentAbility.InflictedStatus,
                            hitAccent
                        );
                    }

                    bool isBasicBite = currentSlot == DogAbilitySlot.BasicAttack && currentAbility.EffectType == DogAbilityEffectType.MeleeHit;
                    target.TakeDamage(outgoingDamage, kb, gameObject, isBasicBite);

                    // En Online, enviar knockback + todos los efectos visuales/sonoro de impacto a los Clientes
                    var targetNet = target.GetComponent<Perretes.Networking.DogNetworkFighter>();
                    if (targetNet != null && targetNet.IsServer && targetNet.IsSpawned)
                    {
                        targetNet.ServerSendKnockbackToOwner(kb);
                        targetNet.ServerBroadcastCombatImpact(
                            gameObject,
                            contactPoint,
                            outgoingDamage,
                            kb,
                            isProjectile: false,
                            currentAbility.InflictedStatus,
                            hitAccent,
                            showComicCallout: true);
                    }

                    if (currentAbility.InflictedStatus != DogStatusType.None && currentAbility.StatusDuration > 0f)
                    {
                        target.ApplyStatus(currentAbility.InflictedStatus, currentAbility.StatusDuration);
                    }

                    if (currentAbility.HitSound != null && AudioSource != null)
                    {
                        AudioSource.PlayOneShot(currentAbility.HitSound);
                    }
                    else
                    {
                        PerretesAudioManager.Instance?.PlayHitImpact(outgoingDamage);
                    }

                    if (currentAbility.ImpactVfxPrefab != null)
                    {
                        GameObject vfx = Instantiate(currentAbility.ImpactVfxPrefab, targetCenter, Quaternion.identity);
                        Destroy(vfx, 2.5f);
                    }
                }
            }
        }

        private void FinishCurrentAbility()
        {
            if (calculatorCast != null)
            {
                calculatorCast.EndCast();
                calculatorCast = null;
            }
            if (chalkboardCast != null)
            {
                chalkboardCast.EndPose();
                chalkboardCast = null;
            }
            currentPhase = CombatActionPhase.Ready;
            activeAbilityName = string.Empty;
            float blendOut = currentAbility != null ? currentAbility.BlendOutTime : 0.1f;
            currentAbility = null;

            if (Movement != null) Movement.IsMovementLocked = false;
            CleanupSpawnedProp();
            StopClipPlayable();

            targetLocomotionWeight = 1f;
            currentBlendSpeed = 1f / Mathf.Max(0.02f, blendOut);
        }

        private float GetOutgoingDamageMultiplier()
        {
            var insulinBoost = GetComponent<SuneoInsulinSpecialAbility>();
            return insulinBoost != null ? insulinBoost.OutgoingDamageMultiplier : 1f;
        }

        private void CancelCurrentAbility()
        {
            FinishCurrentAbility();
        }

        private void StartClipPlayable(DogAbilitySO ability)
        {
            StopClipPlayable();
            if (ability.Clip == null) return;

            if (cachedAnimator == null)
            {
                cachedAnimator = GetComponent<Animator>();
                if (cachedAnimator == null) cachedAnimator = GetComponentInChildren<Animator>(true);
                if (cachedAnimator == null)
                {
                    cachedAnimator = gameObject.AddComponent<Animator>();
                }
            }

            // Critico: si el Animator estaba desactivado en el prefab (m_Enabled: 0),
            // PlayableGraph NO evalua ninguna curva del AnimationClip!
            cachedAnimator.enabled = true;
            cachedAnimator.applyRootMotion = false;
            cachedAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            clipGraph = PlayableGraph.Create($"DogAbility_{ability.AbilityName}");
            clipGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var playableOutput = AnimationPlayableOutput.Create(clipGraph, "Animation", cachedAnimator);
            var clipPlayable = AnimationClipPlayable.Create(clipGraph, ability.Clip);
            clipPlayable.SetTime(0.0);
            clipPlayable.SetSpeed(1.0);
            playableOutput.SetSourcePlayable(clipPlayable);
            clipGraph.Play();
            clipGraph.Evaluate(0f);
            clipGraphValid = true;

            if (ability.BlendClipWithLocomotion && ProceduralAnimator != null)
            {
                // Mezcla por huesos: el animador procedural sigue animando el caminar en todos los huesos
                // que NO toca el AnimationClip (ej. las otras 3 patas, torso, cola, orejas).
                var maskedBones = ResolveClipMaskedBones(ability, cachedAnimator.transform);
                ProceduralAnimator.SetClipBoneMask(maskedBones);
                targetLocomotionWeight = 1f;
                currentBlendSpeed = 1f / Mathf.Max(0.02f, ability.BlendInTime);
            }
            else
            {
                // Modo cuerpo completo: libera de inmediato el IK procedural para que mande el clip desde el frame 1
                if (ProceduralAnimator != null)
                {
                    ProceduralAnimator.ClearClipBoneMask();
                    ProceduralAnimator.LocomotionWeight = 0f;
                }
                targetLocomotionWeight = 0f;
                currentBlendSpeed = 1f / Mathf.Max(0.02f, ability.BlendInTime);
            }
        }

        private void StopClipPlayable()
        {
            bool hadActiveClip = clipGraphValid && clipGraph.IsValid();
            if (hadActiveClip)
            {
                clipGraph.Destroy();
            }
            clipGraphValid = false;
            if (ProceduralAnimator != null)
            {
                ProceduralAnimator.ClearClipBoneMask();
            }
            Transform palmerita = transform.Find("Dog_Armature/Palmerita_3D");
            if (palmerita != null && palmerita.gameObject.activeSelf)
            {
                palmerita.gameObject.SetActive(false);
            }
            Transform cofre = transform.Find("Cofre_Nordin");
            if (cofre != null && cofre.gameObject.activeSelf)
            {
                cofre.gameObject.SetActive(false);
            }
            // Solo restaurar orientacion 2.5D si realmente habia un clip reproduciendose y el movimiento esta activo
            // (evita pisar la rotacion 3/4 del Showroom en el Menu Principal cuando se destruye DogCombatController).
            if (hadActiveClip && Movement != null && Movement.enabled)
            {
                Movement.SnapVisualFacingImmediate();
            }
        }

        private HashSet<Transform> ResolveClipMaskedBones(DogAbilitySO ability, Transform animatorRoot)
        {
            var result = new HashSet<Transform>();
            if (ability == null || animatorRoot == null) return result;

            string[] paths = ability.CachedClipBonePaths;
            if (paths == null || paths.Length == 0) return result;

            for (int i = 0; i < paths.Length; i++)
            {
                string p = paths[i];
                if (string.IsNullOrEmpty(p)) continue;

                Transform found = animatorRoot.Find(p);
                if (found == null)
                {
                    // Fallback por nombre de hueso final si el prefijo de jerarquia varia entre prefabs
                    int slash = p.LastIndexOf('/');
                    string leafName = slash >= 0 ? p.Substring(slash + 1) : p;
                    var allChildren = animatorRoot.GetComponentsInChildren<Transform>(true);
                    for (int c = 0; c < allChildren.Length; c++)
                    {
                        if (allChildren[c].name == leafName)
                        {
                            found = allChildren[c];
                            break;
                        }
                    }
                }

                if (found != null)
                {
                    result.Add(found);
                }
            }

            return result;
        }

        private void SpawnAbilityProp(DogAbilitySO ability)
        {
            CleanupSpawnedProp();
            if (ability.PropPrefab == null || ability.PropSocket == DogSocketSlot.None) return;

            Transform socket = HealthAndStatus.GetSocketTransform(ability.PropSocket);
            if (socket != null)
            {
                spawnedPropInstance = Instantiate(ability.PropPrefab, socket, false);
                spawnedPropInstance.transform.localPosition = Vector3.zero;
                spawnedPropInstance.transform.localRotation = Quaternion.identity;
            }
        }

        private void CleanupSpawnedProp()
        {
            if (spawnedPropInstance != null)
            {
                Destroy(spawnedPropInstance);
                spawnedPropInstance = null;
            }
        }

        private void SpawnVfxAtSocket(GameObject vfxPrefab, DogSocketSlot slot)
        {
            if (vfxPrefab == null) return;
            Transform socket = HealthAndStatus.GetSocketTransform(slot);
            Vector3 pos = socket != null ? socket.position : (transform.position + Vector3.up * 0.5f);
            GameObject vfx = Instantiate(vfxPrefab, pos, Quaternion.identity);
            Destroy(vfx, 2.5f);
        }

        private void LaunchHealingFlag(DogAbilitySO ability)
        {
            if (ability.PropPrefab == null || HealthAndStatus == null) return;
            var stage = Movement != null ? Movement.StageBounds : null;
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;
            Vector3 at = transform.position;
            if (stage != null) at.z = stage.FightPlaneZ;
            float targetX = at.x + 1.45f * facing;
            if (stage != null) targetX = stage.ClampFighterX(targetX, 0.20f);
            if (!DogHealingFlag.TryFindLanding(at, targetX, out var end)
                && !DogHealingFlag.TryFindLanding(at, at.x, out end))
            {
                cooldownTimers[(int)currentSlot] = 0f;
                return;
            }

            var mouth = HealthAndStatus.GetSocketTransform(DogSocketSlot.Mouth);
            Vector3 start = mouth != null && mouth != transform ? mouth.position
                : at + new Vector3(0.39f * facing, 0.49f, 0f);
            start.z = at.z;
            float width = stage != null ? Mathf.Abs(stage.RightWallX - stage.LeftWallX) : 16f;
            float radius = width * 0.125f;
            ShowHealingFlag(start, end, radius);
            GetComponent<Perretes.Networking.DogNetworkFighter>()?.ServerShowHealingFlag(start, end, radius);
        }

        internal void ShowHealingFlag(Vector3 start, Vector3 landing, float radius)
        {
            var ability = GetAbility(DogAbilitySlot.Heal);
            if (ability == null || ability.EffectType != DogAbilityEffectType.HealingFlag || ability.PropPrefab == null) return;
            if (activeHealingFlag != null) activeHealingFlag.Retire();
            activeHealingFlag = DogHealingFlag.Spawn(this, ability.PropPrefab, start, landing, radius,
                ability.HealAmount, !IsOnlineClientWithoutAuthority());
        }

        internal void SetHealingFlagBites(int remaining)
        {
            ApplyHealingFlagBites(remaining);
            GetComponent<Perretes.Networking.DogNetworkFighter>()?.ServerUpdateHealingFlag(remaining);
        }

        internal void ApplyHealingFlagBites(int remaining)
        {
            if (activeHealingFlag != null) activeHealingFlag.SetBitesRemaining(remaining);
        }

        private void LaunchBomb(DogAbilitySO ability)
        {
            var variant = SelectProjectileVariant(ability);
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;
            var stage = Movement != null ? Movement.StageBounds : null;
            float stageWidth = stage != null ? Mathf.Abs(stage.RightWallX - stage.LeftWallX) : 17f;
            float plane = stage != null ? stage.FightPlaneZ : transform.position.z;
            Vector3 offset = ability.ProjectileSpawnLocalOffset;
            Vector3 origin = new Vector3(transform.position.x + facing * offset.z,
                transform.position.y + offset.y, plane);
            float range = Mathf.Max(0.5f, stageWidth * 0.25f - offset.z);
            var target = FindBestTargetInAimCone(origin, new Vector2(facing, 0f),
                ability.AimAssistConeDegrees, range, visibleOnly: true);
            Vector3? aimPoint = null;
            if (target != null)
            {
                Vector3 center = AimCenter(target);
                var targetMovement = target.GetComponent<DogFighterMovement25D>();
                float lead = targetMovement != null ? targetMovement.Velocity.x * 0.10f : 0f;
                float forward = (center.x - origin.x) * facing;
                float maxLead = Mathf.Min(0.40f, forward * 0.5f);
                float assistedDistance = Mathf.Min(range, forward + Mathf.Clamp(lead * facing, -maxLead, maxLead));
                center.x = origin.x + facing * assistedDistance;
                aimPoint = center;
            }
            DogLobbedBomb.Launch(gameObject, HealthAndStatus, variant.ProjectilePrefab, origin, facing,
                range, ability.Damage * GetOutgoingDamageMultiplier(), ability.HitboxRadius, ability.KnockbackForce,
                aimPoint);
        }

        private void FireProjectileVariant(DogAbilitySO ability)
        {
            DogProjectileVariant variant = SelectProjectileVariant(ability);

            int facing = Movement != null ? Movement.CurrentFacingSign : 1;
            float planeZ = (Movement != null && Movement.StageBounds != null)
                ? Movement.StageBounds.FightPlaneZ
                : transform.position.z;

            Vector3 localOff = ability.ProjectileSpawnLocalOffset;
            Vector3 spawnPos = new Vector3(
                transform.position.x + localOff.z * facing,
                transform.position.y + localOff.y,
                planeZ
            );

            // 1. Apuntado direccional del jugador (hacia donde mira + inclinacion arriba/abajo tipo Smash/MultiVersus)
            float verticalInput = ReadVerticalAimInput();
            float manualPitchDeg = verticalInput >= 0f ? verticalInput * 24f : verticalInput * 16f;
            float basePitchDeg = manualPitchDeg + variant.BasePitchOffsetDeg;

            float rad = basePitchDeg * Mathf.Deg2Rad;
            Vector2 aimDir = new Vector2(facing * Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

            // 2. Asistencia de punteria suave (solo si hay un rival DELANTE dentro del cono de apuntado)
            DogHealthAndStatus assistedTarget = FindBestTargetInAimCone(
                spawnPos,
                aimDir,
                ability.AimAssistConeDegrees,
                ability.AimAssistMaxRange
            );

            Vector2 launchDir = aimDir;
            if (assistedTarget != null && ability.AimAssistInitialStrength > 0.001f)
            {
                Vector3 targetCenter = AimCenter(assistedTarget);
                Vector2 toTarget = new Vector2(targetCenter.x - spawnPos.x, targetCenter.y - spawnPos.y).normalized;
                float deltaAngle = Vector2.SignedAngle(aimDir, toTarget);
                float assistedStep = deltaAngle * ability.AimAssistInitialStrength;
                float aRad = assistedStep * Mathf.Deg2Rad;
                float cos = Mathf.Cos(aRad);
                float sin = Mathf.Sin(aRad);
                launchDir = new Vector2(aimDir.x * cos - aimDir.y * sin, aimDir.x * sin + aimDir.y * cos).normalized;
            }

            // 3. Instanciar el modelo 3D de la variante (Escuadra / Cartabon / Regla) y lanzarlo
            GameObject projObj;
            if (variant.ProjectilePrefab != null)
            {
                projObj = Instantiate(variant.ProjectilePrefab, spawnPos, Quaternion.identity);
            }
            else
            {
                projObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                projObj.transform.position = spawnPos;
                projObj.transform.localScale = new Vector3(0.35f, 0.08f, 0.04f);
                var col = projObj.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }

            projObj.name = $"Proyectil_{(string.IsNullOrWhiteSpace(variant.VariantName) ? ability.AbilityName : variant.VariantName)}";

            var proj = projObj.GetComponent<DogProjectile25D>();
            if (proj == null) proj = projObj.AddComponent<DogProjectile25D>();

            float dmg = (variant.DamageOverride > 0f ? variant.DamageOverride : ability.Damage)
                        * GetOutgoingDamageMultiplier();
            Vector2 kb = variant.KnockbackOverride.sqrMagnitude > 0.01f ? variant.KnockbackOverride : ability.KnockbackForce;
            float speed = Mathf.Max(2f, variant.Speed);
            Color trailCol = variant.TrailColor.a > 0.05f ? variant.TrailColor : ability.UiBadgeColor;

            proj.Launch(
                owner: gameObject,
                ownerHp: HealthAndStatus,
                targetForSoftHoming: assistedTarget,
                initialVelocity2D: launchDir * speed,
                gravityValue: variant.Gravity,
                turnRateDeg: variant.HomingTurnRateDeg,
                homingDuration: variant.HomingDuration,
                lifetime: ability.ProjectileLifetime,
                radius: variant.HitRadius > 0.05f ? variant.HitRadius : 0.24f,
                dmg: dmg,
                knockback: kb,
                status: ability.InflictedStatus,
                statusDur: ability.StatusDuration,
                impactSfx: ability.HitSound,
                vfxPrefab: ability.ImpactVfxPrefab,
                spin: variant.SpinInFlight,
                spinSpeed: variant.SpinSpeedDeg,
                trailColor: trailCol,
                planeZ: planeZ
            );
        }

        private DogProjectileVariant SelectProjectileVariant(DogAbilitySO ability)
        {
            if (ability.ProjectileVariants != null && ability.ProjectileVariants.Length > 0)
            {
                int idx;
                if (ability.CycleProjectileVariants)
                {
                    idx = projectileCycleIndex % ability.ProjectileVariants.Length;
                    projectileCycleIndex = (projectileCycleIndex + 1) % ability.ProjectileVariants.Length;
                }
                else
                {
                    idx = UnityEngine.Random.Range(0, ability.ProjectileVariants.Length);
                }
                return ability.ProjectileVariants[idx];
            }

            return new DogProjectileVariant
            {
                VariantName = "Proyectil",
                Speed = 12f,
                Gravity = 1.2f,
                HomingTurnRateDeg = 45f,
                HomingDuration = 0.5f,
                SpinInFlight = true,
                SpinSpeedDeg = 680f,
                HitRadius = 0.24f,
                TrailColor = new Color(0.15f, 0.85f, 1f, 1f)
            };
        }

        private float ReadVerticalAimInput()
        {
            if (Movement != null && !Movement.IsPlayerControlled) return 0f;

            float v = 0f;
            var scheme = Movement != null ? Movement.InputScheme : DogFighterMovement25D.FighterInputScheme.AllDevices;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (scheme == DogFighterMovement25D.FighterInputScheme.Player2_Arrows)
                {
                    if (kb.upArrowKey.isPressed) v += 1f;
                    if (kb.downArrowKey.isPressed) v -= 1f;
                }
                else if (scheme == DogFighterMovement25D.FighterInputScheme.Player1_WASD)
                {
                    if (kb.wKey.isPressed) v += 1f;
                    if (kb.sKey.isPressed) v -= 1f;
                }
                else
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                }
            }

            if (Gamepad.all.Count > 0)
            {
                Gamepad gp = scheme == DogFighterMovement25D.FighterInputScheme.Player2_Arrows
                    ? (Gamepad.all.Count >= 2 ? Gamepad.all[1] : null)
                    : Gamepad.all[0];
                if (gp != null)
                {
                    float gy = gp.leftStick.ReadValue().y;
                    if (Mathf.Abs(gy) > 0.25f) v = Mathf.Clamp(gy, -1f, 1f);
                }
            }

            return Mathf.Clamp(v, -1f, 1f);
        }

        private static Vector3 AimCenter(DogHealthAndStatus target) =>
            target.transform.position + Vector3.up * 0.42f;

        private DogHealthAndStatus FindBestTargetInAimCone(Vector3 origin, Vector2 aimDir, float maxConeDeg,
            float maxRange, bool visibleOnly = false)
        {
            if (maxConeDeg <= 0.1f || maxRange <= 0.1f) return null;

            DogHealthAndStatus best = null;
            float bestScore = float.MaxValue;

            var allFighters = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < allFighters.Length; i++)
            {
                DogHealthAndStatus candidate = allFighters[i];
                if (candidate == null || candidate == HealthAndStatus || candidate.IsKO ||
                    (visibleOnly && candidate.IsInvisible)) continue;

                Vector3 targetCenter = AimCenter(candidate);
                Vector2 toTarget = new Vector2(targetCenter.x - origin.x, targetCenter.y - origin.y);
                float dist = toTarget.magnitude;
                if (dist < 0.25f || dist > maxRange) continue;

                float angle = Vector2.Angle(aimDir, toTarget / dist);
                if (angle <= maxConeDeg)
                {
                    // Prioriza objetivos mejor alineados con la mira y cercanos
                    float score = angle * 0.65f + dist * 1.4f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
            }

            return best;
        }

        private float earFlightPulseTimer;
        private float earFlightPulseDamage = 5f;
        private Vector2 earFlightPulseKb = new Vector2(6.5f, 4.5f);
        private float earFlightPulseRadius = 2.6f;
        private Color earFlightAccent = new Color(0.24f, 0.86f, 1.0f, 1f);

        private void BeginEarFlapFlight(DogAbilitySO ability)
        {
            float duration = ability.StatusDuration > 0.5f ? ability.StatusDuration : 10f;
            earFlightPulseDamage = ability.Damage > 0.1f ? ability.Damage : 5f;
            earFlightPulseKb = ability.KnockbackForce.sqrMagnitude > 0.1f ? ability.KnockbackForce : new Vector2(6.5f, 4.5f);
            earFlightPulseRadius = ability.HitboxRadius > 0.2f ? ability.HitboxRadius : 2.6f;
            earFlightAccent = ability.UiBadgeColor;
            earFlightPulseTimer = 0.30f;

            if (Movement != null)
            {
                Movement.StartEarFlight(duration);
            }

            PerretesAudioManager.Instance?.PlayJump(isDoubleJump: true);
            Perretes.VFX.DogEarFlightVfx.SpawnTakeoffBurst(transform.position);

            var netF = GetComponent<Perretes.Networking.DogNetworkFighter>();
            if (netF != null && netF.IsServer && netF.IsSpawned)
            {
                netF.ServerBroadcastEarFlightStart(duration);
            }
        }

        private void UpdateEarFlightShockwaves(float dt)
        {
            if (Movement == null || !Movement.IsEarFlying) return;

            // Solo la autoridad (Local o Servidor Online) genera las ondas de choque y envia el VFX a los clientes
            if (IsOnlineClientWithoutAuthority()) return;

            earFlightPulseTimer -= dt;
            if (earFlightPulseTimer > 0f) return;
            earFlightPulseTimer = 0.50f;

            Vector3 pulseOrigin = transform.position + Vector3.down * 0.08f;
            Perretes.VFX.DogEarFlightVfx.SpawnShockwavePulse(pulseOrigin, earFlightPulseRadius, isTakeoff: false);

            var netF = GetComponent<Perretes.Networking.DogNetworkFighter>();
            if (netF != null && netF.IsServer && netF.IsSpawned)
            {
                netF.ServerBroadcastEarShockwave(pulseOrigin, earFlightPulseRadius);
            }

            // Empujar y hacer un poco de daño a los rivales que queden justo debajo o muy cerca de las ondas
            var allTargets = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            float dmgMult = GetOutgoingDamageMultiplier();
            float dmg = earFlightPulseDamage * dmgMult;
            var feelDir = Perretes.VFX.SmashVisualFeelDirector.EnsureInstance();

            for (int i = 0; i < allTargets.Length; i++)
            {
                var target = allTargets[i];
                if (target == null || target == HealthAndStatus || target.IsKO) continue;

                Vector3 tPos = target.transform.position;
                float dx = tPos.x - pulseOrigin.x;
                float dy = tPos.y - pulseOrigin.y;

                // Cono de viento debajo de Ilyas: radio horizontal y hasta 3.8m hacia abajo
                if (Mathf.Abs(dx) > earFlightPulseRadius) continue;
                if (dy > 0.75f || dy < -3.9f) continue;

                float pushSign = Mathf.Abs(dx) < 0.08f ? (Movement.CurrentFacingSign >= 0 ? 1f : -1f) : Mathf.Sign(dx);
                Vector2 kb = new Vector2(pushSign * earFlightPulseKb.x, earFlightPulseKb.y);
                Vector3 hitPoint = tPos + Vector3.up * 0.45f;

                if (feelDir != null)
                {
                    feelDir.NotifyCombatImpact(
                        gameObject,
                        target,
                        hitPoint,
                        dmg,
                        kb,
                        isProjectile: false,
                        DogStatusType.None,
                        earFlightAccent,
                        showComicCallout: false);
                }

                target.TakeDamage(dmg, kb, gameObject, isBasicBite: false);

                var targetNet = target.GetComponent<Perretes.Networking.DogNetworkFighter>();
                if (targetNet != null && targetNet.IsServer && targetNet.IsSpawned)
                {
                    targetNet.ServerSendKnockbackToOwner(kb);
                    targetNet.ServerBroadcastCombatImpact(
                        gameObject,
                        hitPoint,
                        dmg,
                        kb,
                        isProjectile: false,
                        DogStatusType.None,
                        earFlightAccent,
                        showComicCallout: false);
                }
            }
        }

        public Vector3 ComputeHitboxWorldCenter(DogAbilitySO ability)
        {
            int facing = Movement != null ? Movement.CurrentFacingSign : 1;
            Vector3 local = ability.HitboxLocalOffset;
            return new Vector3(
                transform.position.x + local.z * facing,
                transform.position.y + local.y,
                transform.position.z + local.x
            );
        }

        private void OnDrawGizmosSelected()
        {
            if (!DrawHitboxGizmos) return;
            DogAbilitySO preview = currentAbility != null ? currentAbility : GetAbility(DogAbilitySlot.BasicAttack);
            if (preview == null || preview.EffectType == DogAbilityEffectType.SelfHeal ||
                preview.EffectType == DogAbilityEffectType.InstantSelfHeal ||
                preview.EffectType == DogAbilityEffectType.LobbedBomb ||
                preview.EffectType == DogAbilityEffectType.HealingFlag) return;

            Gizmos.color = currentPhase == CombatActionPhase.Active
                ? new Color(1f, 0.2f, 0.2f, 0.45f)
                : (currentPhase == CombatActionPhase.Startup
                    ? new Color(1f, 0.85f, 0.15f, 0.35f)
                    : new Color(0.2f, 0.85f, 1f, 0.22f));

            Vector3 center = ComputeHitboxWorldCenter(preview);
            Gizmos.DrawSphere(center, preview.HitboxRadius);
            Gizmos.DrawWireSphere(center, preview.HitboxRadius);
        }
    }
}
