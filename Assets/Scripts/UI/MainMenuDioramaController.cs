using UnityEngine;

namespace Perretes.UI
{
    /// <summary>
    /// Da vida al escenario 3D del Menu Principal ("Rachidia Street Dog Fights Torre Curis Battle Jumpers"):
    ///   - Transiciones suaves de camara cinematografica entre Inicio (Saloon + Letrero), Selector 1P/2P y Ajustes.
    ///   - Ligera respiracion organica de camara estilo Street Fighter 6 / Hi-Fi Rush.
    ///   - Balanceo suave del tablon colgante "TORRE CURIS BATTLE JUMPERS", giro del molino y parpadeo calido de faroles.
    /// </summary>
    public class MainMenuDioramaController : MonoBehaviour
    {
        public enum CameraFocusMode
        {
            HomeSaloon = 0,
            CharacterSelect = 1,
            SettingsCorner = 2
        }

        [Header("Camara y Vistas del Diorama")]
        public Camera TargetCamera;
        public Vector3 HomeCamPos = new Vector3(-0.95f, 1.85f, -7.45f);
        public Vector3 HomeCamEuler = new Vector3(-3.2f, 8.5f, 0f);

        public Vector3 CssCamPos = new Vector3(0.0f, 1.24f, -4.35f);
        public Vector3 CssCamEuler = new Vector3(5.0f, 0.0f, 0f);

        public Vector3 SettingsCamPos = new Vector3(0.45f, 1.55f, -6.20f);
        public Vector3 SettingsCamEuler = new Vector3(1.5f, -5.5f, 0f);

        [Header("Elementos Animados del Escenario")]
        public Transform HangingSubSign;
        public Transform WindmillRotor;
        public Light[] WarmLanternLights;

        private CameraFocusMode currentFocus = CameraFocusMode.HomeSaloon;
        private Vector3 camVelocity;
        private float[] lanternBaseIntensities;

        private void Awake()
        {
            if (TargetCamera == null) TargetCamera = Camera.main;
            if (WarmLanternLights != null && WarmLanternLights.Length > 0)
            {
                lanternBaseIntensities = new float[WarmLanternLights.Length];
                for (int i = 0; i < WarmLanternLights.Length; i++)
                {
                    lanternBaseIntensities[i] = WarmLanternLights[i] != null ? WarmLanternLights[i].intensity : 3f;
                }
            }
        }

        public void SetCameraFocus(CameraFocusMode mode, bool immediate = false)
        {
            currentFocus = mode;
            if (immediate && TargetCamera != null)
            {
                GetTargetPose(mode, out Vector3 p, out Quaternion r);
                TargetCamera.transform.position = p;
                TargetCamera.transform.rotation = r;
                camVelocity = Vector3.zero;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            // 1. Transicion cinematografica suave + respiracion sutil de camara
            if (TargetCamera != null)
            {
                GetTargetPose(currentFocus, out Vector3 desiredPos, out Quaternion desiredRot);

                float swayX = Mathf.Sin(t * 0.55f) * 0.045f;
                float swayY = Mathf.Cos(t * 0.42f) * 0.028f;
                Vector3 alivePos = desiredPos + new Vector3(swayX, swayY, 0f);

                TargetCamera.transform.position = Vector3.SmoothDamp(TargetCamera.transform.position, alivePos, ref camVelocity, 0.24f);
                TargetCamera.transform.rotation = Quaternion.Slerp(TargetCamera.transform.rotation, desiredRot, dt * 5.2f);
            }

            // 2. Balanceo natural en la brisa desertica del tablon colgante del titulo
            if (HangingSubSign != null)
            {
                float swingZ = Mathf.Sin(t * 1.45f) * 1.35f + Mathf.Sin(t * 2.6f) * 0.35f;
                HangingSubSign.localRotation = Quaternion.Euler(0f, 0f, swingZ);
            }

            // 3. Giro suave del molino en el horizonte si existe un nodo rotatorio separado
            if (WindmillRotor != null)
            {
                WindmillRotor.Rotate(0f, 0f, -14f * dt, Space.Self);
            }

            // 4. Parpadeo calido muy sutil de los faroles del Saloon
            if (WarmLanternLights != null && lanternBaseIntensities != null)
            {
                for (int i = 0; i < WarmLanternLights.Length; i++)
                {
                    if (WarmLanternLights[i] == null) continue;
                    float flicker = 1f + Mathf.Sin(t * (3.8f + i * 1.3f)) * 0.06f + Mathf.Cos(t * (9.1f + i * 2.1f)) * 0.03f;
                    WarmLanternLights[i].intensity = lanternBaseIntensities[i] * flicker;
                }
            }
        }

        private void GetTargetPose(CameraFocusMode mode, out Vector3 pos, out Quaternion rot)
        {
            switch (mode)
            {
                case CameraFocusMode.CharacterSelect:
                    pos = CssCamPos;
                    rot = Quaternion.Euler(CssCamEuler);
                    break;
                case CameraFocusMode.SettingsCorner:
                    pos = SettingsCamPos;
                    rot = Quaternion.Euler(SettingsCamEuler);
                    break;
                default:
                    pos = HomeCamPos;
                    rot = Quaternion.Euler(HomeCamEuler);
                    break;
            }
        }
    }
}
