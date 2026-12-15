using System.Collections.Generic;
using Perretes.Combat;
using Perretes.Networking;
using TMPro;
using UnityEngine;

namespace Perretes.VFX
{
    /// <summary>
    /// Visualizador 3D de la Cadena para el Modo Cadenas (funciona automatico en Local 2P, Host y todos los Clientes Online):
    ///   - Cuando un perro lleva la cadena: collar de eslabones dorados/metalicos alrededor del torso + eslabones colgando + cartel "¡CADENA!".
    ///   - Cuando la cadena cae al suelo (muerte por proyectiles/bomba): anillo de cadena dorado girando con haz vertical + "¡COGE LA CADENA!".
    ///   - Al cambiar de portador: destello dorado de robo de cadena.
    /// </summary>
    public class DogChainVisuals : MonoBehaviour
    {
        private static readonly Color GoldBright = new Color(1.0f, 0.84f, 0.16f, 1f);
        private static readonly Color SteelDark = new Color(0.28f, 0.30f, 0.36f, 1f);

        private GameObject equippedChainRoot;
        private TextMeshPro equippedLabel;
        private Transform[] trailingLinks;

        private GameObject droppedChainRoot;
        private Transform droppedRingSpin;
        private TextMeshPro droppedLabel;

        private readonly List<Material> ownedMaterials = new List<Material>();
        private int lastHolderSlot;
        private bool lastDropped;

        private void Awake()
        {
            BuildChainObjects();
        }

        private void BuildChainObjects()
        {
            Material goldMat = CreateMat(GoldBright, transparent: false);
            Material steelMat = CreateMat(SteelDark, transparent: false);
            Material beaconMat = CreateMat(new Color(1.0f, 0.86f, 0.22f, 0.32f), transparent: true);

            // 1. CADENA EQUIPADA SOBRE EL PERRO PORTADOR
            equippedChainRoot = new GameObject("Cadenas_EquippedVisual");
            equippedChainRoot.transform.SetParent(transform, false);

            // Collar de 10 eslabones alternando oro y acero alrededor del cuello/pecho
            int collarLinks = 10;
            for (int i = 0; i < collarLinks; i++)
            {
                float a = (i / (float)collarLinks) * Mathf.PI * 2f;
                var link = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCol(link);
                link.transform.SetParent(equippedChainRoot.transform, false);
                link.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.28f, 0.56f, Mathf.Sin(a) * 0.28f);
                link.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, (i % 2 == 0) ? 0f : 65f);
                link.transform.localScale = new Vector3(0.08f, 0.11f, 0.17f);
                SetupRend(link, (i % 2 == 0) ? goldMat : steelMat);
            }

            // 5 eslabones colgando hacia atras/abajo con balanceo dinamico
            trailingLinks = new Transform[5];
            for (int i = 0; i < trailingLinks.Length; i++)
            {
                var link = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCol(link);
                link.transform.SetParent(equippedChainRoot.transform, false);
                link.transform.localPosition = new Vector3(0f, 0.44f - i * 0.11f, -0.26f - i * 0.08f);
                link.transform.localScale = new Vector3(0.075f, 0.13f, 0.075f);
                SetupRend(link, (i % 2 == 0) ? goldMat : steelMat);
                trailingLinks[i] = link.transform;
            }

            equippedLabel = CreateLabel(equippedChainRoot.transform, "¡CADENA!", 3.0f, GoldBright, new Vector3(0f, 1.48f, 0f));
            equippedChainRoot.SetActive(false);

            // 2. CADENA CAIDA EN EL SUELO (PICKUP)
            droppedChainRoot = new GameObject("Cadenas_DroppedPickup");
            droppedChainRoot.transform.SetParent(transform, false);

            droppedRingSpin = new GameObject("SpinRing").transform;
            droppedRingSpin.SetParent(droppedChainRoot.transform, false);
            for (int i = 0; i < 12; i++)
            {
                float a = (i / 12f) * Mathf.PI * 2f;
                var link = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyCol(link);
                link.transform.SetParent(droppedRingSpin, false);
                link.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.42f, 0.22f, Mathf.Sin(a) * 0.42f);
                link.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, (i % 2 == 0) ? 15f : 75f);
                link.transform.localScale = new Vector3(0.09f, 0.12f, 0.19f);
                SetupRend(link, (i % 2 == 0) ? goldMat : steelMat);
            }

            // Haz de luz vertical dorado para ubicarla al instante en la arena
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyCol(beacon);
            beacon.transform.SetParent(droppedChainRoot.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            beacon.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
            SetupRend(beacon, beaconMat);

            droppedLabel = CreateLabel(droppedChainRoot.transform, "¡COGE LA CADENA!", 3.2f, GoldBright, new Vector3(0f, 1.15f, 0f));
            droppedChainRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            var mm = PerretesMatchManager.Instance;
            if (mm == null || mm.ActiveRuleMode != PerretesMatchRuleMode.Cadenas)
            {
                if (equippedChainRoot != null && equippedChainRoot.activeSelf) equippedChainRoot.SetActive(false);
                if (droppedChainRoot != null && droppedChainRoot.activeSelf) droppedChainRoot.SetActive(false);
                lastHolderSlot = 0;
                lastDropped = false;
                return;
            }

            int holderSlot = mm.ChainHolderSlot;
            bool dropped = mm.ChainDroppedOnGround;
            Camera cam = Camera.main;

            // Detectar robo/recogida de cadena para soltar destello dorado
            if (holderSlot != lastHolderSlot && holderSlot >= 1)
            {
                DogHealthAndStatus newHolder = FindFighterBySlot(holderSlot);
                if (newHolder != null)
                {
                    var dir = SmashVisualFeelDirector.EnsureInstance();
                    if (dir != null) dir.SpawnHitStarburst(newHolder.transform.position + Vector3.up * 0.7f, GoldBright, 1.2f);
                    DogCartoonPopVfx.SpawnComicHitCallout(newHolder.transform.position + Vector3.up * 0.9f, 15f, DogStatusType.None, GoldBright);
                }
            }
            lastHolderSlot = holderSlot;
            lastDropped = dropped;

            if (dropped)
            {
                if (equippedChainRoot.activeSelf) equippedChainRoot.SetActive(false);
                if (!droppedChainRoot.activeSelf) droppedChainRoot.SetActive(true);

                Vector3 pos = mm.DroppedChainWorldPos;
                float bob = Mathf.Sin(Time.time * 4.5f) * 0.12f;
                droppedChainRoot.transform.position = pos + Vector3.up * bob;
                if (droppedRingSpin != null) droppedRingSpin.Rotate(0f, 140f * Time.deltaTime, 0f, Space.Self);
                if (droppedLabel != null && cam != null)
                {
                    droppedLabel.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                }
            }
            else if (holderSlot >= 1)
            {
                if (droppedChainRoot.activeSelf) droppedChainRoot.SetActive(false);
                DogHealthAndStatus holder = FindFighterBySlot(holderSlot);
                if (holder == null || holder.IsKO)
                {
                    if (equippedChainRoot.activeSelf) equippedChainRoot.SetActive(false);
                    return;
                }

                if (!equippedChainRoot.activeSelf) equippedChainRoot.SetActive(true);
                equippedChainRoot.transform.position = holder.transform.position;
                equippedChainRoot.transform.rotation = holder.transform.rotation;

                // Balanceo sutil de los eslabones colgando
                if (trailingLinks != null)
                {
                    for (int i = 0; i < trailingLinks.Length; i++)
                    {
                        if (trailingLinks[i] == null) continue;
                        float sway = Mathf.Sin(Time.time * 9f - i * 0.7f) * (0.04f * (i + 1));
                        trailingLinks[i].localPosition = new Vector3(sway, 0.44f - i * 0.095f, -0.26f - i * 0.08f);
                        trailingLinks[i].localRotation = Quaternion.Euler(25f + i * 8f, 0f, sway * 160f);
                    }
                }

                if (equippedLabel != null && cam != null)
                {
                    equippedLabel.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                }
            }
            else
            {
                if (equippedChainRoot.activeSelf) equippedChainRoot.SetActive(false);
                if (droppedChainRoot.activeSelf) droppedChainRoot.SetActive(false);
            }
        }

        private static DogHealthAndStatus FindFighterBySlot(int slot)
        {
            var all = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsTrainingDummy && all[i].PlayerSlotIndex == slot)
                    return all[i];
            }
            return null;
        }

        private static TextMeshPro CreateLabel(Transform parent, string text, float size, Color col, Vector3 localPos)
        {
            var go = new GameObject("ChainLabel", typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.GetComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bangers_ES_SDF");
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = col;
            tmp.outlineWidth = 0.30f;
            tmp.outlineColor = new Color32(10, 8, 18, 255);
            tmp.rectTransform.sizeDelta = new Vector2(4.2f, 0.9f);
            tmp.sortingOrder = 38;
            return tmp;
        }

        private Material CreateMat(Color color, bool transparent)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void SetupRend(GameObject go, Material mat)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void DestroyCol(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
        }
    }
}
