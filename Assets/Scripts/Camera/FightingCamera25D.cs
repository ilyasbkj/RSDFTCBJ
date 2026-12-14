using System.Collections.Generic;
using Perretes.Core;
using UnityEngine;

namespace Perretes.CameraSystem
{
    /// <summary>
    /// Camara 2.5D de juego de lucha inspirada en Super Smash Bros., Street Fighter 6 y Tekken.
    ///
    /// - Rotacion lateral 100% FIJADA perpendicular al plano de combate (nunca orbita).
    /// - FOV estrecho cinematografico (~34 grados) para mantener volumen 3D sin deformar bordes.
    /// - Dos modos seleccionables en el Inspector:
    ///     1) DynamicFighter25D (Por defecto - Estilo Street Fighter / Smash):
    ///        Sigue el punto medio entre luchadores con suavizado, zona muerta vertical
    ///        (no marea en saltos cortos), zoom dinamico en Z cuando se separan y parada
    ///        exacta en los muros laterales del escenario (StageBounds25D).
    ///     2) FixedStageLock (Camara 100% Estatica de Arena):
    ///        Permanece clavada en el centro del ring encuadrando todo el escenario.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class FightingCamera25D : MonoBehaviour
    {
        public enum CameraFramingMode
        {
            DynamicFighter25D, // Estilo Street Fighter / Smash Bros (encuadre lateral fijo + seguimiento y bordes)
            FixedStageLock     // Estatica total viendo toda la pista de combate
        }

        [Header("Modo de Camara 2.5D")]
        public CameraFramingMode Mode = CameraFramingMode.DynamicFighter25D;
        public StageBounds25D StageBounds;
        [Tooltip("Lista de perros luchadores en pantalla (1, 2 o hasta 4 estilo Smash).")]
        public List<Transform> Targets = new List<Transform>();
        [Tooltip("Si esta activo, la camara anade sola a la lista cualquier perro con DogFighterMovement25D que aparezca en la escena.")]
        public bool AutoFindFighters = true;
        public float AutoFindInterval = 0.5f;
        private float autoFindTimer;

        [Header("Lente y Angulo Lateral Fijo")]
        [Range(20f, 55f)]
        public float FieldOfView = 34f;
        [Tooltip("Ligera inclinacion hacia abajo (en grados) tipica de SF6 / Tekken para ver el suelo 3D.")]
        [Range(0f, 15f)]
        public float PitchDownDegrees = 5.5f;
        [Tooltip("Altura base sobre los pies de los luchadores donde apunta el encuadre.")]
        public float FocusHeightOffset = 0.85f;

        [Header("Distancia y Zoom Dinamico (Eje -Z)")]
        [Tooltip("Garantiza que TODOS los perros (2 a 4) permanezcan siempre 100% visibles aunque esten en esquinas opuestas (arriba/abajo e izq/der).")]
        public bool AlwaysKeepAllFightersVisible = true;
        [Tooltip("Distancia Z cuando hay un solo luchador o estan cerca en cuerpo a cuerpo.")]
        public float MinDistance = 6.2f;
        [Tooltip("Distancia Z maxima al alejarse los luchadores o en modo FixedStageLock.")]
        public float MaxDistance = 42f;
        [Tooltip("Margen horizontal extra alrededor de los luchadores al calcular el zoom.")]
        public float HorizontalPadding = 2.6f;
        [Tooltip("Margen superior extra sobre la cabeza del perro mas alto.")]
        public float VerticalPaddingTop = 1.6f;
        [Tooltip("Margen inferior extra bajo los pies del perro mas bajo (deja sitio al HUD inferior Smash).")]
        public float VerticalPaddingBottom = 2.1f;
        [Tooltip("Tamano aproximado del cuerpo de un perro para no cortarle cabeza, hocico ni cola.")]
        public float FighterHalfWidth = 0.75f;
        public float FighterHeight = 1.15f;

        [Header("Suavizado y Zona Muerta Vertical (Estilo Smash / Street Fighter)")]
        [Tooltip("Zona muerta vertical: la camara no sube en saltos bajos hasta superar este umbral.")]
        public float VerticalDeadZone = 1.15f;
        public float HorizontalSmoothTime = 0.11f;
        public float VerticalSmoothTime = 0.14f;
        [Tooltip("Velocidad al alejarse (zoom out rapido para nunca perder a nadie).")]
        public float ZoomOutSmoothTime = 0.11f;
        [Tooltip("Velocidad al acercarse (zoom in suave cuando vuelven a juntarse).")]
        public float ZoomInSmoothTime = 0.24f;

        [Header("Posicion Fija (Modo FixedStageLock)")]
        public Vector3 FixedArenaOffset = new Vector3(0f, 1.85f, -10.5f);

        private Camera cam;
        private float velX;
        private float velY;
        private float velZ;
        private Vector3 baseSmoothPos;
        private bool basePosInitialized;

        // Shake direccional + Finish Zoom estilo Super Smash Bros. Ultimate (gobernados con unscaledDeltaTime)
        private float shakeRemaining;
        private float shakeTotalDuration = 0.15f;
        private float shakeAmplitude;
        private Vector2 shakeDir = Vector2.right;

        private float finishZoomRemaining;
        private float finishZoomTotal = 0.42f;
        private Vector3 finishZoomWorldFocus;
        private float finishZoomDutchDeg;
        private float currentDutchDeg;

        public void TriggerImpactShake(Vector2 hitDirection, float amplitude, float durationUnscaled = 0.16f)
        {
            shakeAmplitude = Mathf.Max(shakeAmplitude, amplitude);
            shakeTotalDuration = Mathf.Max(0.04f, durationUnscaled);
            shakeRemaining = Mathf.Max(shakeRemaining, durationUnscaled);
            shakeDir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : Vector2.right;
        }

        public void TriggerSpecialFinishZoom(Vector3 worldFocusPoint, float holdDurationUnscaled, float dutchAngleDeg = -3.2f)
        {
            finishZoomWorldFocus = worldFocusPoint;
            finishZoomTotal = Mathf.Max(0.10f, holdDurationUnscaled);
            finishZoomRemaining = finishZoomTotal;
            finishZoomDutchDeg = dutchAngleDeg;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            EnsureReferences();
        }

        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            EnsureReferences();
            SnapImmediately();
        }

        private void LateUpdate()
        {
            if (cam == null) cam = GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = FieldOfView;

            if (!Application.isPlaying)
            {
                transform.rotation = Quaternion.Euler(PitchDownDegrees, 0f, 0f);
                SnapImmediately();
                return;
            }

            float udt = Time.unscaledDeltaTime;

            if (AutoFindFighters)
            {
                autoFindTimer -= udt;
                if (autoFindTimer <= 0f)
                {
                    autoFindTimer = AutoFindInterval;
                    RefreshFightersFromScene();
                }
            }

            if (!basePosInitialized)
            {
                baseSmoothPos = transform.position;
                basePosInitialized = true;
            }

            Vector3 desiredPos = ComputeDesiredCameraPosition();
            float nextX = Mathf.SmoothDamp(baseSmoothPos.x, desiredPos.x, ref velX, HorizontalSmoothTime, Mathf.Infinity, udt);
            float nextY = Mathf.SmoothDamp(baseSmoothPos.y, desiredPos.y, ref velY, VerticalSmoothTime, Mathf.Infinity, udt);
            // Zoom out mas rapido que zoom in (estilo Super Smash Bros.) para que nunca se corte un perro en movimiento rapido
            float zoomSmooth = desiredPos.z < baseSmoothPos.z ? ZoomOutSmoothTime : ZoomInSmoothTime;
            float nextZ = Mathf.SmoothDamp(baseSmoothPos.z, desiredPos.z, ref velZ, zoomSmooth, Mathf.Infinity, udt);
            baseSmoothPos = new Vector3(nextX, nextY, nextZ);

            Vector3 finalPos = baseSmoothPos;
            float targetDutch = 0f;

            // 1. Macro Override de Special Zoom / Finish Zoom
            if (finishZoomRemaining > 0f)
            {
                finishZoomRemaining -= udt;
                float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;
                Vector3 zoomTarget = new Vector3(
                    finishZoomWorldFocus.x,
                    finishZoomWorldFocus.y + 0.18f,
                    planeZ - 4.55f
                );
                float t = Mathf.Clamp01(finishZoomRemaining / finishZoomTotal);
                float blend = t > 0.25f ? 0.88f : (t / 0.25f) * 0.88f;
                finalPos = Vector3.Lerp(baseSmoothPos, zoomTarget, blend);
                targetDutch = finishZoomDutchDeg * blend;
            }

            currentDutchDeg = Mathf.Lerp(currentDutchDeg, targetDutch, udt * 24f);
            transform.rotation = Quaternion.Euler(PitchDownDegrees, 0f, currentDutchDeg);

            // 2. Sacudida direccional de impacto (en tiempo unscaled para funcionar durante Hitlag!)
            if (shakeRemaining > 0f)
            {
                shakeRemaining -= udt;
                float decay = Mathf.Clamp01(shakeRemaining / shakeTotalDuration);
                float osc = Mathf.Sin(Time.unscaledTime * 92f);
                Vector2 perp = new Vector2(-shakeDir.y, shakeDir.x) * (Mathf.Cos(Time.unscaledTime * 67f) * 0.35f);
                Vector2 offset2D = (shakeDir * osc + perp) * (shakeAmplitude * decay);
                finalPos += new Vector3(offset2D.x, offset2D.y, 0f);
            }

            transform.position = finalPos;
        }

        public void SnapImmediately()
        {
            if (cam == null) cam = GetComponent<Camera>();
            EnsureReferences();
            cam.orthographic = false;
            cam.fieldOfView = FieldOfView;
            transform.rotation = Quaternion.Euler(PitchDownDegrees, 0f, 0f);
            baseSmoothPos = ComputeDesiredCameraPosition();
            transform.position = baseSmoothPos;
            basePosInitialized = true;
            velX = velY = velZ = 0f;
        }

        private void RefreshFightersFromScene()
        {
            var fighters = FindObjectsByType<Perretes.Movement.DogFighterMovement25D>(FindObjectsSortMode.None);
            for (int i = 0; i < fighters.Length; i++)
            {
                Transform t = fighters[i].transform;
                if (!Targets.Contains(t))
                {
                    Targets.Add(t);
                }
            }
        }

        private void EnsureReferences()
        {
            if (AutoFindFighters && Application.isPlaying)
            {
                RefreshFightersFromScene();
            }
            if (StageBounds == null)
            {
                StageBounds = FindFirstObjectByType<StageBounds25D>();
            }
            Targets.RemoveAll(t => t == null);
        }

        private Vector3 ComputeDesiredCameraPosition()
        {
            float planeZ = StageBounds != null ? StageBounds.FightPlaneZ : 0f;

            if (Mode == CameraFramingMode.FixedStageLock || Targets == null || Targets.Count == 0)
            {
                return new Vector3(
                    FixedArenaOffset.x,
                    FixedArenaOffset.y,
                    planeZ + FixedArenaOffset.z
                );
            }

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            // Primero encuadrar SOLO a los perros vivos (asi cuando alguien muere y sale volando,
            // la camara se queda enfocando limpiamente el combate restante para el espectador!)
            int aliveCount = 0;
            for (int i = 0; i < Targets.Count; i++)
            {
                Transform t = Targets[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var hp = t.GetComponent<Perretes.Combat.DogHealthAndStatus>();
                if (hp != null && hp.IsKO) continue;

                aliveCount++;
                Vector3 p = t.position;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }

            if (aliveCount == 0)
            {
                return new Vector3(FixedArenaOffset.x, FixedArenaOffset.y, planeZ + FixedArenaOffset.z);
            }

            // Caja envolvente 2D que incluye el cuerpo completo de todos los perros + margenes de seguridad (arriba, abajo, lados)
            float boxMinX = minX - FighterHalfWidth - HorizontalPadding;
            float boxMaxX = maxX + FighterHalfWidth + HorizontalPadding;
            float boxMinY = minY - VerticalPaddingBottom;
            float boxMaxY = maxY + FighterHeight + VerticalPaddingTop;

            float midX = (boxMinX + boxMaxX) * 0.5f;
            float spreadX = Mathf.Max(0.1f, boxMaxX - boxMinX);
            float spreadY = Mathf.Max(0.1f, boxMaxY - boxMinY);

            // Centro vertical inteligente:
            // - Si todos estan cerca del suelo, mantiene estabilidad estilo Street Fighter.
            // - Si hay diferencia de altura (ej. plataforma alta vs suelo), centra entre ambos para no cortar a ninguno!
            float verticalSpanRaw = maxY - minY;
            float trackedHeight;
            if (verticalSpanRaw > VerticalDeadZone * 0.5f || maxY > VerticalDeadZone || minY < -0.5f)
            {
                trackedHeight = (boxMinY + boxMaxY) * 0.5f;
            }
            else
            {
                trackedHeight = minY + FocusHeightOffset;
            }

            // Calcular distancia Z necesaria para que quepan TODOS los perros tanto en ANCHO como en ALTO!
            float aspect = cam != null && cam.aspect > 0.01f ? cam.aspect : (16f / 9f);
            float halfVertFovRad = Mathf.Deg2Rad * (FieldOfView * 0.5f);
            float tanHalfVertFov = Mathf.Tan(halfVertFovRad);
            float tanHalfHorizFov = tanHalfVertFov * aspect;
            float cosPitch = Mathf.Max(0.5f, Mathf.Cos(PitchDownDegrees * Mathf.Deg2Rad));

            float requiredDistX = (spreadX * 0.5f) / Mathf.Max(0.1f, tanHalfHorizFov);
            float requiredDistY = (spreadY * 0.5f) / Mathf.Max(0.1f, tanHalfVertFov * cosPitch);
            float requiredDist = Mathf.Max(MinDistance, requiredDistX, requiredDistY);

            // Si AlwaysKeepAllFightersVisible esta activo, nunca recortamos la distancia si hace falta abrir mas el plano
            float effectiveMax = AlwaysKeepAllFightersVisible ? Mathf.Max(MaxDistance, requiredDist) : MaxDistance;
            float distance = Mathf.Clamp(requiredDist, MinDistance, effectiveMax);

            // Clamping contra los bordes del escenario SOLO si sigue manteniendo a todos los perros 100% visibles
            if (StageBounds != null && StageBounds.EnforceSideWalls)
            {
                float halfVisibleWidth = distance * tanHalfHorizFov;
                float stageWidth = StageBounds.RightWallX - StageBounds.LeftWallX;
                float clampedMidX = midX;

                if (halfVisibleWidth * 2f >= stageWidth)
                {
                    clampedMidX = (StageBounds.LeftWallX + StageBounds.RightWallX) * 0.5f;
                }
                else
                {
                    clampedMidX = Mathf.Clamp(
                        midX,
                        StageBounds.LeftWallX + halfVisibleWidth,
                        StageBounds.RightWallX - halfVisibleWidth
                    );
                }

                // Verificar que clampear no empuja a ningun perro cerca/fuera del borde
                bool keepsAllInside = (boxMinX >= clampedMidX - halfVisibleWidth) && (boxMaxX <= clampedMidX + halfVisibleWidth);
                if (!AlwaysKeepAllFightersVisible || keepsAllInside)
                {
                    midX = clampedMidX;
                }
            }

            // Compensar verticalmente la ligera inclinacion PitchDownDegrees para centrar exactamente en trackedHeight
            float pitchOffsetY = Mathf.Tan(PitchDownDegrees * Mathf.Deg2Rad) * distance;
            float camY = trackedHeight + pitchOffsetY;

            return new Vector3(midX, camY, planeZ - distance);
        }
    }
}
