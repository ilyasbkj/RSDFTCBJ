using UnityEngine;
using UnityEngine.EventSystems;

namespace Perretes.UI
{
    /// <summary>
    /// Efecto elastico estilo Hi-Fi Rush / Persona 5 / MultiVersus al pasar el raton o pulsar un boton:
    /// escala con muelle, inclina un par de grados y empuja ligeramente la tarjeta hacia afuera.
    /// </summary>
    public class StylizedButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float BaseTiltDeg = 0f;
        public float HoverTiltDeg = -1.6f;
        public float HoverScale = 1.055f;
        public float HoverSlideX = 12f;

        private RectTransform rt;
        private Vector2 baseAnchoredPos;
        private bool basePosCaptured;
        private bool hovered;
        private bool pressed;

        private void Awake()
        {
            rt = GetComponent<RectTransform>();
        }

        private void Start()
        {
            CaptureBaseIfNeeded();
        }

        public void CaptureBaseIfNeeded()
        {
            if (rt == null) rt = GetComponent<RectTransform>();
            if (rt != null && !basePosCaptured)
            {
                baseAnchoredPos = rt.anchoredPosition;
                basePosCaptured = true;
            }
        }

        private void OnEnable()
        {
            hovered = false;
            pressed = false;
            if (rt != null && basePosCaptured)
            {
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.Euler(0f, 0f, BaseTiltDeg);
                rt.anchoredPosition = baseAnchoredPos;
            }
        }

        private void Update()
        {
            if (rt == null) return;
            CaptureBaseIfNeeded();

            bool juiceEnabled = PlayerPrefs.GetInt("Perretes_UiJuice", 1) == 1;
            float dt = Time.unscaledDeltaTime;
            float targetScale = !juiceEnabled ? 1f : (pressed ? 0.96f : (hovered ? HoverScale : 1f));
            float targetTilt = !juiceEnabled ? BaseTiltDeg : (hovered ? HoverTiltDeg : BaseTiltDeg);
            Vector2 targetPos = (!juiceEnabled || !hovered) ? baseAnchoredPos : baseAnchoredPos + new Vector2(HoverSlideX, 0f);

            rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * targetScale, dt * 16f);
            Quaternion targetRot = Quaternion.Euler(0f, 0f, targetTilt);
            rt.localRotation = Quaternion.Slerp(rt.localRotation, targetRot, dt * 16f);
            rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, targetPos, dt * 16f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Perretes.Audio.PerretesAudioManager.Instance?.PlayUiHover();
        }

        public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            Perretes.Audio.PerretesAudioManager.Instance?.PlayUiClick();
        }

        public void OnPointerUp(PointerEventData eventData) => pressed = false;
    }
}
