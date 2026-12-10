using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Tulou
{
    /// <summary>
    /// 祖堂牌位交互：文字浮空贴在牌位上方（世界空间），始终面向玩家，没有背景板。
    /// 玩家走近出现"按 F 查看"，按 F 展开说明，再按 F 收起；走远自动收起。
    ///
    /// 挂载：场景里常驻物体，Interaction Point 指向 ANCHOR_AltarInteract。
    /// </summary>
    [DisallowMultipleComponent]
    public class AltarInfoZone : MonoBehaviour
    {
        [Header("交互点")]
        [Tooltip("牌位前的交互点；留空会自动找 ANCHOR_AltarInteract，再找不到就用本物体位置。")]
        [SerializeField] private Transform interactionPoint;

        [Tooltip("触发半径（米，水平距离）。")]
        [SerializeField, Min(0.5f)] private float radius = 2.8f;

        [Header("文字")]
        [SerializeField] private string hintText = "按 F 查看";

        [TextArea(6, 20)]
        [SerializeField]
        private string infoText =
            "土楼要素简介：\n" +
            "①夯土墙：这是土楼标志性夯土墙，采用黄土、砂石、竹枝分层夯筑而成，墙体厚度可达1米以上。" +
            "竹筋如同钢筋，加固墙体，兼具保温、防御、抗震的作用，是客家古建营造智慧的代表。\n" +
            "②环形回廊（走马廊）：环形回廊又称走马廊，连通同一层所有房间。方便族人走动、互助，" +
            "雨天不用淋雨穿行，是土楼内部重要的公共通道。\n" +
            "③天井：天井是土楼的中心庭院，承担采光、通风、雨水汇集的作用。雨水向天井汇聚，" +
            "也寓意“四水归堂”，同时这里是族人晾晒、孩童活动的公共空间。\n" +
            "④祖堂：祖堂位于土楼正中心，是整座土楼的精神核心，用来供奉祖先牌位，举办祭祀、婚嫁、" +
            "宗族议事等重要仪式，体现客家人敬祖重宗的文化传统。";

        [Header("排版")]
        [Tooltip("文字块中心相对交互点的抬高量（米）。")]
        [SerializeField] private float floatHeight = 0.45f;

        [Tooltip("世界空间 Canvas 的缩放，越小字越小。")]
        [SerializeField] private float canvasScale = 0.002f;

        [Tooltip("万一文字还是镜像的，勾上这个再翻 180°。")]
        [SerializeField] private bool flipFacing = false;

        private Canvas canvas;
        private Text hintLabel;
        private Text infoLabel;
        private bool visible;

        /// <summary>设置交互点（场景生成器会调用）。</summary>
        public void SetInteractionPoint(Transform point)
        {
            interactionPoint = point;
            if (canvas != null && point != null)
            {
                canvas.transform.position = point.position + Vector3.up * floatHeight;
            }
        }

        private void Awake()
        {
            if (interactionPoint == null)
            {
                GameObject anchor = GameObject.Find("ANCHOR_AltarInteract");
                if (anchor != null)
                {
                    interactionPoint = anchor.transform;
                }
            }
            if (interactionPoint == null)
            {
                interactionPoint = transform;
            }
            BuildWorldText();
        }

        private void Update()
        {
            bool inRange = IsPlayerInRange();

            if (hintLabel != null)
            {
                hintLabel.gameObject.SetActive(inRange && !visible);
            }

            if (inRange && WasInteractPressed())
            {
                SetVisible(!visible);
            }
            else if (visible && !inRange)
            {
                SetVisible(false);
            }
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (canvas == null || camera == null)
            {
                return;
            }
            Vector3 toCamera = camera.transform.position - canvas.transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Quaternion look = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
            // UI 的正面是 +Z；相机看到 +Z 面文字才是正的，所以默认再转 180°
            look *= Quaternion.Euler(0f, 180f, 0f);
            canvas.transform.rotation = flipFacing ? look * Quaternion.Euler(0f, 180f, 0f) : look;
        }

        private bool IsPlayerInRange()
        {
            Camera camera = Camera.main;
            if (camera == null || interactionPoint == null)
            {
                return false;
            }
            Vector3 a = camera.transform.position;
            Vector3 b = interactionPoint.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b) <= radius;
        }

        private static bool WasInteractPressed()
        {
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                pressed = true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F))
            {
                pressed = true;
            }
#endif
            return pressed;
        }

        private void SetVisible(bool value)
        {
            visible = value;
            if (infoLabel != null)
            {
                infoLabel.gameObject.SetActive(value);
            }
            if (hintLabel != null && value)
            {
                hintLabel.gameObject.SetActive(false);
            }
        }

        private void BuildWorldText()
        {
            Vector3 origin = interactionPoint.position + Vector3.up * floatHeight;

            GameObject canvasGo = new GameObject("AltarInfoText");
            canvasGo.transform.position = origin;
            canvasGo.transform.localScale = Vector3.one * canvasScale;

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1400f, 900f);
            canvasRect.pivot = new Vector2(0.5f, 0.5f);

            Font font = LoadFont();

            // 提示："按 F 查看"，贴在牌位上方
            GameObject hintGo = new GameObject("Hint");
            hintGo.transform.SetParent(canvasGo.transform, false);
            hintLabel = hintGo.AddComponent<Text>();
            hintLabel.font = font;
            hintLabel.fontSize = 46;
            hintLabel.fontStyle = FontStyle.Bold;
            hintLabel.alignment = TextAnchor.MiddleCenter;
            hintLabel.color = new Color(1f, 0.92f, 0.72f, 1f);
            hintLabel.text = hintText;
            hintLabel.raycastTarget = false;
            Outline hintOutline = hintGo.AddComponent<Outline>();
            hintOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            hintOutline.effectDistance = new Vector2(2f, -2f);
            RectTransform hintRect = hintGo.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 0.5f);
            hintRect.anchorMax = new Vector2(0.5f, 0.5f);
            hintRect.pivot = new Vector2(0.5f, 0.5f);
            hintRect.anchoredPosition = Vector2.zero;
            hintRect.sizeDelta = new Vector2(620f, 90f);

            // 说明文字：同样浮空、居中、无背景
            GameObject infoGo = new GameObject("Info");
            infoGo.transform.SetParent(canvasGo.transform, false);
            infoLabel = infoGo.AddComponent<Text>();
            infoLabel.font = font;
            infoLabel.fontSize = 30;
            infoLabel.lineSpacing = 1.35f;
            infoLabel.alignment = TextAnchor.MiddleCenter;
            infoLabel.color = new Color(1f, 0.97f, 0.90f, 1f);
            infoLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            infoLabel.verticalOverflow = VerticalWrapMode.Overflow;
            infoLabel.text = infoText;
            infoLabel.raycastTarget = false;
            Outline infoOutline = infoGo.AddComponent<Outline>();
            infoOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            infoOutline.effectDistance = new Vector2(2f, -2f);
            RectTransform infoRect = infoGo.GetComponent<RectTransform>();
            infoRect.anchorMin = new Vector2(0.5f, 0.5f);
            infoRect.anchorMax = new Vector2(0.5f, 0.5f);
            infoRect.pivot = new Vector2(0.5f, 0.5f);
            infoRect.anchoredPosition = new Vector2(0f, 120f);
            infoRect.sizeDelta = new Vector2(1300f, 700f);

            infoGo.SetActive(false);
        }

        private static Font LoadFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun", "Arial" }, 30);
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return font;
        }
    }
}
