using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Tulou.EditorTools
{
    /// <summary>
    /// 一键搭好"能上下楼"的第一人称玩家，或者给已有玩家补上楼梯参数与身体模型。
    /// 菜单在 Unity 顶部：Tulou ▸ 玩家 ▸ ...
    /// </summary>
    public static class TulouPlayerSetup
    {
        private const float BodyHeight = 1.75f;
        private const float EyeHeight = 1.62f;
        private const float Radius = 0.30f;
        private const float StepOffset = 0.36f;
        private const float SlopeLimit = 50f;

        [MenuItem("Tulou/玩家/创建键鼠第一人称玩家", false, 10)]
        public static void CreateDesktopPlayer()
        {
            GameObject root = new GameObject("DesktopPlayer");
            Undo.RegisterCreatedObjectUndo(root, "创建第一人称玩家");

            // 优先使用模型导出的出生点空物体（GLB 里的 ANCHOR_Spawn_Desktop）
            Vector3 spawn = new Vector3(0f, 0.02f, 7.0f);
            GameObject anchor = GameObject.Find("ANCHOR_Spawn_Desktop");
            if (anchor == null)
            {
                anchor = GameObject.Find("ANCHOR_Spawn_VR");
            }
            if (anchor != null)
            {
                spawn = anchor.transform.position;
                spawn.y = 0.02f;
            }
            root.transform.position = spawn;
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            CharacterController controller = root.AddComponent<CharacterController>();
            ApplyTulouCharacterSettings(controller);

            GameObject cameraGo = new GameObject("PlayerCamera");
            cameraGo.transform.SetParent(root.transform, false);
            cameraGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            cameraGo.AddComponent<AudioListener>();

            Undo.AddComponent<DesktopPlayerController>(root);
            Undo.AddComponent<FirstPersonBodyRig>(root);
            Undo.AddComponent<PlayerPresence>(root);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Tulou] 已创建 DesktopPlayer：CharacterController 已按土楼楼梯参数配置" +
                      "（stepOffset=" + StepOffset + "m，slopeLimit=" + SlopeLimit + "°）。", root);
        }

        [MenuItem("Tulou/玩家/修复选中玩家的楼梯碰撞参数", false, 20)]
        public static void FixSelectedPlayers()
        {
            int fixedCount = 0;
            foreach (GameObject go in Selection.gameObjects)
            {
                CharacterController[] controllers = go.GetComponentsInChildren<CharacterController>(true);
                if (controllers.Length == 0 && go.TryGetComponent(out CharacterController single))
                {
                    controllers = new[] { single };
                }
                foreach (CharacterController controller in controllers)
                {
                    Undo.RecordObject(controller, "修复楼梯碰撞参数");
                    ApplyTulouCharacterSettings(controller);
                    EditorUtility.SetDirty(controller);
                    fixedCount++;
                }
            }

            if (fixedCount == 0)
            {
                Debug.LogWarning("[Tulou] 请先选中玩家根节点（带 CharacterController 的物体）。");
                return;
            }
            Debug.Log("[Tulou] 已修复 " + fixedCount + " 个 CharacterController 的楼梯参数。");
        }

        [MenuItem("Tulou/玩家/给选中玩家添加第一人称身体", false, 30)]
        public static void AddBodyRig()
        {
            int count = 0;
            foreach (GameObject go in Selection.gameObjects)
            {
                if (go.GetComponent<FirstPersonBodyRig>() != null)
                {
                    continue;
                }
                Undo.AddComponent<FirstPersonBodyRig>(go);
                count++;
            }
            Debug.Log(count > 0
                ? "[Tulou] 已添加第一人称身体：" + count + " 个，运行后低头即可看到躯干和四肢。"
                : "[Tulou] 选中物体上已经有 FirstPersonBodyRig。");
        }

        [MenuItem("Tulou/交互/添加祖堂牌位交互", false, 40)]
        public static void AddAltarInteraction()
        {
            if (Object.FindObjectOfType<AltarInfoZone>() != null)
            {
                Debug.Log("[Tulou] 场景里已经有 AltarInfoZone 了，不用重复添加。");
                return;
            }

            GameObject model = GameObject.Find("Tulou");
            if (model == null)
            {
                model = GameObject.Find("Tulou_Chengqi_Simplified");
            }

            GameObject host = new GameObject("AltarInfoZone");
            Undo.RegisterCreatedObjectUndo(host, "添加祖堂交互");
            if (model != null)
            {
                host.transform.SetParent(model.transform, false);
            }

            AltarInfoZone zone = Undo.AddComponent<AltarInfoZone>(host);
            Transform anchor = FindDeep(host.transform.root, "ANCHOR_AltarInteract");
            if (anchor != null)
            {
                zone.SetInteractionPoint(anchor);
                Debug.Log("[Tulou] 祖堂交互已添加，交互点：" + anchor.name + "。运行后走近牌位按 F。");
            }
            else
            {
                Debug.LogWarning("[Tulou] 没找到 ANCHOR_AltarInteract，交互点用 AltarInfoZone 自身位置，请手动拖到牌位前。");
            }
            EditorSceneManager.MarkSceneDirty(host.scene);
        }

        [MenuItem("Tulou/检查/输出土楼模型尺寸与玩家参数", false, 100)]
        public static void PrintModelInfo()
        {
            GameObject root = GameObject.Find("Tulou_Chengqi_Simplified");
            if (root == null)
            {
                Debug.Log("[Tulou] 场景里没找到根节点 Tulou_Chengqi_Simplified。");
            }
            else
            {
                Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    bounds.Encapsulate(renderer.bounds);
                }
                Debug.Log("[Tulou] 模型包围盒 size=" + bounds.size + "，中心=" + bounds.center +
                          "；楼梯踢面约 0.189 m，建议 CharacterController.stepOffset ≥ 0.30 m。");
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static void ApplyTulouCharacterSettings(CharacterController controller)
        {
            controller.radius = Radius;
            controller.height = Mathf.Max(controller.height, BodyHeight);
            controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
            controller.stepOffset = StepOffset;
            controller.slopeLimit = SlopeLimit;
            controller.skinWidth = 0.02f;
            controller.minMoveDistance = 0f;
        }
    }
}
