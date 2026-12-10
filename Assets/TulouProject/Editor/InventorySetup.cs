using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Tulou.EditorTools
{
    /// <summary>
    /// 在最终场景里加入 CS423 要求的三件可收集物件和库存 HUD。
    /// 菜单：Tulou ▸ 场景 ▸ 添加物件采集与库存
    /// 可重复执行；重复执行会先删掉旧的 CollectibleSetup / InventoryHUD。
    /// </summary>
    public static class InventorySetup
    {
        private const string ScenePath = "Assets/Scenes/Tulou_PCVR.unity";
        private const string MaterialDir = "Assets/TulouProject/Materials";

        [MenuItem("Tulou/场景/添加物件采集与库存")]
        public static void Apply()
        {
            EditorSceneManager.OpenScene(ScenePath);

            GameObject experience = GameObject.Find("TulouExperience");
            if (experience == null)
            {
                experience = new GameObject("TulouExperience");
            }

            // 清掉重复执行留下的旧根节点。
            DestroyIfExists("CollectibleSetup");
            DestroyIfExists("InventoryHUD");

            CollectibleInventory inventory =
                Object.FindObjectOfType<CollectibleInventory>();
            if (inventory == null)
            {
                inventory = experience.AddComponent<CollectibleInventory>();
            }

            Font font = AssetDatabase.LoadAssetAtPath<Font>(
                "Assets/Fonts/NotoSansSC-VF.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            Material tea = EnsureMaterial("CollectibleTea",
                new Color(0.86f, 0.83f, 0.74f), 0.58f);
            Material rice = EnsureMaterial("CollectibleRice",
                new Color(0.73f, 0.56f, 0.24f), 0.12f);
            Material earth = EnsureMaterial("CollectibleEarth",
                new Color(0.38f, 0.27f, 0.18f), 0.05f);
            Material stand = EnsureMaterial("CollectibleStand",
                new Color(0.17f, 0.10f, 0.055f), 0.18f);
            Material gold = EnsureMaterial("CollectibleGold",
                new Color(0.95f, 0.68f, 0.25f), 0.35f);

            CreateHud(font, inventory);

            GameObject root = new GameObject("CollectibleSetup");
            root.transform.SetParent(experience.transform, false);

            CreateCollectible(root.transform, inventory, font, "tea", "茶盏",
                "茶盏 · 可收录", PrimitiveType.Cylinder,
                new Vector3(-1.80f, 0.55f, 5.35f),
                new Vector3(0.22f, 0.12f, 0.22f), tea, stand, gold);

            CreateCollectible(root.transform, inventory, font, "rice", "谷穗",
                "谷穗 · 可收录", PrimitiveType.Capsule,
                new Vector3(1.80f, 0.58f, 5.35f),
                new Vector3(0.22f, 0.38f, 0.22f), rice, stand, gold);

            CreateCollectible(root.transform, inventory, font, "earth", "夯土样本",
                "夯土样本 · 可收录", PrimitiveType.Cube,
                new Vector3(0.0f, 0.52f, 4.70f),
                new Vector3(0.30f, 0.20f, 0.30f), earth, stand, gold);

            EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[InventorySetup] 已添加 3 件可收集物件和库存 HUD。");
        }

        private static void CreateHud(Font font, CollectibleInventory inventory)
        {
            GameObject hud = new GameObject("InventoryHUD",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;

            CanvasScaler scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform rect = hud.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -24f);
            rect.sizeDelta = new Vector2(560f, 148f);

            GameObject bg = CreateImage(hud.transform, "Background",
                new Color(0.025f, 0.035f, 0.04f, 0.82f));
            Stretch(bg.GetComponent<RectTransform>());

            Text count = CreateText(hud.transform, "Count",
                "客家文物档案  0/3", font, 23,
                new Color(0.94f, 0.86f, 0.68f, 1f), TextAnchor.MiddleLeft);
            SetRect(count.rectTransform, 20f, -10f, 380f, 30f);

            Text hint = CreateText(hud.transform, "Hint",
                "左键 / Trigger 收录", font, 15,
                new Color(0.68f, 0.68f, 0.62f, 1f), TextAnchor.MiddleRight);
            SetRect(hint.rectTransform, 310f, -10f, 230f, 30f);

            string[] names = { "茶盏", "谷穗", "夯土样本" };
            Text[] slots = new Text[3];
            Button[] buttons = new Button[3];
            for (int i = 0; i < slots.Length; i++)
            {
                GameObject slot = new GameObject("Slot" + i,
                    typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image), typeof(Button));
                slot.transform.SetParent(hud.transform, false);
                SetRect(slot.GetComponent<RectTransform>(),
                    20f + i * 176f, -50f, 165f, 34f);

                Image slotImage = slot.GetComponent<Image>();
                slotImage.color = new Color(0.16f, 0.13f, 0.10f, 0.95f);
                slotImage.raycastTarget = true;

                Button slotButton = slot.GetComponent<Button>();
                slotButton.targetGraphic = slotImage;
                slotButton.transition = Selectable.Transition.ColorTint;
                buttons[i] = slotButton;

                slots[i] = CreateText(slot.transform, "Text",
                    "○  " + names[i], font, 18,
                    new Color(0.72f, 0.72f, 0.68f, 1f), TextAnchor.MiddleCenter);
                Stretch(slots[i].rectTransform);
            }

            Text toast = CreateText(hud.transform, "Toast",
                "靠近展品，左键 / Trigger 收录", font, 15,
                new Color(0.80f, 0.76f, 0.64f, 1f), TextAnchor.MiddleLeft);
            SetRect(toast.rectTransform, 20f, -104f, 500f, 26f);

            // 展品简介面板：点击已收藏的格子后出现。
            GameObject detail = new GameObject("DetailPanel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            detail.transform.SetParent(hud.transform, false);
            SetRect(detail.GetComponent<RectTransform>(), 0f, -160f, 550f, 190f);
            Image detailImage = detail.GetComponent<Image>();
            detailImage.color = new Color(0.035f, 0.045f, 0.05f, 0.97f);
            detailImage.raycastTarget = true;

            Text detailTitle = CreateText(detail.transform, "Title",
                "展品名称", font, 20,
                new Color(0.94f, 0.82f, 0.56f, 1f), TextAnchor.MiddleLeft);
            SetRect(detailTitle.rectTransform, 18f, -10f, 430f, 30f);

            Text detailBody = CreateText(detail.transform, "Body",
                "", font, 14,
                new Color(0.86f, 0.84f, 0.78f, 1f), TextAnchor.UpperLeft);
            SetRect(detailBody.rectTransform, 18f, -48f, 420f, 125f);
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailBody.verticalOverflow = VerticalWrapMode.Truncate;

            GameObject close = new GameObject("Close",
                typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button));
            close.transform.SetParent(detail.transform, false);
            SetRect(close.GetComponent<RectTransform>(), 455f, -12f, 76f, 30f);
            Image closeImage = close.GetComponent<Image>();
            closeImage.color = new Color(0.24f, 0.16f, 0.11f, 1f);
            closeImage.raycastTarget = true;
            Button closeButton = close.GetComponent<Button>();
            closeButton.targetGraphic = closeImage;
            Text closeText = CreateText(close.transform, "Text", "关闭",
                font, 14, new Color(0.92f, 0.86f, 0.74f, 1f),
                TextAnchor.MiddleCenter);
            Stretch(closeText.rectTransform);

            detail.SetActive(false);

            // 收录成功时的中上方提示：比 HUD 里的小字更明显。
            GameObject success = new GameObject("SuccessBanner",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(CanvasGroup));
            Canvas successCanvas = success.GetComponent<Canvas>();
            successCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            successCanvas.sortingOrder = 31;
            CanvasScaler successScaler = success.GetComponent<CanvasScaler>();
            successScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            successScaler.referenceResolution = new Vector2(1280, 720);
            successScaler.matchWidthOrHeight = 0.5f;

            RectTransform successRect = success.GetComponent<RectTransform>();
            successRect.anchorMin = new Vector2(0.5f, 0.5f);
            successRect.anchorMax = new Vector2(0.5f, 0.5f);
            successRect.pivot = new Vector2(0.5f, 0.5f);
            successRect.anchoredPosition = new Vector2(0f, 190f);
            successRect.sizeDelta = new Vector2(660f, 74f);

            GameObject successBg = CreateImage(success.transform, "Background",
                new Color(0.10f, 0.075f, 0.045f, 0.96f));
            Stretch(successBg.GetComponent<RectTransform>());

            Text successText = CreateText(success.transform, "Text",
                "已收录：茶盏", font, 26,
                new Color(1f, 0.82f, 0.42f, 1f), TextAnchor.MiddleCenter);
            Stretch(successText.rectTransform);

            CanvasGroup successGroup = success.GetComponent<CanvasGroup>();
            successGroup.alpha = 0f;
            success.SetActive(false);

            inventory.slotIds = new[] { "tea", "rice", "earth" };
            inventory.slotNames = new[] { "茶盏", "谷穗", "夯土样本" };
            inventory.countText = count;
            inventory.slotTexts = slots;
            inventory.slotButtons = buttons;
            inventory.toastText = toast;
            inventory.detailPanel = detail;
            inventory.detailTitle = detailTitle;
            inventory.detailBody = detailBody;
            inventory.closeButton = closeButton;
            inventory.successBanner = success;
            inventory.successText = successText;
            inventory.successGroup = successGroup;
        }

        private static void CreateCollectible(Transform parent,
            CollectibleInventory inventory, Font font, string id, string display,
            string label, PrimitiveType type, Vector3 position, Vector3 scale,
            Material material, Material standMaterial, Material goldMaterial)
        {
            GameObject item = new GameObject("Collectible_" + id);
            item.transform.SetParent(parent, false);
            item.transform.position = position;

            GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Stand";
            stand.transform.SetParent(item.transform, false);
            stand.transform.localPosition = new Vector3(0f, -0.38f, 0f);
            stand.transform.localScale = new Vector3(0.38f, 0.18f, 0.38f);
            Object.DestroyImmediate(stand.GetComponent<Collider>());
            stand.GetComponent<MeshRenderer>().sharedMaterial = standMaterial;

            GameObject mesh = GameObject.CreatePrimitive(type);
            mesh.name = "Mesh";
            mesh.transform.SetParent(item.transform, false);
            mesh.transform.localPosition = Vector3.zero;
            mesh.transform.localScale = scale;
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.GetComponent<MeshRenderer>().sharedMaterial = material;

            BoxCollider collider = item.AddComponent<BoxCollider>();
            collider.center = Vector3.zero;
            collider.size = new Vector3(0.55f, 0.55f, 0.55f);

            CollectibleItem collectible = item.AddComponent<CollectibleItem>();
            collectible.itemId = id;
            collectible.displayName = display;
            collectible.inventory = inventory;

            item.AddComponent<VRCollectibleInteractable>();

            GameObject labelRoot = CreateLabel(item.transform, font, label, out Text labelText);
            labelRoot.transform.position = position + Vector3.up * 0.58f;
            collectible.labelRoot = labelRoot;
            collectible.labelText = labelText;
            collectible.collectedMark = CreateCollectedMark(item.transform, goldMaterial);
        }

        private static GameObject CreateCollectedMark(Transform parent, Material gold)
        {
            GameObject root = new GameObject("CollectedMark");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -0.34f, 0f);

            // 四根细金条围成一圈，表示“已收藏”，不阻挡射线。
            CreateBar(root.transform, "Front", new Vector3(0f, 0f, 0.30f),
                new Vector3(0.66f, 0.025f, 0.035f), gold);
            CreateBar(root.transform, "Back", new Vector3(0f, 0f, -0.30f),
                new Vector3(0.66f, 0.025f, 0.035f), gold);
            CreateBar(root.transform, "Left", new Vector3(-0.30f, 0f, 0f),
                new Vector3(0.035f, 0.025f, 0.60f), gold);
            CreateBar(root.transform, "Right", new Vector3(0.30f, 0f, 0f),
                new Vector3(0.035f, 0.025f, 0.60f), gold);

            root.SetActive(false);
            return root;
        }

        private static void CreateBar(Transform parent, string name, Vector3 localPos,
            Vector3 localScale, Material material)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = localScale;
            Object.DestroyImmediate(bar.GetComponent<Collider>());
            bar.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject CreateLabel(Transform parent, Font font,
            string text, out Text labelText)
        {
            GameObject root = new GameObject("CollectibleLabel",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(parent, false);

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 15;

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(430, 88);
            rect.localScale = Vector3.one * 0.001f;

            GameObject bg = CreateImage(root.transform, "Background",
                new Color(0.035f, 0.05f, 0.055f, 0.78f));
            Stretch(bg.GetComponent<RectTransform>());

            labelText = CreateText(root.transform, "Text", text, font, 27,
                new Color(0.98f, 0.86f, 0.62f, 1f), TextAnchor.MiddleCenter);
            Stretch(labelText.rectTransform);

            root.AddComponent<CollectibleLabel>();
            return root;
        }

        private static Material EnsureMaterial(string name, Color color,
            float smoothness)
        {
            Directory.CreateDirectory(MaterialDir);
            string path = $"{MaterialDir}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Color");
                }

                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private static Text CreateText(Transform parent, string name, string text,
            Font font, int size, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            Text label = go.GetComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static GameObject CreateImage(Transform parent, string name,
            Color color)
        {
            GameObject go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);

            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        private static void SetRect(RectTransform rect, float x, float y,
            float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void DestroyIfExists(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }
        }
    }
}
