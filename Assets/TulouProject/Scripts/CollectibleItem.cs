using UnityEngine;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// 可收藏展品：桌面中心射线或 VR 手柄选中后，加入“客家文物收藏”，
    /// 但展品仍留在展台上，只增加“已收藏”状态和金色标记。
    /// </summary>
    [DisallowMultipleComponent]
    public class CollectibleItem : MonoBehaviour
    {
        [Header("展品信息")]
        public string itemId = "tea";
        public string displayName = "茶盏";

        [Header("收藏")]
        public CollectibleInventory inventory;

        [Header("视觉状态")]
        public GameObject labelRoot;
        public Text labelText;
        public GameObject collectedMark;
        public Color collectedColor = new Color(0.86f, 0.72f, 0.40f, 1f);

        private Vector3 baseScale;
        private string originalLabel;
        private float collectReadyTime;

        public bool IsCollected { get; private set; }

        private void Awake()
        {
            baseScale = transform.localScale;
            collectReadyTime = Time.unscaledTime + 1.5f;
            if (labelText != null)
            {
                originalLabel = labelText.text;
            }
        }

        /// <summary>桌面左键 / VR Trigger 的最终入口。</summary>
        public void Collect()
        {
            // 场景加载/XR 初始化阶段忽略误触，避免一进场景就自动收录。
            if (Time.unscaledTime < collectReadyTime)
            {
                return;
            }

            if (IsCollected)
            {
                if (inventory != null)
                {
                    inventory.NotifyDuplicate(this);
                }
                return;
            }

            IsCollected = true;
            transform.localScale = baseScale;

            if (labelText != null)
            {
                labelText.text = "✓ 已收录";
                labelText.color = collectedColor;
            }

            if (collectedMark != null)
            {
                collectedMark.SetActive(true);
            }

            if (inventory != null)
            {
                inventory.Add(this);
            }
            else
            {
                Debug.LogWarning("[CollectibleItem] 没有绑定 CollectibleInventory：" + name, this);
            }
        }

        /// <summary>射线悬停时轻微放大。</summary>
        public void SetHover(bool hover)
        {
            if (IsCollected)
            {
                return;
            }

            transform.localScale = baseScale * (hover ? 1.10f : 1.0f);
        }

        public void ResetItem()
        {
            IsCollected = false;
            collectReadyTime = Time.unscaledTime + 0.5f;
            transform.localScale = baseScale;
            if (labelRoot != null)
            {
                labelRoot.SetActive(true);
            }
            if (labelText != null)
            {
                labelText.text = originalLabel;
                labelText.color = new Color(0.98f, 0.86f, 0.62f, 1f);
            }
            if (collectedMark != null)
            {
                collectedMark.SetActive(false);
            }
        }
    }
}
