using UnityEngine;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 独立 HUD 实例：左下操作提示条（静态文案）。
    /// 文案、字号、颜色、描边、锚点偏移均在 Inspector 调整，OnValidate 时即时预览。
    /// </summary>
    public class ControlsHintView : MonoBehaviour
    {
        [Header("组件引用")]
        [SerializeField] private Text hintLabel;

        [Header("文案与样式")]
        [SerializeField] private string hintText =
            "WASD 移动  |  Shift 冲刺  |  空格 跳跃  |  对准展品按 E 找回  |  ESC 释放鼠标";
        [SerializeField] private int fontSize = 22;
        [SerializeField] private Color textColor = new Color(1f, 1f, 1f, 0.95f);
        [SerializeField] private Color outlineColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        [SerializeField] private Vector2 outlineDistance = new Vector2(1.5f, -1.5f);

        [Header("位置与尺寸（相对 HUD_Canvas 左下角）")]
        [SerializeField] private Vector2 size = new Vector2(1100f, 40f);
        [SerializeField] private Vector2 anchoredPosition = new Vector2(36f, 28f);

        private void Reset()
        {
            if (hintLabel == null) hintLabel = GetComponent<Text>();
            ApplyStyle();
        }

        private void OnValidate()
        {
            ApplyStyle();
        }

        [ContextMenu("应用提示样式")]
        public void ApplyStyle()
        {
            if (hintLabel == null) hintLabel = GetComponent<Text>();
            if (hintLabel == null) return;

            hintLabel.text = hintText;
            hintLabel.fontSize = fontSize;
            hintLabel.color = textColor;

            Outline outline = hintLabel.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = outlineColor;
                outline.effectDistance = outlineDistance;
            }

            RectTransform rt = hintLabel.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPosition;
        }
    }
}
