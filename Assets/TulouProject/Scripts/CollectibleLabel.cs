using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 可收集物件上方的小标签，始终面向当前相机。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    public class CollectibleLabel : MonoBehaviour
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

            if (cam == null)
            {
                return;
            }

            if (canvas != null)
            {
                canvas.worldCamera = cam;
            }

            Vector3 toLabel = transform.position - cam.transform.position;
            if (toLabel.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(toLabel.normalized, Vector3.up);
            }
        }
    }
}
