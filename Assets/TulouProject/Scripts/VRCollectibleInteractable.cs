using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Tulou
{
    /// <summary>
    /// VR 手柄射线选中可收集物件后，把物件加入库存。
    /// </summary>
    [DisallowMultipleComponent]
    public class VRCollectibleInteractable : XRSimpleInteractable
    {
        private CollectibleItem item;

        protected override void Awake()
        {
            base.Awake();
            item = GetComponent<CollectibleItem>();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);

            if (item != null)
            {
                item.Collect();
            }
        }

        protected override void OnHoverEntered(HoverEnterEventArgs args)
        {
            base.OnHoverEntered(args);

            if (item != null)
            {
                item.SetHover(true);
            }
        }

        protected override void OnHoverExited(HoverExitEventArgs args)
        {
            base.OnHoverExited(args);

            if (item != null)
            {
                item.SetHover(false);
            }
        }
    }
}
