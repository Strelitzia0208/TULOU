using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Tulou
{
    /// <summary>
    /// 键鼠模式的“屏幕中心射线”：
    /// - 鼠标锁定后，准星固定在屏幕中心；
    /// - 每帧只做 1 次 UGUI GraphicRaycaster 查询 + 1 次 Physics.Raycast；
    /// - UI 按钮通过 ExecuteEvents 派发，和 VR 共用同一套 UGUI；
    /// - 世界热点通过 Hotspot 组件 + "Hotspot" 标签识别。
    ///
    /// 挂载：DesktopPlayer/Main Camera。
    /// </summary>
    [DisallowMultipleComponent]
    public class DesktopRayPointer : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private Camera playerCamera;

        [Tooltip("桌面 EventSystem（只挂 EventSystem，不要挂 InputModule）。")]
        [SerializeField] private EventSystem eventSystem;

        [Tooltip("世界空间 UI Canvas 上的普通 GraphicRaycaster，通常 1~2 个。")]
        [SerializeField] private GraphicRaycaster[] uiRaycasters;

        [Tooltip("屏幕中心准星 Graphic；Image / TMP_Text 都可。")]
        [SerializeField] private Graphic crosshair;

        [Header("射线")]
        [Tooltip("世界热点最大点击距离（米）。")]
        [SerializeField, Min(1.0f)] private float maxDistance = 24.0f;

        [Tooltip("世界射线检测层。建议排除 Player / Ignore Raycast。")]
        [SerializeField] private LayerMask worldMask = ~0;

        [Header("准星颜色")]
        [SerializeField] private Color idleColor = new Color(1.0f, 1.0f, 1.0f, 0.65f);
        [SerializeField] private Color highlightColor = new Color(1.0f, 0.72f, 0.18f, 1.0f);

        private PointerEventData pointerData;
        private readonly List<RaycastResult> uiResults = new List<RaycastResult>(16);
        private GameObject hoveredUi;
        private Hotspot hoveredHotspot;
        private CollectibleItem hoveredCollectible;
        private bool cursorWasLocked;
        private float cursorLockedAt;

        private void Awake()
        {
            if (playerCamera == null)
            {
                playerCamera = GetComponent<Camera>();
            }

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (eventSystem == null)
            {
                // 本模式专用的 EventSystem 应该是当前启用的那个。
                eventSystem = EventSystem.current;
            }

            if (crosshair != null)
            {
                crosshair.color = idleColor;
            }
        }

        private void Start()
        {
            if (eventSystem == null)
            {
                eventSystem = EventSystem.current;
            }

            // 场景里可能还有收藏清单 HUD 的 GraphicRaycaster；
            // 把显式引用和场景中启用的 Raycaster 合并，避免漏掉新增 UI。
            List<GraphicRaycaster> allRaycasters = new List<GraphicRaycaster>();
            if (uiRaycasters != null)
            {
                foreach (GraphicRaycaster raycaster in uiRaycasters)
                {
                    if (raycaster != null && !allRaycasters.Contains(raycaster))
                    {
                        allRaycasters.Add(raycaster);
                    }
                }
            }

            foreach (GraphicRaycaster raycaster in FindObjectsOfType<GraphicRaycaster>(true))
            {
                if (raycaster != null && raycaster.isActiveAndEnabled &&
                    !allRaycasters.Contains(raycaster))
                {
                    allRaycasters.Add(raycaster);
                }
            }

            uiRaycasters = allRaycasters.ToArray();

            pointerData = new PointerEventData(eventSystem)
            {
                button = PointerEventData.InputButton.Left,
                clickCount = 1
            };
        }

        private void Update()
        {
            if (playerCamera == null || Mouse.current == null)
            {
                return;
            }

            // 释放鼠标（Esc）时不做中心射线交互，避免和“点击重新锁定”打架。
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                cursorWasLocked = false;
                if (hoveredUi != null || hoveredHotspot != null || hoveredCollectible != null)
                {
                    SetUiHover(null);
                    hoveredHotspot = null;
                    SetCollectibleHover(null);
                    UpdateCrosshair();
                }
                return;
            }

            if (!cursorWasLocked)
            {
                cursorWasLocked = true;
                cursorLockedAt = Time.unscaledTime;
            }

            UpdatePointerDataPosition();

            bool uiHit = RaycastUi(out GameObject uiTarget);
            Hotspot worldHotspot = null;
            CollectibleItem worldCollectible = null;

            if (!uiHit)
            {
                RaycastWorld(out worldHotspot, out worldCollectible);
            }

            UpdateHover(uiHit ? uiTarget : null, worldHotspot, worldCollectible);
            UpdateCrosshair();

            if (!Mouse.current.leftButton.wasPressedThisFrame)
            {
                return;
            }

            // 锁定光标的那一下通常是“点击画面/窗口焦点”，
            // 不把它当成一次收藏操作；需要玩家再点一次。
            if (Time.unscaledTime - cursorLockedAt < 0.25f)
            {
                return;
            }

            if (uiHit)
            {
                ClickUi(uiTarget);
            }
            else if (worldCollectible != null)
            {
                worldCollectible.Collect();
            }
            else if (worldHotspot != null)
            {
                worldHotspot.Toggle();
            }
        }

        private void OnDisable()
        {
            SetUiHover(null);
            hoveredHotspot = null;
            SetCollectibleHover(null);
            if (crosshair != null)
            {
                crosshair.color = idleColor;
            }
        }

        private void UpdatePointerDataPosition()
        {
            if (pointerData == null)
            {
                return;
            }

            // 鼠标锁定时指针在屏幕中心；这里不依赖操作系统光标坐标。
            pointerData.position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        /// <summary>查询屏幕中心命中的 UGUI 元素。</summary>
        private bool RaycastUi(out GameObject target)
        {
            target = null;
            if (pointerData == null || uiRaycasters == null)
            {
                return false;
            }

            uiResults.Clear();
            foreach (GraphicRaycaster raycaster in uiRaycasters)
            {
                if (raycaster != null && raycaster.isActiveAndEnabled)
                {
                    raycaster.Raycast(pointerData, uiResults);
                }
            }

            if (uiResults.Count == 0)
            {
                return false;
            }

            // 多个 Canvas 时按 Sorting Layer / Order / Depth 取最上层。
            uiResults.Sort(CompareRaycastResults);
            pointerData.pointerCurrentRaycast = uiResults[0];
            target = uiResults[0].gameObject;
            return target != null;
        }

        private static int CompareRaycastResults(RaycastResult a, RaycastResult b)
        {
            int compare = b.sortingLayer.CompareTo(a.sortingLayer);
            if (compare != 0)
            {
                return compare;
            }

            compare = b.sortingOrder.CompareTo(a.sortingOrder);
            if (compare != 0)
            {
                return compare;
            }

            return a.depth.CompareTo(b.depth);
        }

        private void RaycastWorld(out Hotspot hotspot, out CollectibleItem collectible)
        {
            hotspot = null;
            collectible = null;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, worldMask,
                                 QueryTriggerInteraction.Ignore))
            {
                return;
            }

            collectible = hit.collider.GetComponentInParent<CollectibleItem>();
            if (collectible != null && collectible.IsCollected)
            {
                collectible = null;
            }

            if (collectible == null)
            {
                hotspot = hit.collider.GetComponentInParent<Hotspot>();
            }
        }

        private void UpdateHover(GameObject uiTarget, Hotspot hotspot,
            CollectibleItem collectible)
        {
            if (hoveredUi != uiTarget)
            {
                SetUiHover(uiTarget);
            }

            hoveredHotspot = hotspot;
            SetCollectibleHover(collectible);
        }

        private void SetCollectibleHover(CollectibleItem collectible)
        {
            if (hoveredCollectible == collectible)
            {
                return;
            }

            if (hoveredCollectible != null)
            {
                hoveredCollectible.SetHover(false);
            }

            hoveredCollectible = collectible;

            if (hoveredCollectible != null)
            {
                hoveredCollectible.SetHover(true);
            }
        }

        private void SetUiHover(GameObject target)
        {
            if (pointerData == null)
            {
                return;
            }

            if (hoveredUi != null && hoveredUi.activeInHierarchy)
            {
                ExecuteEvents.ExecuteHierarchy(
                    hoveredUi, pointerData, ExecuteEvents.pointerExitHandler);
            }

            hoveredUi = target;

            if (hoveredUi != null && hoveredUi.activeInHierarchy)
            {
                ExecuteEvents.ExecuteHierarchy(
                    hoveredUi, pointerData, ExecuteEvents.pointerEnterHandler);
            }
        }

        private void UpdateCrosshair()
        {
            if (crosshair == null)
            {
                return;
            }

            bool canClick = hoveredUi != null || hoveredHotspot != null ||
                            hoveredCollectible != null;
            crosshair.color = canClick ? highlightColor : idleColor;
        }

        private void ClickUi(GameObject target)
        {
            if (target == null || pointerData == null)
            {
                return;
            }

            pointerData.pressPosition = pointerData.position;
            pointerData.pointerPressRaycast = pointerData.pointerCurrentRaycast;
            pointerData.pointerPress = target;
            pointerData.rawPointerPress = target;
            pointerData.eligibleForClick = true;

            ExecuteEvents.ExecuteHierarchy(target, pointerData, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointerData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointerData, ExecuteEvents.pointerClickHandler);

            pointerData.pointerPress = null;
            pointerData.rawPointerPress = null;
            pointerData.eligibleForClick = false;
        }
    }
}
