using UnityEngine;

namespace Perretes.Core
{
    /// <summary>
    /// Define el plano de combate 2.5D (Z fijo) y los limites laterales y verticales
    /// del escenario, combinando muros laterales estilo Street Fighter / Tekken con
    /// limites visuales de camara estilo Super Smash Bros.
    /// </summary>
    public class StageBounds25D : MonoBehaviour
    {
        [Header("Plano 2.5D")]
        [Tooltip("Coordenada Z fija donde pelean todos los perros.")]
        public float FightPlaneZ = 0f;

        [Header("Muros Laterales del Ring (Estilo Street Fighter / Tekken)")]
        [Tooltip("Si esta activo, los luchadores no pueden salirse de LeftWallX..RightWallX.")]
        public bool EnforceSideWalls = true;
        public float LeftWallX = -8.5f;
        public float RightWallX = 8.5f;

        [Header("Zona de KO / Blast Zone opcional (Estilo Smash Bros)")]
        public float BlastZoneBottomY = -6f;
        public float CeilingY = 10f;

        public float ClampFighterX(float x, float halfWidth = 0.35f)
        {
            if (!EnforceSideWalls)
            {
                return x;
            }
            return Mathf.Clamp(x, LeftWallX + halfWidth, RightWallX - halfWidth);
        }

        private void OnDrawGizmos()
        {
            // Dibujar los limites del plano 2.5D en el Scene View
            Gizmos.color = new Color(0.22f, 0.74f, 0.97f, 0.85f);
            Vector3 bottomLeft = new Vector3(LeftWallX, 0f, FightPlaneZ);
            Vector3 bottomRight = new Vector3(RightWallX, 0f, FightPlaneZ);
            Vector3 topLeft = new Vector3(LeftWallX, 4.5f, FightPlaneZ);
            Vector3 topRight = new Vector3(RightWallX, 4.5f, FightPlaneZ);

            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomLeft, topLeft);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topLeft, topRight);
        }
    }
}
