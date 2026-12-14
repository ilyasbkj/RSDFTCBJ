using Perretes.AnimationSystem;
using Perretes.Combat;
using Perretes.Movement;
using Perretes.Rigging;
using Perretes.VFX;
using UnityEngine;

namespace Perretes.Setup
{
    /// <summary>
    /// Component unico para dar a un modelo compatible DogRig_v1 los modulos
    /// basicos de luchador usados por los perros de Perretes.
    ///
    /// Anadir este componente desde el Inspector tambien anade automaticamente
    /// sus dependencias gracias a RequireComponent.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(DogRigBinder))]
    [RequireComponent(typeof(DogFighterMovement25D))]
    [RequireComponent(typeof(DogProceduralAnimator25D))]
    [RequireComponent(typeof(DogHealthAndStatus))]
    [RequireComponent(typeof(DogCombatController))]
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(DogSmokeEffectController))]
    [RequireComponent(typeof(DogSmashVisualAgent))]
    public sealed class DogFighterSetup : MonoBehaviour
    {
        private void Reset()
        {
            ConfigureRigAndAnimator();
        }

        private void Awake()
        {
            ConfigureRigAndAnimator();
        }

        [ContextMenu("Perretes/Validar luchador y rig")]
        public void ValidateFighter()
        {
            DogRigBinder rig = GetComponentInChildren<DogRigBinder>(true);
            if (rig == null)
            {
                Debug.LogError("[DogFighterSetup] No se encontro DogRigBinder.", this);
                return;
            }

            rig.AutoBind();
            if (rig.ValidateRig(out var missingBones))
            {
                Debug.Log("[DogFighterSetup] Rig DogRig_v1 valido.", this);
                return;
            }

            Debug.LogError(
                "[DogFighterSetup] El modelo no cumple DogRig_v1. Faltan: " +
                string.Join(", ", missingBones),
                this);
        }

        private void ConfigureRigAndAnimator()
        {
            DogRigBinder rig = GetComponent<DogRigBinder>();
            if (rig == null)
                rig = GetComponentInChildren<DogRigBinder>(true);

            if (rig != null)
                rig.AutoBind();

            DogProceduralAnimator25D proceduralAnimator =
                GetComponent<DogProceduralAnimator25D>();
            if (proceduralAnimator != null)
                proceduralAnimator.InitializeIfNeeded();
        }
    }
}