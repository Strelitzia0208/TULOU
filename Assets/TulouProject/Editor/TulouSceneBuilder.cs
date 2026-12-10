using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tulou.EditorTools
{
    /// <summary>
    /// 生成一个可以直接 Play 的土楼场景：
    /// 模型 + 碰撞体 + 第一人称玩家（相机 / 身体 / CharacterController）。
    /// 菜单：Tulou ▸ 场景 ▸ 生成可漫游场景；也可以命令行 -executeMethod 调用。
    /// </summary>
    public static class TulouSceneBuilder
    {
        private const string ModelPath = "Assets/Models/Tulou_Chengqi_Steam.glb";
        private const string ScenePath = "Assets/Scenes/Tulou_Play.unity";
        private const float EyeHeight = 1.62f;
        private const float BodyHeight = 1.75f;

        [MenuItem("Tulou/场景/生成可漫游场景", false, 1)]
        public static void BuildPlayableScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 默认相机换成玩家相机
            foreach (GameObject rootObject in scene.GetRootGameObjects())
            {
                if (rootObject.name == "Main Camera")
                {
                    Object.DestroyImmediate(rootObject);
                }
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (prefab == null)
            {
                AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            }
            if (prefab == null)
            {
                Debug.LogError("[Tulou] 找不到模型：" + ModelPath);
                return;
            }

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Tulou";
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.identity;

            int colliders = AddColliders(model);
            Debug.Log("[Tulou] 已给 " + colliders + " 个物体挂 MeshCollider。");

            GameObject pigHerd = new GameObject("PigHerd");
            pigHerd.transform.SetParent(model.transform, false);
            pigHerd.AddComponent<PenPigMotion>();

            GameObject player = CreatePlayer();
            Debug.Log("[Tulou] 玩家创建完成：" + player.name);

            GameObject altarZone = new GameObject("AltarInfoZone");
            altarZone.transform.SetParent(model.transform, false);
            AltarInfoZone zone = altarZone.AddComponent<AltarInfoZone>();
            Transform altarAnchor = FindDeep(model.transform, "ANCHOR_AltarInteract");
            if (altarAnchor != null)
            {
                zone.SetInteractionPoint(altarAnchor);
                Debug.Log("[Tulou] 祖堂牌位交互已绑定：" + altarAnchor.name);
            }
            else
            {
                Debug.LogWarning("[Tulou] 没找到 ANCHOR_AltarInteract，交互点暂时用 AltarInfoZone 自身位置。");
            }

            EditorSceneManager.SaveScene(scene, ScenePath);

            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Debug.Log("[Tulou] 场景已保存：" + ScenePath);
        }

        private static int AddColliders(GameObject model)
        {
            int count = 0;
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                Transform t = renderer.transform;
                if (!t.name.StartsWith("SM_"))
                {
                    continue;
                }
                if (t.GetComponent<MeshCollider>() == null)
                {
                    t.gameObject.AddComponent<MeshCollider>();
                    count++;
                }
            }
            return count;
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

        private static GameObject CreatePlayer()
        {
            GameObject player = new GameObject("DesktopPlayer");
            player.transform.position = new Vector3(0f, 0.02f, 7.0f);
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.radius = 0.30f;
            controller.height = BodyHeight;
            controller.center = new Vector3(0f, BodyHeight * 0.5f, 0f);
            controller.stepOffset = 0.36f;
            controller.slopeLimit = 50f;
            controller.skinWidth = 0.02f;
            controller.minMoveDistance = 0f;

            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            cameraObject.AddComponent<AudioListener>();

            player.AddComponent<DesktopPlayerController>();
            player.AddComponent<FirstPersonBodyRig>();
            player.AddComponent<PlayerPresence>();
            return player;
        }
    }
}
