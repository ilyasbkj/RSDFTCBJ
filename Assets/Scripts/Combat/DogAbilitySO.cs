using UnityEngine;

namespace Perretes.Combat
{
    public enum DogAbilitySlot
    {
        BasicAttack = 0,
        Special = 1,
        Heal = 2
    }

    public enum DogAbilityEffectType
    {
        MeleeHit,        // Golpe cuerpo a cuerpo en hitbox delante del perro (ej. Mordisco, Zarpazo)
        AreaEffect,      // Efecto en area alrededor o delante (ej. Leer libro + ladrido que duerme al rival)
        SelfHeal,        // Curacion sobre el propio perro (ej. Fumar cigarrillo)
        Projectile,      // Proyectil a distancia con variantes, apuntado direccional y soft-homing (ej. Escuadra/Cartabon/Regla)
        SelfInvisibility, // Invisibilidad temporal (ej. Nordin escondiendose tras su juguetito durante 5s)
        InstantSelfHeal, // Curacion al activar la habilidad, antes de su animacion
        LobbedBomb,
        HealingFlag,
        LootChestHeal,   // Abre un cofre delante de Nordin: la curacion y rareza dependen del combo en los ultimos 10s
        DirectorChalkboard,
        DirectorCalculator,
        EarFlapFlight,   // Vuelo de 10s aleteando con orejas grandes (Ilyas) + ondas expansivas de viento debajo
        PoopBackHeal     // Se cura quieto mientras dispara una caca cartoon hacia atras (poco dano, mucho empuje)
    }

    [System.Serializable]
    public struct DogProjectileVariant
    {
        public string VariantName;
        [Tooltip("Arrastra aqui tu modelo 3D o Prefab (ej. Escuadra, Cartabon, Regla).")]
        public GameObject ProjectilePrefab;
        [Min(1f)] public float Speed;
        [Tooltip("Angulo vertical extra inicial en grados (+ arriba, - abajo).")]
        public float BasePitchOffsetDeg;
        [Min(0f)] public float Gravity;
        [Tooltip("Velocidad maxima de giro en grados/seg del soft-homing (0 = sin aim-assist en vuelo).")]
        [Min(0f)] public float HomingTurnRateDeg;
        [Tooltip("Tiempo en segundos durante el cual el proyectil curva suavemente hacia el rival.")]
        [Min(0f)] public float HomingDuration;
        [Tooltip("Si es true, gira sobre si mismo como un disco/shuriken; si es false, apunta en la direccion de vuelo (como una regla).")]
        public bool SpinInFlight;
        public float SpinSpeedDeg;
        [Min(0f)] public float DamageOverride;
        public Vector2 KnockbackOverride;
        [Min(0.05f)] public float HitRadius;
        public Color TrailColor;
    }

    public enum DogStatusType
    {
        None = 0,
        Sleep = 1,   // Dormido: no puede moverse ni atacar durante StatusDuration
        Stun = 2     // Aturdido brevemente
    }

    public enum DogSocketSlot
    {
        None = 0,
        Mouth = 1,
        PropL = 2,
        PropR = 3,
        HeadTop = 4,
        Back = 5
    }

    /// <summary>
    /// Recurso modular de habilidad/ataque. Crea tantos como quieras desde
    /// Clic Derecho -> Create -> Perretes -> Combate -> Habilidad (DogAbilitySO)
    /// y arrastralos al perfil de cualquier perro sin escribir codigo.
    /// </summary>
    [CreateAssetMenu(fileName = "NuevaHabilidad", menuName = "Perretes/Combate/Habilidad (DogAbilitySO)")]
    public class DogAbilitySO : ScriptableObject
    {
        [Header("Identidad")]
        public string AbilityName = "Mordisco";
        [TextArea(2, 3)]
        public string Description = "Ataque rapido hacia adelante.";
        public Color UiBadgeColor = new Color(0.95f, 0.45f, 0.15f, 1f);

        [Header("Frame Data (Tiempos en segundos)")]
        [Tooltip("Anticipacion antes de aplicar el efecto o activar la hitbox.")]
        [Min(0f)] public float StartupDuration = 0.10f;
        [Tooltip("Ventana en la que la hitbox/efecto esta activa.")]
        [Min(0.02f)] public float ActiveDuration = 0.16f;
        [Tooltip("Recuperacion tras el golpe antes de volver a actuar.")]
        [Min(0f)] public float RecoveryDuration = 0.14f;
        [Tooltip("Tiempo de enfriamiento entre usos.")]
        [Min(0f)] public float Cooldown = 0.45f;
        [Tooltip("Bloquea el movimiento horizontal/salto del perro mientras ejecuta la habilidad.")]
        public bool LockMovement = true;
        [Min(0)] public int MaxCharges;
        [Min(0.1f)] public float ChargeRechargeSeconds = 20f;

        [Header("Tipo y Numeros de Combate")]
        public DogAbilityEffectType EffectType = DogAbilityEffectType.MeleeHit;
        [Min(0f)] public float Damage = 12f;
        [Tooltip("Daño del básico contra un rival quemado por este luchador. Cero usa el daño base.")]
        [Min(0f)] public float BasicDamageAgainstOwnBurn;
        [Min(0f)] public float HealAmount = 0f;
        [Tooltip("Empuje (X = horizontal en la direccion que miras, Y = elevacion vertical).")]
        public Vector2 KnockbackForce = new Vector2(4.5f, 2.2f);
        [Tooltip("Desplazamiento del centro de la hitbox respecto al perro (Z = delante, Y = altura).")]
        public Vector3 HitboxLocalOffset = new Vector3(0f, 0.45f, 0.72f);
        [Min(0.1f)] public float HitboxRadius = 0.65f;

        [Header("Proyectiles a Distancia (Solo si EffectType = Projectile)")]
        [Tooltip("Si es true, alterna en orden (Escuadra -> Cartabon -> Regla); si es false, elige al azar.")]
        public bool CycleProjectileVariants = true;
        [Tooltip("Punto local de salida respecto al perro (Z = delante, Y = altura).")]
        public Vector3 ProjectileSpawnLocalOffset = new Vector3(0f, 0.36f, 0.55f);
        [Tooltip("Cono maximo en grados para el ligero aim-assist inicial si el rival esta delante.")]
        [Range(0f, 45f)] public float AimAssistConeDegrees = 28f;
        [Tooltip("Cuanto inclina el disparo inicial hacia el rival dentro del cono (0 = manual puro, 0.55 = ayuda suave, 1 = directo).")]
        [Range(0f, 1f)] public float AimAssistInitialStrength = 0.55f;
        [Tooltip("Distancia maxima a la que el aim-assist detecta objetivos delante.")]
        [Min(1f)] public float AimAssistMaxRange = 11f;
        [Tooltip("Tiempo maximo de vida del proyectil antes de desaparecer.")]
        [Min(0.3f)] public float ProjectileLifetime = 2.6f;
        public DogProjectileVariant[] ProjectileVariants;

        [Header("Estado Alterado / Invisibilidad (Opcional)")]
        public DogStatusType InflictedStatus = DogStatusType.None;
        [Min(0f)] public float StatusDuration = 0f;
        [Tooltip("Duracion en segundos de la invisibilidad (solo si EffectType = SelfInvisibility).")]
        [Min(0f)] public float InvisibilityDuration = 5.0f;

        [Header("Animacion Manual, Procedural, Prop y Audio")]
        [Tooltip("Activalo para el ataque basico universal de Mordisco: anima cuello, cabeza y mandibula encima de caminar/correr/saltar para cualquier raza.")]
        public bool UseProceduralUniversalBite = false;
        [Tooltip("Activalo para la habilidad de Nordin: mira a camara, saca el plano Prop_JuguetitoEscondite delante de la cara y se vuelve invisible.")]
        public bool UseNordinToyHideAnimation = false;
        [Tooltip("Activalo para la habilidad Easter-Egg de Modelo_PruebaRig: T-Pose glitch de depuracion con pantallazo magenta y ejes 3D.")]
        public bool UseDebugGlitchAnimation = false;
        [Tooltip("Arrastra aqui tu AnimationClip manual (.anim). Si esta vacio, usa la animacion procedural o postura base.")]
        public AnimationClip Clip;
        [Tooltip("Si esta activo, los huesos que NO mueve el AnimationClip siguen haciendo la animacion procedural de caminar/correr/saltar (ideal para curarse en movimiento).")]
        public bool BlendClipWithLocomotion = false;
        [Range(0.02f, 0.3f)]
        public float BlendInTime = 0.07f;
        [Range(0.02f, 0.3f)]
        public float BlendOutTime = 0.10f;

        [HideInInspector]
        public string[] CachedClipBonePaths;

        [Tooltip("Socket de DogRig_v1 donde acoplar temporalmente un objeto (ej. Libro en PropL, Cigarro en Mouth).")]
        public DogSocketSlot PropSocket = DogSocketSlot.None;
        public GameObject PropPrefab;
        public AudioClip CastSound;
        public AudioClip HitSound;
        public GameObject ImpactVfxPrefab;

        public float TotalDuration => StartupDuration + ActiveDuration + RecoveryDuration;

#if UNITY_EDITOR
        private void OnValidate()
        {
            RefreshClipBonePaths();
        }

        public void RefreshClipBonePaths()
        {
            if (Clip == null)
            {
                CachedClipBonePaths = System.Array.Empty<string>();
                return;
            }

            var bindings = UnityEditor.AnimationUtility.GetCurveBindings(Clip);
            var uniquePaths = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].type == typeof(Transform) && !string.IsNullOrEmpty(bindings[i].path))
                {
                    uniquePaths.Add(bindings[i].path);
                }
            }

            var list = new System.Collections.Generic.List<string>(uniquePaths);
            list.Sort(System.StringComparer.Ordinal);
            CachedClipBonePaths = list.ToArray();
        }
#endif
    }
}
