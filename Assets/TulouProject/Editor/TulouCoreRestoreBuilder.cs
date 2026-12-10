#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.SpatialTracking;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Tulou.EditorTools
{
    /// <summary>
    /// 恢复第一天/第二天的核心内容：
    /// - Tag/Layer：Hotspot、Player；
    /// - 4 个热点（按用户要求不再放“瞭望小窗”）；
    /// - UGUI 单面板、关闭按钮、桌面中心射线；
    /// - 天井/祖堂区域音效、昼夜按钮；
    /// - XR Origin + 手柄射线 + InputModeManager 双输入；
    /// - OpenXR General Settings 与常用控制器 Profile。
    ///
    /// 使用方法：菜单 Tulou/场景/生成完整 PCVR 场景
    /// 或命令行：-executeMethod Tulou.EditorTools.TulouCoreRestoreBuilder.BuildAll
    /// </summary>
    public static class TulouCoreRestoreBuilder
    {
        private const string ScenePath = "Assets/Scenes/Tulou_PCVR.unity";
        private const string ModelPath = "Assets/Models/Tulou_Chengqi_Steam.glb";
        private const string FontPath = "Assets/Fonts/NotoSansSC-VF.ttf";
        private const string XRSettingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        private const string OpenXRFeaturePath = "Assets/XR/Settings/OpenXR Package Settings.asset";
        private const string LineMaterialPath = "Assets/TulouProject/Materials/XRLine.mat";
        private const string CourtyardClipPath = "Assets/Audio/Tulou_Courtyard_Ambient.wav";
        private const string HallClipPath = "Assets/Audio/Tulou_Hall_Ambient.wav";

        private const int HotspotLayer = 8;
        private const int PlayerLayer = 9;

        [MenuItem("Tulou/场景/生成完整 PCVR 场景")]
        public static void BuildAll()
        {
            try
            {
                EnsureTagsAndLayers();
                EnsureOpenXR();
                AssetDatabase.Refresh();

                BuildScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[TulouBuilder] 完整 PCVR 场景已生成：" + ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                throw;
            }
        }

        // ------------------------------------------------------------------
        // Project settings
        // ------------------------------------------------------------------

        private static void EnsureTagsAndLayers()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                throw new InvalidOperationException("Cannot load TagManager.asset");
            }

            SerializedObject tagManager = new SerializedObject(assets[0]);

            SerializedProperty tags = tagManager.FindProperty("tags");
            bool hasHotspotTag = false;
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue == "Hotspot")
                {
                    hasHotspotTag = true;
                    break;
                }
            }

            if (!hasHotspotTag)
            {
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "Hotspot";
            }

            SerializedProperty layers = tagManager.FindProperty("layers");
            SetLayer(layers, HotspotLayer, "Hotspot");
            SetLayer(layers, PlayerLayer, "Player");

            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            Debug.Log($"[TulouBuilder] Tags/Layers: Hotspot={LayerMask.NameToLayer("Hotspot")}, " +
                      $"Player={LayerMask.NameToLayer("Player")}");
        }

        private static void SetLayer(SerializedProperty layers, int index, string name)
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(layer.stringValue) || layer.stringValue == name)
            {
                layer.stringValue = name;
            }
            else
            {
                Debug.LogWarning($"[TulouBuilder] Layer {index} already used by '{layer.stringValue}', " +
                                 $"cannot set '{name}'.");
            }
        }

        private static void EnsureOpenXR()
        {
            XRGeneralSettingsPerBuildTarget perTarget =
                AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(XRSettingsPath);
            if (perTarget == null)
            {
                throw new InvalidOperationException("Missing " + XRSettingsPath);
            }

            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Standalone))
            {
                perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Standalone);
            }

            XRGeneralSettings general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (general == null)
            {
                throw new InvalidOperationException("Cannot create XRGeneralSettings for Standalone.");
            }

            if (general.Manager == null)
            {
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Standalone);
            }

            general.InitManagerOnStart = true;
            EditorUtility.SetDirty(general);

            bool assigned = XRPackageMetadataStore.AssignLoader(
                general.Manager,
                "UnityEngine.XR.OpenXR.OpenXRLoader",
                BuildTargetGroup.Standalone);

            if (!assigned)
            {
                Debug.LogWarning("[TulouBuilder] OpenXR loader assignment returned false; " +
                                 "check XR Plug-in Management > PC Standalone.");
            }

            OpenXRSettings openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (openXr != null)
            {
                openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                EditorUtility.SetDirty(openXr);
            }

            // 现有 Package Settings 里的 Profile 默认全部 m_enabled=0。
            // 这里只打开实际会用到的交互 Profile，不打开 Mock/调试特性。
            UnityEngine.Object[] features = AssetDatabase.LoadAllAssetsAtPath(OpenXRFeaturePath);
            int enabledProfiles = 0;
            foreach (UnityEngine.Object obj in features)
            {
                if (!(obj is OpenXRFeature feature))
                {
                    continue;
                }

                string typeName = feature.GetType().Name;
                bool profile =
                    typeName.Contains("OculusTouch") ||
                    typeName.Contains("MetaQuestTouch") ||
                    typeName.Contains("ValveIndex") ||
                    typeName.Contains("HTCVive") ||
                    typeName.Contains("MicrosoftMotion") ||
                    typeName.Contains("HPReverb");

                if (profile)
                {
                    feature.enabled = true;
                    EditorUtility.SetDirty(feature);
                    enabledProfiles++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[TulouBuilder] OpenXR: InitManagerOnStart={general.InitManagerOnStart}, " +
                      $"loaderAssigned={assigned}, profilesEnabled={enabledProfiles}");
        }

        // ------------------------------------------------------------------
        // Scene
        // ------------------------------------------------------------------

        private static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null)
            {
                Debug.LogWarning("[TulouBuilder] Font not found at " + FontPath +
                                 ", falling back to an OS font.");
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Noto Sans SC", "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 36);
            }

            Material lineMaterial = EnsureLineMaterial();

            GameObject model = InstantiateModel();
            AddSelectiveColliders(model);
            AddPigMotion(model);
            AddHotspotProxies(model);
            AddAudioZones(model);
            AddLighting();
            AddUI(font, out Canvas hotspotCanvas, out HotspotInfoPanel panel,
                  out Canvas dayNightCanvas, out GameObject crosshair,
                  out EventSystem vrEventSystem, out EventSystem desktopEventSystem);
            BuildDesktopPlayer(model, hotspotCanvas, dayNightCanvas, panel, crosshair,
                               desktopEventSystem, out GameObject desktopRoot, out Camera desktopCamera);
            BuildVRPlayer(model, lineMaterial, out GameObject vrRoot, out Camera vrCamera);
            AddManagers(model, vrRoot, desktopRoot, vrCamera, desktopCamera,
                        vrEventSystem, desktopEventSystem, hotspotCanvas, dayNightCanvas, crosshair);

            // 两套装置默认 inactive；InputModeManager 在 Awake/Start 里只激活一套。
            desktopRoot.SetActive(false);
            vrRoot.SetActive(false);
            crosshair.SetActive(false);
            vrEventSystem.gameObject.SetActive(false);
            desktopEventSystem.gameObject.SetActive(false);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            Debug.Log("[TulouBuilder] Scene saved. Colliders=" + CountColliders(model));
        }

        private static GameObject InstantiateModel()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (prefab == null)
            {
                throw new InvalidOperationException("Missing model: " + ModelPath);
            }

            GameObject model = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (model == null)
            {
                throw new InvalidOperationException("Cannot instantiate model prefab.");
            }

            model.name = "Tulou";
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.identity;

            // glTFast 有时会把部分 mesh 留在 glTF 场景根层；统一收进 Tulou 根节点。
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root == model)
                {
                    continue;
                }

                if (root.name.StartsWith("SM_") ||
                    root.name.StartsWith("ANCHOR_") ||
                    root.name.StartsWith("HOTSPOT_") ||
                    root.name.StartsWith("ZONE_") ||
                    root.name.StartsWith("Pig_"))
                {
                    root.transform.SetParent(model.transform, true);
                }
            }

            return model;
        }

        private static bool IsStructuralMesh(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (name.Contains("Rail") || name.Contains("Fence") ||
                name.Contains("Slat") || name.Contains("Post") ||
                name.Contains("Window") || name.Contains("Roof") ||
                name.Contains("Furniture") || name.Contains("Tablet") ||
                name.Contains("Lantern"))
            {
                return false;
            }

            return name.StartsWith("SM_Tulou_Wall") ||
                   name.StartsWith("SM_Tulou_Rooms") ||
                   name.StartsWith("SM_Tulou_Corridors") ||
                   name.StartsWith("SM_Tulou_Stairs") ||
                   name.StartsWith("SM_Stair") ||
                   name.StartsWith("SM_Ground") ||
                   name.StartsWith("SM_AncestralHall");
        }

        private static void AddSelectiveColliders(GameObject model)
        {
            int count = 0;
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                Transform t = renderer.transform;
                if (!IsStructuralMesh(t.name))
                {
                    continue;
                }

                if (t.GetComponent<Collider>() == null)
                {
                    MeshCollider collider = t.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = t.GetComponent<MeshFilter>()?.sharedMesh;
                    collider.convex = false;
                    count++;
                }

                GameObjectUtility.SetStaticEditorFlags(
                    t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            Debug.Log("[TulouBuilder] Selective MeshColliders=" + count);
        }

        private static int CountColliders(GameObject model)
        {
            return model.GetComponentsInChildren<Collider>(true).Length;
        }

        private static void AddPigMotion(GameObject model)
        {
            GameObject herd = new GameObject("PigHerd");
            herd.transform.SetParent(model.transform, false);
            herd.AddComponent<PenPigMotion>();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform result = FindDeep(child, name);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private static void AddHotspotProxies(GameObject model)
        {
            GameObject root = new GameObject("HotspotProxies");
            GameObject[] hotspots =
            {
                CreateHotspot(root.transform, model, "Hotspot_Wall", "HOTSPOT_RammedWall",
                    HotspotId.RammedEarthWall, new Vector3(2.4f, 2.2f, 1.0f), new Vector3(0, 0, 0)),
                CreateHotspot(root.transform, model, "Hotspot_Corridor", "HOTSPOT_Corridor",
                    HotspotId.RingCorridor, new Vector3(2.8f, 2.2f, 2.8f), new Vector3(0, 0, 0)),
                CreateHotspot(root.transform, model, "Hotspot_Courtyard", "HOTSPOT_Courtyard",
                    HotspotId.Courtyard, new Vector3(3.0f, 1.5f, 3.0f), new Vector3(0, 0.9f, 0)),
                CreateHotspot(root.transform, model, "Hotspot_Hall", "HOTSPOT_AncestralHall",
                    HotspotId.AncestralHall, new Vector3(3.2f, 2.2f, 2.2f), new Vector3(0, 0, 0))
            };

            // 用户明确删除了“瞭望小窗”的文案；这里不再创建第 5 个热点代理。
            foreach (GameObject hotspot in hotspots)
            {
                if (hotspot != null)
                {
                    hotspot.transform.SetParent(root.transform, true);
                }
            }
        }

        private static GameObject CreateHotspot(Transform parent, GameObject model, string objectName,
            string anchorName, HotspotId id, Vector3 size, Vector3 offset)
        {
            Transform anchor = FindDeep(model.transform, anchorName);
            if (anchor == null)
            {
                Debug.LogWarning("[TulouBuilder] Missing anchor: " + anchorName);
                return null;
            }

            GameObject go = new GameObject(objectName);
            go.transform.position = anchor.position + offset;
            go.transform.rotation = anchor.rotation;
            go.layer = LayerMask.NameToLayer("Hotspot");
            go.tag = "Hotspot";

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = false;

            Hotspot hotspot = go.AddComponent<Hotspot>();
            SetInt(hotspot, "hotspotId", (int)id);

            go.AddComponent<VRHotspotInteractable>();
            return go;
        }

        private static void AddAudioZones(GameObject model)
        {
            AudioClip courtyard = AssetDatabase.LoadAssetAtPath<AudioClip>(CourtyardClipPath);
            AudioClip hall = AssetDatabase.LoadAssetAtPath<AudioClip>(HallClipPath);

            CreateAudioZone(model, "Audio_Courtyard", "ZONE_CourtyardAudio",
                courtyard, 0.55f, 0, new Vector3(0, 1.5f, 0), true);
            CreateAudioZone(model, "Audio_AncestralHall", "ZONE_AncestralHallAudio",
                hall, 0.50f, 10, Vector3.zero, false);

            if (courtyard == null || hall == null)
            {
                Debug.LogWarning("[TulouBuilder] One or both ambient clips are missing; " +
                                 "audio zones will stay silent until clips are assigned.");
            }
        }

        private static void CreateAudioZone(GameObject model, string objectName, string anchorName,
            AudioClip clip, float volume, int priority, Vector3 offset, bool sphere)
        {
            Transform anchor = FindDeep(model.transform, anchorName);
            Vector3 position = anchor != null ? anchor.position + offset : offset;

            GameObject zone = new GameObject(objectName);
            zone.transform.position = position;

            AudioSource source = zone.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0.0f;
            source.volume = 0.0f;
            source.clip = clip;

            if (sphere)
            {
                SphereCollider sphereCollider = zone.AddComponent<SphereCollider>();
                sphereCollider.radius = 6.8f;
                sphereCollider.isTrigger = true;
            }
            else
            {
                BoxCollider box = zone.AddComponent<BoxCollider>();
                box.size = new Vector3(5.8f, 3.2f, 4.8f);
                box.isTrigger = true;
            }

            AreaAudioTrigger trigger = zone.AddComponent<AreaAudioTrigger>();
            SetObject(trigger, "clip", clip);
            SetFloat(trigger, "volume", volume);
            SetInt(trigger, "priority", priority);
        }

        private static void AddLighting()
        {
            GameObject lighting = new GameObject("Lighting");

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(lighting.transform, false);
            sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.80f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;

            GameObject moonObject = new GameObject("Moon");
            moonObject.transform.SetParent(lighting.transform, false);
            moonObject.transform.rotation = Quaternion.Euler(52f, 148f, 0f);
            Light moon = moonObject.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.73f, 1.0f);
            moon.intensity = 0f;
            moon.shadows = LightShadows.None;

            DayNightController controller = lighting.AddComponent<DayNightController>();
            SetObject(controller, "sunLight", sun);
            SetObject(controller, "moonLight", moon);
        }

        // ------------------------------------------------------------------
        // UI
        // ------------------------------------------------------------------

        private static void AddUI(Font font, out Canvas hotspotCanvas, out HotspotInfoPanel panel,
            out Canvas dayNightCanvas, out GameObject crosshair,
            out EventSystem vrEventSystem, out EventSystem desktopEventSystem)
        {
            hotspotCanvas = CreateHotspotPanel(font, out panel);
            dayNightCanvas = CreateDayNightCanvas(font);
            crosshair = CreateCrosshair(font);
            vrEventSystem = CreateEventSystem("EventSystem_VR", true);
            desktopEventSystem = CreateEventSystem("EventSystem_Desktop", false);
        }

        private static Canvas CreateHotspotPanel(Font font, out HotspotInfoPanel panel)
        {
            GameObject root = new GameObject("HotspotPanel",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster),
                typeof(TrackedDeviceGraphicRaycaster), typeof(CanvasGroup));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 20;

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1000, 700);
            rect.localScale = Vector3.one * 0.0012f;

            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            GameObject background = CreateImage(root.transform, "Background",
                new Color(0.055f, 0.065f, 0.075f, 0.94f));
            Stretch(background.GetComponent<RectTransform>());

            Text title = CreateText(root.transform, "Title", "热点标题", font, 64,
                new Color(0.95f, 0.82f, 0.55f, 1f), TextAnchor.UpperLeft);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(0, 1), new Vector2(44, -36), new Vector2(860, 84));

            Text body = CreateText(root.transform, "Body", "热点正文", font, 44,
                new Color(0.92f, 0.92f, 0.89f, 1f), TextAnchor.UpperLeft);
            body.lineSpacing = 1.08f;
            SetRect(body.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(0, 1), new Vector2(44, -142), new Vector2(930, 445));

            Text hint = CreateText(root.transform, "Hint", "再次点击同一热点，或点右上角关闭", font, 26,
                new Color(0.68f, 0.72f, 0.72f, 1f), TextAnchor.LowerLeft);
            SetRect(hint.rectTransform, new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(0, 0), new Vector2(44, 24), new Vector2(800, 44));

            GameObject closeObject = CreateImage(root.transform, "CloseButton",
                new Color(0.22f, 0.25f, 0.28f, 1f));
            SetRect(closeObject.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(1, 1), new Vector2(-42, -34), new Vector2(142, 64));

            Button closeButton = closeObject.AddComponent<Button>();
            closeButton.targetGraphic = closeObject.GetComponent<Image>();
            Text closeLabel = CreateText(closeObject.transform, "Label", "关闭", font, 30,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(closeLabel.rectTransform);

            panel = root.AddComponent<HotspotInfoPanel>();
            SetObject(panel, "titleText", title);
            SetObject(panel, "bodyText", body);
            SetObject(panel, "closeButton", closeButton);
            SetFloat(panel, "distance", 1.9f);
            SetFloat(panel, "lateralOffset", 0.72f);

            return canvas;
        }

        private static Canvas CreateDayNightCanvas(Font font)
        {
            GameObject root = new GameObject("DayNightControls",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster),
                typeof(TrackedDeviceGraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 15;

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(520, 160);
            rect.localScale = Vector3.one * 0.0017f;

            GameObject buttonObject = CreateImage(root.transform, "Button",
                new Color(0.16f, 0.19f, 0.22f, 0.94f));
            Stretch(buttonObject.GetComponent<RectTransform>());
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();

            Text label = CreateText(buttonObject.transform, "Label", "切换至夜晚", font, 40,
                new Color(0.95f, 0.90f, 0.78f, 1f), TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);

            DayNightButton dayButton = buttonObject.AddComponent<DayNightButton>();
            SetObject(dayButton, "label", label);

            // 放在入口内侧右上方，面向出生点。
            GameObject anchorObject = GameObject.Find("ANCHOR_DayNightButton");
            Vector3 position = anchorObject != null
                ? anchorObject.transform.position
                : new Vector3(2.2f, 1.35f, 6.4f);
            root.transform.position = position;
            root.transform.rotation = Quaternion.LookRotation(
                position - new Vector3(0f, 1.6f, 7f), Vector3.up);

            return canvas;
        }

        private static GameObject CreateCrosshair(Font font)
        {
            GameObject root = new GameObject("DesktopCrosshair",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            Text plus = CreateText(root.transform, "Plus", "+", font, 30,
                new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
            SetRect(plus.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            plus.raycastTarget = false;

            return root;
        }

        private static EventSystem CreateEventSystem(string name, bool vr)
        {
            GameObject go = new GameObject(name);
            EventSystem eventSystem = go.AddComponent<EventSystem>();
            eventSystem.sendNavigationEvents = false;

            if (vr)
            {
                go.AddComponent<XRUIInputModule>();
            }

            return eventSystem;
        }

        private static GameObject CreateImage(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font,
            int size, Color color, TextAnchor alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = content;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ------------------------------------------------------------------
        // Players
        // ------------------------------------------------------------------

        private static void BuildDesktopPlayer(GameObject model, Canvas hotspotCanvas,
            Canvas dayNightCanvas, HotspotInfoPanel panel, GameObject crosshair,
            EventSystem eventSystem, out GameObject root, out Camera camera)
        {
            Transform spawn = FindDeep(model.transform, "ANCHOR_Spawn_Desktop");
            Vector3 position = spawn != null ? spawn.position : new Vector3(0, 0.02f, 7f);

            root = new GameObject("DesktopPlayer");
            root.transform.position = new Vector3(position.x, 0.02f, position.z);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            root.layer = LayerMask.NameToLayer("Player");
            root.tag = "Player";

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.875f, 0f);
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.36f;
            controller.skinWidth = 0.02f;

            root.AddComponent<DesktopPlayerController>();
            root.AddComponent<FirstPersonBodyRig>();

            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cameraObject.tag = "MainCamera";
            camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            camera.fieldOfView = 65f;
            cameraObject.AddComponent<AudioListener>();

            CreatePlayerPresence(root, 1.0f);

            DesktopRayPointer pointer = cameraObject.AddComponent<DesktopRayPointer>();
            SetObject(pointer, "playerCamera", camera);
            SetObject(pointer, "eventSystem", eventSystem);
            SetArray(pointer, "uiRaycasters", new UnityEngine.Object[]
            {
                hotspotCanvas.GetComponent<GraphicRaycaster>(),
                dayNightCanvas.GetComponent<GraphicRaycaster>()
            });
            SetObject(pointer, "crosshair", crosshair.GetComponentInChildren<Text>(true));
            SetInt(pointer, "worldMask", (1 << 0) | (1 << HotspotLayer));

            SetObject(root.GetComponent<DesktopPlayerController>(), "playerCamera", camera);
            SetObject(root.GetComponent<FirstPersonBodyRig>(), "cameraTransform", cameraObject.transform);
        }

        private static void BuildVRPlayer(GameObject model, Material lineMaterial,
            out GameObject root, out Camera camera)
        {
            Transform spawn = FindDeep(model.transform, "ANCHOR_Spawn_VR");
            Vector3 position = spawn != null ? spawn.position : new Vector3(0, 0f, 7f);

            root = new GameObject("XR Origin (VR)");
            root.transform.position = new Vector3(position.x, 0f, position.z);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            root.layer = LayerMask.NameToLayer("Player");
            root.tag = "Player";

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.875f, 0f);
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.36f;
            controller.skinWidth = 0.02f;

            VRPlayerLocomotion locomotion = root.AddComponent<VRPlayerLocomotion>();

            GameObject offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.transform.SetParent(offset.transform, false);
            cameraObject.tag = "MainCamera";
            camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            camera.fieldOfView = 60f;
            cameraObject.AddComponent<AudioListener>();

            TrackedPoseDriver pose = cameraObject.AddComponent<TrackedPoseDriver>();
            pose.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice,
                TrackedPoseDriver.TrackedPose.Center);

            XROrigin origin = root.AddComponent<XROrigin>();
            origin.Camera = camera;
            origin.CameraFloorOffsetObject = offset;

            CreatePlayerPresence(root, 1.0f);

            GameObject interactionManagerObject = new GameObject("XR Interaction Manager");
            XRInteractionManager manager = interactionManagerObject.AddComponent<XRInteractionManager>();

            CreateController(offset.transform, manager, lineMaterial, XRNode.LeftHand);
            CreateController(offset.transform, manager, lineMaterial, XRNode.RightHand);

            SetObject(locomotion, "headCamera", camera);
        }

        private static void CreateController(Transform parent, XRInteractionManager manager,
            Material lineMaterial, XRNode node)
        {
            GameObject go = new GameObject(node == XRNode.LeftHand ? "Left Controller" : "Right Controller");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(
                node == XRNode.LeftHand ? -0.25f : 0.25f, 1.1f, 0.35f);

            XRController controller = go.AddComponent<XRController>();
            controller.controllerNode = node;
            controller.selectUsage = InputHelpers.Button.Trigger;
            controller.activateUsage = InputHelpers.Button.Trigger;
            controller.uiPressUsage = InputHelpers.Button.Trigger;

            XRRayInteractor ray = go.AddComponent<XRRayInteractor>();
            ray.interactionManager = manager;
            ray.maxRaycastDistance = 24f;
            ray.raycastMask = (1 << 0) | (1 << HotspotLayer);
            ray.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            ray.hitClosestOnly = true;
            ray.enableUIInteraction = true;
            ray.lineType = XRRayInteractor.LineType.StraightLine;

            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = 0.005f;
            line.endWidth = 0.005f;
            line.material = lineMaterial;
            line.startColor = new Color(0.4f, 0.9f, 1f, 0.8f);
            line.endColor = new Color(0.4f, 0.9f, 1f, 0.15f);

            XRInteractorLineVisual visual = go.AddComponent<XRInteractorLineVisual>();
            visual.lineWidth = 0.005f;

            GameObject hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = "ControllerVisual";
            hand.transform.SetParent(go.transform, false);
            hand.transform.localPosition = Vector3.zero;
            hand.transform.localScale = new Vector3(0.06f, 0.06f, 0.16f);
            UnityEngine.Object.DestroyImmediate(hand.GetComponent<Collider>());
            hand.layer = LayerMask.NameToLayer("Ignore Raycast");
            MeshRenderer handRenderer = hand.GetComponent<MeshRenderer>();
            handRenderer.sharedMaterial = lineMaterial;
        }

        private static void CreatePlayerPresence(GameObject playerRoot, float height)
        {
            GameObject presence = new GameObject("PlayerPresence");
            presence.transform.SetParent(playerRoot.transform, false);
            presence.layer = LayerMask.NameToLayer("Player");

            PlayerPresence component = presence.AddComponent<PlayerPresence>();
            Rigidbody body = presence.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = presence.AddComponent<Rigidbody>();
            }
            body.isKinematic = true;
            body.useGravity = false;

            SphereCollider sphere = presence.GetComponent<SphereCollider>();
            if (sphere == null)
            {
                sphere = presence.AddComponent<SphereCollider>();
            }
            sphere.radius = 0.36f;
            sphere.center = new Vector3(0f, height, 0f);
            sphere.isTrigger = true;
        }

        // ------------------------------------------------------------------
        // Managers / wiring
        // ------------------------------------------------------------------

        private static void AddManagers(GameObject model, GameObject vrRoot, GameObject desktopRoot,
            Camera vrCamera, Camera desktopCamera, EventSystem vrEventSystem,
            EventSystem desktopEventSystem, Canvas hotspotCanvas, Canvas dayNightCanvas,
            GameObject crosshair)
        {
            GameObject experience = new GameObject("TulouExperience");

            HotspotManager hotspotManager = experience.AddComponent<HotspotManager>();
            HotspotInfoPanel panel = UnityEngine.Object.FindObjectOfType<HotspotInfoPanel>();
            SetObject(hotspotManager, "infoPanel", panel);

            InputModeManager inputMode = experience.AddComponent<InputModeManager>();
            SetObject(inputMode, "vrRigRoot", vrRoot);
            SetObject(inputMode, "desktopRigRoot", desktopRoot);
            SetObject(inputMode, "vrCamera", vrCamera);
            SetObject(inputMode, "desktopCamera", desktopCamera);
            SetObject(inputMode, "vrEventSystem", vrEventSystem);
            SetObject(inputMode, "desktopEventSystem", desktopEventSystem);
            SetArray(inputMode, "worldSpaceCanvases", new UnityEngine.Object[]
            {
                hotspotCanvas,
                dayNightCanvas
            });
            SetObject(inputMode, "desktopCrosshair", crosshair);
            SetFloat(inputMode, "detectionDelay", 0.8f);
            SetInt(inputMode, "modeOverride", (int)InputModeManager.ModeOverride.Auto);

            SetObject(panel, "closeButton", panel.GetComponentInChildren<Button>(true));
        }

        // ------------------------------------------------------------------
        // Serialized helpers
        // ------------------------------------------------------------------

        private static void SetObject(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning($"[TulouBuilder] Property '{property}' not found on {target.GetType().Name}");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object target, string property, UnityEngine.Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning($"[TulouBuilder] Array '{property}' not found on {target.GetType().Name}");
                return;
            }

            p.ClearArray();
            for (int i = 0; i < values.Length; i++)
            {
                p.InsertArrayElementAtIndex(i);
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(UnityEngine.Object target, string property, int value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning($"[TulouBuilder] Int '{property}' not found on {target.GetType().Name}");
                return;
            }
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(UnityEngine.Object target, string property, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning($"[TulouBuilder] Float '{property}' not found on {target.GetType().Name}");
                return;
            }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material EnsureLineMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
            if (existing != null)
            {
                return existing;
            }

            string directory = Path.GetDirectoryName(LineMaterialPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            Material material = new Material(shader)
            {
                name = "XRLine",
                color = new Color(0.35f, 0.85f, 1f, 0.8f)
            };
            AssetDatabase.CreateAsset(material, LineMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
#endif
