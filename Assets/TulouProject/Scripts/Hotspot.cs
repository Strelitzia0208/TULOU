using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 热点数据组件。统一要求：
    /// - 物体 Tag = "Hotspot"
    /// - 同一物体有 Collider（建议非 Trigger，或用 Raycast 时包含 Trigger）
    /// - 同一物体有 VRHotspotInteractable（VR 射线 select 事件）
    ///
    /// 文案默认来自 HotspotTextLibrary，选中枚举即可，无需手工填五段文字。
    /// </summary>
    [DisallowMultipleComponent]
    public class Hotspot : MonoBehaviour
    {
        [Header("内容")]
        [SerializeField] private HotspotId hotspotId = HotspotId.RammedEarthWall;

        [Tooltip("勾选后使用下面的自定义标题/正文，不再读取 HotspotTextLibrary。")]
        [SerializeField] private bool useCustomText;

        [SerializeField] private string customTitle;

        [TextArea(4, 12)]
        [SerializeField] private string customBody;

        public HotspotId Id => hotspotId;

        /// <summary>挂在热点下方的文字牌；由 HotspotManager 切换“提示/简介”两种内容。</summary>
        public HotspotMarker Marker { get; private set; }

        public string Title
        {
            get
            {
                if (useCustomText && !string.IsNullOrWhiteSpace(customTitle))
                {
                    return customTitle;
                }

                return HotspotTextLibrary.GetTitle(hotspotId);
            }
        }

        public string Body
        {
            get
            {
                if (useCustomText && !string.IsNullOrWhiteSpace(customBody))
                {
                    return customBody;
                }

                return HotspotTextLibrary.GetBody(hotspotId);
            }
        }

        private void Awake()
        {
            Marker = GetComponentInChildren<HotspotMarker>(true);

            if (gameObject.tag != "Hotspot")
            {
                Debug.LogWarning(
                    $"[Hotspot] '{name}' 的 Tag 不是 Hotspot，请到 Tags and Layers 中创建并设置。",
                    this);
            }

            if (GetComponent<Collider>() == null)
            {
                Debug.LogWarning(
                    $"[Hotspot] '{name}' 没有 Collider，VR 射线和键鼠射线都无法选中。",
                    this);
            }
        }

        /// <summary>两套输入都调用这一个入口，保证打开/关闭逻辑完全一致。</summary>
        public void Toggle()
        {
            if (HotspotManager.Instance == null)
            {
                Debug.LogError("[Hotspot] 场景中缺少 HotspotManager。", this);
                return;
            }

            HotspotManager.Instance.Toggle(this);
        }
    }
}
