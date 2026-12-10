using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;

namespace Tulou
{
    /// <summary>
    /// 玩家模式管理：
    /// - 启动时自动检测 XR，只启用一套玩家装置；
    /// - 运行中可以按 F1 在 PC / VR 之间热切换；
    /// - 头显就绪时自动切到 VR，头显失联一段时间后自动回 PC；
    /// - 切换时保持玩家当前位置和朝向（PC ←→ VR 互相同步）。
    ///
    /// 注意：本组件必须放在两个玩家装置之外，建议挂在场景根节点
    /// "TulouExperience" 上；两套玩家装置在场景里默认保持 inactive。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public class InputModeManager : MonoBehaviour
    {
        public enum Mode
        {
            Desktop,
            VR
        }

        public enum ModeOverride
        {
            Auto,
            ForceDesktop,
            ForceVR
        }

        [Header("两套玩家装置（默认都保持 inactive）")]
        [SerializeField] private GameObject vrRigRoot;
        [SerializeField] private GameObject desktopRigRoot;

        [Header("两套相机")]
        [SerializeField] private Camera vrCamera;
        [SerializeField] private Camera desktopCamera;

        [Header("两套 EventSystem")]
        [Tooltip("VR EventSystem：EventSystem + XRUIInputModule。")]
        [SerializeField] private EventSystem vrEventSystem;

        [Tooltip("桌面 EventSystem：只挂 EventSystem，不挂 InputModule；" +
                 "UI 点击由 DesktopRayPointer 从屏幕中心派发。")]
        [SerializeField] private EventSystem desktopEventSystem;

        [Header("共用 UI（同一套 UGUI，不复制）")]
        [Tooltip("所有 World Space Canvas：信息面板、昼夜按钮等。")]
        [SerializeField] private Canvas[] worldSpaceCanvases;

        [Tooltip("仅桌面模式显示的准星 UI 根节点（可为空）。")]
        [SerializeField] private GameObject desktopCrosshair;

        [Header("XR 检测")]
        [Tooltip("等待 OpenXR 完成初始化的时间（秒）。设备启动较慢时可调大。")]
        [SerializeField, Range(0.0f, 5.0f)] private float detectionDelay = 0.6f;

        [Tooltip("Auto 为正式发布逻辑；Force 选项只用于编辑器/无头显测试。")]
        [SerializeField] private ModeOverride modeOverride = ModeOverride.Auto;

        [Header("PC / VR 热切换")]
        [Tooltip("允许按 F1 在 PC / VR 之间切换。")]
        [SerializeField] private bool enableHotSwitch = true;

        [Tooltip("热切换按键（Input System）。")]
        [SerializeField] private Key toggleKey = Key.F1;

        [Tooltip("头显就绪时自动切到 VR；VR 中头显失联一段时间后自动回 PC。")]
        [SerializeField] private bool autoSwitch = true;

        [Tooltip("自动检测间隔（秒）。")]
        [SerializeField, Min(0.2f)] private float autoCheckInterval = 1.0f;

        [Tooltip("VR 中头显失联多久后自动回 PC（秒）。")]
        [SerializeField, Min(1.0f)] private float vrLostGraceSeconds = 5.0f;

        [Tooltip("PC 模式下最多自动尝试初始化 XR 的次数，每次间隔 10 秒。0 表示只靠 F1。")]
        [SerializeField, Min(0)] private int autoInitAttempts = 6;

        public static InputModeManager Instance { get; private set; }

        public Mode CurrentMode { get; private set; }
        public Camera ActiveCamera { get; private set; }
        public bool IsVR => CurrentMode == Mode.VR;

        /// <summary>模式应用完成后触发，方便其他系统刷新相机或射线。</summary>
        public event Action<Mode> ModeChanged;

        private bool initialised;
        private bool switching;
        private bool suppressAutoEnter;
        private Coroutine watchRoutine;
        private float nextAutoInitTime;

        private XROrigin vrOrigin;
        private TrackingOriginModeFlags lastOriginMode = (TrackingOriginModeFlags)(-1);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[InputModeManager] 场景中存在多个实例，保留第一个。", this);
                enabled = false;
                return;
            }

            Instance = this;

            // 热点代理只用于射线命中，不应该挡住 CharacterController。
            int playerLayer = LayerMask.NameToLayer("Player");
            int hotspotLayer = LayerMask.NameToLayer("Hotspot");
            if (playerLayer >= 0 && hotspotLayer >= 0)
            {
                Physics.IgnoreLayerCollision(playerLayer, hotspotLayer, true);
            }

            // 先全部关掉，保证启动阶段不会同时出现两个 AudioListener / 两套控制。
            if (vrRigRoot != null)
            {
                vrRigRoot.SetActive(false);
            }

            if (desktopRigRoot != null)
            {
                desktopRigRoot.SetActive(false);
            }

            // 启动阶段也不让两个 UI 输入模块同时工作。
            if (vrEventSystem != null)
            {
                vrEventSystem.gameObject.SetActive(false);
            }

            if (desktopEventSystem != null)
            {
                desktopEventSystem.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            StartCoroutine(InitialiseModeRoutine());
        }

        private void Update()
        {
            if (initialised && IsVR && vrOrigin != null)
            {
                TrackingOriginModeFlags mode = vrOrigin.CurrentTrackingOriginMode;
                if (mode != lastOriginMode)
                {
                    lastOriginMode = mode;
                    ApplyTrackingOriginOffset();
                    StartCoroutine(CalibrateVrHeightRoutine());
                }
            }

            if (initialised && IsVR && Keyboard.current != null)
            {
                if (Keyboard.current.pageUpKey.wasPressedThisFrame)
                {
                    AdjustVrHeight(0.05f);
                }

                if (Keyboard.current.pageDownKey.wasPressedThisFrame)
                {
                    AdjustVrHeight(-0.05f);
                }
            }

            if (!initialised || !enableHotSwitch || switching)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
            {
                ToggleMode();
            }
        }

        /// <summary>F1 或外部 UI 调用的热切换入口。</summary>
        public void ToggleMode()
        {
            if (!initialised || switching)
            {
                return;
            }

            if (IsVR)
            {
                SwitchToDesktop(false);
            }
            else
            {
                StartCoroutine(SwitchToVrRoutine());
            }
        }

        private IEnumerator InitialiseModeRoutine()
        {
            if (detectionDelay > 0.0f)
            {
                yield return new WaitForSecondsRealtime(detectionDelay);
            }
            else
            {
                // 至少等一帧，让 OpenXR 完成第一帧初始化。
                yield return null;
            }

            bool detectedXr = DetectXrDisplay();
            bool useVr;

            switch (modeOverride)
            {
                case ModeOverride.ForceVR:
                    useVr = true;
                    break;
                case ModeOverride.ForceDesktop:
                    useVr = false;
                    break;
                default:
                    useVr = detectedXr;
                    break;
            }

#if UNITY_EDITOR
            if (modeOverride != ModeOverride.Auto)
            {
                Debug.Log($"[InputModeManager] 使用 Inspector 强制模式：{modeOverride}。" +
                          $"实际 XR 检测结果：{detectedXr}");
            }
#endif
            ApplyMode(useVr ? Mode.VR : Mode.Desktop);
            initialised = true;

            if (autoSwitch && modeOverride == ModeOverride.Auto)
            {
                watchRoutine = StartCoroutine(WatchXrRoutine());
            }
        }

        /// <summary>
        /// 不依赖场景内的 XR Origin，直接查询 XR 显示子系统是否处于活动状态。
        /// 头显已连接但未佩戴时，OpenXR 仍会报告 isDeviceActive = true，
        /// 这符合“检测到设备接入就进入 VR 模式”的需求。
        /// </summary>
        private bool DetectXrDisplay()
        {
            bool active = XRSettings.isDeviceActive;
            Debug.Log($"[InputModeManager] XR isDeviceActive={active}, " +
                      $"loadedDeviceName='{XRSettings.loadedDeviceName}'。");
            return active;
        }

        // ------------------------------------------------------------------
        // 热切换
        // ------------------------------------------------------------------

        private IEnumerator SwitchToVrRoutine()
        {
            switching = true;

            try
            {
                if (!XRSettings.isDeviceActive)
                {
                    EnsureXrStarted();

                    float waited = 0.0f;
                    while (!XRSettings.isDeviceActive && waited < 3.0f)
                    {
                        waited += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }

                if (!XRSettings.isDeviceActive)
                {
                    Debug.LogWarning("[InputModeManager] 切 VR 失败：头显 / OpenXR 运行时还没就绪。" +
                                     "请先启动 SteamVR 或 PICO 互联，再按 F1 重试。");
                    yield break;
                }

                SyncDesktopToVr();
                ApplyMode(Mode.VR);
                suppressAutoEnter = false;
            }
            finally
            {
                switching = false;
            }
        }

        private void SwitchToDesktop(bool automatic)
        {
            if (!IsVR || switching)
            {
                return;
            }

            SyncVrToDesktop();
            ApplyMode(Mode.Desktop);

            // 手动从 VR 切回 PC 时，只要头显还连着，就不要让自动逻辑立刻又切回 VR。
            if (!automatic && XRSettings.isDeviceActive)
            {
                suppressAutoEnter = true;
            }
        }

        /// <summary>
        /// 确保 XR loader / 子系统已经启动。启动失败（比如 SteamVR 没开）时返回 false，
        /// 由 F1 或自动轮询稍后重试。
        /// </summary>
        private bool EnsureXrStarted()
        {
            if (XRSettings.isDeviceActive)
            {
                return true;
            }

            XRManagerSettings manager = XRGeneralSettings.Instance != null
                ? XRGeneralSettings.Instance.Manager
                : null;

            if (manager == null)
            {
                return false;
            }

            try
            {
                if (!manager.isInitializationComplete)
                {
                    manager.InitializeLoaderSync();
                }

                if (!manager.isInitializationComplete || manager.activeLoader == null)
                {
                    return false;
                }

                XRDisplaySubsystem display =
                    manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>();
                if (display == null || !display.running)
                {
                    manager.StartSubsystems();
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[InputModeManager] XR 初始化失败：" + exception.Message, this);
                return false;
            }
        }

        private IEnumerator WatchXrRoutine()
        {
            float lostTime = 0.0f;
            int initAttemptsUsed = 0;
            bool lastActive = XRSettings.isDeviceActive;
            nextAutoInitTime = Time.unscaledTime + 10.0f;

            while (true)
            {
                yield return new WaitForSecondsRealtime(autoCheckInterval);

                bool active = XRSettings.isDeviceActive;
                if (active != lastActive)
                {
                    lastActive = active;
                    suppressAutoEnter = false;
                    initAttemptsUsed = 0;
                }

                if (!IsVR)
                {
                    lostTime = 0.0f;

                    if (active && !suppressAutoEnter && !switching)
                    {
                        StartCoroutine(SwitchToVrRoutine());
                        continue;
                    }

                    // 启动时运行时不在这里：定时尝试初始化，等 SteamVR/PICO 互联起来后自动进 VR。
                    if (!active && !suppressAutoEnter && !switching &&
                        autoInitAttempts > 0 && initAttemptsUsed < autoInitAttempts &&
                        Time.unscaledTime >= nextAutoInitTime)
                    {
                        initAttemptsUsed++;
                        nextAutoInitTime = Time.unscaledTime + 10.0f;
                        EnsureXrStarted();
                    }
                }
                else if (active)
                {
                    lostTime = 0.0f;
                }
                else
                {
                    lostTime += autoCheckInterval;
                    if (lostTime >= vrLostGraceSeconds && !switching)
                    {
                        Debug.Log("[InputModeManager] 头显失联，自动切回 PC 模式。");
                        SwitchToDesktop(true);
                        lostTime = 0.0f;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // 位置 / 朝向同步
        // ------------------------------------------------------------------

        private void SyncDesktopToVr()
        {
            if (desktopRigRoot == null || vrRigRoot == null)
            {
                return;
            }

            Camera cam = desktopCamera != null ? desktopCamera : ActiveCamera;
            float yaw = cam != null
                ? cam.transform.eulerAngles.y
                : desktopRigRoot.transform.eulerAngles.y;

            Vector3 feet = desktopRigRoot.transform.position;
            PlaceRig(vrRigRoot, feet, yaw);

            Debug.Log($"[InputModeManager] 位置同步 PC → VR：{feet}，yaw={yaw:F1}");
        }

        private void SyncVrToDesktop()
        {
            if (desktopRigRoot == null || vrRigRoot == null)
            {
                return;
            }

            Camera cam = vrCamera != null ? vrCamera : ActiveCamera;
            Vector3 feet = vrRigRoot.transform.position;
            float yaw = vrRigRoot.transform.eulerAngles.y;

            if (cam != null)
            {
                feet.x = cam.transform.position.x;
                feet.z = cam.transform.position.z;
                yaw = cam.transform.eulerAngles.y;

                if (desktopCamera != null)
                {
                    // VR 头显的俯仰带到桌面相机，重新切回 VR/桌面时视角连续。
                    float pitch = -Mathf.Asin(Mathf.Clamp(cam.transform.forward.y, -1f, 1f)) *
                                  Mathf.Rad2Deg;
                    pitch = Mathf.Clamp(pitch, -75f, 75f);
                    desktopCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
            }

            PlaceRig(desktopRigRoot, feet, yaw);

            Debug.Log($"[InputModeManager] 位置同步 VR → PC：{feet}，yaw={yaw:F1}");
        }

        private static void PlaceRig(GameObject root, Vector3 position, float yaw)
        {
            if (root == null)
            {
                return;
            }

            CharacterController controller = root.GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null)
            {
                controller.enabled = false;
            }

            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            if (controller != null)
            {
                controller.enabled = wasEnabled;
            }

            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------
        // 模式应用
        // ------------------------------------------------------------------

        /// <summary>
        /// 应用模式：只激活一套玩家和一套 EventSystem，并切换 UI 射线类型。
        /// </summary>
        public void ApplyMode(Mode mode)
        {
            if (vrRigRoot == null || desktopRigRoot == null)
            {
                Debug.LogError("[InputModeManager] VR/Desktop 玩家根节点未赋值。", this);
                return;
            }

            bool vr = mode == Mode.VR;
            CurrentMode = mode;

            // 先启用 UI 输入模块，再启用玩家装置。
            // 这样 XR Ray Interactor / DesktopRayPointer 在 OnEnable 时就能找到可用的 EventSystem。
            if (vrEventSystem != null)
            {
                vrEventSystem.gameObject.SetActive(vr);
            }

            if (desktopEventSystem != null)
            {
                desktopEventSystem.gameObject.SetActive(!vr);
            }

            vrRigRoot.SetActive(vr);
            desktopRigRoot.SetActive(!vr);

            ActiveCamera = vr ? vrCamera : desktopCamera;
            if (ActiveCamera == null)
            {
                ActiveCamera = vr
                    ? vrRigRoot.GetComponentInChildren<Camera>(true)
                    : desktopRigRoot.GetComponentInChildren<Camera>(true);
            }

            if (ActiveCamera == null)
            {
                Debug.LogError("[InputModeManager] 找不到当前模式的相机。", this);
            }

            if (vr)
            {
                EnsureVrOrigin();
                ApplyTrackingOriginOffset();
                StartCoroutine(CalibrateVrHeightRoutine());
            }

            ConfigureWorldSpaceCanvases(vr, ActiveCamera);

            if (desktopCrosshair != null)
            {
                desktopCrosshair.SetActive(!vr);
            }

            // 键鼠模式锁定并隐藏光标，用屏幕中心准星交互；VR 模式释放光标。
            if (vr)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            ModeChanged?.Invoke(mode);
            Debug.Log($"[InputModeManager] 已切换到 {mode} 模式；" +
                      $"ActiveCamera={(ActiveCamera != null ? ActiveCamera.name : "null")}");
        }

        private void EnsureVrOrigin()
        {
            if (vrOrigin != null || vrRigRoot == null)
            {
                return;
            }

            vrOrigin = vrRigRoot.GetComponent<XROrigin>();
            if (vrOrigin == null)
            {
                vrOrigin = vrRigRoot.GetComponentInChildren<XROrigin>(true);
            }
        }

        /// <summary>
        /// SteamVR/PICO 的 OpenXR 运行时可能报告 Device、Floor 或 Unbounded。
        /// XROrigin 会把 CameraYOffset 加到 Device/Unbounded 模式上；如果运行时已经给出
        /// 相对地面的真实头显高度，再叠加 1.62 就会明显过高。
        /// 这里按实际模式设置：Device 用 1.62，Floor/Unbounded 用 0。
        /// </summary>
        private void ApplyTrackingOriginOffset()
        {
            if (vrOrigin == null)
            {
                return;
            }

            TrackingOriginModeFlags mode = vrOrigin.CurrentTrackingOriginMode;
            float offset;

            switch (mode)
            {
                case TrackingOriginModeFlags.Device:
                    offset = 1.62f;
                    break;
                case TrackingOriginModeFlags.Floor:
                case TrackingOriginModeFlags.Unbounded:
                    offset = 0f;
                    break;
                default:
                    // 模式还没确定，等 Update 里检测到变化后再设置。
                    return;
            }

            vrOrigin.CameraYOffset = offset;
            Debug.Log($"[InputModeManager] TrackingOrigin={mode} " +
                      $"(requested={vrOrigin.RequestedTrackingOriginMode})，CameraYOffset={offset}");
        }

        /// <summary>
        /// 进 VR 后等跟踪稳定，测量一次实际眼高。若明显超过正常人眼高（例如 3.2m），
        /// 说明运行时又叠加了一次偏移，这里按差值把 CameraYOffset 修正回 ~1.62。
        /// </summary>
        private IEnumerator CalibrateVrHeightRoutine()
        {
            yield return new WaitForSecondsRealtime(1.0f);

            if (!IsVR || vrOrigin == null || vrCamera == null || vrRigRoot == null)
            {
                yield break;
            }

            ApplyTrackingOriginOffset();
            yield return null;

            float eyeHeight = vrCamera.transform.position.y - vrRigRoot.transform.position.y;
            Debug.Log($"[InputModeManager] VR eye height={eyeHeight:F2}m, " +
                      $"TrackingOrigin={vrOrigin.CurrentTrackingOriginMode}");

            if (Mathf.Abs(eyeHeight - 1.62f) > 0.15f)
            {
                SetVrEyeHeight(1.62f, eyeHeight);
            }
        }

        /// <summary>
        /// 通过移动 CameraFloorOffsetObject 把 VR 眼高调到目标值。
        /// 直接移动 offset 而不是只改 CameraYOffset，避免 Floor 模式下 XROrigin 把偏移强制回 0。
        /// </summary>
        private void SetVrEyeHeight(float targetEyeHeight, float currentEyeHeight)
        {
            if (vrCamera == null || vrCamera.transform.parent == null)
            {
                return;
            }

            Transform offset = vrCamera.transform.parent;
            Vector3 position = offset.localPosition;
            position.y = Mathf.Clamp(position.y - (currentEyeHeight - targetEyeHeight), 0f, 3f);
            offset.localPosition = position;

            if (vrOrigin != null && vrOrigin.CurrentTrackingOriginMode != TrackingOriginModeFlags.Floor)
            {
                vrOrigin.CameraYOffset = position.y;
            }

            Debug.Log($"[InputModeManager] VR 眼高校准：{currentEyeHeight:F2}m → {targetEyeHeight:F2}m，" +
                      $"CameraOffsetY={position.y:F2}");
        }

        /// <summary>VR 中按 PageUp / PageDown 手动微调眼高（每次 5cm）。</summary>
        private void AdjustVrHeight(float delta)
        {
            if (!IsVR || vrCamera == null || vrCamera.transform.parent == null)
            {
                return;
            }

            Transform offset = vrCamera.transform.parent;
            Vector3 position = offset.localPosition;
            position.y = Mathf.Clamp(position.y + delta, 0f, 3f);
            offset.localPosition = position;

            if (vrOrigin != null && vrOrigin.CurrentTrackingOriginMode != TrackingOriginModeFlags.Floor)
            {
                vrOrigin.CameraYOffset = position.y;
            }

            Debug.Log($"[InputModeManager] 手动调整 VR 眼高：CameraOffsetY={position.y:F2}（PageUp/PageDown）");
        }

        /// <summary>
        /// 同一套 World Space UI 根据模式切换 GraphicRaycaster：
        /// - VR：TrackedDeviceGraphicRaycaster + XRUIInputModule
        /// - 桌面：普通 GraphicRaycaster + DesktopRayPointer 手动派发点击
        /// 同时把 Canvas 的 Event Camera 指向当前模式相机。
        /// </summary>
        private void ConfigureWorldSpaceCanvases(bool vr, Camera activeCamera)
        {
            if (worldSpaceCanvases == null)
            {
                return;
            }

            foreach (Canvas canvas in worldSpaceCanvases)
            {
                if (canvas == null)
                {
                    continue;
                }

                canvas.worldCamera = activeCamera;

                GraphicRaycaster desktopRaycaster = canvas.GetComponent<GraphicRaycaster>();
                TrackedDeviceGraphicRaycaster vrRaycaster =
                    canvas.GetComponent<TrackedDeviceGraphicRaycaster>();

                if (desktopRaycaster != null)
                {
                    desktopRaycaster.enabled = !vr;
                }

                if (vrRaycaster != null)
                {
                    vrRaycaster.enabled = vr;
                }

                if (vr && vrRaycaster == null)
                {
                    Debug.LogWarning($"[InputModeManager] Canvas '{canvas.name}' 缺少 " +
                                     "TrackedDeviceGraphicRaycaster，VR 手柄将无法点击 UI。",
                                     canvas);
                }

                if (!vr && desktopRaycaster == null)
                {
                    Debug.LogWarning($"[InputModeManager] Canvas '{canvas.name}' 缺少 " +
                                     "GraphicRaycaster，键鼠将无法点击 UI。", canvas);
                }
            }
        }

        private void OnDestroy()
        {
            if (watchRoutine != null)
            {
                StopCoroutine(watchRoutine);
                watchRoutine = null;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
