using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Tulou
{
    /// <summary>
    /// VR 手柄射线选中入口。
    /// 同一个热点物体上还会挂 Hotspot，用于保存数据并由键鼠射线调用。
    /// 没有使用 XR Grab Interactable，热点不会被抓取或移动。
    /// </summary>
    [DisallowMultipleComponent]
    public class VRHotspotInteractable : XRSimpleInteractable
    {
        private Hotspot hotspot;

        protected override void Awake()
        {
            base.Awake();
            hotspot = GetComponent<Hotspot>();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);

            if (hotspot != null)
            {
                hotspot.Toggle();
            }
        }
    }
}
