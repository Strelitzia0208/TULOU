#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Tulou.EditorTools
{
    /// <summary>
    /// 按 2026-12-05 的反馈直接修改主场景 Tulou_PCVR.unity：
    /// 1) 热点提示：贴到热点上方、靠近淡入“交互查看简介”，交互后在原位换成标题+简介，再次交互恢复；
    /// 2) 房间灯：14 盏房间灯被镜像放到了楼梯间，这里统一镜像回真实房间；
    /// 3) 一层地板：补一块覆盖建筑内部的实体碰撞地板；
    /// 4) 桌面底部操作提示补上“空格跳跃”。
    ///
    /// 菜单：Tulou ▸ 场景 ▸ 应用交互/灯光/地板修复
    /// </summary>
    public static class TulouFeedbackFixBuilder
    {
        private const string ScenePath = "Assets/Scenes/Tulou_PCVR.unity";
        private const string PromptText = "交互查看简介";
        private const float PromptHeightOffset = 0.95f;

        [MenuItem("Tulou/场景/应用交互/灯光/地板修复")]
        public static void ApplyAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            StringBuilder log = new StringBuilder();

            FixWallHotspot(log);
            int promptCount = FixHotspotPrompts(log);
            RemoveLegacyPanel(log);
            UpdateDesktopHint(log);
            int lightCount = FixRoomLights(log);
            FixFloorCollision(log);
            int furnitureCount = AddFurnitureColliders(log);
            Physics.SyncTransforms();
            Validate(scene, log);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Directory.CreateDirectory("Diagnostics");
            File.WriteAllText(Path.Combine("Diagnostics", "fix_report.txt"), log.ToString());
            Debug.Log("[TulouFix] 热点文字牌 " + promptCount + " 个，房间灯 " + lightCount + " 盏，" +
                      "地板碰撞已补，家具碰撞体 " + furnitureCount + " 个。");
        }

        // ------------------------------------------------------------------
        // 1. 热点提示 / 简介
        // ------------------------------------------------------------------

        /// <summary>
        /// 原“夯土墙”热点的锚点正好落在房间径向隔墙上，提示牌会被隔墙切掉一半。
        /// 这里把它挪到一间房的外夯土墙内侧（开间中心、半径 12.3 m、视高 1.6 m）。
        /// </summary>
        private static void FixWallHotspot(StringBuilder log)
        {
            GameObject wall = GameObject.Find("Hotspot_Wall");
            if (wall == null)
            {
                return;
            }

            const float angle = 128f * Mathf.Deg2Rad;
            const float radius = 12.2f;
            wall.transform.position = new Vector3(
                Mathf.Cos(angle) * radius, 1.6f, Mathf.Sin(angle) * radius);
            log.AppendLine("[热点] Hotspot_Wall -> " + wall.transform.position.ToString("F2"));
        }

        private static int FixHotspotPrompts(StringBuilder log)
        {
            // 旧提示牌由另一个一次性脚本生成，层级不可靠，这里整体重建。
            HotspotMarker[] oldMarkers = UnityEngine.Object.FindObjectsOfType<HotspotMarker>(true);
            foreach (HotspotMarker old in oldMarkers)
            {
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NotoSansSC-VF.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            Hotspot[] hotspots = UnityEngine.Object.FindObjectsOfType<Hotspot>(true);
            int fixedCount = 0;
            foreach (Hotspot hotspot in hotspots)
            {
                GameObject root = new GameObject("HotspotMarker_" + hotspot.gameObject.name,
                    typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));

                Canvas canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 12;

                RectTransform rect = root.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(780f, 520f);

                CanvasGroup group = root.GetComponent<CanvasGroup>();
                group.alpha = 0.0f;
                group.interactable = false;
                group.blocksRaycasts = false;

                // 未交互：一行提示，居中。
                Text prompt = CreateLabel(root.transform, "Prompt", font, 64, PromptText,
                    new Color(1.0f, 0.95f, 0.86f, 1.0f), TextAnchor.MiddleCenter);
                Stretch(prompt.rectTransform);

                // 交互后：标题 + 正文，占据同一块位置。
                GameObject detail = new GameObject("Detail", typeof(RectTransform));
                detail.transform.SetParent(root.transform, false);
                Stretch(detail.GetComponent<RectTransform>());

                Text title = CreateLabel(detail.transform, "Title", font, 52, "热点标题",
                    new Color(1.0f, 0.86f, 0.56f, 1.0f), TextAnchor.MiddleLeft);
                RectTransform titleRect = title.rectTransform;
                titleRect.anchorMin = new Vector2(0f, 1f);
                titleRect.anchorMax = new Vector2(1f, 1f);
                titleRect.pivot = new Vector2(0.5f, 1f);
                titleRect.offsetMin = new Vector2(26f, -110f);
                titleRect.offsetMax = new Vector2(-26f, -14f);

                Text body = CreateLabel(detail.transform, "Body", font, 36, "热点正文",
                    new Color(0.96f, 0.95f, 0.90f, 1.0f), TextAnchor.UpperLeft);
                body.lineSpacing = 1.12f;
                RectTransform bodyRect = body.rectTransform;
                bodyRect.anchorMin = Vector2.zero;
                bodyRect.anchorMax = Vector2.one;
                bodyRect.offsetMin = new Vector2(26f, 22f);
                bodyRect.offsetMax = new Vector2(-26f, -118f);

                detail.SetActive(false);

                HotspotMarker marker = root.AddComponent<HotspotMarker>();

                // 挂到热点正上方，位置跟着热点走。
                root.transform.SetParent(hotspot.transform, false);
                root.transform.position = hotspot.transform.position + Vector3.up * PromptHeightOffset;
                root.transform.localScale = new Vector3(0.002f, 0.002f, 0.002f);

                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchoredPosition = new Vector2(0f, PromptHeightOffset);

                // Canvas 正面是 -Z：forward 水平朝外，正面朝院内。
                Vector3 outward = root.transform.position;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.001f)
                {
                    outward = Vector3.forward;
                }
                root.transform.rotation = Quaternion.LookRotation(outward.normalized, Vector3.up);

                SerializedObject so = new SerializedObject(marker);
                SetObject(so, "promptText", prompt);
                SetObject(so, "detailRoot", detail);
                SetObject(so, "titleText", title);
                SetObject(so, "bodyText", body);
                SetObject(so, "canvasGroup", group);
                SetFloat(so, "showDistance", 5.5f);
                SetFloat(so, "fadeSpeed", 8.0f);
                SetFloat(so, "collapseExtraDistance", 2.0f);
                so.ApplyModifiedPropertiesWithoutUndo();

                fixedCount++;
                log.AppendLine(string.Format("[提示] {0} -> 热点 {1} @{2}", root.name, hotspot.name,
                    root.transform.position.ToString("F2")));
            }

            return fixedCount;
        }

        /// <summary>删除旧的“单独弹出”信息面板，简介改为显示在热点位置。</summary>
        private static void RemoveLegacyPanel(StringBuilder log)
        {
            GameObject panel = GameObject.Find("HotspotPanel");
            if (panel != null)
            {
                UnityEngine.Object.DestroyImmediate(panel);
                log.AppendLine("[面板] 已移除旧的 HotspotPanel（简介改到热点位置显示）");
            }
        }

        /// <summary>桌面底部操作提示补上跳跃键。</summary>
        private static void UpdateDesktopHint(StringBuilder log)
        {
            GameObject hint = GameObject.Find("DesktopHint");
            if (hint == null)
            {
                return;
            }

            Text text = hint.GetComponentInChildren<Text>(true);
            if (text == null)
            {
                return;
            }

            text.text = "点击画面锁定鼠标 · WASD 移动 · 空格跳跃 · 左键查看简介 · Esc 释放鼠标";
            log.AppendLine("[提示条] 已更新：" + text.text);
        }

        // ------------------------------------------------------------------
        // 2. 房间灯
        // ------------------------------------------------------------------

        private static readonly float[] StairAngles = { 60f, -30f, -120f, 150f };

        private static bool IsStairAngle(float angle)
        {
            foreach (float stair in StairAngles)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(angle, stair)) < 12.0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static int FixRoomLights(StringBuilder log)
        {
            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>(true);
            int count = 0;
            foreach (Light light in lights)
            {
                if (!light.gameObject.name.StartsWith("RoomLight_") ||
                    light.gameObject.name == "RoomLight_CentralHall")
                {
                    continue;
                }

                Vector3 p = light.transform.position;
                float angle = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;

                // 只有落在楼梯间角度的灯才需要镜像；已经修好的灯保持不动，脚本可重复运行。
                if (!IsStairAngle(angle))
                {
                    continue;
                }

                p.x = -p.x;
                light.transform.position = p;
                count++;
            }

            // 按楼层输出角度，确认 7 间房各有一盏灯。
            List<float> ground = new List<float>();
            List<float> upper = new List<float>();
            foreach (Light light in lights)
            {
                if (!light.gameObject.name.StartsWith("RoomLight_") ||
                    light.gameObject.name == "RoomLight_CentralHall")
                {
                    continue;
                }

                Vector3 p = light.transform.position;
                float angle = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                (p.y < 4.5f ? ground : upper).Add(Mathf.Round(angle));
                log.AppendLine(string.Format("[灯] {0} angle={1:F0} r={2:F2} y={3:F2} I={4}",
                    light.gameObject.name, angle, new Vector2(p.x, p.z).magnitude, p.y, light.intensity));
            }

            ground.Sort();
            upper.Sort();
            log.AppendLine("[灯] 一层角度: " + string.Join(", ", ground.ConvertAll(v => v.ToString("F0")).ToArray()));
            log.AppendLine("[灯] 二层角度: " + string.Join(", ", upper.ConvertAll(v => v.ToString("F0")).ToArray()));
            return count;
        }

        // ------------------------------------------------------------------
        // 3. 地板碰撞
        // ------------------------------------------------------------------

        private static void FixFloorCollision(StringBuilder log)
        {
            GameObject floor = GameObject.Find("FloorCollision");
            if (floor == null)
            {
                floor = new GameObject("FloorCollision");
            }

            floor.transform.position = Vector3.zero;
            floor.transform.rotation = Quaternion.identity;
            floor.transform.localScale = Vector3.one;
            floor.layer = 0;

            BoxCollider box = floor.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = floor.AddComponent<BoxCollider>();
            }

            // 建筑内地面标高 0.09 m；顶面正好落在这个高度。
            box.center = new Vector3(0f, -0.21f, 0f);
            box.size = new Vector3(30f, 0.6f, 30f);
            box.isTrigger = false;
            box.enabled = true;

            log.AppendLine(string.Format("[地板] FloorCollision top={0:F2} size={1}",
                box.bounds.max.y, box.size));
        }

        // ------------------------------------------------------------------
        // 4. 家具碰撞
        // ------------------------------------------------------------------

        /// <summary>
        /// 模型把房间家具（床、桌、柜、灶、缸、猪栏、厕所隔断等）合并成了一个
        /// SM_Tulou_Furniture 网格，之前没有挂任何 Collider，所以能穿过去。
        /// 这里给家具合并网格和祖堂牌位面补上 MeshCollider。
        /// </summary>
        private static int AddFurnitureColliders(StringBuilder log)
        {
            GameObject model = GameObject.Find("Tulou");
            if (model == null)
            {
                log.AppendLine("[家具] 找不到 Tulou 模型");
                return 0;
            }

            int added = 0;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !IsFurnitureMesh(filter.gameObject.name))
                {
                    continue;
                }

                if (filter.GetComponent<Collider>() != null)
                {
                    continue;
                }

                MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
                added++;

                log.AppendLine(string.Format("[家具] {0} 加 MeshCollider，顶点 {1}，包围盒 {2}",
                    filter.gameObject.name, filter.sharedMesh.vertexCount, filter.sharedMesh.bounds.ToString("F2")));
            }

            log.AppendLine("[家具] 新增碰撞体数量: " + added);
            return added;
        }

        private static bool IsFurnitureMesh(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (name == "SM_Tulou_Furniture")
            {
                return true;
            }

            if (name.StartsWith("SM_AncestralHall_TabletFace"))
            {
                return true;
            }

            return name.StartsWith("FD_");
        }

        // ------------------------------------------------------------------
        // 工具
        // ------------------------------------------------------------------

        private static Text CreateLabel(Transform parent, string name, Font font, int size,
            string text, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            Text label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.text = text;
            label.alignment = anchor;
            label.color = color;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            // 只做文字描边，不加背景板。
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2.0f, -2.0f);

            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetObject(SerializedObject so, string property, UnityEngine.Object value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p != null)
            {
                p.objectReferenceValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string property, float value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p != null)
            {
                p.floatValue = value;
            }
        }

        // ------------------------------------------------------------------
        // 校验
        // ------------------------------------------------------------------

        private static void Validate(Scene scene, StringBuilder log)
        {
            log.AppendLine("=== 校验：热点文字牌 ===");
            foreach (HotspotMarker marker in UnityEngine.Object.FindObjectsOfType<HotspotMarker>(true))
            {
                log.AppendLine(string.Format("{0} parent={1} world={2} alpha={3} expanded={4}",
                    marker.name, marker.transform.parent != null ? marker.transform.parent.name : "null",
                    marker.transform.position.ToString("F2"),
                    marker.GetComponent<CanvasGroup>() != null
                        ? marker.GetComponent<CanvasGroup>().alpha.ToString("F2") : "no-group",
                    marker.IsExpanded));
            }

            log.AppendLine("=== 校验：旧面板 ===");
            log.AppendLine("HotspotPanel exists = " + (GameObject.Find("HotspotPanel") != null));

            log.AppendLine("=== 校验：地板碰撞 ===");
            for (int i = 0; i < 12; i++)
            {
                float deg = 90.0f - 30.0f * i;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(rad) * 11f, 0f, Mathf.Sin(rad) * 11f);
                RaycastHit hit;
                bool ok = Physics.Raycast(new Vector3(p.x, 1.5f, p.z), Vector3.down, out hit, 5f,
                    ~0, QueryTriggerInteraction.Ignore);
                log.AppendLine(string.Format("angle {0,6:F0}: {1}", deg,
                    ok ? hit.collider.name + " y=" + hit.point.y.ToString("F2") : "MISS"));
            }
        }
    }
}
#endif


