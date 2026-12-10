using UnityEngine;
using UnityEngine.XR;

namespace Tulou
{
    /// <summary>
    /// VR 平滑移动：
    /// - 读取左手手柄的摇杆，按头显朝向在地面平面移动；
    /// - 右手 A 键跳跃；
    /// - 使用 CharacterController 做碰撞和重力，防止穿墙；
    /// - 不使用 XRI 的 Continuous Move Provider，避免与本脚本重复移动；
    /// - VR 下自动生成一具可见身体，低头能看到躯干、手臂和腿；
    /// - 移动速度、跳跃高度都在 Inspector 可调。
    ///
    /// 挂载：XR Origin 根节点（与 CharacterController 同一物体）。
    /// 头部追踪由 Main Camera 上的 Tracked Pose Driver 负责，本脚本不旋转相机。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class VRPlayerLocomotion : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("XR Origin 下的 Main Camera（头部相机）。")]
        [SerializeField] private Camera headCamera;

        [Header("移动")]
        [Tooltip("摇杆推满时的移动速度（米/秒），Inspector 可调。")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 2.4f;

        [Tooltip("速度趋近目标的加速度。VR 中建议略低，减少眩晕。")]
        [SerializeField, Min(0.1f)] private float acceleration = 12.0f;

        [Tooltip("摇杆死区。")]
        [SerializeField, Range(0.0f, 0.5f)] private float deadZone = 0.15f;

        [Tooltip("使用哪只手的摇杆移动。")]
        [SerializeField] private XRNode movementHand = XRNode.LeftHand;

        [Header("物理")]
        [SerializeField] private float gravity = -20.0f;

        [Header("跳跃")]
        [Tooltip("跳跃高度（米）。")]
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.0f;

        [Tooltip("跳跃按键所在的手：Pico 的 A 键在右手，所以默认 RightHand。")]
        [SerializeField] private XRNode jumpHand = XRNode.RightHand;

        [Header("身体")]
        [Tooltip("VR 下自动生成可见身体，低头能看到躯干、手臂和腿。")]
        [SerializeField] private bool showBodyInVR = true;

        [Tooltip("身体眼睛高度（米），应与 XR Origin 的 Camera Y Offset 一致。")]
        [SerializeField, Min(1.0f)] private float bodyEyeHeight = 1.62f;

        private CharacterController controller;
        private InputDevice movementDevice;
        private InputDevice jumpDevice;
        private bool jumpHeld;
        private float nextDeviceSearchTime;
        private float verticalVelocity;
        private Vector3 horizontalVelocity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (headCamera == null)
            {
                headCamera = GetComponentInChildren<Camera>(true);
            }

            if (headCamera == null)
            {
                Debug.LogError("[VRPlayerLocomotion] 找不到头部相机。", this);
            }

            RefreshMovementDevice();
            SetupBody();
        }

        private void OnEnable()
        {
            RefreshMovementDevice();
        }

        /// <summary>VR 下自动补一具可见身体（桌面身体是场景里单独挂的，不受影响）。</summary>
        private void SetupBody()
        {
            if (!showBodyInVR)
            {
                return;
            }

            FirstPersonBodyRig body = GetComponent<FirstPersonBodyRig>();
            if (body == null)
            {
                body = gameObject.AddComponent<FirstPersonBodyRig>();
            }

            body.Configure(headCamera != null ? headCamera.transform : null, bodyEyeHeight, true, true);
        }

        private void Update()
        {
            if (!movementDevice.isValid || !jumpDevice.isValid)
            {
                RefreshMovementDevice();
            }

            Vector2 stick = ReadMoveAxis();
            Vector3 desired = Vector3.zero;

            if (stick.sqrMagnitude > 0.0001f)
            {
                Vector3 forward = headCamera != null ? headCamera.transform.forward : transform.forward;
                forward.y = 0.0f;
                if (forward.sqrMagnitude < 0.0001f)
                {
                    forward = transform.forward;
                }
                forward.Normalize();

                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                desired = (forward * stick.y + right * stick.x) * moveSpeed;
            }

            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, desired, acceleration * Time.deltaTime);

            // 右手 A 键：按下沿触发一次跳跃，按住不会连跳。
            bool jumpPressed = false;
            if (jumpDevice.isValid)
            {
                jumpDevice.TryGetFeatureValue(CommonUsages.primaryButton, out jumpPressed);
            }

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0.0f)
                {
                    verticalVelocity = -2.0f;
                }

                if (jumpPressed && !jumpHeld)
                {
                    verticalVelocity = Mathf.Sqrt(2.0f * Mathf.Abs(gravity) * jumpHeight);
                }
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            jumpHeld = jumpPressed;

            Vector3 motion = horizontalVelocity + Vector3.up * verticalVelocity;
            controller.Move(motion * Time.deltaTime);
        }

        private void RefreshMovementDevice()
        {
            if (Time.unscaledTime < nextDeviceSearchTime)
            {
                return;
            }

            // 每秒最多查询一次，避免每帧调用 InputDevices 的检索接口。
            nextDeviceSearchTime = Time.unscaledTime + 1.0f;
            movementDevice = InputDevices.GetDeviceAtXRNode(movementHand);
            jumpDevice = InputDevices.GetDeviceAtXRNode(jumpHand);
        }

        private Vector2 ReadMoveAxis()
        {
            if (!movementDevice.isValid)
            {
                return Vector2.zero;
            }

            if (!movementDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 raw))
            {
                return Vector2.zero;
            }

            float magnitude = raw.magnitude;
            if (magnitude <= deadZone)
            {
                return Vector2.zero;
            }

            float remapped = Mathf.InverseLerp(deadZone, 1.0f, magnitude);
            return raw.normalized * remapped;
        }
    }
}
