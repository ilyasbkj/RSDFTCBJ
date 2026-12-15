using UnityEngine;

namespace Perretes.Combat
{
    /// <summary>
    /// Ficha modular completa de un perro luchador (nombre, color en HUD Smash, vida y sus 3 habilidades).
    /// Permite personalizar cualquier perro nuevo solo editando este asset en el Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "NuevoPerfilPerro", menuName = "Perretes/Combate/Perfil de Perro (DogFighterProfileSO)")]
    public class DogFighterProfileSO : ScriptableObject
    {
        [Header("Identidad en Combate y HUD")]
        public string FighterName = "Perrete";
        public Color PlayerAccentColor = new Color(0.92f, 0.25f, 0.28f, 1f);
        public Sprite Portrait;

        [Header("Estadisticas Base")]
        [Min(1f)] public float MaxHealth = 100f;
        [Tooltip("Resistencia al empuje (1 = normal, >1 = perro pesado como Bulldog, <1 = perro ligero como Chihuahua).")]
        [Range(0.4f, 2.5f)] public float KnockbackResistance = 1f;
        [Tooltip("Cooldown personalizado del mordisco basico (en segundos) solo para este perro. 0 = usa el Cooldown del asset BasicAttack.")]
        [Min(0f)] public float BasicAttackCooldownOverride = 0f;

        [Header("Kit de Habilidades (Modular)")]
        public DogAbilitySO BasicAttack;
        public DogAbilitySO SpecialAbility;
        public DogAbilitySO HealAbility;
    }
}
