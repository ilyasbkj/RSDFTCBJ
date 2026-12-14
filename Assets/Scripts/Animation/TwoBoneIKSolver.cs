using UnityEngine;

namespace Perretes.AnimationSystem
{
    /// <summary>
    /// Solver analitico exacto de Two-Bone IK independiente de los ejes locales del FBX.
    /// Calcula la posicion geometrica exacta de la articulacion intermedia (codo o rodilla)
    /// en el semiplano definido por el Pole Vector para evitar hiperextensiones o giros raros.
    /// </summary>
    public static class TwoBoneIKSolver
    {
        public static void Solve(
            Transform rootBone,
            Transform midBone,
            Transform tipBone,
            Vector3 targetWorldPos,
            Vector3 poleWorldDir,
            float weight = 1f,
            float softReachRatio = 0.995f)
        {
            if (rootBone == null || midBone == null || tipBone == null || weight <= 0.0001f)
            {
                return;
            }

            Quaternion origRootRot = rootBone.rotation;
            Quaternion origMidRot = midBone.rotation;

            Vector3 a = rootBone.position;
            Vector3 b = midBone.position;
            Vector3 c = tipBone.position;

            float lenAB = Vector3.Distance(a, b);
            float lenBC = Vector3.Distance(b, c);
            if (lenAB < 1e-4f || lenBC < 1e-4f)
            {
                return;
            }

            Vector3 at = targetWorldPos - a;
            float rawDist = at.magnitude;
            if (rawDist < 1e-5f)
            {
                return;
            }

            float minReach = Mathf.Abs(lenAB - lenBC) + 0.004f;
            float maxReach = (lenAB + lenBC) * softReachRatio;

            // Soft-IK: suaviza exponencialmente el ultimo 6% antes de la extension total
            // para eliminar el tipico "golpe / pop" de rodilla en zancadas largas.
            float softStart = maxReach * 0.93f;
            float d = rawDist;
            if (d > softStart)
            {
                float over = d - softStart;
                float margin = Mathf.Max(0.001f, maxReach - softStart);
                d = softStart + margin * (1f - Mathf.Exp(-over / margin));
            }
            d = Mathf.Clamp(d, minReach, maxReach);

            Vector3 u = at / rawDist;
            Vector3 clampedTarget = a + u * d;

            // Proyectar direccion de rodilla/codo (Pole) perpendicularmente a la linea hombro->pata
            Vector3 polePerp = poleWorldDir - Vector3.Dot(poleWorldDir, u) * u;
            if (polePerp.sqrMagnitude < 1e-6f)
            {
                // Fallback seguro si el pole fuera colineal
                Vector3 currentBend = (b - a) - Vector3.Dot(b - a, u) * u;
                polePerp = currentBend.sqrMagnitude > 1e-6f ? currentBend : Vector3.forward;
            }
            Vector3 nBend = polePerp.normalized;

            // Geometria exacta de interseccion de circunferencias (Ley del Coseno constructiva)
            float x = (lenAB * lenAB - lenBC * lenBC + d * d) / (2f * d);
            float hSq = Mathf.Max(0f, lenAB * lenAB - x * x);
            float h = Mathf.Sqrt(hSq);

            Vector3 desiredMidPos = a + u * x + nBend * h;

            // 1. Rotar hueso superior (Hombro / Cadera) para llevar el codo/rodilla a desiredMidPos
            Vector3 curAB = b - a;
            Vector3 newAB = desiredMidPos - a;
            if (curAB.sqrMagnitude > 1e-8f && newAB.sqrMagnitude > 1e-8f)
            {
                Quaternion deltaRoot = Quaternion.FromToRotation(curAB, newAB);
                rootBone.rotation = deltaRoot * rootBone.rotation;
            }

            // 2. Rotar hueso intermedio (Antebrazo / Tibia) para llevar el tobillo/muneca a clampedTarget
            Vector3 bNow = midBone.position;
            Vector3 curBC = tipBone.position - bNow;
            Vector3 newBC = clampedTarget - bNow;
            if (curBC.sqrMagnitude > 1e-8f && newBC.sqrMagnitude > 1e-8f)
            {
                Quaternion deltaMid = Quaternion.FromToRotation(curBC, newBC);
                midBone.rotation = deltaMid * midBone.rotation;
            }

            // Mezcla opcional si LocomotionWeight < 1 (para transiciones suaves a habilidades)
            if (weight < 0.999f)
            {
                rootBone.rotation = Quaternion.Slerp(origRootRot, rootBone.rotation, weight);
                midBone.rotation = Quaternion.Slerp(origMidRot, midBone.rotation, weight);
            }
        }
    }
}
