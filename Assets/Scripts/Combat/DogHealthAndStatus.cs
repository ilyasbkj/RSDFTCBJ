using System;
using Perretes.Movement;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>
    /// Componente universal de Vida, Dano, Curacion, Knockback y Estados Alterados (Dormido/Aturdido).
    /// Funciona tanto para jugadores humanos (P1..P4) como para Maniquies de entrenamiento.
    /// </summary>
    [DisallowMultipleComponent]
    public class DogHealthAndStatus : MonoBehaviour
    {
        [Header("Identificacion en Partida (Estilo Smash Bros, 1 a 4)")]
        [Range(1, 4)]
        public int PlayerSlotIndex = 1;
        public DogFighterProfileSO Profile;
        [Tooltip("Opcional: sobrescribe el nombre mostrado si no hay Profile asignado.")]
        public string FallbackFighterName = "Perrete";
        public Color FallbackAccentColor = new Color(0.92f, 0.25f, 0.28f, 1f);

        [Header("Modo Maniqui de Pruebas")]
        [Tooltip("Si esta activo, se etiqueta como MANIQUI en el HUD y recupera vida tras unos segundos sin recibir golpes.")]
        public bool IsTrainingDummy = false;
        [Tooltip("Segundos sin recibir dano antes de que el maniqui regenere vida automaticamente (0 = desactivado).")]
        public float DummyAutoResetDelay = 4.5f;
        [Tooltip("Segundos tras quedar en 0 HP antes de reiniciar la vida del maniqui.")]
        public float DummyKORespawnDelay = 1.6f;

        [Header("Estado en Vivo (Solo Lectura)")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;
        [SerializeField] private DogStatusType activeStatus = DogStatusType.None;
        [SerializeField] private float statusRemainingTime;
        [SerializeField] private float invisibilityRemainingTime;
        [SerializeField] private bool isKO;

        private DogFighterMovement25D movement;
        private DogRigBinder rigBinder;
        private float timeSinceLastHit;
        private float koTimer;
        private int burnTicks;
        private float burnDamagePerTick;
        private double nextBurnTick;
        private GameObject burnAttacker;
        private VFX.DogBurnFlames burnFlames;
        private bool isBurning;
        private double abilityLockUntil;
        private double directorRunBoostUntil;

        // Eventos para el HUD estilo Smash Bros y efectos visuales
        public static event Action<DogHealthAndStatus, GameObject, float> OnAnyFighterDamaged;
        public static event Action<DogHealthAndStatus, GameObject, float, bool> OnAnyFighterDamagedDetailed;
        public event Action<DogHealthAndStatus> OnHealthChanged;
        public event Action<DogHealthAndStatus, float> OnDamaged;
        public event Action<DogHealthAndStatus, float> OnHealed;
        public event Action<DogHealthAndStatus, DogStatusType, float> OnStatusChanged;
        public event Action<DogHealthAndStatus, bool, float> OnInvisibilityChanged;
        public event Action<DogHealthAndStatus> OnKO;
        public event Action<DogHealthAndStatus, bool> OnBurnChanged;

        public string DisplayName => Profile != null && !string.IsNullOrWhiteSpace(Profile.FighterName)
            ? Profile.FighterName
            : FallbackFighterName;

        public Color AccentColor => Profile != null ? Profile.PlayerAccentColor : FallbackAccentColor;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
        public DogStatusType ActiveStatus => activeStatus;
        public float StatusRemainingTime => statusRemainingTime;
        public bool IsInvisible => invisibilityRemainingTime > 0f && !isKO;
        public float InvisibilityRemainingTime => invisibilityRemainingTime;
        public bool IsKO => isKO;
        public bool IsBurning => isBurning && !isKO;
        public float AbilityLockRemaining => isKO ? 0f : Mathf.Max(0f, (float)(abilityLockUntil - Time.timeAsDouble));
        public bool AreAbilitiesLocked => AbilityLockRemaining > 0f;
        public float GroundSpeedMultiplier => !isKO && Time.timeAsDouble < directorRunBoostUntil ? 1.15f : 1f;

        internal void ApplyAbilityLock(float duration)
        {
            if (!isKO) abilityLockUntil = System.Math.Max(abilityLockUntil, Time.timeAsDouble + duration);
        }

        internal void ApplyDirectorRunBoost(float duration)
        {
            if (!isKO) directorRunBoostUntil = System.Math.Max(directorRunBoostUntil, Time.timeAsDouble + duration);
        }

        private void ClearDirectorEffects()
        {
            abilityLockUntil = 0;
            directorRunBoostUntil = 0;
        }
        internal bool IsBurningFrom(GameObject attacker) => IsBurning && attacker != null && burnAttacker == attacker;
        public bool IsIncapacitated => isKO || activeStatus == DogStatusType.Sleep || activeStatus == DogStatusType.Stun;
        public Vector2 LastKnockbackDir { get; private set; } = new Vector2(1f, 0.65f);
        public bool LastHitWasBasicBite { get; private set; }
        public GameObject LastAttacker { get; private set; }

        public void SetLastKnockbackDir(Vector2 dir)
        {
            if (dir.sqrMagnitude > 0.001f) LastKnockbackDir = dir.normalized;
        }

        private void Awake()
        {
            movement = GetComponent<DogFighterMovement25D>();
            rigBinder = GetComponentInChildren<DogRigBinder>();
            InitializeStats();
        }

        public void InitializeStats()
        {
            maxHealth = Profile != null ? Mathf.Max(1f, Profile.MaxHealth) : 100f;
            currentHealth = maxHealth;
            activeStatus = DogStatusType.None;
            statusRemainingTime = 0f;
            invisibilityRemainingTime = 0f;
            isKO = false;
            ClearBurn();
            ClearDirectorEffects();
            OnHealthChanged?.Invoke(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Temporizador de estados alterados (Dormido / Aturdido)
            if (activeStatus != DogStatusType.None)
            {
                statusRemainingTime -= dt;
                if (statusRemainingTime <= 0f)
                {
                    ClearStatus();
                }
            }

            // Temporizador de invisibilidad (ej. Nordin 5s)
            if (invisibilityRemainingTime > 0f)
            {
                invisibilityRemainingTime -= dt;
                if (invisibilityRemainingTime <= 0f)
                {
                    invisibilityRemainingTime = 0f;
                    OnInvisibilityChanged?.Invoke(this, false, 0f);
                }
            }

            UpdateBurn();

            // Logica comoda del Maniqui de entrenamiento
            if (IsTrainingDummy)
            {
                if (isKO)
                {
                    koTimer -= dt;
                    if (koTimer <= 0f)
                    {
                        ResetFullHealth();
                    }
                }
                else if (DummyAutoResetDelay > 0f && currentHealth < maxHealth)
                {
                    timeSinceLastHit += dt;
                    if (timeSinceLastHit >= DummyAutoResetDelay)
                    {
                        ResetFullHealth();
                    }
                }
            }
        }

        public void TakeDamage(float amount, Vector2 knockbackWorld, GameObject attacker = null, bool isBasicBite = false)
        {
            ApplyDamage(amount, knockbackWorld, attacker, isPeriodic: false, isBasicBite: isBasicBite);
        }

        private void ApplyDamage(float amount, Vector2 knockbackWorld, GameObject attacker, bool isPeriodic, bool isBasicBite = false)
        {
            if (isKO || amount < 0f) return;

            timeSinceLastHit = 0f;
            if (!isPeriodic)
            {
                LastHitWasBasicBite = isBasicBite;
                LastAttacker = attacker;
            }

            // Recibir un golpe fuerte despierta al perro si estaba dormido (clasico de Smash / RPG)
            if (!isPeriodic && activeStatus == DogStatusType.Sleep && amount > 0.1f)
            {
                ClearStatus();
            }

            currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);

            if (knockbackWorld.sqrMagnitude > 0.001f)
            {
                Vector2 knDir = knockbackWorld.normalized;
                knDir.y = Mathf.Clamp(Mathf.Abs(knDir.y) < 0.35f ? 0.62f : knDir.y, 0.35f, 0.92f);
                LastKnockbackDir = knDir.normalized;
            }
            else if (!isPeriodic && attacker != null)
            {
                float sx = transform.position.x >= attacker.transform.position.x ? 1f : -1f;
                LastKnockbackDir = new Vector2(sx * 0.80f, 0.60f).normalized;
            }

            if (movement != null && knockbackWorld.sqrMagnitude > 0.001f)
            {
                float resist = Profile != null ? Mathf.Max(0.4f, Profile.KnockbackResistance) : 1f;
                movement.ApplyExternalImpulse(knockbackWorld / resist);
            }

            bool justKO = false;
            if (currentHealth <= 0f)
            {
                isKO = true;
                justKO = true;
                ClearBurn();
                ClearDirectorEffects();
                if (invisibilityRemainingTime > 0f)
                {
                    invisibilityRemainingTime = 0f;
                    OnInvisibilityChanged?.Invoke(this, false, 0f);
                }
                koTimer = DummyKORespawnDelay;
            }

            OnDamaged?.Invoke(this, amount);
            if (!isPeriodic)
            {
                OnAnyFighterDamaged?.Invoke(this, attacker, amount);
                OnAnyFighterDamagedDetailed?.Invoke(this, attacker, amount, isBasicBite);
            }
            OnHealthChanged?.Invoke(this);

            if (justKO)
            {
                OnKO?.Invoke(this);
                Perretes.Audio.PerretesAudioManager.Instance?.PlayKO();
            }
        }

        public void ApplyBurn(int seconds, float damagePerSecond, GameObject attacker)
        {
            if (isKO || seconds <= 0 || damagePerSecond <= 0f) return;
            // A new burn refreshes the same effect instead of stacking several timers.
            burnTicks = seconds;
            burnDamagePerTick = damagePerSecond;
            burnAttacker = attacker;
            nextBurnTick = Time.timeAsDouble + 1.0;
            SetBurning(true);
        }

        private void UpdateBurn()
        {
            while (burnTicks > 0 && !isKO && Time.timeAsDouble >= nextBurnTick)
            {
                burnTicks--;
                nextBurnTick += 1.0;
                ApplyDamage(burnDamagePerTick, Vector2.zero, burnAttacker, isPeriodic: true);
                if (burnTicks == 0) ClearBurn();
            }
        }

        private void ClearBurn()
        {
            burnTicks = 0;
            burnAttacker = null;
            SetBurning(false);
        }

        internal void SyncBurnFromServer(bool active) => SetBurning(active && !isKO);

        private void SetBurning(bool active)
        {
            if (isBurning == active) return;
            isBurning = active;
            if (active)
            {
                burnFlames = VFX.DogBurnFlames.Create(this);
            }
            else if (burnFlames != null)
            {
                burnFlames.gameObject.SetActive(false);
                Destroy(burnFlames.gameObject);
                burnFlames = null;
            }
            OnBurnChanged?.Invoke(this, active);
        }

        public void Heal(float amount)
        {
            if (isKO || amount <= 0f) return;

            float before = currentHealth;
            currentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
            float actualHealed = currentHealth - before;

            if (actualHealed > 0.001f)
            {
                OnHealed?.Invoke(this, actualHealed);
                OnHealthChanged?.Invoke(this);
            }
        }

        public void ApplyStatus(DogStatusType status, float duration)
        {
            if (isKO || status == DogStatusType.None || duration <= 0f) return;

            activeStatus = status;
            statusRemainingTime = Mathf.Max(statusRemainingTime, duration);
            timeSinceLastHit = 0f;
            OnStatusChanged?.Invoke(this, activeStatus, statusRemainingTime);
        }

        public void ClearStatus()
        {
            if (activeStatus == DogStatusType.None) return;
            activeStatus = DogStatusType.None;
            statusRemainingTime = 0f;
            OnStatusChanged?.Invoke(this, DogStatusType.None, 0f);
        }

        public void ApplyInvisibility(float duration)
        {
            if (isKO || duration <= 0f) return;
            invisibilityRemainingTime = Mathf.Max(invisibilityRemainingTime, duration);
            OnInvisibilityChanged?.Invoke(this, true, invisibilityRemainingTime);
        }

        public void SyncInvisibilityFromServer(float remainingTime)
        {
            bool wasInv = invisibilityRemainingTime > 0f;
            invisibilityRemainingTime = Mathf.Max(0f, remainingTime);
            bool nowInv = invisibilityRemainingTime > 0f;
            if (wasInv != nowInv || nowInv)
            {
                OnInvisibilityChanged?.Invoke(this, nowInv, invisibilityRemainingTime);
            }
        }

        public void ResetFullHealth()
        {
            isKO = false;
            currentHealth = maxHealth;
            if (invisibilityRemainingTime > 0f)
            {
                invisibilityRemainingTime = 0f;
                OnInvisibilityChanged?.Invoke(this, false, 0f);
            }
            ClearStatus();
            ClearBurn();
            ClearDirectorEffects();
            OnHealthChanged?.Invoke(this);
        }

        /// <summary>Sincroniza vida y estado recibidos desde el Host/Servidor en modo Online.</summary>
        public void ApplyNetworkStateFromServer(float newHealth, float newMaxHealth, DogStatusType newStatus, float newStatusTime, bool newKO)
        {
            bool wasKO = isKO;
            bool tookDamage = newHealth < currentHealth - 0.01f;
            bool gotHealed = newHealth > currentHealth + 0.01f;
            float delta = Mathf.Abs(newHealth - currentHealth);

            maxHealth = Mathf.Max(1f, newMaxHealth);
            currentHealth = Mathf.Clamp(newHealth, 0f, maxHealth);
            activeStatus = newStatus;
            statusRemainingTime = newStatusTime;
            isKO = newKO;
            if (newKO)
            {
                ClearBurn();
                ClearDirectorEffects();
            }

            if (tookDamage) OnDamaged?.Invoke(this, delta);
            else if (gotHealed) OnHealed?.Invoke(this, delta);
            OnHealthChanged?.Invoke(this);
            OnStatusChanged?.Invoke(this, activeStatus, statusRemainingTime);

            if (!wasKO && isKO)
            {
                OnKO?.Invoke(this);
                if (Perretes.Audio.PerretesAudioManager.Instance != null)
                    Perretes.Audio.PerretesAudioManager.Instance.PlayKO();
            }
        }

        public Transform GetSocketTransform(DogSocketSlot slot)
        {
            if (rigBinder == null) rigBinder = GetComponentInChildren<DogRigBinder>();
            if (rigBinder == null) return transform;

            switch (slot)
            {
                case DogSocketSlot.Mouth: return rigBinder.SocketMouth != null ? rigBinder.SocketMouth : rigBinder.Head;
                case DogSocketSlot.PropL: return rigBinder.SocketPropL != null ? rigBinder.SocketPropL : rigBinder.FrontLegL.Paw;
                case DogSocketSlot.PropR: return rigBinder.SocketPropR != null ? rigBinder.SocketPropR : rigBinder.FrontLegR.Paw;
                case DogSocketSlot.HeadTop: return rigBinder.SocketHeadTop != null ? rigBinder.SocketHeadTop : rigBinder.Head;
                case DogSocketSlot.Back: return rigBinder.SocketBack != null ? rigBinder.SocketBack : rigBinder.Spine02;
                default: return transform;
            }
        }
    }
}
