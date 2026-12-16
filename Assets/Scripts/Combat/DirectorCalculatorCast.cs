using System.Collections.Generic;
using Perretes.Audio;
using Perretes.Rigging;
using UnityEngine;

namespace Perretes.Combat
{
    [DefaultExecutionOrder(10000)]
    internal sealed class DirectorCalculatorCast : MonoBehaviour
    {
        private readonly List<Material> materials = new List<Material>();
        private GameObject calculator;
        private DogCombatController combat;
        private Transform jaw;
        private float startTime, flightTime, biteTime = -1f;

        internal void Begin(DogCombatController owner, float duration)
        {
            combat = owner;
            jaw = GetComponent<DogRigBinder>()?.Jaw;
            startTime = Time.time;
            flightTime = duration;
            calculator = new GameObject("Director_Calculadora");
            BuildCalculator();
            PositionCalculator(0f);
            PerretesAudioManager.Instance?.PlayThrowProjectile();
        }

        private Vector3 MouthPosition()
        {
            var socket = combat.HealthAndStatus?.GetSocketTransform(DogSocketSlot.Mouth);
            return socket != null ? socket.position : transform.position + transform.forward * 0.38f + Vector3.up * 0.49f;
        }

        private void LateUpdate()
        {
            float t = Mathf.Clamp01((Time.time - startTime) / flightTime);
            if (biteTime < 0f) PositionCalculator(t);
            if (jaw != null)
            {
                float open = biteTime < 0f ? Mathf.InverseLerp(0.65f, 0.99f, t)
                    : 1f - Mathf.InverseLerp(0f, 0.12f, Time.time - biteTime);
                jaw.rotation = Quaternion.AngleAxis(27f * open, transform.right) * jaw.rotation;
            }
        }

        private void PositionCalculator(float t)
        {
            // Sample the animated mouth every frame so running, turning and jumping move the arc.
            Vector3 position = MouthPosition() + Vector3.up * (1.13f * Mathf.Sin(Mathf.PI * t));
            Quaternion facing = DirectorChalkboardWave.CameraFacing();
            calculator.transform.SetPositionAndRotation(position,
                facing * Quaternion.Euler(0f, 24f * Mathf.Sin(Mathf.PI * t), 28f * Mathf.Sin(2f * Mathf.PI * t)));
            calculator.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.42f, Mathf.InverseLerp(0.88f, 1f, t));
        }

        internal void Bite()
        {
            PositionCalculator(1f);
            calculator.SetActive(false);
            biteTime = Time.time;
            PerretesAudioManager.Instance?.PlayHitImpact(5f);
        }

        internal void EndCast()
        {
            enabled = false;
            Destroy(this);
        }

        private void BuildCalculator()
        {
            var shell = MakeMaterial(new Color(0.12f, 0.19f, 0.28f));
            var screen = MakeMaterial(new Color(0.68f, 0.89f, 0.61f));
            var key = MakeMaterial(new Color(0.89f, 0.92f, 0.90f));
            var operation = MakeMaterial(new Color(1f, 0.56f, 0.19f));
            Block("Carcasa", Vector3.zero, new Vector3(0.56f, 0.77f, 0.11f), shell);
            Block("Pantalla LCD", new Vector3(0f, 0.23f, -0.06f), new Vector3(0.44f, 0.18f, 0.025f), screen);
            Block("Indicador LCD", new Vector3(0.12f, 0.23f, -0.077f), new Vector3(0.12f, 0.035f, 0.01f), shell);
            for (int row = 0; row < 4; row++)
            for (int column = 0; column < 4; column++)
                Block("Tecla", new Vector3(-0.174f + column * 0.116f, 0.058f - row * 0.103f, -0.067f),
                    new Vector3(0.077f, 0.068f, 0.035f), column == 3 ? operation : key);
        }

        private Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = color };
            materials.Add(material);
            return material;
        }

        private void Block(string label, Vector3 position, Vector3 scale, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = label;
            var collider = block.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            block.transform.SetParent(calculator.transform, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void OnDisable()
        {
            if (calculator != null)
            {
                calculator.SetActive(false);
                Destroy(calculator);
            }
            foreach (var material in materials) Destroy(material);
            materials.Clear();
        }
    }
}
