using System.Collections.Generic;
using Perretes.Movement;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Perretes.UI
{
    internal sealed class PerretesVictoryShowcase : MonoBehaviour
    {
        private const float DeckHeight = 0.88f;
        private const int StageLayer = 30; // VictoryShowcase in TagManager
        private static readonly Color Gold = new Color(1f, 0.71f, 0.20f);
        private readonly List<Object> ownedAssets = new List<Object>();
        private readonly List<Transform> confetti = new List<Transform>();
        private RenderTexture image;
        private Camera stageCamera;
        private Transform stage;
        private CanvasGroup fade;
        private RectTransform title;
        private static readonly string[] DanceLabels = { "Patitas arriba", "Colita loca", "Saltitos" };
        private readonly Image[] danceChips = new Image[3];
        private readonly TextMeshProUGUI[] danceText = new TextMeshProUGUI[3];
        private Transform cup;
        private VictoryDogDances dogDances;
        private byte activeDance;
        private float danceStartedAt;
        private float lastPoseTime;

        internal static PerretesVictoryShowcase Create(Transform parent, GameObject fighter, string winnerName, Color accent, int dancePlayerSlot)
        {
            var root = new GameObject("VictoryShowcase", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            var canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 110;
            var scene = root.AddComponent<PerretesVictoryShowcase>();
            scene.fade = root.GetComponent<CanvasGroup>();
            scene.fade.blocksRaycasts = true;
            scene.Build(fighter, winnerName, accent);
            if (dancePlayerSlot > 0) scene.BuildDancePrompts(dancePlayerSlot);
            return scene;
        }

        private void Build(GameObject fighter, string winnerName, Color accent)
        {
            var backdrop = new GameObject("StageImage", typeof(RectTransform), typeof(RawImage));
            backdrop.transform.SetParent(transform, false);
            Stretch((RectTransform)backdrop.transform);
            var raw = backdrop.GetComponent<RawImage>();
            raw.color = new Color(0.06f, 0.035f, 0.08f);

            var caption = PerretesCartoonUIArt.CreateTMP(transform, "WinnerName", winnerName.ToUpperInvariant(),
                70f, TextAlignmentOptions.Center, Color.white, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            title = caption.rectTransform;
            PlaceTitle(title, 0.81f, 0.94f);
            var win = PerretesCartoonUIArt.CreateTMP(transform, "Win", "WIN", 40f,
                TextAlignmentOptions.Center, Gold, PerretesCartoonUIArt.DisplayFont, addComicOutline: true);
            PlaceTitle(win.rectTransform, 0.73f, 0.82f);

            int width = Mathf.Clamp(Screen.width, 640, 1920);
            int height = Mathf.Max(1, Mathf.RoundToInt(width * (Screen.height / (float)Mathf.Max(1, Screen.width))));
            image = new RenderTexture(width, height, 24) { name = "Victory stage" };
            raw.texture = image;
            raw.color = Color.white;

            stage = MakeTransform("Victory stage", null);
            Transform set = stage;
            set.position = new Vector3(0f, -250f, 0f);
            stageCamera = MakeTransform("Victory camera", set).gameObject.AddComponent<Camera>();
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = new Color(0.055f, 0.025f, 0.079f);
            stageCamera.cullingMask = 1 << StageLayer;
            stageCamera.targetTexture = image;
            stageCamera.orthographic = true;
            stageCamera.orthographicSize = Mathf.Max(1.84f, 2.9f / ((float)width / height));
            stageCamera.nearClipPlane = 0.1f;
            stageCamera.farClipPlane = 25f;
            stageCamera.useOcclusionCulling = false;

            AddLight(set, new Vector3(38f, -30f, 0f), new Color(1f, 0.81f, 0.65f), 1.65f);
            AddLight(set, new Vector3(28f, 143f, 0f), Color.Lerp(new Color(0.6f, 0.8f, 1f), accent, 0.35f), 1.15f);
            Material brass = MakeMaterial(Gold, 0.53f, 0.73f);
            Material body = MakeMaterial(new Color(0.19f, 0.105f, 0.29f), 0.15f, 0.46f);
            Material highlight = MakeMaterial(Color.Lerp(accent, Gold, 0.42f), 0.20f, 0.55f);
            Material floor = MakeMaterial(new Color(0.088f, 0.055f, 0.13f), 0f, 0.18f);
            MakePrimitive(PrimitiveType.Cube, set, "Floor", new Vector3(0f, -0.15f, 0f), new Vector3(20f, 0.12f, 20f), floor);
            BuildStep(set, -2.04f, 0.38f, 1.3f, body, highlight);
            BuildStep(set, 2.04f, 0.32f, 1.3f, body, highlight);
            BuildStep(set, 0f, DeckHeight, 3.05f, body, brass);

            cup = MakeTransform("Victory trophy", set);
            cup.localPosition = new Vector3(0.94f, DeckHeight, 0.06f);
            BuildCup(cup, brass, body);
            if (fighter != null) BuildDog(set, fighter);
            BuildConfetti(set, brass, highlight);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void PlaceTitle(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0.08f, bottom);
            rect.anchorMax = new Vector2(0.92f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = rect.GetComponent<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = label.fontSize;
            label.raycastTarget = false;
        }

        private Transform MakeTransform(string label, Transform parent)
        {
            var node = new GameObject(label) { layer = StageLayer };
            node.transform.SetParent(parent, false);
            return node.transform;
        }

        private void AddLight(Transform set, Vector3 euler, Color color, float intensity)
        {
            var light = MakeTransform("Stage light", set).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << StageLayer;
            light.color = color;
            light.intensity = intensity;
            light.transform.localEulerAngles = euler;
        }

        private Material MakeMaterial(Color color, float metal, float smooth)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Smoothness", smooth);
            ownedAssets.Add(material);
            return material;
        }

        private Transform MakePrimitive(PrimitiveType kind, Transform parent, string label,
            Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            go.name = label;
            go.layer = StageLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        private void BuildStep(Transform set, float x, float height, float width, Material body, Material trim)
        {
            MakePrimitive(PrimitiveType.Cube, set, "Podium", new Vector3(x, height / 2f, 0.07f),
                new Vector3(width, height, 1.8f), body);
            MakePrimitive(PrimitiveType.Cube, set, "Podium trim", new Vector3(x, height - 0.046f, 0.07f),
                new Vector3(width + 0.06f, 0.092f, 1.86f), trim);
        }

        private void BuildCup(Transform trophy, Material gold, Material baseMaterial)
        {
            MakePrimitive(PrimitiveType.Cube, trophy, "Trophy base", new Vector3(0f, 0.095f, 0f),
                new Vector3(0.52f, 0.19f, 0.39f), baseMaterial);
            MakePrimitive(PrimitiveType.Cube, trophy, "Gold plaque", new Vector3(0f, 0.095f, -0.201f),
                new Vector3(0.32f, 0.084f, 0.014f), gold);

            Vector2[] profile = {
                new Vector2(0.20f, 0.19f), new Vector2(0.20f, 0.22f), new Vector2(0.13f, 0.25f),
                new Vector2(0.085f, 0.30f), new Vector2(0.07f, 0.43f), new Vector2(0.12f, 0.50f),
                new Vector2(0.20f, 0.56f), new Vector2(0.27f, 0.67f), new Vector2(0.32f, 0.85f),
                new Vector2(0.34f, 0.91f), new Vector2(0.30f, 0.91f), new Vector2(0.28f, 0.85f),
                new Vector2(0.23f, 0.69f), new Vector2(0.13f, 0.60f), new Vector2(0.005f, 0.57f)
            };
            const int sides = 48;
            var points = new Vector3[profile.Length * sides];
            var indices = new List<int>();
            for (int ring = 0; ring < profile.Length; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    int a = ring * sides + i;
                    points[a] = new Vector3(Mathf.Cos(angle) * profile[ring].x, profile[ring].y,
                        Mathf.Sin(angle) * profile[ring].x);
                    if (ring + 1 == profile.Length) continue;
                    int b = ring * sides + (i + 1) % sides;
                    indices.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            var mesh = new Mesh { name = "Trophy bowl", vertices = points, triangles = indices.ToArray() };
            mesh.RecalculateNormals();
            ownedAssets.Add(mesh);
            var bowl = MakeTransform("Trophy bowl", trophy);
            bowl.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            bowl.gameObject.AddComponent<MeshRenderer>().sharedMaterial = gold;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 previous = new Vector3(side * 0.27f, 0.81f, 0f);
                for (int i = 1; i <= 14; i++)
                {
                    float t = i / 14f;
                    Vector3 point = new Vector3(side * (Mathf.Lerp(0.27f, 0.20f, t) + 0.25f * Mathf.Sin(Mathf.PI * t)),
                        Mathf.Lerp(0.81f, 0.52f, t) + 0.11f * Mathf.Sin(Mathf.PI * t), 0f);
                    var handle = MakePrimitive(PrimitiveType.Cylinder, trophy, "Cup handle", (previous + point) / 2f,
                        new Vector3(0.065f, Vector3.Distance(previous, point) * 0.61f, 0.065f), gold);
                    handle.localRotation = Quaternion.FromToRotation(Vector3.up, point - previous);
                    previous = point;
                }
            }
        }

        private void BuildDog(Transform set, GameObject fighter)
        {
            Transform dog = MakeTransform("Winner model", set);
            var transforms = new Dictionary<Transform, Transform>();
            CopyBones(fighter.transform, dog, transforms);
            var movement = fighter.GetComponent<DogFighterMovement25D>();
            dog.localRotation = Quaternion.Euler(0f, 127f + (movement != null ? movement.ModelYawOffsetDegrees : 0f), 0f);

            SkinnedMeshRenderer body = null;
            foreach (var renderer in fighter.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !transforms.TryGetValue(renderer.transform, out Transform node)) continue;
                if (renderer is SkinnedMeshRenderer original && original.sharedMesh != null)
                {
                    var skin = node.gameObject.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = original.sharedMesh;
                    var bones = original.bones;
                    for (int i = 0; i < bones.Length; i++)
                        bones[i] = bones[i] != null && transforms.TryGetValue(bones[i], out Transform bone) ? bone : null;
                    skin.bones = bones;
                    if (original.rootBone != null && transforms.TryGetValue(original.rootBone, out Transform rootBone))
                        skin.rootBone = rootBone;
                    skin.localBounds = original.localBounds;
                    skin.updateWhenOffscreen = true;
                    skin.sharedMaterials = original.sharedMaterials;
                    if (body == null || skin.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = skin;
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter))
                {
                    node.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    node.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                }
            }

            Bounds bounds = new Bounds(dog.position + Vector3.up * 0.5f, Vector3.one);
            if (body != null)
            {
                var baked = new Mesh();
                body.BakeMesh(baked);
                var b = baked.bounds;
                bounds = new Bounds(body.transform.TransformPoint(b.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    bounds.Encapsulate(body.transform.TransformPoint(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? 1f : -1f, (i & 2) == 0 ? 1f : -1f, (i & 4) == 0 ? 1f : -1f))));
                Destroy(baked);
            }

            float factor = 1.22f / Mathf.Max(0.1f, bounds.size.y);
            factor = Mathf.Min(factor, 2.05f / Mathf.Max(0.1f, bounds.size.x));
            dog.localScale = Vector3.one * factor;
            dog.localPosition = new Vector3(-0.49f - (bounds.center.x - dog.position.x) * factor,
                DeckHeight - (bounds.min.y - dog.position.y) * factor, 0f);
            dogDances = new VictoryDogDances(dog, DeckHeight);
        }

        private Transform CopyBones(Transform source, Transform parent, Dictionary<Transform, Transform> map)
        {
            Transform copy = MakeTransform(source.name, parent);
            map.Add(source, copy);
            copy.localPosition = source.localPosition;
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale;
            foreach (Transform child in source)
                if (child.name != "Blunt" && child.name != "Libro" && child.name != "Cofre_Nordin" && child.name != "Palmerita_3D")
                    CopyBones(child, copy, map);
            return copy;
        }

        private void BuildConfetti(Transform set, Material gold, Material accent)
        {
            for (int i = 0; i < 36; i++)
                confetti.Add(MakePrimitive(PrimitiveType.Cube, set, "Confetti", Vector3.zero,
                    new Vector3(0.024f, 0.079f, 0.018f), i % 3 == 0 ? accent : gold));
        }

        internal void PlayDance(byte dance)
        {
            if (dance < 1 || dance > DanceLabels.Length) return;
            if (activeDance == dance && lastPoseTime - danceStartedAt < VictoryDogDances.Duration) return;
            activeDance = dance;
            danceStartedAt = lastPoseTime;
            UpdateDancePrompts();
        }

        private void BuildDancePrompts(int playerSlot)
        {
            var header = PerretesCartoonUIArt.CreateTMP(transform, "DanceOwner", $"P{playerSlot}  ·  ELIGE TU BAILE",
                24f, TextAlignmentOptions.Center, Gold, PerretesCartoonUIArt.HeaderFont, addComicOutline: true);
            PlaceTitle(header.rectTransform, 0.102f, 0.155f);

            const float width = 0.184f;
            for (int i = 0; i < DanceLabels.Length; i++)
            {
                float left = 0.21f + i * 0.198f;
                var chip = new GameObject($"VictoryDance{i + 1}", typeof(RectTransform), typeof(Image));
                chip.transform.SetParent(transform, false);
                var rect = (RectTransform)chip.transform;
                rect.anchorMin = new Vector2(left, 0.027f);
                rect.anchorMax = new Vector2(left + width, 0.099f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                danceChips[i] = chip.GetComponent<Image>();
                danceChips[i].raycastTarget = false;
                danceText[i] = PerretesCartoonUIArt.CreateTMP(chip.transform, "Key",
                    $"{i + 1}   {DanceLabels[i].ToUpperInvariant()}", 23f, TextAlignmentOptions.Center,
                    Color.white, PerretesCartoonUIArt.HeaderFont, addComicOutline: false);
                Stretch(danceText[i].rectTransform);
                danceText[i].enableAutoSizing = true;
                danceText[i].fontSizeMin = 11f;
                danceText[i].fontSizeMax = 23f;
                danceText[i].raycastTarget = false;
            }
            UpdateDancePrompts();
        }

        private void UpdateDancePrompts()
        {
            for (int i = 0; i < danceChips.Length; i++)
            {
                if (danceChips[i] == null) continue;
                bool selected = activeDance == i + 1;
                danceChips[i].color = selected ? Gold : new Color(0.10f, 0.06f, 0.18f, 0.94f);
                danceText[i].color = selected ? new Color(0.07f, 0.035f, 0.10f) : Color.white;
            }
        }

        internal void RenderPose(float elapsed, float duration)
        {
            lastPoseTime = elapsed;
            float danceTime = elapsed - danceStartedAt;
            if (activeDance != 0 && danceTime >= VictoryDogDances.Duration)
            {
                activeDance = 0;
                UpdateDancePrompts();
            }
            dogDances?.Pose(elapsed, activeDance, danceTime);
            float enter = Mathf.SmoothStep(0f, 1f, elapsed / 0.33f);
            fade.alpha = enter * Mathf.SmoothStep(0f, 1f, (duration - elapsed) / 0.28f);
            title.anchoredPosition = new Vector2(0f, (1f - enter) * 20f);
            if (stageCamera == null) return;

            float sweep = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            stageCamera.transform.localPosition = new Vector3(Mathf.Lerp(-0.70f, 0.34f, sweep), 2.15f, -6.2f);
            stageCamera.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.38f, 0.10f) -
                stageCamera.transform.localPosition);
            cup.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-20f, 19f, sweep), 0f);
            for (int i = 0; i < confetti.Count; i++)
            {
                float phase = Mathf.Repeat(elapsed * (0.24f + 0.018f * (i % 7)) + i * 0.618f, 1f);
                float x = Mathf.Repeat(i * 0.771f, 1f) * 6.1f - 3.05f;
                confetti[i].localPosition = new Vector3(x + Mathf.Sin(phase * 5f + i) * 0.18f,
                    4.1f - phase * 4.1f, Mathf.Lerp(-1.3f, 1.5f, Mathf.Repeat(i * 0.45f, 1f)));
                confetti[i].localRotation = Quaternion.Euler(elapsed * 140f + i * 31, i * 37, elapsed * 50f);
            }
        }

        private void OnDestroy()
        {
            if (stageCamera != null) { stageCamera.enabled = false; stageCamera.targetTexture = null; }
            if (stage != null) Destroy(stage.gameObject);
            if (image != null) { image.Release(); Destroy(image); }
            foreach (var asset in ownedAssets) Destroy(asset);
        }
    }
}
