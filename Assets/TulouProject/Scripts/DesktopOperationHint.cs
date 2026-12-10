using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 桌面端屏幕底部的操作提示条；进入 VR 后自动隐藏，避免固定 HUD。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class DesktopOperationHint : MonoBehaviour
    {
        private Canvas canvas;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
        }

        private void Update()
        {
            bool vr = InputModeManager.Instance != null && InputModeManager.Instance.IsVR;
            if (canvas != null && canvas.enabled == vr)
            {
                canvas.enabled = !vr;
            }
        }
    }
}
