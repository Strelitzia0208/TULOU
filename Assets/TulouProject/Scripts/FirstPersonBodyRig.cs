using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 第一人称身体：给相机绑一具可见的身体模型，让玩家低头能看到自己的
    /// 躯干、手臂和腿，走路时四肢摆动。
    ///
    /// 设计要点：
    /// - 身体挂在玩家根节点下，只跟随根节点的 Yaw，不跟随相机俯仰，
    ///   所以仰头低头时身体不会跟着翻转；
    /// - VR 下可以打开 followCameraYaw，让身体朝向跟着头显朝向转；
    /// - 身体由基础几何体拼成，不带任何 Collider，碰撞完全交给根节点上的
    ///   CharacterController，避免"自己撞自己"；
    /// - 步频由 CharacterController.velocity 推算，不需要改原有控制器；
    /// - 头部默认隐藏（否则低头会看到后脑勺）。
    ///
    /// 挂载：玩家根节点（和 CharacterController 同一物体）。
    /// </summary>
    [DisallowMultipleComponent]
    public class FirstPersonBodyRig : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("第一人称相机；留空会自动在子物体中查找。")]
        [SerializeField] private Transform cameraTransform;

        [Header("尺寸")]
        [Tooltip("眼睛高度（米），用于对齐头部；应与相机子物体的本地 Y 高度一致。")]
        [SerializeField, Min(1.0f)] private float eyeHeight = 1.62f;

        [Header("外观")]
        [SerializeField] private Color shirtColor = new Color(0.36f, 0.40f, 0.46f, 1f);
        [SerializeField] private Color pantsColor = new Color(0.20f, 0.22f, 0.26f, 1f);
        [SerializeField] private Color skinColor = new Color(0.82f, 0.66f, 0.53f, 1f);
        [SerializeField] private Color shoeColor = new Color(0.11f, 0.10f, 0.09f, 1f);

        [Header("动画")]
        [Tooltip("一个完整步态周期（左右各迈一步）走过的距离，米。")]
        [SerializeField, Min(0.4f)] private float strideLength = 1.40f;

        [Tooltip("大腿前后摆动最大角度（度）。")]
        [SerializeField, Range(0f, 60f)] private float legSwingAngle = 32f;

        [Tooltip("手臂前后摆动最大角度（度）。")]
        [SerializeField, Range(0f, 60f)] private float armSwingAngle = 24f;

        [Tooltip("行走时身体上下起伏幅度（米）。")]
        [SerializeField, Range(0f, 0.10f)] private float bobHeight = 0.03f;

        [Header("可见性")]
        [Tooltip("第一人称下隐藏头部，避免低头看到后脑勺；第三人称预览时可关闭。")]
        [SerializeField] private bool hideHeadInFirstPerson = true;

        [Header("VR")]
        [Tooltip("VR 下让身体朝向跟随头部朝向；桌面模式保持关闭。")]
        [SerializeField] private bool followCameraYaw = false;

        private CharacterController controller;
        private Transform bodyRoot;
        private Transform torso;
        private Transform head;
        private Transform armPivotL;
        private Transform armPivotR;
        private Transform legPivotL;
        private Transform legPivotR;
        private Renderer headRenderer;
        private float stepPhase;
        private bool built;

        /// <summary>相机节点，供其他脚本读取。</summary>
        public Transform CameraTransform
        {
            get
            {
                if (cameraTransform == null)
                {
                    Camera cam = GetComponentInChildren<Camera>(true);
                    if (cam != null)
                    {
                        cameraTransform = cam.transform;
                    }
                }
                return cameraTransform;
            }
        }

        private void Awake()
        {
            Build();
        }

        private void LateUpdate()
        {
            if (!built)
            {
                return;
            }

            Animate();
        }

        /// <summary>
        /// 运行时配置（VR 下由 VRPlayerLocomotion 调用）：
        /// 指定相机、眼睛高度、是否跟随头部朝向、是否隐藏头部。
        /// </summary>
        public void Configure(Transform camera, float eye, bool followYaw, bool hideHead)
        {
            cameraTransform = camera;
            followCameraYaw = followYaw;
            hideHeadInFirstPerson = hideHead;

            if (headRenderer != null)
            {
                headRenderer.enabled = !hideHeadInFirstPerson;
            }

            if (!Mathf.Approximately(eyeHeight, eye))
            {
                eyeHeight = eye;
                if (built)
                {
                    Rebuild();
                }
            }
        }

        /// <summary>整体显示/隐藏身体（例如切到 VR 时隐藏桌面身体）。</summary>
        public void SetBodyVisible(bool visible)
        {
            if (bodyRoot != null)
            {
                bodyRoot.gameObject.SetActive(visible);
            }
        }

        /// <summary>单独显示/隐藏头部。</summary>
        public void SetHeadVisible(bool visible)
        {
            if (headRenderer != null)
            {
                headRenderer.enabled = visible;
            }
        }

        /// <summary>重建身体（改了尺寸/颜色后调用）。</summary>
        public void Rebuild()
        {
            if (bodyRoot != null)
            {
                Destroy(bodyRoot.gameObject);
                bodyRoot = null;
            }
            built = false;
            Build();
        }

        private void Build()
        {
            if (built)
            {
                return;
            }
            built = true;

            if (controller == null)
            {
                controller = GetComponent<CharacterController>();
            }
            if (controller == null)
            {
                controller = GetComponentInParent<CharacterController>();
            }

            Material shirt = CreateMaterial(shirtColor);
            Material pants = CreateMaterial(pantsColor);
            Material skin = CreateMaterial(skinColor);
            Material shoe = CreateMaterial(shoeColor);

            GameObject rootGo = new GameObject("FPBody");
            bodyRoot = rootGo.transform;
            bodyRoot.SetParent(transform, false);
            bodyRoot.localPosition = Vector3.zero;
            bodyRoot.localRotation = Quaternion.identity;

            // 身体比例按 1.75 m 成人：臀 0.94、胸 1.22、肩 1.41、眼 1.62

            CreateCapsule("Pelvis", bodyRoot, new Vector3(0f, 0.94f, 0f), 0.26f, 0.15f, pants);
            torso = CreateCapsule("Torso", bodyRoot, new Vector3(0f, 1.22f, 0f), 0.52f, 0.17f, shirt);
            CreateCapsule("Neck", bodyRoot, new Vector3(0f, 1.50f, 0f), 0.10f, 0.055f, skin);

            head = CreatePart("Head", PrimitiveType.Sphere, bodyRoot,
                new Vector3(0f, eyeHeight + 0.015f, 0f), new Vector3(0.21f, 0.23f, 0.21f), skin);
            headRenderer = head.GetComponent<Renderer>();
            if (hideHeadInFirstPerson && headRenderer != null)
            {
                headRenderer.enabled = false;
            }

            BuildArm("L", 1f, shirt, skin);
            BuildArm("R", -1f, shirt, skin);
            BuildLeg("L", 1f, pants, shoe);
            BuildLeg("R", -1f, pants, shoe);
        }

        private void BuildArm(string side, float sign, Material shirt, Material skin)
        {
            Transform pivot = new GameObject("ArmPivot" + side).transform;
            pivot.SetParent(bodyRoot, false);
            pivot.localPosition = new Vector3(0.215f * sign, 1.40f, 0f);
            pivot.localRotation = Quaternion.identity;

            CreateCapsule("UpperArm" + side, pivot, new Vector3(0f, -0.30f, 0f), 0.30f, 0.052f, shirt);
            CreateCapsule("ForeArm" + side, pivot, new Vector3(0f, -0.47f, 0f), 0.24f, 0.045f, shirt);
            CreatePart("Hand" + side, PrimitiveType.Sphere, pivot,
                new Vector3(0f, -0.63f, 0f), new Vector3(0.09f, 0.11f, 0.09f), skin);

            if (side == "L")
            {
                armPivotL = pivot;
            }
            else
            {
                armPivotR = pivot;
            }
        }

        private void BuildLeg(string side, float sign, Material pants, Material shoe)
        {
            Transform pivot = new GameObject("LegPivot" + side).transform;
            pivot.SetParent(bodyRoot, false);
            pivot.localPosition = new Vector3(0.095f * sign, 0.90f, 0f);
            pivot.localRotation = Quaternion.identity;

            CreateCapsule("Thigh" + side, pivot, new Vector3(0f, -0.22f, 0f), 0.44f, 0.075f, pants);
            CreateCapsule("Shin" + side, pivot, new Vector3(0f, -0.66f, 0f), 0.42f, 0.065f, pants);
            CreatePart("Foot" + side, PrimitiveType.Cube, pivot,
                new Vector3(0f, -0.875f, 0.055f), new Vector3(0.10f, 0.07f, 0.24f), shoe);

            if (side == "L")
            {
                legPivotL = pivot;
            }
            else
            {
                legPivotR = pivot;
            }
        }

        private void Animate()
        {
            Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
            bool grounded = controller == null || controller.isGrounded;

            float planarSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float weight = Mathf.Clamp01(planarSpeed / 1.5f);   // 慢走时摆动幅度小
            if (!grounded)
            {
                weight *= 0.35f;                                 // 腾空时摆动减弱
            }

            // 步频：走过 strideLength 恰好完成一个左右循环
            stepPhase += planarSpeed * Time.deltaTime / Mathf.Max(0.4f, strideLength) * Mathf.PI * 2f;
            if (stepPhase > Mathf.PI * 2f)
            {
                stepPhase -= Mathf.PI * 2f;
            }

            float swing = Mathf.Sin(stepPhase) * weight;
            float legAngle = swing * legSwingAngle;
            float armAngle = swing * armSwingAngle;
            if (legPivotL != null) legPivotL.localRotation = Quaternion.Euler(legAngle, 0f, 0f);
            if (legPivotR != null) legPivotR.localRotation = Quaternion.Euler(-legAngle, 0f, 0f);
            if (armPivotL != null) armPivotL.localRotation = Quaternion.Euler(-armAngle, 0f, 0f);
            if (armPivotR != null) armPivotR.localRotation = Quaternion.Euler(armAngle, 0f, 0f);

            // 身体起伏：每迈一步一次，幅度随速度增加
            float bob = -Mathf.Abs(Mathf.Sin(stepPhase)) * bobHeight * weight;
            bodyRoot.localPosition = new Vector3(0f, bob, 0f);

            // VR 下身体朝向跟随头显朝向；桌面模式由玩家根节点自身的 Yaw 决定。
            if (followCameraYaw && cameraTransform != null)
            {
                bodyRoot.rotation = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
            }

            // 站立时的轻微呼吸，避免完全静止像雕塑
            if (weight < 0.05f && torso != null)
            {
                float breath = Mathf.Sin(Time.time * 1.6f) * 0.004f;
                torso.localPosition = new Vector3(0f, 1.22f + breath, 0f);
            }
        }

        private Transform CreateCapsule(string partName, Transform parent, Vector3 localPos,
                                        float length, float radius, Material material)
        {
            // Unity 胶囊默认高 2、直径 1：y 缩放 = 长度/2，x/z 缩放 = 直径
            return CreatePart(partName, PrimitiveType.Capsule, parent, localPos,
                new Vector3(radius * 2f, length * 0.5f, radius * 2f), material);
        }

        private Transform CreatePart(string partName, PrimitiveType type, Transform parent,
                                     Vector3 localPos, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;

            // 身体不参与物理：去掉自带 Collider，避免和 CharacterController 打架
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go.transform;
        }

        private static Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = new Material(shader);
            material.name = "FPBodyMaterial";
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.15f);
            }
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.15f);
            }
            return material;
        }
    }
}
