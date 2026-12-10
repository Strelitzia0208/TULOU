using UnityEngine;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// 热点上方的世界空间文字牌，两种状态共用同一个位置：
    /// - 靠近且未打开：显示“交互查看简介”；
    /// - 交互一次：同一位置替换成该热点的标题 + 简介正文；
    /// - 再次交互：恢复成“交互查看简介”。
    ///
    /// 不再有单独弹出的信息面板；文字始终贴在热点上方，并面向当前相机。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    public class HotspotMarker : MonoBehaviour
    {
        [Header("显示距离")]
        [Tooltip("玩家相机进入这个距离（米）后文字淡入，离开后淡出。")]
        [SerializeField, Min(0.5f)] private float showDistance = 5.5f;

        [Tooltip("淡入淡出的速度（透明度/秒）。")]
        [SerializeField, Min(0.1f)] private float fadeSpeed = 8.0f;

        [Tooltip("打开简介后，走出这个额外距离会自动收回成“交互查看简介”。")]
        [SerializeField, Min(0.0f)] private float collapseExtraDistance = 2.0f;

        [Header("内容")]
        [Tooltip("未打开时显示的提示文字。")]
        [SerializeField] private Text promptText;

        [Tooltip("打开简介时显示的根节点（标题 + 正文）。")]
        [SerializeField] private GameObject detailRoot;

        [SerializeField] private Text titleText;

        [SerializeField] private Text bodyText;

        [Header("淡入淡出")]
        [Tooltip("留空会自动取本物体上的 CanvasGroup，没有就自动添加。")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("呼吸动画")]
        [SerializeField] private float pulseAmount = 0.03f;
        [SerializeField] private float pulseSpeed = 2.0f;

        private Canvas canvas;
        private Vector3 baseScale;

        /// <summary>当前是否显示的是简介正文。</summary>
        public bool IsExpanded { get; private set; }

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            baseScale = transform.localScale;

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            canvasGroup.alpha = 0.0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            ApplyContent(false, null, null);
        }

        /// <summary>
        /// 打开 / 收起简介。打开时把同一块文字换成标题 + 正文。
        /// </summary>
        public void SetExpanded(bool expanded, string title, string body)
        {
            IsExpanded = expanded;
            ApplyContent(expanded, title, body);
        }

        private void ApplyContent(bool expanded, string title, string body)
        {
            if (expanded)
            {
                if (titleText != null)
                {
                    titleText.text = title;
                }

                if (bodyText != null)
                {
                    bodyText.text = body;
                }
            }

            if (promptText != null)
            {
                promptText.gameObject.SetActive(!expanded);
            }

            if (detailRoot != null)
            {
                detailRoot.SetActive(expanded);
            }
        }

        private void LateUpdate()
        {
            Camera cam = InputModeManager.Instance != null
                ? InputModeManager.Instance.ActiveCamera
                : Camera.main;

            if (cam == null)
            {
                return;
            }

            if (canvas != null)
            {
                canvas.worldCamera = cam;
            }

            float distance = Vector3.Distance(cam.transform.position, transform.position);

            // 打开简介后走出范围，自动收回到“交互查看简介”，下次靠近仍是提示。
            if (IsExpanded && distance > showDistance + collapseExtraDistance)
            {
                SetExpanded(false, null, null);
            }

            float targetAlpha = distance <= showDistance ? 1.0f : 0.0f;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.MoveTowards(
                    canvasGroup.alpha, targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
            }

            bool visible = canvasGroup == null || canvasGroup.alpha > 0.001f;
            if (!visible)
            {
                return;
            }

            Vector3 toMarker = transform.position - cam.transform.position;
            if (toMarker.sqrMagnitude > 0.0001f)
            {
                // Canvas 正面是 -Z；forward 指向相机反方向，正面才朝向玩家。
                transform.rotation = Quaternion.LookRotation(toMarker.normalized, Vector3.up);
            }

            float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;
            transform.localScale = baseScale * pulse;
        }
    }
}
