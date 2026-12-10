using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 给 World Space Canvas（房间木牌 / 操作提示）持续指定当前相机，
    /// 避免桌面/VR 切换后 Canvas 丢失 Event Camera。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class WorldCanvasCameraBinder : MonoBehaviour
    {
        private Canvas canvas;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
        }

        private void LateUpdate()
        {
            Camera cam = InputModeManager.Instance != null
                ? InputModeManager.Instance.ActiveCamera
                : Camera.main;

            if (cam != null && canvas != null)
            {
                canvas.worldCamera = cam;
            }
        }
    }
}
