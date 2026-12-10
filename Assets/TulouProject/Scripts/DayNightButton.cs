using UnityEngine;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// 场景内世界空间“昼夜”按钮。挂载在 UGUI Button 所在物体上。
    /// 自动把 Button.onClick 接到 DayNightController，不需要在 Inspector 拖事件。
    /// VR 手柄射线和键鼠中心射线都通过同一个 Button 触发。
    /// </summary>
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public class DayNightButton : MonoBehaviour
    {
        [Tooltip("场景中的 DayNightController；留空会自动查找。")]
        [SerializeField] private DayNightController dayNightController;

        [Tooltip("按钮上的 TMP 文本，用于显示当前可执行的操作。")]
        [SerializeField] private Text label;

        [SerializeField] private string dayLabel = "切换至夜晚";
        [SerializeField] private string nightLabel = "切换至白天";

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);

            if (dayNightController == null)
            {
                dayNightController = FindObjectOfType<DayNightController>();
            }
        }

        private void Start()
        {
            if (dayNightController == null)
            {
                Debug.LogError("[DayNightButton] 场景中缺少 DayNightController。", this);
                return;
            }

            dayNightController.StateChanged += HandleStateChanged;
            HandleStateChanged(dayNightController.IsNight);
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
            }

            if (dayNightController != null)
            {
                dayNightController.StateChanged -= HandleStateChanged;
            }
        }

        private void OnClick()
        {
            if (dayNightController != null)
            {
                dayNightController.Toggle();
            }
        }

        private void HandleStateChanged(bool isNight)
        {
            if (label != null)
            {
                label.text = isNight ? nightLabel : dayLabel;
            }
        }
    }
}
