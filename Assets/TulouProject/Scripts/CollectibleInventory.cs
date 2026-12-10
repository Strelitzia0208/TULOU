using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// “客家文物收藏”清单。桌面和 VR 共用状态：
    /// - 展品选中后仍留在展台上；
    /// - 清单只记录已收藏的 Item；
    /// - 点击清单条目可以查看该展品的简介；
    /// - 重复收藏会给提示，不会重复添加。
    /// </summary>
    [DisallowMultipleComponent]
    public class CollectibleInventory : MonoBehaviour
    {
        public static CollectibleInventory Instance { get; private set; }

        [Header("HUD")]
        public Text countText;
        public Button[] slotButtons;
        public Text[] slotTexts;
        public Text toastText;

        [Header("收录成功提示")]
        public GameObject successBanner;
        public Text successText;
        public CanvasGroup successGroup;

        [Header("展品详情")]
        public GameObject detailPanel;
        public Text detailTitle;
        public Text detailBody;
        public Button closeButton;

        [Header("配置")]
        public string[] slotIds = { "tea", "rice", "earth" };
        public string[] slotNames = { "茶盏", "谷穗", "夯土样本" };
        [TextArea] public string[] descriptions =
        {
            "茶盏：土楼人家日常饮茶、待客的器皿，放在厨房与灶台一起使用。",
            "谷穗：粮仓里保存的稻谷，是土楼自给自足生活的核心作物。",
            "夯土样本：外墙夯土的材料样本，能看到水平夯层与细草筋。",
        };

        private readonly List<CollectibleItem> collected = new List<CollectibleItem>();
        private float toastClearAt;
        private int lastAddFrame = -1;
        private float lastAddTime = -1f;
        private float successHideAt;

        public int CollectedCount => collected.Count;
        public int TotalCount => slotNames != null ? slotNames.Length : 3;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[CollectibleInventory] 场景中存在多个收藏清单，保留第一个。", this);
                enabled = false;
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int index = i;
                    if (slotButtons[i] != null)
                    {
                        slotButtons[i].onClick.AddListener(() => ShowDetail(index));
                    }
                }
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HideDetail);
            }

            // 场景重新进入时不要继承上次运行的收藏状态。
            collected.Clear();
            foreach (CollectibleItem item in FindObjectsOfType<CollectibleItem>(true))
            {
                item.ResetItem();
            }

            HideDetail();
            RefreshHud();

            if (successBanner != null)
            {
                successBanner.SetActive(false);
            }

            if (toastText != null)
            {
                toastText.text = "靠近展品，左键 / Trigger 收录";
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (toastText != null && toastClearAt > 0f &&
                Time.unscaledTime >= toastClearAt)
            {
                toastText.text = string.Empty;
                toastClearAt = 0f;
            }

            if (successBanner != null && successBanner.activeSelf)
            {
                if (Time.unscaledTime >= successHideAt && successGroup != null)
                {
                    successGroup.alpha = Mathf.MoveTowards(
                        successGroup.alpha, 0f, Time.unscaledDeltaTime * 2.5f);
                    if (successGroup.alpha <= 0.01f)
                    {
                        successBanner.SetActive(false);
                    }
                }
            }
        }

        public void Add(CollectibleItem item)
        {
            if (item == null || collected.Contains(item))
            {
                return;
            }

            // 一次射线/一次点击只结算一件，避免多 Collider 或 XR 事件
            // 在同一帧重复添加。
            if (Time.frameCount == lastAddFrame ||
                Time.unscaledTime - lastAddTime < 0.25f)
            {
                return;
            }

            lastAddFrame = Time.frameCount;
            lastAddTime = Time.unscaledTime;
            collected.Add(item);
            RefreshHud();

            if (toastText != null)
            {
                toastText.text = $"已收录：{item.displayName}（{collected.Count}/{TotalCount}）";
                if (collected.Count >= TotalCount)
                {
                    toastText.text = "已收录全部三件土楼文物";
                }
                toastClearAt = Time.unscaledTime + 3.5f;
            }

            ShowSuccess(collected.Count >= TotalCount
                ? "三件文物已全部收录"
                : $"已收录：{item.displayName}");
        }

        private void ShowSuccess(string message)
        {
            if (successBanner == null)
            {
                return;
            }

            successBanner.SetActive(true);
            if (successText != null)
            {
                successText.text = message;
            }

            if (successGroup != null)
            {
                successGroup.alpha = 1f;
            }

            successHideAt = Time.unscaledTime + 2.2f;
        }

        public void NotifyDuplicate(CollectibleItem item)
        {
            if (toastText == null || item == null)
            {
                return;
            }

            toastText.text = $"已经收录：{item.displayName}";
            toastClearAt = Time.unscaledTime + 2.5f;
        }

        public void ShowDetail(int index)
        {
            CollectibleItem item = FindCollected(index);
            if (item == null)
            {
                if (toastText != null)
                {
                    toastText.text = "先收录这件展品，再查看档案";
                    toastClearAt = Time.unscaledTime + 2.5f;
                }
                return;
            }

            if (detailPanel == null)
            {
                return;
            }

            if (detailTitle != null)
            {
                detailTitle.text = index < slotNames.Length ? slotNames[index] : item.displayName;
            }

            if (detailBody != null && descriptions != null && index < descriptions.Length)
            {
                detailBody.text = descriptions[index];
            }

            detailPanel.SetActive(true);
        }

        private CollectibleItem FindCollected(int index)
        {
            if (index < 0 || slotIds == null || index >= slotIds.Length)
            {
                return null;
            }

            return collected.Find(item => item != null && item.itemId == slotIds[index]);
        }

        public void HideDetail()
        {
            if (detailPanel != null)
            {
                detailPanel.SetActive(false);
            }
        }

        private void RefreshHud()
        {
            int count = collected.Count;

            if (countText != null)
            {
                countText.text = $"客家文物档案  {count}/{TotalCount}";
            }

            if (slotTexts == null)
            {
                return;
            }

            for (int i = 0; i < slotTexts.Length; i++)
            {
                if (slotTexts[i] == null)
                {
                    continue;
                }

                string name = (slotNames != null && i < slotNames.Length)
                    ? slotNames[i]
                    : $"展品 {i + 1}";

                bool got = FindCollected(i) != null;
                slotTexts[i].text = got ? $"✓  {name}" : $"○  {name}";
                slotTexts[i].color = got
                    ? new Color(0.84f, 0.72f, 0.42f, 1f)
                    : new Color(0.72f, 0.72f, 0.68f, 1f);

                if (slotButtons != null && i < slotButtons.Length && slotButtons[i] != null)
                {
                    slotButtons[i].interactable = true;
                }
            }
        }
    }
}
