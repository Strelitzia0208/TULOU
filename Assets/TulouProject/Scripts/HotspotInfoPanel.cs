using System;
using UnityEngine;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// 唯一的 UGUI 科普面板。
    ///
    /// 设计要点：
    /// - World Space Canvas，Canvas Scale 约 0.0012，实际尺寸约 1.1 m × 0.8 m；
    /// - 打开时放在当前相机前方偏右，避免完全遮住准星/手柄射线，
    ///   这样“再次点同一个热点关闭”仍然可用；
    /// - 不每帧跟随玩家，只在打开时定位一次，避免每帧计算；
    /// - 关闭按钮使用标准 UGUI Button，VR 与键鼠共用。
    ///
    /// 组件挂载：HotspotPanel（World Space Canvas 根物体）。
    /// 该物体上还需要 CanvasGroup、GraphicRaycaster、
    /// TrackedDeviceGraphicRaycaster（由 InputModeManager 切换）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public class HotspotInfoPanel : MonoBehaviour
    {
        [Header("文本")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;

        [Header("关闭")]
        [SerializeField] private Button closeButton;

        [Header("面板摆放（相对当前相机）")]
        [Tooltip("面板到眼睛的距离（米）。")]
        [SerializeField, Min(0.6f)] private float distance = 2.1f;

        [Tooltip("面板向右偏移（米）；偏右可让中心准星仍能点到热点。")]
        [SerializeField] private float lateralOffset = 0.78f;

        [Tooltip("面板高度偏移（米），0 表示与眼睛同高。")]
        [SerializeField] private float verticalOffset = 0.0f;

        [Tooltip("碰到墙体时把面板拉近的遮挡层。建议只选 Default，不要包含 Player/Hotspot。")]
        [SerializeField] private LayerMask obstructionMask = 1;

        [Tooltip("遮挡时面板允许的最近距离。")]
        [SerializeField, Min(0.4f)] private float minObstructedDistance = 0.7f;

        private CanvasGroup canvasGroup;

        public bool IsOpen { get; private set; }

        /// <summary>面板关闭后触发，HotspotManager 用它清空 activeHotspot。</summary>
        public event Action Closed;

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
            }
        }

        /// <summary>打开面板并更新文案。</summary>
        public void Open(string title, string body)
        {
            if (titleText != null)
            {
                titleText.text = title;
            }

            if (bodyText != null)
            {
                bodyText.text = body;
            }

            PositionInFrontOfCamera();
            SetVisible(true);
            IsOpen = true;
        }

        /// <summary>关闭面板；可被关闭按钮、热点再次点击调用。</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            SetVisible(false);
            Closed?.Invoke();
        }

        private void SetVisible(bool visible)
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            canvasGroup.alpha = visible ? 1.0f : 0.0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        /// <summary>
        /// 把面板放到当前活动相机前方，并使用水平朝向（不跟随头部俯仰/翻滚）。
        /// World Space UGUI 的正面法线是 -forward，因此 Canvas.forward 与相机水平
        /// 前向一致时，面板正面朝向玩家。
        /// </summary>
        private void PositionInFrontOfCamera()
        {
            Camera cam = InputModeManager.Instance != null
                ? InputModeManager.Instance.ActiveCamera
                : Camera.main;

            if (cam == null)
            {
                Debug.LogWarning("[HotspotInfoPanel] 没有活动相机，面板保持原位。", this);
                return;
            }

            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            }

            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }

            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            Vector3 origin = cam.transform.position;
            Vector3 position = origin
                               + forward * distance
                               + right * lateralOffset
                               + Vector3.up * verticalOffset;

            // 如果相机到面板中心之间被墙挡住，就把面板整体拉近到墙前。
            // 只在打开面板时执行一次，不产生每帧射线开销。
            if (Physics.Linecast(origin, position, out RaycastHit hit,
                                 obstructionMask, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Max(minObstructedDistance, hit.distance - 0.12f);
                // 保留绝对右偏量，确保面板拉到很近时左边缘也不会盖住中心热点。
                position = origin
                           + forward * allowed
                           + right * lateralOffset
                           + Vector3.up * verticalOffset;
            }

            transform.SetPositionAndRotation(
                position, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
