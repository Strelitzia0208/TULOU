using UnityEngine;
using UnityEngine.InputSystem;

namespace Tulou
{
    /// <summary>
    /// 键鼠第一人称控制：
    /// - WASD 移动，Shift 可选加速（默认关闭）
    /// - 鼠标控制视角，俯仰角限制在 -75° ~ +75°
    /// - CharacterController 自带重力、斜坡和墙体碰撞，不依赖 Rigidbody
    ///
    /// 组件挂载：DesktopPlayer 根节点（与 CharacterController 同一物体）。
    /// 主相机是子物体，脚本只旋转根节点 Yaw 和相机局部 Pitch。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class DesktopPlayerController : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("留空会自动在子物体中查找 Camera。")]
        [SerializeField] private Camera playerCamera;

        [Header("移动")]
        [Tooltip("移动速度（米/秒），Inspector 可调。")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.2f;

        [Tooltip("速度趋近目标的加速度，越大越跟手。")]
        [SerializeField, Min(0.1f)] private float acceleration = 18.0f;

        [Tooltip("按住 Shift 时的速度倍率；设为 1 表示不使用冲刺。")]
        [SerializeField, Min(1.0f)] private float sprintMultiplier = 1.0f;

        [Header("视角")]
        [Tooltip("鼠标灵敏度（度/像素）。")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;

        [Tooltip("向下俯视限制（负值）。")]
        [SerializeField] private float minPitch = -75.0f;

        [Tooltip("向上仰视限制（正值）。")]
        [SerializeField] private float maxPitch = 75.0f;

        [Header("跳跃")]
        [Tooltip("跳跃高度（米）。")]
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.0f;

        [Header("物理")]
        [Tooltip("重力加速度，负值向下。")]
        [SerializeField] private float gravity = -20.0f;

        [Header("光标")]
        [Tooltip("进入键鼠模式时锁定并隐藏鼠标；按 Esc 可释放，点击 Game 视图重新锁定。")]
        [SerializeField] private bool lockCursorOnEnable = false;

        private CharacterController controller;
        private float yaw;
        private float pitch;
        private float verticalVelocity;
        private Vector3 horizontalVelocity;
        private float lookWarmup;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (playerCamera == null)
            {
                Debug.LogError("[DesktopPlayerController] 找不到玩家相机。", this);
            }
        }

        private void OnEnable()
        {
            InitialiseLookAngles();
            // 锁定光标的瞬间，系统可能带进一帧很大的鼠标 delta；跳过
            // 200 ms，避免一进场景就被随机甩到某个房间。
            lookWarmup = 0.2f;
            if (lockCursorOnEnable)
            {
                LockCursor();
            }
        }

        private void OnDisable()
        {
            // 只有键鼠装置被关闭时才释放光标。VR 模式不会执行到这里。
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0.0f;
        }

        private void Update()
        {
            HandleCursorRelease();

            if (Keyboard.current == null || Mouse.current == null)
            {
                return;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                HandleLook();
            }
            else if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                // 在 Game 视图点一下重新锁定，避免与 UI 点击互相争抢。
                LockCursor();
                return;
            }

            HandleMove();
        }

        private void HandleCursorRelease()
        {
            if (Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame &&
                Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void HandleLook()
        {
            if (lookWarmup > 0.0f)
            {
                lookWarmup -= Time.unscaledDeltaTime;
                return;
            }

            Vector2 delta = Mouse.current.delta.ReadValue();
            delta.x = Mathf.Clamp(delta.x, -80.0f, 80.0f);
            delta.y = Mathf.Clamp(delta.y, -80.0f, 80.0f);

            yaw += delta.x * mouseSensitivity;
            pitch -= delta.y * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0.0f, yaw, 0.0f);
            if (playerCamera != null)
            {
                playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0.0f, 0.0f);
            }
        }

        private void HandleMove()
        {
            float x = 0.0f;
            float z = 0.0f;

            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1.0f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1.0f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) z -= 1.0f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) z += 1.0f;

            Vector2 input = new Vector2(x, z);
            if (input.sqrMagnitude > 1.0f)
            {
                input.Normalize();
            }

            float speed = moveSpeed;
            if (Keyboard.current.leftShiftKey.isPressed && sprintMultiplier > 1.0f)
            {
                speed *= sprintMultiplier;
            }

            // 以玩家根节点朝向为基准；相机只负责俯仰，不参与水平移动方向。
            Vector3 desired = (transform.forward * input.y + transform.right * input.x) * speed;
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, desired, acceleration * Time.deltaTime);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0.0f)
                {
                    verticalVelocity = -2.0f;
                }

                if (Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    verticalVelocity = Mathf.Sqrt(2.0f * Mathf.Abs(gravity) * jumpHeight);
                }
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 motion = horizontalVelocity + Vector3.up * verticalVelocity;
            controller.Move(motion * Time.deltaTime);
        }

        private void InitialiseLookAngles()
        {
            yaw = transform.eulerAngles.y;
            if (playerCamera != null)
            {
                float rawPitch = playerCamera.transform.localEulerAngles.x;
                pitch = NormalizeAngle(rawPitch);
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360.0f;
            if (angle > 180.0f)
            {
                angle -= 360.0f;
            }
            return angle;
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
