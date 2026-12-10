using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 全场景唯一的热点开关管理器：
    /// - 同一时间最多只有一个热点处于“打开简介”状态；
    /// - 再次交互当前热点：收起，恢复“交互查看简介”；
    /// - 交互别的热点：先收起上一个，再打开新的。
    ///
    /// VR 手柄和键鼠最终都调用 Hotspot.Toggle() → HotspotManager.Toggle()，
    /// 两套输入共享完全相同的开关逻辑。
    /// 简介文字直接显示在热点上方的提示牌里，不再有单独弹出的面板。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class HotspotManager : MonoBehaviour
    {
        public static HotspotManager Instance { get; private set; }

        private Hotspot activeHotspot;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[HotspotManager] 场景中存在多个实例，保留第一个。", this);
                enabled = false;
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// 打开 / 收起热点简介的唯一入口。
        /// </summary>
        public void Toggle(Hotspot hotspot)
        {
            if (hotspot == null)
            {
                return;
            }

            HotspotMarker marker = hotspot.Marker;
            if (marker == null)
            {
                Debug.LogWarning("[HotspotManager] 热点没有 HotspotMarker，无法显示文字：" + hotspot.name, hotspot);
                return;
            }

            // 再次交互同一个热点：收起，恢复“交互查看简介”。
            if (activeHotspot == hotspot && marker.IsExpanded)
            {
                marker.SetExpanded(false, null, null);
                return;
            }

            // 交互别的热点：先收起上一个。
            if (activeHotspot != null && activeHotspot != hotspot && activeHotspot.Marker != null)
            {
                activeHotspot.Marker.SetExpanded(false, null, null);
            }

            activeHotspot = hotspot;
            marker.SetExpanded(true, hotspot.Title, hotspot.Body);
        }

        /// <summary>供外部逻辑一次性收起当前简介。</summary>
        public void ClosePanel()
        {
            if (activeHotspot != null && activeHotspot.Marker != null)
            {
                activeHotspot.Marker.SetExpanded(false, null, null);
            }

            activeHotspot = null;
        }
    }
}
